using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Game.Abilities;
using CapySwarm.Rendering;

namespace CapySwarm.Game.Orchestrators
{
    /// <summary>
    /// <see cref="AbilityEffectContext"/> against live gameplay objects — every one of the 19
    /// stub's "16 callbacks" undercount; scout report §2 confirms 21 ctor params = Rng + 19 delegates +
    /// the CreateVisualEffectNodes flag). Visual-effect nodes stay DISABLED
    /// (<c>createVisualEffectNodes: false</c>) — the per-ability Create*Visual bodies that would RENT
    /// only builds the shared pool/lifetime/popup plumbing those visuals will use, plus the callback
    /// </summary>
    public sealed class AbilitiesOrchestrator
    {
        // Not scene-serialized — both are created/reset purely in code, so no scene wiring is needed.
        private readonly AbilityEffectPool _effectPool = new AbilityEffectPool();
        private Transform _effectsContainer;
        private GameObject _popupTemplate;

        // abilities actually cast every frame, reuse one scratch buffer instead of 10+ allocs/frame
        // whenever multiple bot-targeting abilities are active).
        private readonly List<AbilityBotSnapshot> _botSnapshotScratch = new List<AbilityBotSnapshot>();

        private bool _isChoosingAbility;
        private List<AbilityId> _currentChoices = new List<AbilityId>();
        private AbilityChoiceOverlayOptions _currentOptions = AbilityChoiceOverlayOptions.Default;
        private int _rerollCount;

        // for the same reason _isChoosingAbility etc. are (round-transient effect-flow bookkeeping, not
        // round-persistent gameplay data) -- mirrors CollisionsOrchestrator.GrantShield's own
        // grant-once/expire-later split, just against these orchestrator-local fields instead of
        // RoundState, since nothing else in the codebase needs to query "is a speed buff active".
        private bool _hasActivePlayerSpeedBuff;
        private float _playerSpeedBuffExpiresAt;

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
        public void BuildFor(GameContext ctx, CollisionsOrchestrator collisions)
        {
            // spawns; destroy the previous round's before replacing it so restarts don't leak.
            // DestroyImmediate (not Destroy), matching RoundFlowOrchestrator.LoadArena's identical
            // choice: StartRound also runs from EditMode tests that call it directly (no PlayMode
            // loop), where Destroy() is illegal and logs an error; DestroyImmediate is legal and
            // deterministic in both Edit and Play mode, and this only runs once per round boundary.
            if (_effectsContainer != null)
                UnityEngine.Object.DestroyImmediate(_effectsContainer.gameObject);
            _effectsContainer = new GameObject("AbilityEffects").transform;

            _effectPool.ReleaseAll();
            _effectPool.SetContainer(_effectsContainer);

            // "Play Again"/round-loss path) must not leave a stale overlay reference armed against the
            // NEW round's RoundState.
            _isChoosingAbility = false;
            _currentChoices = new List<AbilityId>();
            _currentOptions = AbilityChoiceOverlayOptions.Default;
            _rerollCount = 0;
            _hasActivePlayerSpeedBuff = false;
            _playerSpeedBuffExpiresAt = 0f;
            // is not enough on its own -- ctx.PlayerHerd is a REUSED scene HerdView (StartRound assigns
            // the same serialized field every round, GameController.cs:326), and its own multiplier
            // (HerdState._speedMultiplier) is untouched by ResetToStartingSize (size/direction only).
            // Dying mid-buff skips TickPlayerSpeedBuffExpiry entirely (GameController's top-of-frame
            // IsGameOver guard stops ticking), so without this line the multiplier would carry over
            // into the new round while the flag above reports no buff active -- permanently faster,
            // with no path back to 1x. Mirrors AbilitySystem.ResetFromState's identical fix for the bot
            // side (_botStaggers.Clear()).
            ctx.PlayerHerd?.SetSpeedMultiplier(1f);

            if (ctx.State != null)
                AbilityChoiceSystem.ResetForNewRound(ctx.State);

            var context = new AbilityEffectContext(
                // System.Random every round via AbilityEffectContext's own fallback) — the moment an
                // ability consumes context.Rng, a seeded --seed 42 harness run must stay reproducible.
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
                nudgeBotHerd: (handle, targetPositionPx) => ResolveBot(ctx, handle)?.NudgeLeaderTo(targetPositionPx),
                grantTimedShield: durationSeconds => collisions?.GrantShield(ctx, durationSeconds),
                refreshShieldVisual: () => CollisionsOrchestrator.RefreshShieldVisual(ctx),
                // ON for normal interactive play (no --demo flag). EditMode/PlayMode tests that go
                // through BuildFor also run without --demo, so they see visuals ON too — harmless,
                // since none of them assert a specific ability's visual stays null; the 29 rules tests
                // construct their own AbilityEffectContext directly with createVisualEffectNodes:false
                // and never go through BuildFor at all, so they are unaffected either way.
                createVisualEffectNodes: !DemoMode.IsEnabled(),
                setBotSpeedMultiplier: (handle, multiplier) => ResolveBot(ctx, handle)?.SetSpeedMultiplier(multiplier),
                setAllBotSpeedMultipliers: multiplier => SetAllBotSpeedMultipliers(ctx, multiplier),
                clampArenaPosition: (position, margin) => ClampToArenaBounds(ctx, position, margin),
                recordAbilityCast: (id, tier, count) => RecordAbilityCast(ctx, id, tier, count),
                recordAbilityHit: (id, damage, defeated) => RecordAbilityHit(ctx, id, damage, defeated),
                recordAbilityChargeAbsorbed: (id, chargesRemaining) => RecordAbilityChargeAbsorbed(ctx, id, chargesRemaining),
                acquireEffectVisual: (template, positionPx, lifetimeSeconds) => AcquireEffectVisual(ctx, template, positionPx, lifetimeSeconds),
                repositionEffectVisual: (instance, positionPx) => RepositionEffectVisual(ctx, instance, positionPx),
                getFoodIconSprite: () => ctx.Pickups != null ? ctx.Pickups.GetIconSprite(PickupType.Food) : null,
                spawnPickup: (positionPx, type) => SpawnPickup(ctx, positionPx, type),
                grantTimedPlayerSpeedBuff: (multiplier, durationSeconds) => GrantTimedPlayerSpeedBuff(ctx, multiplier, durationSeconds),
                grantTimedBotStagger: (handle, multiplier, _) => ResolveBot(ctx, handle)?.SetSpeedMultiplier(multiplier));

            ctx.Abilities = new AbilitySystem(context);
            if (ctx.State != null)
                ctx.Abilities.ResetFromState(ctx.State);
        }

        public void Tick(GameContext ctx, float dt)
        {
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless)
                return;

            ctx.Abilities?.Tick(dt);
            TickPlayerSpeedBuffExpiry(ctx);
        }

        /// grant-once/expire-later contract -- mirrors <see cref="CollisionsOrchestrator.GrantShield"/>/
        /// <see cref="SpawningOrchestrator.UpdateShield"/>'s identical split, just against this
        /// orchestrator's own fields instead of RoundState (see the field doc comment above).</summary>
        private void TickPlayerSpeedBuffExpiry(GameContext ctx)
        {
            if (!_hasActivePlayerSpeedBuff || ctx?.State == null)
                return;
            if (ctx.State.ElapsedTime < _playerSpeedBuffExpiresAt)
                return;

            _hasActivePlayerSpeedBuff = false;
            ctx.PlayerHerd?.SetSpeedMultiplier(1f);
        }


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

            // Review fix (adversarial-review SHOULD-FIX 1): roll BEFORE emitting any telemetry, exactly
            // like OpenChoice's own review-finding-#1 fix — a choice that immediately early-returns with
            // nothing applied (every ability already maxed) must not emit ability_choice_opened/
            // ability_choices_rolled. Reachable here in a way it effectively isn't in normal play: a
            // --demo_ability_plan that maxes all 6 abilities before --demo_open_ability_choice_at fires
            // (a one-flag operation in a harness run) used to leave a phantom choice_opened/choices_rolled
            // was fixed to protect.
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

        private IReadOnlyList<AbilityBotSnapshot> GetBotSnapshots(GameContext ctx)
        {
            _botSnapshotScratch.Clear();

            var bots = ctx?.BotManager?.Bots;
            if (bots == null || bots.Count == 0)
                return _botSnapshotScratch;

            for (int i = 0; i < bots.Count; i++)
            {
                var bot = bots[i];
                if (bot == null || !bot.Visible)
                    continue;

                _botSnapshotScratch.Add(new AbilityBotSnapshot(new AbilityBotHandle(i), bot.LeaderPosition, bot.TotalSize));
            }
            // INVARIANT: this is a reused, cleared-every-call scratch buffer (not a fresh List) — a
            // caller must finish iterating the returned list before the NEXT GetBotSnapshots() call,
            // or earlier results are silently invalidated out from under it. Safe today: every
            // AbilitySystem call site consumes the list fully within one method body, with no nested
            // re-entrant call to GetBotSnapshots during that iteration (review nit, non-blocking).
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
                // the round's effects container so it gets torn down (and lazily rebuilt) with every
                // round restart, rather than surviving forever as an orphaned root GameObject. Unity's
                // overridden null-check makes the `_popupTemplate == null` guard above self-healing —
                // once _effectsContainer is destroyed at the top of the NEXT BuildFor, this template
                // (as its child) is destroyed too, and this branch rebuilds it fresh.
                _popupTemplate.transform.SetParent(_effectsContainer, worldPositionStays: false);
            }

            Vector3 positionUnits = PxToUnits(ctx, positionPx);
            GameObject instance = _effectPool.Acquire(_popupTemplate, positionUnits, Quaternion.identity);
            var label = instance.GetComponent<PopupLabel>();
            label?.Setup(text, color, _effectPool);
        }

        /// the ONE place AbilitySystem's rented visuals get positioned (px→view-units, the conversion
        /// AbilitySystem itself can't perform without <see cref="GameContext.BoundsUnits"/>) and have
        /// their <see cref="AbilityEffectLifetime"/> (re)configured with a live pool reference, so the
        /// the pool instead of falling back to <c>Destroy</c>.</summary>
        private GameObject AcquireEffectVisual(GameContext ctx, GameObject template, Vector2 positionPx, float lifetimeSeconds)
        {
            if (template == null)
                return null;

            Vector3 positionUnits = PxToUnits(ctx, positionPx);
            GameObject instance = _effectPool.Acquire(template, positionUnits, Quaternion.identity);
            instance.GetComponent<AbilityEffectLifetime>()?.Begin(_effectPool, lifetimeSeconds);
            return instance;
        }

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

            var bot = ResolveBot(ctx, handle);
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

        /// (grant half) -- sets/refreshes the timer and immediately applies the multiplier; expiry is
        /// checked every frame by <see cref="TickPlayerSpeedBuffExpiry"/>. Refresh-not-stack: a second
        /// grant while one is already active simply overwrites both the expiry and the multiplier
        /// (PicnicPatch's Grand Picnic re-grants every tick the player stays inside; HerdRoar's
        /// Stampede Roar grants once per cast -- either can win depending on which fired more recently).</summary>
        private void GrantTimedPlayerSpeedBuff(GameContext ctx, float multiplier, float durationSeconds)
        {
            if (ctx?.State == null || ctx.PlayerHerd == null)
                return;

            _hasActivePlayerSpeedBuff = true;
            _playerSpeedBuffExpiresAt = ctx.State.ElapsedTime + Math.Max(0f, durationSeconds);
            ctx.PlayerHerd.SetSpeedMultiplier(Math.Max(0f, multiplier));
        }

        /// the SAME <see cref="SpawnController"/> statics + per-type cap checks
        /// <see cref="SpawningOrchestrator"/> already uses for its own periodic spawns, so a
        /// Garden-Patch-sprouted pickup counts against (and is blocked by) the exact same caps an
        /// ordinarily-spawned one would be. First/only caller today spawns <see cref="PickupType.Food"/>;
        /// the other three cases exist so the seam is genuinely "type + position", not a Food-only
        /// hack, without inventing any new cap policy.</summary>
        private static void SpawnPickup(GameContext ctx, Vector2 positionPx, PickupType type)
        {
            if (ctx?.Pickups == null || ctx.State?.ArenaConfig == null)
                return;

            switch (type)
            {
                case PickupType.Food:
                    if (ctx.ActiveCount(PickupType.Food) >= ctx.State.ArenaConfig.MaxFoodCount)
                        return;
                    SpawnController.SpawnFood(ctx.Pickups, positionPx);
                    return;
                case PickupType.Shield:
                    if (ctx.ActiveCount(PickupType.Shield) >= GameConstants.ShieldMaxCount)
                        return;
                    SpawnController.SpawnShield(ctx.Pickups, positionPx);
                    return;
                case PickupType.Energy:
                    if (ctx.ActiveCount(PickupType.Energy) >= GameConstants.EnergyMaxCount)
                        return;
                    SpawnController.SpawnEnergy(ctx.Pickups, positionPx);
                    return;
                case PickupType.Coin:
                    SpawnController.SpawnCoinAt(ctx.Pickups, positionPx, GameConstants.CoinMaxCount, () => ctx.ActiveCount(PickupType.Coin));
                    return;
                default:
                    return;
            }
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
        private static Vector3 PxToUnits(GameContext ctx, Vector2 px)
        {
            Rect boundsUnits = ctx?.BoundsUnits ?? ArenaDefinition.DefaultWorldBoundsUnits;
            return (Vector3)CoordinateMap.PxToUnits(px, boundsUnits, ViewScale.PixelsPerUnit);
        }
    }
}
