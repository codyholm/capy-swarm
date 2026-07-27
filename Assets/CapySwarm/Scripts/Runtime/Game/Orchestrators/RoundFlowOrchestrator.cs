using System;
using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    public sealed class RoundFlowOrchestrator
    {
        /// <summary>
        /// Raised once when the round ends (game over). The results overlay shows itself from here and
        /// consumes the <see cref="RoundResultSummary"/> argument (null if no live
        /// <see cref="GlobalState"/> applied the round).
        /// </summary>
        public event Action<RoundState, RoundResultSummary> RoundEnded;

        private GameObject _currentArenaInstance;

        public LoadedArena LoadArena(ArenaRegistry registry, ArenaId arenaId)
        {
            FreeCurrentArena();
            LoadedArena loaded = ArenaLoader.Load(registry, arenaId);
            _currentArenaInstance = loaded?.Instance;
            return loaded;
        }

        /// <summary>Free the tracked current arena instance (if any). Called by LoadArena before
        /// loading the next; also safe to call directly for explicit teardown.</summary>
        public void FreeCurrentArena()
        {
            if (_currentArenaInstance != null)
                UnityEngine.Object.DestroyImmediate(_currentArenaInstance);
            _currentArenaInstance = null;
        }

        /// <summary>
        /// Merge the loaded prefab geometry with <c>Arenas.BaseArenas[arenaId]</c> and build the round
        /// state. This is the assembly path: prefab bounds/obstacles + base tuning/roster →
        /// one ArenaConfig → <see cref="GameLogic.CreateRoundState"/>.
        /// </summary>
        public RoundState BuildRoundState(LoadedArena loaded, ArenaId arenaId, GameMode mode)
        {
            if (loaded == null) throw new ArgumentNullException(nameof(loaded));
            if (!Arenas.BaseArenas.TryGetValue(arenaId, out var baseConfig))
                throw new InvalidOperationException($"No BaseArenas entry for arena '{arenaId}'.");

            ArenaConfig merged = ArenaConfigAssembler.Merge(loaded, baseConfig);
            return GameLogic.CreateRoundState(arenaId, mode, merged);
        }

        /// <summary>Frame step 6: win/loss. Arcade ends on time-out; Endless ends when lives hit 0.</summary>
        public void CheckGameConditions(GameContext ctx)
        {
            var state = ctx?.State;
            if (state == null || state.IsGameOver) return;

            if (state.Mode == GameMode.Arcade && state.ElapsedTime >= state.RoundDuration)
            {
                EndRound(ctx);
                return;
            }

            if (state.Mode == GameMode.Endless && state.LivesRemaining <= 0)
            {
                EndRound(ctx);
            }
        }

        public void EndRound(GameContext ctx)
        {
            var state = ctx?.State;
            if (state == null || state.IsGameOver) return;

            state.IsGameOver = true;
            ctx.PendingBotRespawns.Clear();

            StopAllHerdMovement(ctx);

            int score = GameConstants.CalculateScore(state.MaxHerdSize, state.BotsDefeated);
            state.FinalScore = score;

            // Persistence/progression seam. Null-tolerant - PlayMode/EditMode harnesses
            // and the demo current design construct a RoundFlowOrchestrator without a live GlobalState in the
            // scene, and must stay green with no persistence side effects. The warning
            // surfaces the no-GlobalState case instead of silently skipping persistence -
            // the ?. contract for harness scenes is intentional and stays, but a real gameplay scene
            // missing GlobalState was previously indistinguishable from a harness.
            RoundResultSummary summary = null;
            if (GlobalState.Instance != null)
            {
                summary = GlobalState.Instance.ApplyRoundResults(state);
            }
            else
            {
                Debug.LogWarning("[RoundFlow] No GlobalState — round results not persisted");
            }

            if (AudioManager.Instance != null) AudioManager.Instance.StopBackgroundMusic();

            Debug.Log($"[RoundFlow] Game Over — score {score}, maxHerd {state.MaxHerdSize}, botsDefeated {state.BotsDefeated}");
            RoundEnded?.Invoke(state, summary);
        }

        /// <summary>
        /// Zero player and bot movement directions to prevent drift beneath the results state.
        /// This is intentional end-of-round behavior.
        /// </summary>
        public void StopAllHerdMovement(GameContext ctx)
        {
            if (ctx == null) return;
            if (ctx.PlayerHerd != null)
                ctx.PlayerHerd.SetDirection(Vector2.zero);
            if (ctx.BotManager != null)
            {
                var bots = ctx.BotManager.Bots;
                for (int i = 0; i < bots.Count; i++)
                {
                    if (bots[i] != null)
                        bots[i].SetDirectionGameplay(Vector2.zero);
                }
            }
        }
    }
}
