using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    /// <summary>
    /// Frame-step wiring for the pure <see cref="RunGoals"/> engine -- selects up to
    /// <see cref="RunGoals.MaxActiveGoals"/> live goals at round start (<see cref="SelectFor"/>, called
    /// from <see cref="GameController.StartRound"/> alongside <c>AbilitiesOrchestrator.BuildFor</c>),
    /// then re-evaluates progress every frame (<see cref="Tick"/>, frame step 3b -- appended right
    /// after step 3's HUD projection, since both read the same fresh RoundState and HudOrchestrator
    /// itself already has this same one-frame lag relative to that frame's own collisions). On a
    /// threshold crossing this orchestrator applies the coin bonus and emits telemetry; the HUD chip
    /// presentation lives in <c>GoalChipsController</c> -- this class only exposes
    /// <see cref="ActiveGoals"/> for that HUD to bind to.
    ///
    /// Endless-only, mirroring <c>AbilitiesOrchestrator</c>'s own top-of-method mode guard: Arcade runs
    /// never select or evaluate goals.
    /// </summary>
    public sealed class RunGoalsOrchestrator
    {
        private readonly List<RunGoal> _activeGoals = new List<RunGoal>();

        /// <summary>This round's selected goals (0-3, Endless only). Empty in Arcade.</summary>
        public IReadOnlyList<RunGoal> ActiveGoals => _activeGoals;

        /// <summary>Selects this round's goals. Call once at round start (mirrors
        /// AbilitiesOrchestrator.BuildFor's per-round bootstrap timing).</summary>
        public void SelectFor(GameContext ctx)
        {
            _activeGoals.Clear();
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless)
                return;

            _activeGoals.AddRange(RunGoals.SelectGoals(ctx.State, GameRng.Shared));

            foreach (var goal in _activeGoals)
                CapyTestLog.GoalSelected(goal.Id, goal.Type.ToString(), goal.Target);
        }

        /// <summary>Re-evaluates progress against the live RoundState; on any newly-crossed threshold,
        /// applies the coin bonus directly to RoundState.CoinsCollected (free HUD counter bump + free
        /// once-only GlobalState.ApplyRoundResults banking) and
        /// emits goal_completed telemetry.</summary>
        public void Tick(GameContext ctx)
        {
            if (ctx?.State == null || ctx.State.Mode != GameMode.Endless || _activeGoals.Count == 0)
                return;

            var newlyCompleted = RunGoals.EvaluateProgress(_activeGoals, ctx.State);
            if (newlyCompleted.Count == 0)
                return;

            float t = ctx.State.ElapsedTime;
            int frame = ctx.DemoFrameCount;

            foreach (var goal in newlyCompleted)
            {
                ctx.State.CoinsCollected += RunGoals.CompletionCoinBonus;
                CapyTestLog.GoalCompleted(frame, t, goal.Id, goal.Target, RunGoals.CompletionCoinBonus);
                if (DemoReport.IsEnabled)
                {
                    DemoReport.AddBalanceEvent(
                        frame,
                        t,
                        "goal_completed",
                        new Dictionary<string, object>
                        {
                            ["goal_id"] = goal.Id,
                            ["bonus"] = RunGoals.CompletionCoinBonus,
                        });
                }
            }
        }
    }
}
