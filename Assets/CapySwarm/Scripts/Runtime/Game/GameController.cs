using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Types;
using CapySwarm.Rendering;
using CapySwarm.Game.Abilities;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Services;
using CapySwarm.UI;

namespace CapySwarm.Game
{
    /// <summary>
    /// Owns round startup and the fixed gameplay update order, delegating input, spawning,
    /// collisions, abilities, bots, goals, HUD, and round flow to focused orchestrators.
    /// </summary>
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

        [Header("Content")]
        [Tooltip("String-keyed skin -> CharacterAnimationSet lookup. Resolves the " +
                 "equipped player skin at StartRound; see ApplyPlayerSkin.")]
        [SerializeField] private ArtCatalog _artCatalog;

        [Header("Pickups / Camera")]
        [SerializeField] private PickupPool _pickups;
        [SerializeField] private FollowCamera _camera;

        [Header("UI (HUD / Pause)")]
        [SerializeField] private TouchJoystick _joystick;
        [SerializeField] private PauseMenu _pauseMenu;

        [Header("UI (Ability Choice)")]
        [SerializeField] private AbilityChoiceOverlayController _abilityOverlay;

        [Header("Ability Visuals")]
        [SerializeField] private Material _abilityLineMaterial;

        [Header("UI (Dev Panel)")]
        [SerializeField] private DemoLabPanelController _demoLabPanel;

        [Header("UI (Onboarding)")]
        [SerializeField] private InGameOnboardingOverlay _onboardingOverlay;

        [Header("Arena Fill Background")]
        [Tooltip("The shared 1-native-px solid-white sprite (ArenaSharedAssets.SolidWhitePath) -- " +
                 "reused for the runtime fill layer, exactly like every arena's own baked Background.")]
        [SerializeField] private Sprite _solidWhiteSprite;
        [Tooltip("Mall's tiled floor texture (mall_floor_tile.png) for the procedural Mall background.")]
        [SerializeField] private Sprite _mallFloorTileSprite;
        [Tooltip("Backrooms' tiled carpet texture (backrooms_carpet.png) for the procedural Backrooms " +
                 "background.")]
        [SerializeField] private Sprite _backroomsCarpetSprite;

        private ArenaFillBackground _arenaFillBackground;

        [Header("Defeat Burst")]
        [Tooltip("Pooled one-shot particle burst played at a bot's LeaderPosition on defeat (battle or " +
                 "ability-caused). " +
                 "Optional: if unassigned, SpawnDefeatBurst below no-ops and no burst plays (same " +
                 "silent-degrade convention as _solidWhiteSprite's arena-fill-background layer).")]
        [SerializeField] private GameObject _defeatBurstPrefab;

        // Not scene-serialized -- created/reset purely in code every round (AbilitiesOrchestrator.BuildFor's
        // exact _effectPool/_effectsContainer pattern), keyed by the one _defeatBurstPrefab above.
        private readonly AbilityEffectPool _defeatBurstPool = new AbilityEffectPool();
        private Transform _defeatBurstContainer;

        // --- orchestrators (pinned order) ---
        private readonly InputOrchestrator _input = new InputOrchestrator();
        private readonly HudOrchestrator _hud = new HudOrchestrator();
        private readonly RunGoalsOrchestrator _runGoals = new RunGoalsOrchestrator();
        private readonly BotAIOrchestrator _botAI = new BotAIOrchestrator();
        private readonly RoundFlowOrchestrator _roundFlow = new RoundFlowOrchestrator();
        private readonly SpawningOrchestrator _spawning = new SpawningOrchestrator();
        private readonly CollisionsOrchestrator _collisions = new CollisionsOrchestrator();
        private readonly AbilitiesOrchestrator _abilities = new AbilitiesOrchestrator();
        private readonly DemoOrchestrator _demo = new DemoOrchestrator();
        private readonly DemoAbilityAutomationOrchestrator _demoAbilities = new DemoAbilityAutomationOrchestrator();

        private DemoCaptureController _demoCapture;
        private bool _demoPickupStreamProofCapture;
        private bool _demoPickupStreamProofCaptureStarted;
        private float _demoPickupStreamProofCaptureStartSeconds;

        // --demo_capture_on_ability, parsed once per round in InitializeDemoAbilityCastCapture
        // (mirrors DemoAbilityAutomationOrchestrator.Initialize's own once-per-round parse of its
        // sibling demo flags rather than re-parsing on every cast).
        private AbilityId? _demoCaptureOnAbility;

        private GameContext _ctx;
        private bool _paused;
        private bool _roundStartGateActive;

        // Exposed for UI (HUD/joystick/results) and the PlayMode smoke.
        public GameContext Context => _ctx;
        public HudState Hud => _hud.Latest;
        // Named to match RunGoalsOrchestrator.ActiveGoals (not "RunGoals" -- that's the static engine
        // class in this same namespace; a same-named property would shadow it for any future code
        // written inside this class).
        public IReadOnlyList<RunGoal> ActiveGoals => _runGoals.ActiveGoals;
        public InputOrchestrator Input => _input;
        public HerdView PlayerHerd => _playerHerd;

        /// <summary>Test seam (mirrors Context/Abilities above): lets EditMode/PlayMode tests observe
        /// --demo_capture_on_ability wiring via DemoCaptureController's own internal
        /// CaptureIndex/PeriodicCaptureCount counters, without widening DemoCaptureController's
        /// internals to public.</summary>
        internal DemoCaptureController DemoCapture => _demoCapture;

        /// <summary>The battle-ability choice orchestrator (roll/apply/reroll/telemetry) — exposed for
        /// UI (the overlay's own click handlers forward into <see cref="PickAbility"/>/
        /// <see cref="RequestAbilityReroll"/> below rather than reading this directly) and PlayMode
        /// tests.</summary>
        public AbilitiesOrchestrator Abilities => _abilities;

        /// <summary>The battle ability choice overlay UI — exposed for PlayMode tests.</summary>
        public AbilityChoiceOverlayController AbilityOverlay => _abilityOverlay;

        /// <summary>The onboarding presentation surface — exposed for PlayMode tests.</summary>
        public InGameOnboardingOverlay OnboardingOverlay => _onboardingOverlay;

        /// <summary>Whether automatic onboarding currently owns the round-start freeze.</summary>
        public bool IsRoundStartGateActive => _roundStartGateActive;

        /// <summary>Raised once when the round ends (game over) — delegates to RoundFlowOrchestrator's
        /// event. <see cref="UI.ResultsOverlay"/> subscribes here. Carries the
        /// <see cref="RoundResultSummary"/> the persistence seam produced (null if no live
        /// GlobalState applied the round).</summary>
        public event System.Action<RoundState, RoundResultSummary> RoundEnded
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
            if (_artCatalog == null) { error = "ArtCatalog not assigned."; return false; }
            if (_worldMount == null) { error = "World mount not assigned."; return false; }
            if (_playerHerd == null) { error = "PlayerHerd not assigned."; return false; }
            if (_botsContainer == null) { error = "Bots container not assigned."; return false; }
            if (_botPrefab == null) { error = "Bot prefab not assigned."; return false; }
            if (_pickups == null) { error = "PickupPool not assigned."; return false; }
            if (_camera == null) { error = "FollowCamera not assigned."; return false; }
            if (_joystick == null) { error = "TouchJoystick not assigned."; return false; }
            if (_pauseMenu == null) { error = "PauseMenu not assigned."; return false; }
            if (_abilityOverlay == null) { error = "AbilityChoiceOverlayController not assigned."; return false; }
            if (_abilityLineMaterial == null) { error = "Ability line material not assigned."; return false; }
            if (_demoLabPanel == null) { error = "DemoLabPanelController not assigned."; return false; }
            if (_onboardingOverlay == null) { error = "InGameOnboardingOverlay not assigned."; return false; }
            error = null;
            return true;
        }

        // ==================== lifecycle ====================

        private void Awake()
        {
            DemoRng.ConfigureRuntimeDefaults(Debug.Log, Debug.LogWarning);
            CapyTestLog.ConfigureRuntimeDefault(Debug.Log);
            DemoReport.ConfigureRuntimeDefaults(Debug.Log, Debug.LogError);

            if (_onboardingOverlay != null)
                _onboardingOverlay.Dismissed += CompleteRoundStartGate;
            _roundFlow.RoundEnded += HandleRoundEnded;
        }

        private void Start()
        {
            // Read GlobalState.Instance.SelectedArenaId / SelectedMode when Bootstrap ran first;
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
            if (_onboardingOverlay != null)
                _onboardingOverlay.Dismissed -= CompleteRoundStartGate;
            ReleaseRoundStartGateForDestruction();

            _roundFlow.RoundEnded -= HandleRoundEnded;
            _abilities.ResetPlayerSpeedEffects(_ctx);

            if (_playerHerd != null)
                _playerHerd.ObstacleBumped -= OnPlayerObstacleBumped;

            if (AudioManager.Instance != null) AudioManager.Instance.StopBackgroundMusic();
        }

        private void HandleRoundEnded(RoundState _, RoundResultSummary __)
        {
            CancelRoundStartGate();
            _abilities.ResetPlayerSpeedEffects(_ctx);
            // The round is over and the results screen owns the screen -- the joystick must not
            // stay eligible for a stray touch behind it.
            _joystick?.SetGameplayActive(false);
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
            _ctx.BotManager?.TickSpawnProtections(dt);  // 2b enemy activation protection
            _hud.Tick(_ctx);                            // 3  HUD projection
            _runGoals.Tick(_ctx);                       // 3b run goals
            _botAI.UpdateBotAI(_ctx);                   // 4  bot AI
            _botAI.ProcessPendingBotRespawns(_ctx);     // 5  pending respawns
            _roundFlow.CheckGameConditions(_ctx);       // 6  win/loss
            if (StopAfterRoundEnd())
                return;
            _spawning.UpdateSpawning(_ctx, dt);         // 7  spawning
            _spawning.UpdateShield(_ctx);               // 8  shield timer
            _ctx.Difficulty?.Update(_ctx.State);        // 9  difficulty (endless scaling)
            _collisions.CheckPlayerCollisions(_ctx);    // 10 player collisions (food→…→battle)
            if (StopAfterRoundEnd())
                return;
            _collisions.CheckBotFoodCollisions(_ctx);   // 10b bots eat food
            _abilities.Tick(_ctx, dt);                  // 11 abilities
            // 11b ability choice threshold reached: pause + show the overlay. Guarded on
            // !_ctx.State.IsGameOver because steps 6 (CheckGameConditions) and 10 (CheckPlayerCollisions,
            // battle defeats) can set IsGameOver THIS SAME frame — the top-of-frame guard above only
            // catches the PREVIOUS frame's game-over, so without this check a threshold crossed on the
            // exact frame the round ends could open the ability overlay on top of the results screen.
            // UNIFIED for interactive and demo/harness runs (see
            // AbilitiesOrchestrator.TryOpenChoiceIfThresholdReached's doc comment) — the overlay's own
            // 20s unscaled auto-pick deadline keeps a seeded harness run from hanging indefinitely.
            if (!_ctx.State.IsGameOver && _abilities.TryOpenChoiceIfThresholdReached(_ctx))
                OpenAbilityOverlay();
            _demo.Tick(_ctx, dt);                       // 12 demo / autotest
            if (!_ctx.State.IsGameOver && !_abilities.IsChoosingAbility)
                _demoAbilities.Tick(_ctx, _abilities);
            TickDemoCapture();                         // 12c demo screenshot capture
        }

        /// <summary>
        /// Ends the fixed-step immediately after a loss is observed. Collision and condition
        /// checks can finalize a round in the middle of this method; no later spawn, pickup, or
        /// ability work may mutate the state captured by <see cref="RoundFlowOrchestrator.EndRound"/>
        /// before the demo report is written.
        /// </summary>
        private bool StopAfterRoundEnd()
        {
            if (_ctx?.State == null || !_ctx.State.IsGameOver)
                return false;

            if (_ctx.DemoModeEnabled)
                DemoOrchestrator.EndRun(_ctx);
            return true;
        }

        /// <summary>Opens the ability choice overlay: pauses, hides the pause menu (see
        /// <see cref="PauseMenu.HideForOverlay"/>'s doc comment), and shows the current choices.
        /// Shared by the threshold path (FixedUpdate step 11b) and
        /// DemoLab's "Offer Ability" button (<see cref="RequestDemoAbilityOffer"/>) — both call
        /// <c>AbilitiesOrchestrator</c> methods that roll into <c>_abilities.CurrentChoices</c>/
        /// <c>CurrentOptions</c> first, then call this to actually show it.</summary>
        private void OpenAbilityOverlay()
        {
            SetPaused(true);
            _pauseMenu?.HideForOverlay();
            _abilityOverlay?.ShowChoices(_abilities.CurrentChoices, _ctx.State, _abilities.CurrentOptions);
        }

        // ==================== round bootstrap ====================

        /// <summary>Initialize and start a new round: load+merge the arena, build state, wire herds,
        /// pool, bots, difficulty, abilities, camera. See RoundFlowOrchestrator for the merge path.</summary>
        public void StartRound(ArenaId arenaId, GameMode mode)
        {
            CancelRoundStartGate();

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
            _ctx.ConfigurePickupStreams();
            EnsureArenaFillBackground(arenaId, boundsUnits, loaded.Instance);
            _ctx.ArenaBotSpeedMultiplier = _ctx.State.ArenaConfig.Tuning?.ResolveBotSpeedMultiplier(_ctx.State.Mode) ?? 1f;
            _ctx.UsePhysicsObstacles = loaded.Obstacles.Count > 0;
            _ctx.ObstacleRects = SpawnHelper.GetObstacleRects(_ctx.State.ArenaConfig);
            _ctx.FoodEatenThisRound = 0;
            _ctx.PendingBotRespawns.Clear();
            InitializeDemoAutotest(_ctx);
            GameRng.PrepareForRound();
            _demoAbilities.Initialize(_ctx);

            // --- player herd ---
            _ctx.PlayerHerd = _playerHerd;
            ApplyEquippedPlayerSkin();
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
                int foodCap = _ctx.State.ArenaConfig.MaxFoodCount;
                _pickups.PrepareForRound(
                    foodCap,
                    GameConstants.AmbientCoinMaxCount,
                    GameConstants.ShieldMaxCount,
                    GameConstants.EnergyMaxCount,
                    GameConstants.RewardCoinHardCap);
                _ctx.PreparePickupScratch(
                    foodCap,
                    GameConstants.AmbientCoinMaxCount,
                    GameConstants.ShieldMaxCount,
                    GameConstants.EnergyMaxCount,
                    GameConstants.RewardCoinHardCap);
            }

            // --- bots ---
            _ctx.BotManager = new BotManager(_botPrefab, _botsContainer,
                (clearance, avoid, avoidRadius, margin) => _spawning.TryGetValidSpawnPoint(
                    _ctx, GameConstants.BotSpawnSpreadFactor, clearance, avoid, avoidRadius, margin));
            _ctx.BotManager.SetBoundsUnits(boundsUnits);
            _ctx.BotManager.SpawnInitialBots(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier);

            // --- difficulty (endless scaling side-effects) ---
            _ctx.Difficulty = new DifficultyManager(
                () => _ctx.BotManager.Count,
                () => _ctx.BotManager.SpawnAdditionalBot(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier),
                () => _ctx.BotManager.ApplySpeedMultiplier(GameConstants.BotSpeed, _ctx.State.CurrentSpeedMultiplier, _ctx.ArenaBotSpeedMultiplier),
                Debug.Log);

            // --- abilities (visual-less) + end-round seam ---
            _abilities.BuildFor(_ctx, _collisions, _abilityLineMaterial);
            _collisions.EndRound = _roundFlow.EndRound;

            // --- run goals: selected once per round, same bootstrap timing as
            // abilities above -- see RunGoalsOrchestrator's own mode guard (Endless only).
            _runGoals.SelectFor(_ctx);

            _defeatBurstPool.ResetForNewRound();
            if (_defeatBurstContainer != null)
                DestroyImmediate(_defeatBurstContainer.gameObject);
            _defeatBurstContainer = new GameObject("DefeatBursts").transform;
            if (_worldMount != null)
                _defeatBurstContainer.SetParent(_worldMount, false);
            _defeatBurstPool.SetContainer(_defeatBurstContainer);
            _collisions.BotDefeated = SpawnDefeatBurst;

            // --- initial food burst ---
            _spawning.SpawnInitialFood(_ctx);
            if (_ctx.DemoModeEnabled && DemoMode.PickupStreamProof())
                _spawning.StagePickupStreamProof(_ctx);

            SpawnDemoFlaggedEnemies();
            BootstrapDemoAbilityAutomation();
            InitializeDemoCapture();
            InitializeDemoAbilityCastCapture();

            // --- camera ---
            if (_camera != null)
            {
                _camera.SetBounds(boundsUnits);
                _camera.SetTarget(_playerHerd.HeroTransform);
            }

            if (AudioManager.Instance != null) AudioManager.Instance.PlayBackgroundMusic();

            // Presentation is the only step above that varies per round: everything before this point
            // builds an identical world whether or not guidance runs, so the bootstrap never has to
            // ask whether onboarding is eligible. Guidance hides the initial enemies and pickups and
            // freezes the round; every ineligible or fail-open route starts the fully prepared round
            // immediately.
            if (TryBeginRoundStartGate())
            {
                _ctx.BotManager.HideAllBots();
                if (_ctx.Pickups != null) _ctx.Pickups.HideAllPickups();
                SetPaused(true);
                _pauseMenu?.HideForOverlay();
            }
            else
            {
                SetPaused(false);
            }
        }

        private void ApplyEquippedPlayerSkin()
        {
            if (_artCatalog == null || _playerHerd == null)
                return;

            string demoSkinId = DemoMode.IsEnabled() ? DemoMode.GetSkinRaw() : null;
            string skinId = !string.IsNullOrWhiteSpace(demoSkinId)
                ? demoSkinId
                : GlobalState.Instance != null
                    ? GlobalState.Instance.State.SelectedSkinId
                    : "default";
            CapySkin skin = Skins.GetSkin(skinId);
            CharacterAnimationSet heroSet = _artCatalog.GetCharacterAnimationSet(skin.SpriteFramesPath);
            if (heroSet == null)
                return; // missing catalog entry: leave whatever the scene/prefab already wired untouched.

            CapySkin defaultSkin = Skins.GetSkin("default");
            CharacterAnimationSet followerSet = _artCatalog.GetCharacterAnimationSet(defaultSkin.SpriteFramesPath);
            _playerHerd.ApplyAnimationSets(heroSet, followerSet);
        }

        private void EnsureArenaFillBackground(ArenaId arenaId, Rect boundsUnits, GameObject arenaInstance)
        {
            if (_arenaFillBackground != null)
            {
                DestroyImmediate(_arenaFillBackground.gameObject);
                _arenaFillBackground = null;
            }

            if (_worldMount == null || _solidWhiteSprite == null || _ctx?.State?.ArenaConfig == null)
                return;

            var backgroundChild = arenaInstance != null ? arenaInstance.transform.Find("Background") : null;
            var backgroundSr = backgroundChild != null ? backgroundChild.GetComponent<SpriteRenderer>() : null;
            if (backgroundSr != null)
                backgroundSr.enabled = false;

            var go = new GameObject("ArenaFillBackground");
            go.transform.SetParent(_worldMount, false);
            go.transform.SetSiblingIndex(0);
            _arenaFillBackground = go.AddComponent<ArenaFillBackground>();
            _arenaFillBackground.Initialize(boundsUnits, _solidWhiteSprite);

            Color ownColor = _ctx.State.ArenaConfig.GetBackgroundColor();

            switch (arenaId)
            {
                case ArenaId.Mall:
                    if (_mallFloorTileSprite != null)
                    {
                        _arenaFillBackground.ConfigureTiled(
                            new Color(0.06f, 0.18f, 0.20f, 1f),
                            _mallFloorTileSprite, Vector2.one, new Color(1f, 1f, 1f, 0.78f));
                        _arenaFillBackground.SetGrid(true, cellSizePx: 128f, lineWidthPx: 2f, majorEvery: 4);
                    }
                    else
                    {
                        _arenaFillBackground.Configure(ownColor);
                    }
                    break;

                case ArenaId.Ohio:
                    _arenaFillBackground.Configure(new Color(0.76f, 0.77f, 0.79f, 1f)); // sidewalk override.
                    _arenaFillBackground.SetGrid(true, cellSizePx: 128f, lineWidthPx: 1f, majorEvery: 4);
                    _arenaFillBackground.SetRoadGrid(true, blockSizePx: 960f, roadWidthPx: 300f,
                        roadColor: new Color(0.40f, 0.40f, 0.46f, 1f),
                        laneColor: new Color(1f, 1f, 1f, 0.35f),
                        centerLaneColor: new Color(1f, 0.86f, 0.20f, 0.45f),
                        crosswalkColor: new Color(1f, 1f, 1f, 0.55f));
                    break;

                case ArenaId.PoolParty:
                    _arenaFillBackground.Configure(ownColor);
                    _arenaFillBackground.SetGrid(true, cellSizePx: 128f, lineWidthPx: 2f, majorEvery: 4);
                    break;

                case ArenaId.Backrooms:
                    if (_backroomsCarpetSprite != null)
                    {
                        _arenaFillBackground.ConfigureTiled(ownColor, _backroomsCarpetSprite, Vector2.one,
                            new Color(1f, 1f, 1f, 0.60f));
                    }
                    else
                    {
                        _arenaFillBackground.Configure(ownColor);
                    }
                    _arenaFillBackground.SetGrid(true, cellSizePx: 128f, lineWidthPx: 1f, majorEvery: 4);
                    break;

                case ArenaId.NightMarket:
                    _arenaFillBackground.Configure(ownColor);
                    _arenaFillBackground.SetGrid(true, cellSizePx: 128f, lineWidthPx: 1f, majorEvery: 4);
                    break;

                case ArenaId.VolcanoValley:
                    _arenaFillBackground.Configure(ownColor);
                    var lavaMinor = new Color(1f, 0.4f, 0f, 0.12f);
                    var lavaMajor = new Color(1f, 0.4f, 0f, 0.22f);
                    _arenaFillBackground.SetGrid(true, cellSizePx: 128f, lineWidthPx: 2f, majorEvery: 4,
                        minorColorOverride: lavaMinor, majorColorOverride: lavaMajor);
                    break;

                default:
                    _arenaFillBackground.Configure(ownColor);
                    break;
            }
        }

        private const float DefeatBurstMaxLifetimeSeconds = 0.4f;

        private void SpawnDefeatBurst(Vector2 positionPx)
        {
            if (_defeatBurstPrefab == null || _ctx?.State == null)
                return;

            Vector3 positionUnits = (Vector3)CoordinateMap.PxToUnits(positionPx, _ctx.BoundsUnits, ViewScale.PixelsPerUnit);
            GameObject instance = _defeatBurstPool.Acquire(_defeatBurstPrefab, positionUnits, Quaternion.identity);

            var lifetime = instance.GetComponent<AbilityEffectLifetime>();
            if (lifetime != null)
                lifetime.Begin(_defeatBurstPool, DefeatBurstMaxLifetimeSeconds);

            var particles = instance.GetComponent<ParticleSystem>();
            if (particles != null)
            {
                // Clear+Play (not just Play): a pooled instance may carry residual particles from a
                // previous rental if it was ever released early -- guarantees a clean burst every time.
                particles.Clear(true);
                particles.Play(true);
            }
        }

        /// <summary>Begins gate ownership only after onboarding confirms it is actually visible.</summary>
        private bool TryBeginRoundStartGate()
        {
            if (_onboardingOverlay == null)
                return false;

            bool hasSeen = GlobalState.Instance == null || GlobalState.Instance.State.HasSeenInGameOnboarding;
            if (!OnboardingFlow.ShouldShow(_ctx.DemoModeEnabled, _ctx.DemoHideUi, hasSeen))
                return false;

            if (!_onboardingOverlay.Show())
                return false;

            _roundStartGateActive = true;
            return true;
        }

        /// <summary>
        /// Reveals the initial enemies and pickups and releases a live gated round. Guidance counts
        /// as seen only here, so a player who leaves before finishing it still receives it on their
        /// next round.
        /// </summary>
        private void CompleteRoundStartGate()
        {
            if (!_roundStartGateActive)
                return;

            _roundStartGateActive = false;
            if (_ctx?.State != null && !_ctx.State.IsGameOver)
            {
                if (_ctx.BotManager != null)
                    _ctx.BotManager.RevealAllBots();
                if (_ctx.Pickups != null)
                    _ctx.Pickups.RevealAllPickups();
            }

            if (GlobalState.Instance != null)
                GlobalState.Instance.MarkInGameOnboardingSeen();

            SetPaused(false);
        }

        /// <summary>Releases a live gate without revealing its hidden enemies or marking guidance seen.</summary>
        private void CancelRoundStartGate()
        {
            if (!_roundStartGateActive)
                return;

            _roundStartGateActive = false;
            if (_onboardingOverlay != null)
                _onboardingOverlay.Dismiss();
            SetPaused(false);
        }

        /// <summary>Normalizes global pause state without re-arming live-round collaborators.</summary>
        private void ReleaseRoundStartGateForDestruction()
        {
            _roundStartGateActive = false;
            if (_onboardingOverlay != null)
                _onboardingOverlay.Dismiss();
            _paused = false;
            Time.timeScale = 1f;
        }

        private void SpawnDemoFlaggedEnemies()
        {
            if (!_ctx.DemoModeEnabled)
                return;
            if (_ctx.BotManager == null || _ctx.State?.ArenaConfig == null || _playerHerd == null)
                return;

            Vector2 playerPosition = _playerHerd.LeaderPosition;

            if (DemoMode.SpawnAllEnemies())
                _ctx.BotManager.SpawnEnemyRoster(_ctx.State, playerPosition, _ctx.ArenaBotSpeedMultiplier);

            string enemyRaw = DemoMode.GetSpawnEnemyRaw();
            if (string.IsNullOrWhiteSpace(enemyRaw))
                return;

            if (!DemoMode.TryParseEnemyType(enemyRaw, out EnemyType enemyType))
            {
                string message = $"Unknown enemy '{enemyRaw}'.";
                DemoReport.AddFailure("invalid_demo_spawn_enemy", message, _ctx.DemoFrameCount);
                Debug.LogError($"[DemoMode] {message} Skipping selected enemy spawn.");
                return;
            }

            string countRaw = DemoMode.GetSpawnEnemyCountRaw();
            if (!DemoMode.TryParseEnemySpawnCount(countRaw, out int count, out string error))
            {
                DemoReport.AddFailure("invalid_demo_spawn_enemy_count", error, _ctx.DemoFrameCount);
                Debug.LogError($"[DemoMode] Invalid --demo_spawn_enemy_count value: {error} Skipping selected enemy spawn.");
                return;
            }

            _ctx.BotManager.SpawnEnemyType(_ctx.State, playerPosition, _ctx.ArenaBotSpeedMultiplier, enemyType, count);
        }

        private void BootstrapDemoAbilityAutomation()
        {
            if (!_ctx.DemoModeEnabled)
                return;

            if (_demoAbilities.HasAutomation)
                _ctx.BotManager?.SpawnCombatTargetHerds(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier);

            _demoAbilities.ApplyForcedAbility(_ctx, _abilities);
        }

        private void InitializeDemoCapture()
        {
            _demoCapture = null;
            _demoPickupStreamProofCapture = false;
            _demoPickupStreamProofCaptureStarted = false;
            _demoPickupStreamProofCaptureStartSeconds = 0f;
            if (!_ctx.DemoModeEnabled)
                return;

            string captureDir = DemoMode.GetCaptureDir();
            if (string.IsNullOrWhiteSpace(captureDir))
                return;

            _demoCapture = new DemoCaptureController();
            int everyFrames = DemoMode.GetCaptureEveryFrames();
            if (DemoMode.PickupStreamProof())
            {
                _demoPickupStreamProofCapture = true;
                _demoPickupStreamProofCaptureStartSeconds = DemoMode.GetCaptureStartSeconds(1f);
                everyFrames = Mathf.Max(1, Mathf.RoundToInt(DemoMode.GetCaptureEverySeconds(4f) * 60f));
            }

            _demoCapture.Initialize(captureDir, everyFrames, DemoMode.GetCaptureCount());
            _demoCapture.AttachContext(gameObject, GetCaptureMetadata);
        }

        private void TickDemoCapture()
        {
            if (_demoCapture == null)
                return;

            Camera captureCamera = _camera != null ? _camera.Camera : null;
            float elapsedTime = _ctx?.State?.ElapsedTime ?? 0f;
            if (!_demoPickupStreamProofCapture)
            {
                _demoCapture.TickCapture(captureCamera, elapsedTime);
                return;
            }

            if (elapsedTime < _demoPickupStreamProofCaptureStartSeconds)
                return;

            if (!_demoPickupStreamProofCaptureStarted)
            {
                _demoPickupStreamProofCaptureStarted = true;
                CapturePickupStreamProofSubject(
                    captureCamera, PickupStreamId.Food, "food", "before", periodic: false);
                CapturePickupStreamProofSubject(
                    captureCamera, PickupStreamId.AmbientCoin, "ambient_coin", "before", periodic: false);
                CapturePickupStreamProofSubject(
                    captureCamera, PickupStreamId.Energy, "energy", "before", periodic: false);
                CapturePickupStreamProofReward(
                    captureCamera, "before", periodic: false);
                return;
            }

            if (_demoCapture.WillCaptureOnNextTick)
                CapturePickupStreamProofPeriodicBoundary(captureCamera);
            else
                _demoCapture.TickCapture(captureCamera, elapsedTime);
        }

        private void CapturePickupStreamProofPeriodicBoundary(Camera captureCamera)
        {
            switch (_demoCapture.PeriodicCaptureCount)
            {
                case 0:
                    CapturePickupStreamProofSubject(
                        captureCamera, PickupStreamId.Food, "food", "after", periodic: true);
                    CapturePickupStreamProofSubject(
                        captureCamera, PickupStreamId.AmbientCoin, "ambient_coin", "after", periodic: false);
                    break;
                case 1:
                    CapturePickupStreamProofSubject(
                        captureCamera, PickupStreamId.Energy, "energy", "after", periodic: true);
                    break;
                case 2:
                    CapturePickupStreamProofReward(captureCamera, "after", periodic: true);
                    break;
                case 3:
                    CapturePickupStreamProofSubject(
                        captureCamera, PickupStreamId.Shield, "shield", "before", periodic: true);
                    break;
                case 4:
                    CapturePickupStreamProofSubject(
                        captureCamera, PickupStreamId.Shield, "shield", "after", periodic: true);
                    break;
            }
        }

        private void CapturePickupStreamProofSubject(
            Camera captureCamera,
            PickupStreamId stream,
            string streamName,
            string phase,
            bool periodic)
        {
            bool hasExpectation = _ctx.TryGetPickupProofProtected(stream, out int subjectId);
            CapturePickupProofSubject(
                captureCamera,
                streamName,
                phase,
                periodic,
                hasExpectation,
                subjectId);
        }

        private void CapturePickupStreamProofReward(
            Camera captureCamera,
            string phase,
            bool periodic)
        {
            int subjectId = _ctx.PickupProofRewardAcquisitionId;
            CapturePickupProofSubject(
                captureCamera,
                "reward",
                phase,
                periodic,
                _ctx.PickupProofEnabled && subjectId > 0,
                subjectId);
        }

        private void CapturePickupProofSubject(
            Camera captureCamera,
            string streamName,
            string phase,
            bool periodic,
            bool hasExpectation,
            int subjectId)
        {
            int captureIndex = _demoCapture.CaptureIndex;
            Pickup subject = null;
            bool subjectActive = hasExpectation &&
                _ctx.Pickups.TryGetActiveAcquisition(subjectId, out subject);
            string subjectType = subjectActive
                ? subject.Type.ToString().ToLowerInvariant()
                : "none";
            string subjectSource = subjectActive && subject.Source == PickupSource.BattleReward
                ? "battle_reward"
                : subjectActive ? "ambient" : "none";
            Vector2 subjectPosition = subjectActive ? subject.PositionPx : default;
            Vector3 originalCameraPosition = captureCamera != null
                ? captureCamera.transform.position
                : default;

            try
            {
                if (captureCamera != null && subjectActive)
                {
                    Vector3 subjectViewPosition = subject.transform.position;
                    captureCamera.transform.position = new Vector3(
                        subjectViewPosition.x,
                        subjectViewPosition.y,
                        originalCameraPosition.z);
                }

                if (periodic)
                    _demoCapture.TickCapture(captureCamera, _ctx.State.ElapsedTime);
                else
                    _demoCapture.CaptureNow(captureCamera);
            }
            finally
            {
                if (captureCamera != null)
                    captureCamera.transform.position = originalCameraPosition;
            }

            if (_demoCapture.CaptureIndex == captureIndex + 1)
            {
                DemoReport.AddPickupProofCapture(
                    _ctx.DemoFrameCount,
                    _ctx.State.ElapsedTime,
                    captureIndex,
                    streamName,
                    phase,
                    subjectId,
                    subjectActive,
                    subjectType,
                    subjectSource,
                    subjectPosition.x,
                    subjectPosition.y);
            }
        }

        /// <summary>Wires <c>--demo_capture_on_ability</c> (demo-path-only) to
        /// <see cref="DemoCaptureController.CaptureNow"/> via
        /// <see cref="GameContext.OnAbilityCast"/>. Parses the flag once per round — same pattern as
        /// <see cref="DemoAbilityAutomationOrchestrator.Initialize"/> parsing its own sibling demo flags
        /// once rather than on every tick/cast. Registers the handler unconditionally (cheap no-op
        /// outside --demo, since both <see cref="_demoCaptureOnAbility"/> and <see cref="_demoCapture"/>
        /// stay null there), matching how CapyTestLog/DemoReport gate themselves internally instead of
        /// at the call site.</summary>
        private void InitializeDemoAbilityCastCapture()
        {
            _demoCaptureOnAbility = null;
            if (_ctx.DemoModeEnabled)
            {
                string raw = DemoMode.GetCaptureOnAbilityRaw();
                if (!string.IsNullOrWhiteSpace(raw) && DemoMode.TryParseAbilityId(raw, out AbilityId abilityId))
                    _demoCaptureOnAbility = abilityId;
            }

            _ctx.OnAbilityCast = HandleDemoAbilityCastCapture;
        }

        /// <summary>Event-triggered capture: fires <see cref="DemoCaptureController.CaptureNow"/> the
        /// moment the ability named by <c>--demo_capture_on_ability</c> actually casts. Deliberately does
        /// NOT consume the periodic --demo_capture_every/--demo_capture_count budget (CaptureNow's own
        /// contract, pinned by DemoCaptureControllerTests) — an ability-triggered shot and the
        /// periodic sweep are independent.</summary>
        private void HandleDemoAbilityCastCapture(AbilityId id, int tier, int count)
        {
            if (_demoCapture == null || _demoCaptureOnAbility != id)
                return;

            _demoCapture.CaptureNow(_camera != null ? _camera.Camera : null);
        }

        private DemoCaptureController.CaptureMetadata GetCaptureMetadata()
        {
            string[] enemyTypeNames = Array.Empty<string>();
            EnemyType[] arenaEnemyTypes = _ctx?.State?.ArenaConfig?.EnemyTypes;
            if (arenaEnemyTypes != null && arenaEnemyTypes.Length > 0)
            {
                enemyTypeNames = new string[arenaEnemyTypes.Length];
                for (int i = 0; i < arenaEnemyTypes.Length; i++)
                    enemyTypeNames[i] = arenaEnemyTypes[i].ToString();
            }

            return new DemoCaptureController.CaptureMetadata
            {
                ArenaName = (_ctx?.State?.ArenaId.ToString() ?? "unknown").ToLowerInvariant(),
                ModeName = (_ctx?.State?.Mode.ToString() ?? "unknown").ToLowerInvariant(),
                ElapsedTime = _ctx?.State?.ElapsedTime ?? 0f,
                PlayerSize = _playerHerd != null ? _playerHerd.TotalSize : 0,
                BotCount = _ctx?.BotManager?.Count ?? 0,
                PlayerPosition = _playerHerd != null ? _playerHerd.LeaderPosition : Vector2.zero,
                EnemyTypesPresent = enemyTypeNames,
                FrameNumber = _ctx?.DemoFrameCount ?? 0,
            };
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

            bool captureEnabled = !DemoMode.NoScreenshots() && !string.IsNullOrWhiteSpace(DemoMode.GetCaptureDir());
            CapyTestLog.RunStart(
                arenaName,
                modeName,
                ctx.DemoSeed,
                ctx.DemoRunSeconds,
                captureEnabled,
                captureEnabled ? DemoMode.GetCaptureStartSeconds() : (float?)null,
                captureEnabled ? DemoMode.GetCaptureEverySeconds() : (float?)null,
                ctx.DemoSnapshotEverySeconds,
                ctx.DemoReportPath);

            ctx.DemoSnapshotTimer = 0f;
            ctx.DemoFrameCount = 0;
            ctx.DemoRunEnded = false;
            ctx.DemoElapsed = 0f;
        }

        /// <summary>Restart the current arena/mode ("Play Again"). Destroys bots, resets state.</summary>
        public void RestartRound()
        {
            if (_ctx?.BotManager != null)
                _ctx.BotManager.ClearBots();
            ArenaId arena = _ctx?.State?.ArenaId ?? _startArena;
            GameMode mode = _ctx?.State?.Mode ?? _startMode;
            StartRound(arena, mode);
        }

        /// <summary>Whether a modal flow currently freezes the live round through
        /// <see cref="SetPaused"/>.</summary>
        public bool IsPaused => _paused;

        public void SetPaused(bool paused)
        {
            _paused = paused;
            Time.timeScale = paused ? 0f : 1f;

            // Eligibility is event-driven here (not polled from FixedUpdate) because
            // Time.timeScale=0 stops FixedUpdate entirely while paused. Resuming only re-arms the
            // joystick for a LIVE round -- game-over is handled by HandleRoundEnded, not by this
            // path re-enabling it.
            if (paused)
            {
                _joystick?.SetGameplayActive(false);
                if (_ctx?.PlayerHerd != null)
                    _ctx.PlayerHerd.SetDirection(Vector2.zero);
            }
            else if (_ctx?.State != null && !_ctx.State.IsGameOver)
                _joystick?.SetGameplayActive(true);
        }

        // ==================== ability choice overlay glue ====================

        /// <summary>Apply a picked ability (a button click OR the overlay's own deterministic
        /// auto-pick) and resume the round. Thin glue only — <see cref="AbilitiesOrchestrator.PickAbility"/>
        /// does the actual state mutation + telemetry (MonoBehaviour shell, plain-C#
        /// orchestrator does the work) — mirrors how <see cref="PauseMenu.Close"/> is a thin call into
        /// <see cref="SetPaused"/>.</summary>
        public void PickAbility(AbilityId id)
        {
            if (_ctx == null)
                return;
            if (!_abilities.PickAbility(_ctx, id))
                return;

            _abilityOverlay?.HideOverlay();
            SetPaused(false);
        }

        public AbilityRerollResult RequestAbilityReroll(AbilityChoiceOverlayOptions options = null)
        {
            if (_ctx == null)
                return new AbilityRerollResult { Success = false, FailureReason = "Round is not active." };

            AbilityRerollResult result = _abilities.TryReroll(_ctx, options);
            if (result.Success)
                _abilityOverlay?.ShowChoices(_abilities.CurrentChoices, _ctx.State, _abilities.CurrentOptions);

            return result;
        }


        public bool RequestDemoAbilityOffer()
        {
            if (_ctx == null || !CanUseDemoLab())
                return false;

            if (_abilities.IsChoosingAbility)
                return RequestAbilityReroll(AbilityChoiceOverlayOptions.DevWithReroll)?.Success ?? false;

            bool opened = _abilities.TryOpenChoice(_ctx, AbilityChoiceOverlayOptions.DevWithReroll);
            if (opened)
                OpenAbilityOverlay();
            return opened;
        }

        public AbilityRerollResult RequestDemoAbilityReroll()
        {
            if (_ctx == null || !CanUseDemoLab() || !_abilities.IsChoosingAbility)
                return new AbilityRerollResult { Success = false, FailureReason = "Open an ability offer before rerolling." };

            return RequestAbilityReroll(AbilityChoiceOverlayOptions.DevWithReroll);
        }

        public bool RequestDemoAbilityGrant(AbilityId id, int tier)
        {
            if (!CanUseDemoLab())
                return false;

            return _abilities.SetAbilityTier(_ctx, id, tier);
        }

        public bool RequestDemoAbilityUpgrade(AbilityId id)
        {
            if (!CanUseDemoLab())
                return false;

            int currentTier = AbilityChoiceSystem.GetTier(_ctx.State, id);
            return _abilities.SetAbilityTier(_ctx, id, currentTier + 1);
        }

        public bool RequestDemoAbilityMaxTier(AbilityId id)
        {
            if (!CanUseDemoLab())
                return false;
            if (!AbilityCatalog.Definitions.TryGetValue(id, out AbilityDefinition def))
                return false;

            return _abilities.SetAbilityTier(_ctx, id, def.MaxTier);
        }

        public bool RequestDemoResetCooldowns()
        {
            if (!CanUseDemoLab())
                return false;

            _abilities.ResetCooldowns(_ctx, "demo_lab");
            return true;
        }

        public bool RequestDemoSpawnAllEnemies()
        {
            if (!CanUseDemoLab())
                return false;

            _ctx.BotManager?.SpawnEnemyRoster(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier);
            return true;
        }

        public bool RequestDemoSpawnEnemy(EnemyType type, int count)
        {
            if (!CanUseDemoLab())
                return false;
            if (!EnemyTypes.Configs.ContainsKey(type))
                return false;

            _ctx.BotManager?.SpawnEnemyType(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier, type, count);
            return true;
        }

        public bool RequestDemoClearEnemies()
        {
            if (!CanUseDemoLab())
                return false;

            _ctx.PendingBotRespawns.Clear();
            _ctx.BotManager?.ClearBots();
            return true;
        }

        public bool RequestDemoSpawnCombatTargets()
        {
            if (!CanUseDemoLab())
                return false;

            _ctx.BotManager?.SpawnCombatTargetHerds(_ctx.State, _playerHerd.LeaderPosition, _ctx.ArenaBotSpeedMultiplier);
            return true;
        }

        public IReadOnlyList<AbilityDebugSnapshot> GetAbilityDebugSnapshot() => _ctx?.Abilities?.GetDebugSnapshot();

        public int GetBotCount() => _ctx?.BotManager?.Count ?? 0;

        private bool CanUseDemoLab()
        {
            return !_roundStartGateActive && _ctx?.State != null &&
                   _ctx.State.Mode == GameMode.Endless && _ctx.Abilities != null;
        }

        // ==================== DemoLab panel visibility ====================

        /// <summary>This predicate is shared by runtime and tests; do not
        /// reimplement it. The DemoLab panel calls this to decide its visibility.</summary>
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
