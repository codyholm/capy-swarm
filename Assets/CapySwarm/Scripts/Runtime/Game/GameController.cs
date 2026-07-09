using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Types;
using CapySwarm.Rendering;
using CapySwarm.Game.Orchestrators;
using CapySwarm.UI;

namespace CapySwarm.Game
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class GameController : MonoBehaviour
    {
        [Header("Arena")]
        [SerializeField] private ArenaRegistry _arenaRegistry;
        [SerializeField] private Transform _worldMount;
        [SerializeField] private ArenaId _startArena = ArenaId.Mall;
        [SerializeField] private GameMode _startMode = GameMode.Endless;

        [Header("Herds")]
        [SerializeField] private HerdView _playerHerd;
        [SerializeField] private Transform _botsContainer;
        [SerializeField] private GameObject _botPrefab;

        [Header("Pickups / Camera")]
        [SerializeField] private PickupPool _pickups;
        [SerializeField] private FollowCamera _camera;

        [Header("UI (requirement)")]
        [SerializeField] private VirtualJoystick _joystick;

        // --- orchestrators (pinned order) ---
        private readonly InputOrchestrator _input = new InputOrchestrator();
        private readonly HudOrchestrator _hud = new HudOrchestrator();
        private readonly BotAIOrchestrator _botAI = new BotAIOrchestrator();
        private readonly RoundFlowOrchestrator _roundFlow = new RoundFlowOrchestrator();
        private readonly SpawningOrchestrator _spawning = new SpawningOrchestrator();
        private readonly CollisionsOrchestrator _collisions = new CollisionsOrchestrator();
        private readonly AbilitiesOrchestrator _abilities = new AbilitiesOrchestrator();
        private readonly DemoOrchestrator _demo = new DemoOrchestrator();

        private GameContext _ctx;
        private bool _paused;

        public GameContext Context => _ctx;
        public HudState Hud => _hud.Latest;
        public InputOrchestrator Input => _input;
        public HerdView PlayerHerd => _playerHerd;

        /// <summary>Raised once when the round ends (game over) — delegates to RoundFlowOrchestrator's
        public event System.Action<RoundState> RoundEnded
        {
            add => _roundFlow.RoundEnded += value;
            remove => _roundFlow.RoundEnded -= value;
        }

        /// <summary>
        /// Fail-fast check that every serialized scene reference is wired. Used by the scene-load
        /// EditMode test and callable at runtime before StartRound.
        /// </summary>
        public bool ValidateWiring(out string error)
        {
            if (_arenaRegistry == null) { error = "ArenaRegistry not assigned."; return false; }
            if (_worldMount == null) { error = "World mount not assigned."; return false; }
            if (_playerHerd == null) { error = "PlayerHerd not assigned."; return false; }
            if (_botsContainer == null) { error = "Bots container not assigned."; return false; }
            if (_botPrefab == null) { error = "Bot prefab not assigned."; return false; }
            if (_pickups == null) { error = "PickupPool not assigned."; return false; }
            if (_camera == null) { error = "FollowCamera not assigned."; return false; }
            if (_joystick == null) { error = "VirtualJoystick not assigned."; return false; }
            error = null;
            return true;
        }

        // ==================== lifecycle ====================

        private void Awake()
        {
            ProgressionHelper.DevFlags = (IDevFlags)GlobalState.Instance ?? new DefaultDevFlags();
        }

        private void Start()
        {
            // DemoMode overrides always win; the serialized _startArena/_startMode are the last-resort
            // fallback for opening Game.unity directly (no GlobalState instance yet).
            ArenaId arena = DemoMode.GetArenaOverride()
                ?? (GlobalState.Instance != null ? GlobalState.Instance.SelectedArenaId : _startArena);
            GameMode mode = DemoMode.GetModeOverride()
                ?? (GlobalState.Instance != null ? GlobalState.Instance.SelectedMode : _startMode);
            StartRound(arena, mode);
        }

        private void OnDestroy()
        {
            if (_playerHerd != null)
                _playerHerd.ObstacleBumped -= OnPlayerObstacleBumped;
        }

        // ==================== the pinned frame loop ====================

        private void FixedUpdate()
        {
            if (_ctx?.State == null || _paused)
                return;

            if (_ctx.DemoModeEnabled && _ctx.DemoRunEnded)
                return;

            if (_ctx.State.IsGameOver)
            {
                if (_ctx.DemoModeEnabled)
                    DemoOrchestrator.EndRun(_ctx);
                return;
            }

            float dt = Time.fixedDeltaTime;

            if (_joystick != null)
            {
                _input.ExternalActive = _joystick.IsActive;
                _input.ExternalDirection = _joystick.Direction;
            }

            _input.Tick(_ctx, dt);                      // 1  input
            _ctx.State.ElapsedTime += dt;               // 2  elapsed time
            _hud.Tick(_ctx);                            // 3  HUD projection
            _botAI.UpdateBotAI(_ctx);                   // 4  bot AI
            _botAI.ProcessPendingBotRespawns(_ctx);     // 5  pending respawns
            _roundFlow.CheckGameConditions(_ctx);       // 6  win/loss
            _spawning.UpdateSpawning(_ctx, dt);         // 7  spawning
            _spawning.UpdateShield(_ctx);               // 8  shield timer
            _ctx.Difficulty?.Update(_ctx.State);        // 9  difficulty (endless scaling)
            _collisions.CheckPlayerCollisions(_ctx);    // 10 player collisions (food→…→battle)
            _collisions.CheckBotFoodCollisions(_ctx);   // 10b bots eat food
            _abilities.Tick(_ctx, dt);                  // 11 abilities
            _demo.Tick(_ctx, dt);                       // 12 demo / autotest
        }

        // ==================== round bootstrap ====================

        /// <summary>Initialize and start a new round: load+merge the arena, build state, wire herds,
        /// pool, bots, difficulty, abilities, camera. See RoundFlowOrchestrator for the D3 merge path.</summary>
        public void StartRound(ArenaId arenaId, GameMode mode)
        {
            _ctx = new GameContext
            {
                DemoModeEnabled = DemoMode.IsEnabled(),
            };
            _ctx.DemoHideUi = _ctx.DemoModeEnabled && DemoMode.HideUi();

            // --- arena: load prefab + read bounds (units) ---
            LoadedArena loaded = _roundFlow.LoadArena(_arenaRegistry, arenaId);
            if (loaded.Instance != null && _worldMount != null)
                loaded.Instance.transform.SetParent(_worldMount, false);

            var def = loaded.Instance != null ? loaded.Instance.GetComponent<ArenaDefinition>() : null;
            Rect boundsUnits = def != null ? def.WorldBounds : ArenaDefinition.DefaultWorldBoundsUnits;
            _ctx.BoundsUnits = boundsUnits;

            // --- round state (merge geometry + base tuning → CreateRoundState) ---
            _ctx.State = _roundFlow.BuildRoundState(loaded, arenaId, mode);
            _ctx.ArenaBotSpeedMultiplier = _ctx.State.ArenaConfig.Tuning?.BotSpeedMultiplier ?? 1f;
            _ctx.UsePhysicsObstacles = loaded.Obstacles.Count > 0;
            _ctx.ObstacleRects = SpawnHelper.GetObstacleRects(_ctx.State.ArenaConfig);
            _ctx.FoodEatenThisRound = 0;
            _ctx.SpawnController.ResetForNewRound();
            _ctx.PendingBotRespawns.Clear();
            InitializeDemoAutotest(_ctx);

            // --- player herd ---
            _ctx.PlayerHerd = _playerHerd;
            _playerHerd.SetBounds(boundsUnits, 20f / Rendering.ViewScale.PixelsPerUnit);
            _playerHerd.SetMoveSpeedPx(GameConstants.PlayerSpeed);
            _playerHerd.ObstacleBumped -= OnPlayerObstacleBumped;
            _playerHerd.ObstacleBumped += OnPlayerObstacleBumped;
            _playerHerd.ResetToStartingSize();
            Vector2 safeSpawn = SpawnHelper.FindSafeSpawnNearCenter(_ctx.State.ArenaConfig, 40f, 30f);
            _playerHerd.SetLeaderPosition(safeSpawn);

            // --- pickup pool ---
            _ctx.Pickups = _pickups;
            if (_pickups != null)
            {
                _pickups.SetBounds(boundsUnits);
                _pickups.ReleaseAll();
            }

            // --- bots ---
            _ctx.BotManager = new BotManager(_botPrefab, _botsContainer,
                (clearance, avoid, avoidRadius, margin) => _spawning.TryGetValidSpawnPoint(_ctx, clearance, avoid, avoidRadius, margin));
            _ctx.BotManager.SetBoundsUnits(boundsUnits);
            _ctx.BotManager.SpawnInitialBots(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier);

            // --- difficulty (endless scaling side-effects) ---
            _ctx.Difficulty = new DifficultyManager(
                () => _ctx.BotManager.Count,
                () => _ctx.BotManager.SpawnAdditionalBot(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier),
                () => _ctx.BotManager.ApplySpeedMultiplier(GameConstants.BotSpeed, _ctx.State.CurrentSpeedMultiplier, _ctx.ArenaBotSpeedMultiplier));

            // --- abilities (visual-less) + end-round seam ---
            _abilities.BuildFor(_ctx);
            _collisions.EndRound = _roundFlow.EndRound;

            // --- initial food burst ---
            _spawning.SpawnInitialFood(_ctx);

            // --- camera ---
            if (_camera != null)
                _camera.SetTarget(_playerHerd.HeroTransform);
        }

        private static void InitializeDemoAutotest(GameContext ctx)
        {
            if (ctx == null || !ctx.DemoModeEnabled)
                return;

            ctx.DemoSeed = DemoMode.GetSeed();
            ctx.DemoRunSeconds = DemoMode.GetRunSeconds(12);
            ctx.DemoSnapshotEverySeconds = DemoMode.GetSnapshotEverySeconds(2f);
            ctx.DemoReportPath = DemoMode.GetReportPath();

            DemoRng.Initialize(ctx.DemoSeed);
            CapyTestLog.Enable();
            DemoReport.Enable(ctx.DemoReportPath);

            string arenaName = (ctx.State?.ArenaId.ToString() ?? "unknown").ToLowerInvariant();
            string modeName = (ctx.State?.Mode.ToString() ?? "unknown").ToLowerInvariant();
            DemoReport.Begin(arenaName, modeName, ctx.DemoSeed, ctx.DemoRunSeconds, 60);

            // regardless of --demo_capture_dir/--demo_no_screenshots so the harness is never promised
            // flag computation: !DemoMode.NoScreenshots() && captureDir non-empty.
            CapyTestLog.RunStart(
                arenaName,
                modeName,
                ctx.DemoSeed,
                ctx.DemoRunSeconds,
                false,
                null,
                null,
                ctx.DemoSnapshotEverySeconds,
                ctx.DemoReportPath);

            ctx.DemoSnapshotTimer = 0f;
            ctx.DemoFrameCount = 0;
            ctx.DemoRunEnded = false;
            ctx.DemoElapsed = 0f;
        }

        public void RestartRound()
        {
            if (_ctx?.BotManager != null)
                _ctx.BotManager.ClearBots();
            ArenaId arena = _ctx?.State?.ArenaId ?? _startArena;
            GameMode mode = _ctx?.State?.Mode ?? _startMode;
            StartRound(arena, mode);
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }


        public bool ShouldShowDemoLabPanel()
        {
            return DemoLabVisibility.ShouldShow(_ctx?.State, _ctx?.DemoModeEnabled ?? false, _ctx?.DemoHideUi ?? false);
        }


        private void OnPlayerObstacleBumped(Collider2D obstacle)
        {
            if (_ctx == null || _paused) return;
            _collisions.OnPlayerObstacleBumped(_ctx, obstacle);
        }
    }
}
