using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Abilities;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Per-ability visual "capture check" tests: grant a tier, force an immediate cast
    /// (cooldown reset, not the `--demo_force_ability` flag path),
    /// and assert the OBSERVABLE visual GameObject the 4 spawn methods build. Each test also
    /// exercises teardown (either the pure-rule explicit release via a round reset, for the 3 effects
    /// AbilitySystem tracks in its own per-tick lists, or the natural <see cref="AbilityEffectLifetime"/>
    /// timer, for the 3 one-shot timer-released effects) and confirms the released instance is
    /// deactivated (returned to its pool), not merely left dangling.
    ///
    /// Runs with <c>CreateVisualEffectNodes</c> true by injecting a graphics-capable device into a
    /// test-owned <see cref="AbilitiesOrchestrator"/>. This keeps the node-level assertions meaningful
    /// when the PlayMode runner itself uses <c>-nographics</c>.
    /// </summary>
    [TestFixture]
    public sealed class AbilityVisualCaptureTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private GameController _controller;
        private GameContext _ctx;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            _controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_controller, "the loaded Game scene must contain a GameController.");
            _ctx = _controller.Context;
            Assert.IsNotNull(_ctx?.Abilities, "AbilitiesOrchestrator.BuildFor must wire an AbilitySystem by Start().");
            _ctx.BotManager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);

            var productionEffects = GameObject.Find("AbilityEffects");
            if (productionEffects != null)
                Object.DestroyImmediate(productionEffects);

            var productionAbilityLineMaterial = _ctx.Abilities.EffectContext.AbilityLineMaterial;
            Assert.IsNotNull(productionAbilityLineMaterial,
                "the scene-owned ability context must carry GameController's committed line material.");

            var visualAbilities = new AbilitiesOrchestrator(() => GraphicsDeviceType.Metal);
            visualAbilities.BuildFor(_ctx, new CollisionsOrchestrator(), productionAbilityLineMaterial);

            Assert.IsTrue(_ctx.Abilities.EffectContext.CreateVisualEffectNodes,
                "The test-owned graphics-capable orchestrator must enable visual nodes.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;

            var leftoverEffects = GameObject.Find("AbilityEffects");
            if (leftoverEffects != null)
                Object.Destroy(leftoverEffects);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }

        private void GrantTier(AbilityId id, int tiers = 1)
        {
            for (int i = 0; i < tiers; i++)
                AbilityChoiceSystem.Apply(_ctx.State, id);

            _ctx.Abilities.ResetFromState(_ctx.State);
        }

        // ==================== 1: SnackToss (CreateSnackProjectileVisual) ====================

        [UnityTest]
        public IEnumerator SnackToss_Cast_SpawnsProjectileVisual_AndReleasesOnRoundReset()
        {
            GrantTier(AbilityId.SnackToss);
            _ctx.Abilities.ResetCooldowns();

            yield return new WaitForFixedUpdate();

            var visual = GameObject.Find("SnackTossProjectile");
            Assert.IsNotNull(visual, "SnackToss's cooldown-zero cast must spawn a visible projectile.");
            Assert.IsTrue(visual.activeInHierarchy);
            Assert.IsNotNull(visual.GetComponentInChildren<SpriteRenderer>(), "the projectile must carry a SpriteRenderer.");
            Assert.IsNotNull(visual.GetComponent<AbilityEffectLifetime>(), "a pool-rented visual must carry AbilityEffectLifetime.");

            Assert.IsTrue(_ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtime));
            Assert.AreEqual(1, runtime.ActiveEffectCount, "the instance-cap counter must reflect the one active projectile.");

            // Explicit-release path: AbilitySystem's own tracked SnackProjectile list frees its visual
            // via FreeProjectileVisual/ReleaseVisual on a round reset — the SAME path a real hit/expiry
            // uses, just triggered deterministically instead of waiting out the projectile's full
            // tracked lifetime (its reach divided by its speed).
            _ctx.Abilities.ResetFromState(_ctx.State);

            Assert.IsNull(GameObject.Find("SnackTossProjectile"),
                "a released projectile must be deactivated (returned to its pool), not left active.");
        }

        [UnityTest]
        public IEnumerator SnackToss_Tier5Cast_RespectsMaxActiveEffectsCapWithRealVisuals()
        {
            // Tier 5: ProjectileCount=3, MaxActiveEffects=3 (AbilityCatalog.cs) — a single cast should
            // spawn exactly 3 visible projectiles, proving the pure-rule cap (already covered headless
            // by the 29 AbilitySystem rules tests) holds up now that real pooled visuals back it.
            GrantTier(AbilityId.SnackToss, tiers: 5);
            _ctx.Abilities.ResetCooldowns();

            yield return new WaitForFixedUpdate();

            Assert.IsTrue(_ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtime));
            Assert.AreEqual(3, runtime.ActiveEffectCount);
            Assert.AreEqual(3, CountActiveEffectChildren("SnackTossProjectile"),
                "exactly MaxActiveEffects=3 real projectile visuals must be active, no more.");
        }

        /// <summary>Every rented ability-effect instance is parented under the round's "AbilityEffects"
        /// container (AbilitiesOrchestrator.AddEffectNode) — counting active, name-matching direct
        /// children there is a scene-observable proxy for "how many of this visual are live" without
        /// needing a test-only accessor into the orchestrator's private pool.</summary>
        private static int CountActiveEffectChildren(string name)
        {
            var container = GameObject.Find("AbilityEffects");
            if (container == null)
                return 0;

            int count = 0;
            var containerTransform = container.transform;
            for (int i = 0; i < containerTransform.childCount; i++)
            {
                var child = containerTransform.GetChild(i);
                if (child.gameObject.activeSelf && child.name == name)
                    count++;
            }
            return count;
        }

        // ==================== 2: ThunderLash (AddThunderLashEffect) ====================

        [UnityTest]
        public IEnumerator ThunderLash_Cast_SpawnsBoltVisual_AndSelfReleasesAfterLifetime()
        {
            GrantTier(AbilityId.ThunderLash);
            _ctx.Abilities.ResetCooldowns();

            yield return new WaitForFixedUpdate();

            var visual = GameObject.Find("ThunderLash");
            Assert.IsNotNull(visual, "ThunderLash's cooldown-zero cast must spawn a visible bolt.");
            Assert.IsTrue(visual.activeInHierarchy);
            var line = visual.GetComponentInChildren<LineRenderer>();
            Assert.IsNotNull(line, "the bolt must carry a LineRenderer.");
            // The bolt is a jagged polyline, so the vertex count is a presentation detail that is free
            // to change. What must hold is the shape contract: it starts on the caster and its final
            // vertex is its furthest point, so the lateral zig-zag never renders the strike as
            // reaching beyond the range that actually deals damage.
            Assert.GreaterOrEqual(line.positionCount, 2, "the bolt must be a polyline between the caster and the strike end.");
            Assert.AreEqual(Vector3.zero, line.GetPosition(0), "the bolt must start at the caster.");

            Vector3 end = line.GetPosition(line.positionCount - 1);
            float endDistance = end.magnitude;
            Assert.Greater(endDistance, 0f, "the bolt must extend away from the caster.");
            Assert.Greater(line.positionCount, 2,
                "the bolt must carry intermediate vertices; a straight two-point line is the placeholder it replaced.");

            Vector3 axis = end.normalized;
            float widestOffAxis = 0f;
            for (int i = 1; i < line.positionCount - 1; i++)
            {
                Vector3 point = line.GetPosition(i);
                Assert.LessOrEqual(point.magnitude, endDistance + 0.0001f,
                    "no intermediate bolt vertex may sit further out than the strike end.");
                widestOffAxis = Mathf.Max(widestOffAxis, Vector3.Cross(axis, point).magnitude);
            }

            // Without this the whole zig-zag could collapse back to a straight line and every other
            // assertion here would still pass.
            Assert.Greater(widestOffAxis, 0f,
                "the bolt must actually deviate from the straight line between caster and strike end.");
            Assert.IsTrue(ReferenceEquals(line.sharedMaterial, _ctx.Abilities.EffectContext.AbilityLineMaterial),
                "Thunder Lash must retain the exact shared material asset supplied through AbilityEffectContext.");
            Assert.IsNotNull(visual.GetComponent<AbilityEffectLifetime>());

            yield return new WaitForSeconds(0.35f);

            Assert.IsNull(GameObject.Find("ThunderLash"),
                "the bolt must self-release back to its pool once its lifetime elapses.");
        }

        // ==================== 3: MudPuddle (CreateCircleZoneVisual, shared with PicnicPatch) ====================

        [UnityTest]
        public IEnumerator MudPuddle_Cast_SpawnsZoneVisual_AndReleasesOnRoundReset()
        {
            GrantTier(AbilityId.MudPuddle);
            _ctx.Abilities.ResetCooldowns();

            yield return new WaitForFixedUpdate();

            var visual = GameObject.Find("MudPuddle");
            Assert.IsNotNull(visual, "MudPuddle's cooldown-zero cast must spawn a visible zone.");
            Assert.IsTrue(visual.activeInHierarchy);
            Assert.IsNotNull(visual.transform.Find("Fill")?.GetComponent<SpriteRenderer>());
            Assert.IsNotNull(visual.transform.Find("Outline")?.GetComponent<SpriteRenderer>());

            Assert.IsTrue(_ctx.Abilities.TryGetRuntimeState(AbilityId.MudPuddle, out var runtime));
            Assert.AreEqual(1, runtime.ActiveEffectCount, "the instance-cap counter must reflect the one active puddle.");

            // Explicit-release path: ClearMudPuddles frees every tracked puddle visual on reset.
            _ctx.Abilities.ResetFromState(_ctx.State);

            Assert.IsNull(GameObject.Find("MudPuddle"),
                "a released zone must be deactivated (returned to its pool), not left active.");
        }

        // ==================== 4: PicnicPatch (CreateCircleZoneVisual, shared with MudPuddle) ====================

        [UnityTest]
        public IEnumerator PicnicPatch_Cast_SpawnsZoneVisual_AndReleasesOnRoundReset()
        {
            GrantTier(AbilityId.PicnicPatch);

            // PicnicPatch has no cooldown gate (only a relocate timer starting well above zero), so it
            // places its patch on the very first tick after ResetFromState — no ResetCooldowns needed.
            yield return new WaitForFixedUpdate();

            var visual = GameObject.Find("PicnicPatch");
            Assert.IsNotNull(visual, "PicnicPatch must place its patch on its first tick.");
            Assert.IsTrue(visual.activeInHierarchy);
            Assert.IsNotNull(visual.transform.Find("Fill")?.GetComponent<SpriteRenderer>());
            Assert.IsNotNull(visual.transform.Find("Outline")?.GetComponent<SpriteRenderer>());

            // Explicit-release path: ClearPicnicPatch frees the tracked patch visual on reset.
            _ctx.Abilities.ResetFromState(_ctx.State);

            Assert.IsNull(GameObject.Find("PicnicPatch"),
                "a released zone must be deactivated (returned to its pool), not left active.");
        }

        // ==================== 5: HerdRoar (AddCircleEffect, shared with BubbleGuard break-pop) ====================

        [UnityTest]
        public IEnumerator HerdRoar_Cast_SpawnsRingVisual_AndSelfReleasesAfterLifetime()
        {
            GrantTier(AbilityId.HerdRoar);
            _ctx.Abilities.ResetCooldowns();

            yield return new WaitForFixedUpdate();

            var visual = GameObject.Find("HerdRoarRing");
            Assert.IsNotNull(visual, "HerdRoar's cooldown-zero cast must spawn a visible ring.");
            Assert.IsTrue(visual.activeInHierarchy);
            Assert.IsNotNull(visual.transform.Find("Fill")?.GetComponent<SpriteRenderer>());
            Assert.IsNotNull(visual.transform.Find("Outline")?.GetComponent<SpriteRenderer>());
            Assert.IsNotNull(visual.GetComponentInChildren<AbilityPulseAnimator>(),
                "HerdRoar's ring must carry the pulse animator per the user decision to enable animation.");

            yield return new WaitForSeconds(0.5f);

            Assert.IsNull(GameObject.Find("HerdRoarRing"),
                "the ring must self-release back to its pool once its lifetime elapses.");
        }

        // ==================== 6: BubbleGuard break-pop (AddCircleEffect, shared with HerdRoar) ====================

        [UnityTest]
        public IEnumerator BubbleGuard_BreakPop_SpawnsRingVisual_AndSelfReleasesAfterLifetime()
        {
            GrantTier(AbilityId.BubbleGuard, tiers: 5); // tier 5 unlocks the break-pop (EmitBubbleGuardBreakPop).
            // ResetFromState (unlike the real mid-round OnAbilityTierChanged path) doesn't itself poke
            // the shield visual — refresh it explicitly through the same public delegate the wiring
            // tests use, so the BubbleGuard shield-bubble display can be asserted below.
            _ctx.Abilities.EffectContext.RefreshShieldVisual();

            Assert.IsTrue(_ctx.Abilities.HasBubbleGuardCharges);
            Assert.AreEqual(3, _ctx.Abilities.BubbleGuardChargeCount, "tier 5 grants 3 shield charges.");
            Assert.IsTrue(_controller.PlayerHerd.ShieldVisualActive, "granting BubbleGuard must show the shield visual.");

            // Drain every charge; the LAST consumption (0 remaining) triggers the tier-5 break-pop.
            Assert.IsTrue(_ctx.Abilities.TryConsumeBubbleGuardCharge());
            Assert.IsTrue(_ctx.Abilities.TryConsumeBubbleGuardCharge());
            Assert.IsTrue(_ctx.Abilities.TryConsumeBubbleGuardCharge());
            Assert.AreEqual(0, _ctx.Abilities.BubbleGuardChargeCount);

            var visual = GameObject.Find("BubbleGuardBreakPop");
            Assert.IsNotNull(visual, "draining the last BubbleGuard charge at tier 5 must spawn the break-pop ring.");
            Assert.IsTrue(visual.activeInHierarchy);

            yield return new WaitForSeconds(0.4f);

            Assert.IsNull(GameObject.Find("BubbleGuardBreakPop"),
                "the break-pop ring must self-release back to its pool once its lifetime elapses.");
        }
    }
}
