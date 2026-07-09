using System;
using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    public sealed class DemoAbilityAutomationOrchestrator
    {
        private AbilityId? _forceAbility;
        private int _forceAbilityTier = 1;
        private bool _forceAbilityApplied;
        private List<DemoMode.DemoAbilityPlanStep> _plan = new List<DemoMode.DemoAbilityPlanStep>();
        private bool[] _planApplied = Array.Empty<bool>();
        private float? _openAbilityChoiceAt;
        private bool _openedAbilityChoice;
        private int _rerollBeforePick;

        public bool HasAutomation => _forceAbility.HasValue || _plan.Count > 0 || _openAbilityChoiceAt.HasValue;

        public void Initialize(GameContext ctx)
        {
            _forceAbility = null;
            _forceAbilityTier = 1;
            _forceAbilityApplied = false;
            _plan = new List<DemoMode.DemoAbilityPlanStep>();
            _planApplied = Array.Empty<bool>();
            _openAbilityChoiceAt = null;
            _openedAbilityChoice = false;
            _rerollBeforePick = 0;

            if (ctx == null || !ctx.DemoModeEnabled)
                return;

            string forceAbilityRaw = DemoMode.GetForceAbilityRaw();
            if (!string.IsNullOrWhiteSpace(forceAbilityRaw))
            {
                if (DemoMode.TryParseAbilityId(forceAbilityRaw, out AbilityId abilityId))
                {
                    _forceAbility = abilityId;
                    string tierRaw = DemoMode.GetForceAbilityTierRaw();
                    if (DemoMode.TryParseAbilityTier(abilityId, tierRaw, out int tier, out string tierError))
                        _forceAbilityTier = tier;
                    else
                        RecordDemoFailure(ctx, "invalid_demo_force_ability_tier", tierError);
                }
                else
                {
                    RecordDemoFailure(ctx, "invalid_demo_force_ability", $"Unknown ability '{forceAbilityRaw}'.");
                }
            }

            if (!DemoMode.TryGetAbilityPlan(out List<DemoMode.DemoAbilityPlanStep> plan, out string planError))
            {
                RecordDemoFailure(ctx, "invalid_demo_ability_plan", planError);
            }
            else
            {
                _plan = plan;
                _planApplied = new bool[_plan.Count];
            }

            string openChoiceRaw = DemoMode.GetOpenAbilityChoiceAtRaw();
            if (!string.IsNullOrWhiteSpace(openChoiceRaw))
            {
                if (DemoMode.TryParseNonNegativeFloat(openChoiceRaw, "--demo_open_ability_choice_at", out float atSeconds, out string openError))
                    _openAbilityChoiceAt = atSeconds;
                else
                    RecordDemoFailure(ctx, "invalid_demo_open_ability_choice_at", openError);
            }

            string rerollRaw = DemoMode.GetRerollBeforePickRaw();
            if (!string.IsNullOrWhiteSpace(rerollRaw))
            {
                if (DemoMode.TryParseNonNegativeInt(rerollRaw, "--demo_reroll_before_pick", out int count, out string rerollError))
                    _rerollBeforePick = count;
                else
                    RecordDemoFailure(ctx, "invalid_demo_reroll_before_pick", rerollError);
            }
        }

        public void ApplyForcedAbility(GameContext ctx, AbilitiesOrchestrator abilities)
        {
            if (_forceAbilityApplied || !_forceAbility.HasValue || abilities == null)
                return;

            abilities.ApplyDemoAbilityTier(ctx, _forceAbility.Value, _forceAbilityTier, "forced");
            _forceAbilityApplied = true;
        }

        public void Tick(GameContext ctx, AbilitiesOrchestrator abilities)
        {
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless || abilities == null)
                return;

            for (int i = 0; i < _plan.Count; i++)
            {
                if (_planApplied[i])
                    continue;

                DemoMode.DemoAbilityPlanStep step = _plan[i];
                if (ctx.State.ElapsedTime < step.AtSeconds)
                    continue;

                abilities.ApplyDemoAbilityTier(ctx, step.AbilityId, step.Tier, "plan");
                _planApplied[i] = true;
            }

            if (_openAbilityChoiceAt.HasValue && !_openedAbilityChoice && ctx.State.ElapsedTime >= _openAbilityChoiceAt.Value)
            {
                abilities.RunDemoAbilityChoice(ctx, _rerollBeforePick);
                _openedAbilityChoice = true;
            }
        }

        private static void RecordDemoFailure(GameContext ctx, string id, string message)
        {
            int frame = ctx?.DemoFrameCount ?? 0;
            DemoReport.AddFailure(id, message, frame);
            CapyTestLog.AssertionFailed(id, message, frame);
        }
    }
}
