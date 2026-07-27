using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using CapySwarm.Types;
using CapySwarm.Game.Abilities;
using CapySwarm.Rendering;

namespace CapySwarm.Game.Orchestrators
{
    /// <summary>
    /// Frame step 11 (pinned order): tick the battle-ability runtime. Wires
    /// <see cref="AbilityEffectContext"/> against live gameplay objects and owns the pooled
    /// visual-effect plumbing used by ability casts.
    /// </summary>
    public sealed class AbilitiesOrchestrator
    {
        private readonly Func<GraphicsDeviceType> _graphicsDeviceType;

        public AbilitiesOrchestrator()
            : this(() => SystemInfo.graphicsDeviceType)
        {
        }

        internal AbilitiesOrchestrator(Func<GraphicsDeviceType> graphicsDeviceType)
        {
            _graphicsDeviceType = graphicsDeviceType
                ?? throw new ArgumentNullException(nameof(graphicsDeviceType));
        }

        // Rented-effect plumbing. Not scene-serialized — both are created/reset purely in code, so
        // no scene wiring is needed.
        private readonly AbilityEffectPool _effectPool = new AbilityEffectPool();
        private Transform _effectsContainer;
        private GameObject _popupTemplate;

        // GetBotSnapshots would otherwise allocate a fresh List every call. Abilities cast every
        // frame, so reuse one scratch buffer instead of 10+ allocs/frame whenever multiple
        // bot-targeting abilities are active.
        private readonly List<AbilityBotSnapshot> _botSnapshotScratch = new List<AbilityBotSnapshot>();

        private bool _isChoosingAbility;
        private List<AbilityId> _currentChoices = new List<AbilityId>();
        private AbilityChoiceOverlayOptions _currentOptions = AbilityChoiceOverlayOptions.Default;
        private int _rerollCount;

        // Source-local durations are round-transient orchestration state, not persisted RoundState data.
        private readonly PlayerSpeedEffectArbiter _playerSpeedEffects = new PlayerSpeedEffectArbiter();

        /// <summary>True while a 3-card choice is open and the round is paused for it.</summary>
        public bool IsChoosingAbility => _isChoosingAbility;

        /// <summary>The choices currently on offer, in roll order (card 0 is the deterministic
        /// auto-pick target — see <see cref="CapySwarm.UI.AbilityChoiceFlow"/>).</summary>
        public IReadOnlyList<AbilityId> CurrentChoices => _currentChoices;

        /// <summary>Whether the currently-open choice was opened with the dev reroll button visible.</summary>
        public AbilityChoiceOverlayOptions CurrentOptions => _currentOptions;

        /// <summary>Build the fully-wired <see cref="AbilitySystem"/> for this round and store it on
        /// the context. <paramref name="collisions"/> is the SAME <see cref="CollisionsOrchestrator"/>
        /// instance <see cref="GameController"/> ticks frame step 10 with — abilities reuse its shield
        /// grant / food-tick growth / battle-defeat paths rather than duplicating them.</summary>
        public void BuildFor(GameContext ctx, CollisionsOrchestrator collisions, Material abilityLineMaterial = null)
        {
            // Fresh per-round container for any rented visual + popups this round spawns; destroy
            // the previous round's before replacing it so restarts don't leak.
            // DestroyImmediate (not Destroy), matching RoundFlowOrchestrator.LoadArena's identical
            // choice: StartRound also runs from EditMode tests that call it directly (no PlayMode
            // loop), where Destroy() is illegal and logs an error; DestroyImmediate is legal and
            // deterministic in both Edit and Play mode, and this only runs once per round boundary.
            //
            // ResetForNewRound BEFORE the destroy (this ordering is shared with GameController's
            // DefeatBurst pool -- same AbilityEffectPool class, same root cause): calling ReleaseAll
            // AFTER DestroyImmediate left any already-self-released instance's stale reference sitting
            // in the pool's _inactive stack forever (ReleaseAll only ever walks _active), which the
            // next round's first Acquire would then rent out already-destroyed. See
            // AbilityEffectPool.ResetForNewRound's own doc comment for the full story.
            _effectPool.ResetForNewRound();
            if (_effectsContainer != null)
                UnityEngine.Object.DestroyImmediate(_effectsContainer.gameObject);
            _effectsContainer = new GameObject("AbilityEffects").transform;

            _effectPool.SetContainer(_effectsContainer);

            // A fresh round starts with no choice in progress — a restart mid-choice (the
            // "Play Again"/round-loss path) must not leave a stale overlay reference armed against
            // the NEW round's RoundState.
            _isChoosingAbility = false;
            _currentChoices = new List<AbilityId>();
            _currentOptions = AbilityChoiceOverlayOptions.Default;
            _rerollCount = 0;
            // The HerdView is reused across restarts, so both policy state and its applied value must reset.
            ResetPlayerSpeedEffects(ctx);

            if (ctx.State != null)
                AbilityChoiceSystem.ResetForNewRound(ctx.State);

            var context = new AbilityEffectContext(
                // Route the ability RNG through the ONE DemoRng-aware shared source (GameRng.Shared)
                // instead of rng:null (which mints a fresh, unseeded System.Random every round via
                // AbilityEffectContext's own fallback) — the moment an ability consumes context.Rng,
                // a seeded --seed 42 harness run must stay reproducible.
                rng: GameRng.Shared,
                getPlayerLeaderPosition: () => ctx.PlayerHerd != null ? ctx.PlayerHerd.LeaderPosition : Vector2.zero,
                getPlayerDirection: () => ctx.PlayerHerd != null ? ctx.PlayerHerd.TargetDirection : Vector2.zero,
                getPlayerHerdSize: () => ctx.PlayerHerd != null ? ctx.PlayerHerd.TotalSize : 0,
                getBotSnapshots: () => GetBotSnapshots(ctx),
                copyBotSegmentPositions: (handle, results) => CopyBotSegmentPositions(ctx, handle, results),
                getCurrentBattleScore: () => ctx.State != null
                    ? GameConstants.CalculateScore(ctx.State.MaxHerdSize, ctx.State.BotsDefeated)
                    : 0,
                addEffectNode: node => AddEffectNode(node),
                spawnPopup: (positionPx, text, color) => SpawnPopup(ctx, positionPx, text, color),
                applyPlayerFoodTick: (positionPx, source) => ApplyPlayerFoodTick(ctx, collisions, positionPx, source),
                damageBotHerd: (handle, damage, source, hitPositionPx) => DamageBotHerd(ctx, collisions, handle, damage, source, hitPositionPx),
                nudgeBotHerd: (handle, targetPositionPx) => ResolveUnprotectedBot(ctx, handle)?.NudgeLeaderTo(targetPositionPx),
                grantTimedShield: durationSeconds => collisions?.GrantShield(ctx, durationSeconds),
                refreshShieldVisual: () => CollisionsOrchestrator.RefreshShieldVisual(ctx),
                // Demo and batch execution can still render captures. Only a truly null graphics
                // device suppresses nodes built through the production context.
                createVisualEffectNodes: _graphicsDeviceType() != GraphicsDeviceType.Null,
                setBotSpeedMultiplier: (handle, multiplier) => ResolveUnprotectedBot(ctx, handle)?.SetSpeedMultiplier(multiplier),
                setAllBotSpeedMultipliers: multiplier => SetAllBotSpeedMultipliers(ctx, multiplier),
                clampArenaPosition: (position, margin) => ClampToArenaBounds(ctx, position, margin),
                recordAbilityCast: (id, tier, count) => RecordAbilityCast(ctx, id, tier, count),
                recordAbilityHit: (id, damage, defeated) => RecordAbilityHit(ctx, id, damage, defeated),
                recordAbilityChargeAbsorbed: (id, chargesRemaining) => RecordAbilityChargeAbsorbed(ctx, id, chargesRemaining),
                acquireEffectVisual: (template, positionPx, lifetimeSeconds) => AcquireEffectVisual(ctx, template, positionPx, lifetimeSeconds),
                repositionEffectVisual: (instance, positionPx) => RepositionEffectVisual(ctx, instance, positionPx),
                getFoodIconSprite: () => ctx.Pickups != null ? ctx.Pickups.GetIconSprite(PickupType.Food) : null,
                trySpawnPickup: (positionPx, type) => TrySpawnPickup(ctx, positionPx, type),
                grantTimedPlayerSpeedBuff: (source, multiplier, durationSeconds) => GrantTimedPlayerSpeedBuff(source, multiplier, durationSeconds),
                grantTimedBotStagger: (handle, multiplier, _) => ResolveUnprotectedBot(ctx, handle)?.SetSpeedMultiplier(multiplier),
                abilityLineMaterial: abilityLineMaterial);

            ctx.Abilities = new AbilitySystem(context);
            if (ctx.State != null)
                ctx.Abilities.ResetFromState(ctx.State);
        }

        public void Tick(GameContext ctx, float dt)
        {
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless)
                return;
            if (ctx.State.IsGameOver)
            {
                ResetPlayerSpeedEffects(ctx);
                return;
            }

            _playerSpeedEffects.Tick(dt);
            ctx.Abilities?.Tick(dt);
            ApplyPlayerSpeedEffects(ctx);
        }

        /// <summary>Clear every temporary player-speed source and immediately restore a live herd to
        /// its baseline multiplier. Lifecycle owners call this at boundaries where no later frame is
        /// guaranteed.</summary>
        public void ResetPlayerSpeedEffects(GameContext ctx)
        {
            _playerSpeedEffects.Reset();
            if (ctx?.PlayerHerd != null)
                ctx.PlayerHerd.SetSpeedMultiplier(1f);
        }

        private void ApplyPlayerSpeedEffects(GameContext ctx)
        {
            if (ctx?.PlayerHerd != null)
                ctx.PlayerHerd.SetSpeedMultiplier(_playerSpeedEffects.CurrentMultiplier);
        }

        // ==================== Choice overlay flow ====================

        public bool TryOpenChoiceIfThresholdReached(GameContext ctx, AbilityChoiceOverlayOptions options = null)
        {
            if (ctx?.State == null || ctx.Abilities?.EffectContext == null)
                return false;
            if (ctx.State.Mode != GameMode.Endless)
                return false;
            if (_isChoosingAbility)
                return false;

            int score = ctx.Abilities.EffectContext.GetCurrentBattleScore();
            if (score < ctx.State.NextAbilityScoreThreshold)
                return false;

            return OpenChoice(ctx, options);
        }

        public bool TryOpenChoice(GameContext ctx, AbilityChoiceOverlayOptions options = null)
        {
            if (ctx?.State == null || ctx.Abilities?.EffectContext == null)
                return false;
            if (ctx.State.Mode != GameMode.Endless)
                return false;
            if (_isChoosingAbility)
                return false;

            return OpenChoice(ctx, options);
        }

        private bool OpenChoice(GameContext ctx, AbilityChoiceOverlayOptions options)
        {
            var choices = AbilityChoiceSystem.RollChoices(ctx.State, GameConstants.BattleAbilityChoicesCount, GameRng.Shared);

            if (choices.Count == 0)
            {
                AbilityChoiceSystem.AdvanceThreshold(ctx.State);
                return false;
            }

            string source = GetChoiceSource(options);
            RecordAbilityChoiceOpened(ctx, source);
            _currentChoices = choices;
            RecordAbilityChoicesRolled(ctx, _currentChoices, source);

            _isChoosingAbility = true;
            _currentOptions = options ?? AbilityChoiceOverlayOptions.Default;
            _rerollCount = 0;
            return true;
        }

        public bool PickAbility(GameContext ctx, AbilityId id)
        {
            if (ctx?.State == null || !_isChoosingAbility)
                return false;
            if (!_currentChoices.Contains(id))
                return false;

            string source = GetChoiceSource(_currentOptions);

            AbilityChoiceSystem.Apply(ctx.State, id);
            int newTier = AbilityChoiceSystem.GetTier(ctx.State, id);
            int oldTier = ctx.Abilities?.OnAbilityTierChanged(id, newTier) ?? 0;
            AbilityChoiceSystem.AdvanceThreshold(ctx.State);
            RecordAbilityPicked(ctx, id, source, countAsChoice: true);
            if (AbilityChoiceSystem.DidCrossStageBoundary(oldTier, newTier))
                RecordAbilityEvolved(ctx, id, oldTier, newTier, source);

            AbilityCatalog.Definitions.TryGetValue(id, out AbilityDefinition def);
            string name = def?.Name ?? id.ToString();
            ctx.Abilities?.EffectContext?.SpawnPopup(
                ctx.PlayerHerd != null ? ctx.PlayerHerd.LeaderPosition : Vector2.zero,
                $"{name}!",
                Color.cyan);

            _isChoosingAbility = false;
            _currentChoices = new List<AbilityId>();
            _currentOptions = AbilityChoiceOverlayOptions.Default;
            _rerollCount = 0;
            return true;
        }

        public AbilityRerollResult TryReroll(GameContext ctx, AbilityChoiceOverlayOptions options = null)
        {
            if (ctx?.State == null || !_isChoosingAbility)
            {
                return new AbilityRerollResult
                {
                    Success = false,
                    FailureReason = "No ability choice is in progress.",
                };
            }

            AbilityRerollResult result = AbilityRerollService.Reroll(
                ctx.State,
                _currentChoices,
                GameConstants.BattleAbilityChoicesCount,
                GameRng.Shared,
                AbilityRerollPolicy.DevUnlimited);

            if (!result.Success)
                return result;

            _currentChoices = new List<AbilityId>(result.Choices);
            _currentOptions = options ?? _currentOptions ?? AbilityChoiceOverlayOptions.DevWithReroll;
            _rerollCount++;
            RecordAbilityRerolled(ctx, _currentChoices, GetChoiceSource(_currentOptions), _rerollCount);
            return result;
        }

        private static string GetChoiceSource(AbilityChoiceOverlayOptions options)
        {
            if (options?.ShowRerollButton == true)
                return "dev_overlay";

            return DemoMode.IsEnabled() ? "threshold_auto" : "threshold_overlay";
        }


        public bool SetAbilityTier(GameContext ctx, AbilityId id, int tier, string source = "demo_lab")
        {
            if (ctx?.State == null)
                return false;
            if (!AbilityCatalog.Definitions.TryGetValue(id, out AbilityDefinition def))
                return false;

            int targetTier = Mathf.Clamp(tier, 1, Math.Max(1, def.MaxTier));
            ctx.State.AbilityTiers ??= new Dictionary<AbilityId, int>();
            ctx.State.AbilityTiers[id] = targetTier;

            int oldTier = ctx.Abilities?.OnAbilityTierChanged(id, targetTier) ?? 0;
            ctx.Abilities?.EffectContext?.SpawnPopup(
                ctx.PlayerHerd != null ? ctx.PlayerHerd.LeaderPosition : Vector2.zero,
                $"{def.Name} T{targetTier}",
                Color.cyan);
            if (AbilityChoiceSystem.DidCrossStageBoundary(oldTier, targetTier))
                RecordAbilityEvolved(ctx, id, oldTier, targetTier, source);
            return true;
        }

        public void ResetCooldowns(GameContext ctx, string source)
        {
            ctx?.Abilities?.ResetCooldowns();
            RecordAbilityCooldownsReset(ctx, source);
        }

        public bool ApplyDemoAbilityTier(GameContext ctx, AbilityId id, int tier, string source)
        {
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless)
                return false;
            if (!SetAbilityTier(ctx, id, tier, source))
                return false;

            ctx.Abilities?.ResetCooldowns();
            RecordAbilityCooldownsReset(ctx, source);
            RecordAbilityPicked(ctx, id, source, countAsChoice: false);
            return true;
        }

        public bool RunDemoAbilityChoice(GameContext ctx, int rerollBeforePick)
        {
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless)
                return false;

            const string source = "demo_flag";

            // Roll BEFORE emitting any telemetry, the same ordering OpenChoice uses — a choice that
            // immediately early-returns with nothing applied (every ability already maxed) must not
            // emit ability_choice_opened/ability_choices_rolled. Reachable here in a way it
            // effectively isn't in normal play: a --demo_ability_plan that maxes all 6 abilities
            // before --demo_open_ability_choice_at fires (a one-flag operation in a harness run)
            // would otherwise leave a phantom choice_opened/choices_rolled pair with no matching
            // ability_picked, breaking the parser's counter-match.
            List<AbilityId> choices = AbilityChoiceSystem.RollChoices(ctx.State, GameConstants.BattleAbilityChoicesCount, GameRng.Shared);

            if (choices.Count == 0)
            {
                AbilityChoiceSystem.AdvanceThreshold(ctx.State);
                return false;
            }

            RecordAbilityChoiceOpened(ctx, source);
            RecordAbilityChoicesRolled(ctx, choices, source);

            for (int i = 0; i < rerollBeforePick; i++)
            {
                AbilityRerollResult result = AbilityRerollService.Reroll(
                    ctx.State, choices, GameConstants.BattleAbilityChoicesCount, GameRng.Shared, AbilityRerollPolicy.DevUnlimited);
                if (!result.Success)
                    break;

                choices = new List<AbilityId>(result.Choices);
                RecordAbilityRerolled(ctx, choices, source, i + 1);
            }

            AbilityId picked = choices[0];
            AbilityChoiceSystem.Apply(ctx.State, picked);
            int newTier = AbilityChoiceSystem.GetTier(ctx.State, picked);
            int oldTier = ctx.Abilities?.OnAbilityTierChanged(picked, newTier) ?? 0;
            AbilityChoiceSystem.AdvanceThreshold(ctx.State);
            ctx.Abilities?.ResetCooldowns();
            RecordAbilityCooldownsReset(ctx, source);
            RecordAbilityPicked(ctx, picked, source, countAsChoice: true);
            if (AbilityChoiceSystem.DidCrossStageBoundary(oldTier, newTier))
                RecordAbilityEvolved(ctx, picked, oldTier, newTier, source);
            return true;
        }

        // ==================== choice-lifecycle telemetry ====================

        private static void RecordAbilityChoiceOpened(GameContext ctx, string source)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            CapyTestLog.AbilityChoiceOpened(frame, t, source);
            DemoReport.AddAbilityEvent(frame, t, "ability_choice_opened", "none",
                new Dictionary<string, object> { ["source"] = source });
        }

        private static void RecordAbilityChoicesRolled(GameContext ctx, IReadOnlyList<AbilityId> choices, string source)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            string[] names = GetChoiceNames(choices);
            CapyTestLog.AbilityChoicesRolled(frame, t, source, names);
            DemoReport.AddAbilityEvent(frame, t, "ability_choices_rolled", "none",
                new Dictionary<string, object> { ["source"] = source, ["choices"] = names });
        }

        private static void RecordAbilityRerolled(GameContext ctx, IReadOnlyList<AbilityId> choices, string source, int rerollCount)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            string[] names = GetChoiceNames(choices);
            CapyTestLog.AbilityRerolled(frame, t, source, rerollCount, names);
            DemoReport.AddAbilityEvent(frame, t, "ability_rerolled", "none",
                new Dictionary<string, object> { ["source"] = source, ["reroll_count"] = rerollCount, ["choices"] = names });
        }

        private static void RecordAbilityPicked(GameContext ctx, AbilityId id, string source, bool countAsChoice)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            int tier = AbilityChoiceSystem.GetTier(ctx.State, id);
            int abilitiesChosen = ctx.State?.AbilitiesChosen ?? 0;
            int battleScore = ctx.Abilities?.EffectContext?.GetCurrentBattleScore() ?? 0;
            int nextThreshold = ctx.State?.NextAbilityScoreThreshold ?? 0;
            string abilityId = id.ToString();

            if (countAsChoice)
                DemoReport.AddAbilityPick(frame, t, abilityId, abilitiesChosen, battleScore, nextThreshold);
            CapyTestLog.AbilityPicked(frame, t, abilityId, tier, abilitiesChosen, source);
            DemoReport.AddAbilityEvent(frame, t, "ability_picked", abilityId, new Dictionary<string, object>
            {
                ["tier"] = tier,
                ["abilities_chosen"] = abilitiesChosen,
                ["battle_score"] = battleScore,
                ["next_ability_score_threshold"] = nextThreshold,
                ["source"] = source,
                ["counts_as_choice"] = countAsChoice,
            });
        }

        private static void RecordAbilityEvolved(GameContext ctx, AbilityId id, int fromTier, int toTier, string source)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            int fromStage = AbilityChoiceSystem.GetStageForTier(fromTier);
            int toStage = AbilityChoiceSystem.GetStageForTier(toTier);
            string abilityId = id.ToString();

            CapyTestLog.AbilityEvolved(frame, t, abilityId, fromStage, toStage, toTier, source);
            DemoReport.AddAbilityEvent(frame, t, "ability_evolved", abilityId, new Dictionary<string, object>
            {
                ["from_stage"] = fromStage,
                ["to_stage"] = toStage,
                ["tier"] = toTier,
                ["source"] = source,
            });
        }

        private static void RecordAbilityCooldownsReset(GameContext ctx, string source)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            CapyTestLog.AbilityCooldownsReset(frame, t, source);
            DemoReport.AddAbilityEvent(frame, t, "ability_cooldowns_reset", "none",
                new Dictionary<string, object> { ["source"] = source });
        }

        private static string[] GetChoiceNames(IReadOnlyList<AbilityId> choices)
        {
            if (choices == null || choices.Count == 0)
                return Array.Empty<string>();

            var names = new string[choices.Count];
            for (int i = 0; i < choices.Count; i++)
                names[i] = choices[i].ToString();
            return names;
        }

        // ==================== callback bodies ====================

        private static HerdView ResolveBot(GameContext ctx, AbilityBotHandle handle)
        {
            var bots = ctx?.BotManager?.Bots;
            if (bots == null)
                return null;

            int index = handle.Index;
            if (index < 0 || index >= bots.Count)
                return null;

            return bots[index];
        }

        private static HerdView ResolveUnprotectedBot(GameContext ctx, AbilityBotHandle handle)
        {
            var bot = ResolveBot(ctx, handle);
            return bot != null && !bot.IsSpawnProtected ? bot : null;
        }

        private IReadOnlyList<AbilityBotSnapshot> GetBotSnapshots(GameContext ctx)
        {
            _botSnapshotScratch.Clear();

            var bots = ctx?.BotManager?.Bots;
            if (bots == null || bots.Count == 0)
                return _botSnapshotScratch;

            for (int i = 0; i < bots.Count; i++)
            {
                var bot = bots[i];
                if (bot == null || !bot.Visible || bot.IsSpawnProtected)
                    continue;

                _botSnapshotScratch.Add(new AbilityBotSnapshot(new AbilityBotHandle(i), bot.LeaderPosition, bot.TotalSize));
            }
            // INVARIANT: this is a reused, cleared-every-call scratch buffer (not a fresh List) — a
            // caller must finish iterating the returned list before the NEXT GetBotSnapshots() call,
            // or earlier results are silently invalidated out from under it. Safe today: every
            // AbilitySystem call site consumes the list fully within one method body, with no nested
            // re-entrant call to GetBotSnapshots during that iteration.
            return _botSnapshotScratch;
        }

        private static void CopyBotSegmentPositions(GameContext ctx, AbilityBotHandle handle, List<Vector2> results)
        {
            if (results == null)
                return;

            var bot = ResolveBot(ctx, handle);
            if (bot == null)
            {
                results.Clear();
                return;
            }

            bot.GetSegmentPositions(results);
        }

        private void AddEffectNode(GameObject node)
        {
            if (node != null && _effectsContainer != null)
                node.transform.SetParent(_effectsContainer, worldPositionStays: true);
        }

        private void SpawnPopup(GameContext ctx, Vector2 positionPx, string text, Color color)
        {
            if (_popupTemplate == null)
            {
                _popupTemplate = PopupLabel.CreateTemplate();
                // Parent the template under the round's effects container so it gets torn down (and
                // lazily rebuilt) with every round restart, rather than surviving forever as an
                // orphaned root GameObject. Unity's overridden null-check makes the
                // `_popupTemplate == null` guard above self-healing —
                // once _effectsContainer is destroyed at the top of the NEXT BuildFor, this template
                // (as its child) is destroyed too, and this branch rebuilds it fresh.
                _popupTemplate.transform.SetParent(_effectsContainer, worldPositionStays: false);
            }

            Vector3 positionUnits = PxToUnits(ctx, positionPx);
            GameObject instance = _effectPool.Acquire(_popupTemplate, positionUnits, Quaternion.identity);
            var label = instance.GetComponent<PopupLabel>();
            label?.Setup(text, color, _effectPool);
        }

        /// <summary><see cref="AbilityEffectContext.AcquireEffectVisual"/>'s implementation —
        /// the ONE place AbilitySystem's rented visuals get positioned (px→view-units, the conversion
        /// AbilitySystem itself can't perform without <see cref="GameContext.BoundsUnits"/>) and have
        /// their <see cref="AbilityEffectLifetime"/> (re)configured with a live pool reference, so the
        /// <c>ReleaseVisual</c> path in <c>AbilitySystem</c> correctly returns them to the pool
        /// instead of falling back to <c>Destroy</c>.</summary>
        private GameObject AcquireEffectVisual(GameContext ctx, GameObject template, Vector2 positionPx, float lifetimeSeconds)
        {
            if (template == null)
                return null;

            Vector3 positionUnits = PxToUnits(ctx, positionPx);
            GameObject instance = _effectPool.Acquire(template, positionUnits, Quaternion.identity);
            instance.GetComponent<AbilityEffectLifetime>()?.Begin(_effectPool, lifetimeSeconds);
            return instance;
        }

        /// <summary><see cref="AbilityEffectContext.RepositionEffectVisual"/>'s implementation
        /// — SnackToss's projectile visual needs its transform re-synced every tick as the pure rules
        /// integrate <c>projectile.Position</c> (px); everything else is placed once and left alone.</summary>
        private static void RepositionEffectVisual(GameContext ctx, GameObject instance, Vector2 positionPx)
        {
            if (instance == null)
                return;

            instance.transform.position = PxToUnits(ctx, positionPx);
        }

        private static void ApplyPlayerFoodTick(GameContext ctx, CollisionsOrchestrator collisions, Vector2 positionPx, string source)
        {
            if (ctx?.PlayerHerd == null || collisions == null)
                return;

            collisions.ApplyPlayerFoodTick(ctx, positionPx, string.IsNullOrEmpty(source) ? "ability" : source);
        }

        private static bool DamageBotHerd(
            GameContext ctx,
            CollisionsOrchestrator collisions,
            AbilityBotHandle handle,
            int damage,
            AbilityId source,
            Vector2 hitPositionPx)
        {
            if (damage <= 0)
                return false;

            var bot = ResolveUnprotectedBot(ctx, handle);
            if (bot == null || !bot.Visible)
                return false;

            int sizeBefore = bot.TotalSize;
            bot.Shrink(damage);
            bool defeated = BattleHelper.IsDefeated(bot.TotalSize);
            if (defeated)
                collisions?.HandleAbilityDefeat(ctx, bot, sizeBefore, source, damage);

            return defeated;
        }

        private static void SetAllBotSpeedMultipliers(GameContext ctx, float multiplier)
        {
            var bots = ctx?.BotManager?.Bots;
            if (bots == null)
                return;

            for (int i = 0; i < bots.Count; i++)
                bots[i]?.SetSpeedMultiplier(multiplier);
        }

        /// <summary>Record or refresh one source. Application stays centralized after the current
        /// <see cref="AbilitySystem.Tick"/> so all grants made during that tick compose before the herd
        /// receives its effective multiplier.</summary>
        private void GrantTimedPlayerSpeedBuff(AbilityId source, float multiplier, float durationSeconds)
        {
            _playerSpeedEffects.Grant(source, multiplier, durationSeconds);
        }

        /// <summary>Validates a Garden Patch candidate through the shared arena placement policy,
        /// then delegates a successful food request to the existing pooled spawn path.</summary>
        private static AbilityPickupSpawnAttemptResult TrySpawnPickup(
            GameContext ctx,
            Vector2 positionPx,
            PickupType type)
        {
            if (type != PickupType.Food || ctx?.Pickups == null || ctx.State?.ArenaConfig == null)
                return AbilityPickupSpawnAttemptResult.AtCapacity;

            if (ctx.ActiveCount(PickupType.Food, PickupSource.Ambient) >=
                ctx.State.ArenaConfig.MaxFoodCount)
                return AbilityPickupSpawnAttemptResult.AtCapacity;

            float foodClearance = GameConstants.FoodRadius + 6f;
            if (!SpawningOrchestrator.IsSpawnCandidateValid(
                    ctx,
                    positionPx,
                    clearanceRadius: foodClearance,
                    arenaInset: foodClearance))
            {
                return AbilityPickupSpawnAttemptResult.InvalidPlacement;
            }

            SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Food, PickupSource.Ambient, positionPx);
            return AbilityPickupSpawnAttemptResult.Spawned;
        }

        private static Vector2 ClampToArenaBounds(GameContext ctx, Vector2 position, float margin)
        {
            Rect bounds = ctx?.ArenaBoundsPx ?? default;
            if (bounds.width <= 0f || bounds.height <= 0f)
                return position;

            float minX = bounds.xMin + margin;
            float maxX = bounds.xMax - margin;
            float minY = bounds.yMin + margin;
            float maxY = bounds.yMax - margin;

            // Degenerate guard: a margin larger than half the arena would invert min/max — collapse to
            // the arena center rather than let Mathf.Clamp silently swap its own bounds.
            if (minX > maxX) minX = maxX = bounds.center.x;
            if (minY > maxY) minY = maxY = bounds.center.y;

            return new Vector2(Mathf.Clamp(position.x, minX, maxX), Mathf.Clamp(position.y, minY, maxY));
        }

        private static void RecordAbilityCast(GameContext ctx, AbilityId id, int tier, int count)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            CapyTestLog.AbilityCast(frame, t, id.ToString(), tier, count);
            DemoReport.AddAbilityEvent(frame, t, "ability_cast", id.ToString(),
                new Dictionary<string, object> { ["tier"] = tier, ["count"] = count });
            ctx?.OnAbilityCast?.Invoke(id, tier, count);
        }

        private static void RecordAbilityHit(GameContext ctx, AbilityId id, int damage, bool defeated)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            CapyTestLog.AbilityHit(frame, t, id.ToString(), damage, defeated);
            DemoReport.AddAbilityEvent(frame, t, "ability_hit", id.ToString(),
                new Dictionary<string, object> { ["damage"] = damage, ["defeated"] = defeated });
        }

        private static void RecordAbilityChargeAbsorbed(GameContext ctx, AbilityId id, int chargesRemaining)
        {
            float t = ctx?.State?.ElapsedTime ?? 0f;
            int frame = ctx?.DemoFrameCount ?? 0;
            CapyTestLog.AbilityChargeAbsorbed(frame, t, id.ToString(), chargesRemaining);
            DemoReport.AddAbilityEvent(frame, t, "ability_charge_absorbed", id.ToString(),
                new Dictionary<string, object> { ["charges_remaining"] = chargesRemaining });
        }

        // ==================== coordinate seam (CoordinateMap; WORLD space) ====================
        // Delegates to CoordinateMap, the canonical px<->units seam.
        private static Vector3 PxToUnits(GameContext ctx, Vector2 px)
        {
            Rect boundsUnits = ctx?.BoundsUnits ?? ArenaDefinition.DefaultWorldBoundsUnits;
            return (Vector3)CoordinateMap.PxToUnits(px, boundsUnits, ViewScale.PixelsPerUnit);
        }
    }
}
