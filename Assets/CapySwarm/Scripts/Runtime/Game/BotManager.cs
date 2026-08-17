using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public sealed class BotManager
    {
        private const float DemoFormationRadius = 200f;
        private const float DemoFormationBoundsMargin = 80f;
        private const float BotBoundsMarginUnits = 20f / CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        // ==================== DEPENDENCIES ====================
        private readonly GameObject _botScene;
        private readonly Transform _container;
        private readonly Func<float, List<Vector2>, float, float, Vector2?> _getSpawnPoint;

        // ==================== STATE ====================
        private readonly List<HerdView> _bots = new List<HerdView>();
        private Rect _boundsUnits = ArenaDefinition.DefaultWorldBoundsUnits;
        private static readonly ArenaTuning DefaultArenaTuning = new ArenaTuning();
        private ArenaTuning _activeArenaTuning = DefaultArenaTuning;

        // ==================== PROPERTIES ====================
        public int Count => _bots.Count;
        public IReadOnlyList<HerdView> Bots => _bots;

        // ==================== CONSTRUCTOR ====================
        public BotManager(
            GameObject botScene,
            Transform container,
            Func<float, List<Vector2>, float, float, Vector2?> getSpawnPoint)
        {
            _botScene = botScene ?? throw new ArgumentNullException(nameof(botScene));
            _container = container ?? throw new ArgumentNullException(nameof(container));
            _getSpawnPoint = getSpawnPoint ?? throw new ArgumentNullException(nameof(getSpawnPoint));
        }

        /// <summary>Arena bounds (VIEW UNITS, centered) applied to each spawned bot for edge clamping.</summary>
        public void SetBoundsUnits(Rect boundsUnits) => _boundsUnits = boundsUnits;

        // ==================== PUBLIC METHODS ====================

        private static EnemyType? ChooseEnemyType(RoundState state)
        {
            var enemyTypes = state?.ArenaConfig?.EnemyTypes;
            if (enemyTypes == null || enemyTypes.Length == 0)
                return null;

            int index = GameRng.Range(0, enemyTypes.Length);
            return enemyTypes[index];
        }

        private void SetActiveArenaTuning(RoundState state)
        {
            _activeArenaTuning = state?.Mode == GameMode.Endless
                ? state.ArenaConfig?.Tuning ?? DefaultArenaTuning
                : DefaultArenaTuning;
        }

        private int RollStartingSize()
        {
            var range = _activeArenaTuning.ResolveEndlessBotStartingSizeRange(
                GameConstants.BotStartingSizeMin,
                GameConstants.BotStartingSizeMax);
            return Mathf.Max(1, GameRng.RangeInclusive(range.Min, range.Max));
        }

        public void SpawnInitialBots(RoundState state, Vector2 playerPos, float arenaBotSpeedMultiplier)
        {
            if (_botScene == null || _container == null) return;

            SetActiveArenaTuning(state);

            int arenaIndex = (int)state.ArenaId;
            int botCount = GetInitialBotCountForState(state);
            float speedMultiplier;

            if (state.Mode == GameMode.Arcade)
            {
                speedMultiplier = 1.0f + (arenaIndex * GameConstants.ArcadeSpeedIncrementPercent);
            }
            else
            {
                speedMultiplier = state.CurrentSpeedMultiplier;
            }

            var avoidPoints = new List<Vector2> { playerPos };

            for (int i = 0; i < botCount; i++)
            {
                var pos = _getSpawnPoint(50f, avoidPoints, 100f, 100f);
                if (pos.HasValue)
                {
                    SpawnBotAt(pos.Value, speedMultiplier, arenaBotSpeedMultiplier, ChooseEnemyType(state));
                }
            }
        }

        internal static int GetInitialBotCountForState(RoundState state)
        {
            if (state?.Mode == GameMode.Arcade)
            {
                int arenaIndex = (int)state.ArenaId;
                int formulaBotCount = GameConstants.ArcadeBaseBotCount + (arenaIndex * GameConstants.ArcadeBotIncrement);
                return state.ArenaConfig?.Tuning?.ArcadeBotCountOverride ?? formulaBotCount;
            }

            int maxBotCount = state?.ArenaConfig?.Tuning?.EndlessMaxBotCountOverride
                ?? GameConstants.EndlessMaxBotCount;
            return Math.Min(GameConstants.EndlessInitialBotCount, maxBotCount);
        }

        public void SpawnEnemyType(RoundState state, Vector2 playerPos, float arenaBotSpeedMultiplier, EnemyType enemyType, int count)
        {
            if (_botScene == null || _container == null) return;
            if (state?.ArenaConfig == null) return;

            SetActiveArenaTuning(state);

            var bounds = new Rect(0, 0, state.ArenaConfig.Width, state.ArenaConfig.Height);
            int spawnCount = Math.Max(1, count);

            for (int i = 0; i < spawnCount; i++)
            {
                SpawnBotAt(GetVisibleFormationPosition(bounds, playerPos, i, spawnCount), 1.0f, arenaBotSpeedMultiplier, enemyType);
            }
        }

        public void SpawnEnemyRoster(RoundState state, Vector2 playerPos, float arenaBotSpeedMultiplier)
        {
            if (_botScene == null || _container == null) return;
            if (state?.ArenaConfig == null) return;

            SetActiveArenaTuning(state);

            var enemyTypes = state.ArenaConfig.EnemyTypes;
            if (enemyTypes == null || enemyTypes.Length == 0)
            {
                var fallbackTypes = new List<EnemyType>();
                foreach (var enemyType in EnemyTypes.Configs.Keys)
                    fallbackTypes.Add(enemyType);
                enemyTypes = fallbackTypes.ToArray();
            }

            var bounds = new Rect(0, 0, state.ArenaConfig.Width, state.ArenaConfig.Height);
            for (int i = 0; i < enemyTypes.Length; i++)
            {
                SpawnBotAt(GetVisibleFormationPosition(bounds, playerPos, i, enemyTypes.Length), 1.0f, arenaBotSpeedMultiplier, enemyTypes[i]);
            }
        }

        public void ClearBots()
        {
            // DemoLab's "Clear Enemies" button (GameController.RequestDemoClearEnemies)
            // reaches this from an EditMode test (StartRound driven directly, no Play Mode) — Destroy()
            // logs an error and no-ops outside Play Mode ("Destroy may not be called from edit mode!").
            // DestroyImmediate is legal in both Edit and Play mode and is the same idiom
            // AbilitiesOrchestrator.BuildFor already uses for its own per-round teardown, for the same
            // "this can run from EditMode tests too" reason.
            bool useImmediate = !Application.isPlaying;

            foreach (var bot in _bots)
            {
                if (bot == null)
                    continue;

                if (useImmediate)
                    UnityEngine.Object.DestroyImmediate(bot.gameObject);
                else
                    UnityEngine.Object.Destroy(bot.gameObject);
            }

            _bots.Clear();
        }

        private static Vector2 GetVisibleFormationPosition(Rect bounds, Vector2 playerPos, int index, int count)
        {
            float angleRatio = count <= 1 ? 0.5f : (float)index / (count - 1);
            float angleDeg = -135f + (angleRatio * 270f);
            float angleRad = angleDeg * Mathf.PI / 180f;

            var position = new Vector2(
                playerPos.x + Mathf.Cos(angleRad) * DemoFormationRadius,
                playerPos.y + Mathf.Sin(angleRad) * DemoFormationRadius);

            return SpawnHelper.ClampPointToBounds(bounds, position, DemoFormationBoundsMargin);
        }

        public void SpawnBotAt(Vector2 positionPx, float speedMultiplier, float arenaBotSpeedMultiplier, EnemyType? enemyType)
        {
            if (_botScene == null || _container == null) return;

            var go = UnityEngine.Object.Instantiate(_botScene, _container);
            go.name = enemyType.HasValue ? $"Bot_{enemyType.Value}" : "Bot";
            var bot = go.GetComponent<HerdView>();
            if (bot == null)
            {
                UnityEngine.Object.Destroy(go);
                return;
            }

            if (enemyType.HasValue)
                bot.SetEnemyType(enemyType.Value);

            int targetSize = RollStartingSize();

            bot.SetBounds(_boundsUnits, BotBoundsMarginUnits);
            bot.SetMoveSpeedPx(GameConstants.BotSpeed * GameConstants.BaseEnemySpeedMultiplier * speedMultiplier * arenaBotSpeedMultiplier);
            bot.SetLeaderPosition(positionPx);

            // HerdView starts at TotalSize 1 (hero only); grow to the target starting size.
            if (targetSize > 1)
                bot.Grow(targetSize - 1);

            _bots.Add(bot);
            ActivateBot(bot);
        }

        public void SpawnAdditionalBot(RoundState state, Vector2 playerPos, float arenaBotSpeedMultiplier)
        {
            if (_botScene == null || _container == null) return;

            SetActiveArenaTuning(state);

            var avoidPoints = new List<Vector2> { playerPos };
            var pos = _getSpawnPoint(50f, avoidPoints, 150f, 150f);

            if (pos.HasValue)
            {
                SpawnBotAt(pos.Value, state.CurrentSpeedMultiplier, arenaBotSpeedMultiplier, ChooseEnemyType(state));
            }
        }

        public void SpawnCombatTargetHerds(RoundState state, Vector2 playerPos, float arenaBotSpeedMultiplier)
        {
            if (_botScene == null || _container == null) return;
            if (state?.ArenaConfig?.EnemyTypes == null || state.ArenaConfig.EnemyTypes.Length == 0) return;

            SetActiveArenaTuning(state);

            var bounds = new Rect(0, 0, state.ArenaConfig.Width, state.ArenaConfig.Height);
            var enemyTypes = state.ArenaConfig.EnemyTypes;
            var offsets = new[]
            {
                new Vector2(180f, -80f),
                new Vector2(220f, 80f),
                new Vector2(120f, 180f),
                new Vector2(-160f, 130f),
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                var position = SpawnHelper.ClampPointToBounds(bounds, playerPos + offsets[i], DemoFormationBoundsMargin);
                SpawnBotAt(position, 0.85f, arenaBotSpeedMultiplier, enemyTypes[i % enemyTypes.Length]);
            }
        }

        public void RespawnBot(HerdView bot, Vector2 playerPos)
        {
            if (bot == null) return;

            var avoidPoints = new List<Vector2> { playerPos };
            var pos = _getSpawnPoint(50f, avoidPoints, 150f, 150f);

            if (pos.HasValue)
            {
                bot.SetLeaderPosition(pos.Value);
                int targetSize = RollStartingSize();

                // Shrink if too big (e.g., defeated bot was larger than target).
                while (bot.TotalSize > targetSize && bot.FollowerCount > 0)
                    bot.Shrink(1);

                // Grow if too small.
                while (bot.TotalSize < targetSize)
                    bot.Grow(1);
            }

            bot.SetSpeedMultiplier(1f);
            ActivateBot(bot);
        }

        public void TickSpawnProtections(float dt)
        {
            for (int i = 0; i < _bots.Count; i++)
            {
                HerdView bot = _bots[i];
                if (bot != null)
                    bot.TickSpawnProtection(dt);
            }
        }

        public void ApplySpeedMultiplier(float baseSpeed, float multiplier, float arenaMult)
        {
            float newSpeed = baseSpeed * GameConstants.BaseEnemySpeedMultiplier * multiplier * arenaMult;
            foreach (var bot in _bots)
            {
                if (bot != null)
                    bot.SetMoveSpeedPx(newSpeed);
            }
        }

        /// <summary>
        /// Hides every live bot's renderers. Simulation state is untouched, and the AI and collision
        /// loops already skip non-visible bots, so hidden enemies are inert as well as unseen.
        /// </summary>
        public void HideAllBots()
        {
            foreach (var bot in _bots)
            {
                if (bot != null)
                    bot.Visible = false;
            }
        }

        /// <summary>
        /// Brings every bot back through the standard activation path, so each one fades in and
        /// receives spawn protection exactly like a respawn rather than popping in at full alpha.
        /// The asymmetry with <see cref="HideAllBots"/> is deliberate: leaving is instant, arriving
        /// is animated and protected.
        /// </summary>
        public void RevealAllBots()
        {
            foreach (var bot in _bots)
            {
                if (bot != null)
                    ActivateBot(bot);
            }
        }

        /// <summary>Composes the shared visibility seam with the arrival treatment that is specific
        /// to enemies — a fade plus a protection window, so a bot never materializes already able to
        /// take a fight.</summary>
        private static void ActivateBot(HerdView bot)
        {
            bot.Visible = true;
            bot.BeginSpawnProtection();
            bot.FadeIn(GameConstants.EnemyActivationProtectionSeconds);
        }
    }
}
