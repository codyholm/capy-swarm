using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CapySwarm.Game.Abilities;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Synchronous Thunder Lash visual-context coverage. The test uses the real pooled objects and
    /// committed material asset without loading a scene or advancing runtime frames.
    /// </summary>
    [TestFixture]
    public sealed class AbilityVisualContextTests
    {
        private const string AbilityLineMaterialPath = "Assets/CapySwarm/Content/Art/Materials/AbilityLine.mat";

        [Test]
        public void ThunderLash_VisualContexts_TransitionCachedTemplateAndPooledBoltMaterials()
        {
            var committedMaterial = AssetDatabase.LoadAssetAtPath<Material>(AbilityLineMaterialPath);
            Assert.IsNotNull(committedMaterial, "the committed line material asset must exist.");

            var templateField = typeof(AbilitySystem).GetField("_thunderLashTemplate",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(templateField, "AbilitySystem must retain its cached Thunder Lash template.");

            var originalTemplate = templateField.GetValue(null) as GameObject;
            templateField.SetValue(null, null);

            var poolRoot = new GameObject("ThunderLashMaterialTestPool");
            var pool = new AbilityEffectPool();
            pool.SetContainer(poolRoot.transform);

            try
            {
                var unwiredSystem = new AbilitySystem(CreateThunderLashVisualContext(pool, null));
                AddThunderLashVisual(unwiredSystem);

                Assert.AreEqual(1, pool.Active.Count, "the visual-capable null-material context must still spawn a bolt safely.");
                var pooledBolt = pool.Active[0];
                pooledBolt.GetComponent<AbilityEffectLifetime>().ReleaseNow();

                var wiredSystem = new AbilitySystem(CreateThunderLashVisualContext(pool, committedMaterial));
                AddThunderLashVisual(wiredSystem);

                Assert.AreEqual(1, pool.Active.Count);
                var cachedTemplate = templateField.GetValue(null) as GameObject;
                Assert.IsNotNull(cachedTemplate, "Thunder Lash must retain its cached template.");
                var cachedLine = cachedTemplate.GetComponentInChildren<LineRenderer>(true);
                Assert.IsNotNull(cachedLine, "the cached Thunder Lash template must carry a LineRenderer.");
                Assert.IsTrue(ReferenceEquals(cachedLine.sharedMaterial, committedMaterial),
                    "the cached template must be rebound before later bolts are cloned.");
                var reboundBolt = pool.Active[0];
                Assert.AreSame(pooledBolt, reboundBolt,
                    "the correctly wired cast must exercise the bolt instance pooled by the null-material context.");
                var line = reboundBolt.GetComponentInChildren<LineRenderer>();
                Assert.IsNotNull(line, "Thunder Lash must carry a LineRenderer.");
                Assert.IsTrue(ReferenceEquals(line.sharedMaterial, committedMaterial),
                    "a correctly wired Thunder Lash cast must bind the exact committed shared material.");

                reboundBolt.GetComponent<AbilityEffectLifetime>().ReleaseNow();

                var nullAfterWiredSystem = new AbilitySystem(CreateThunderLashVisualContext(pool, null));
                AddThunderLashVisual(nullAfterWiredSystem);

                Assert.AreEqual(1, pool.Active.Count);
                var clearedBolt = pool.Active[0];
                Assert.AreSame(pooledBolt, clearedBolt,
                    "the null-material cast must exercise the bolt instance previously bound to the committed material.");
                Assert.IsNull(cachedLine.sharedMaterial,
                    "the cached template must clear its material when the current context has none.");
                var clearedLine = clearedBolt.GetComponentInChildren<LineRenderer>();
                Assert.IsNotNull(clearedLine, "Thunder Lash must carry a LineRenderer.");
                Assert.IsNull(clearedLine.sharedMaterial,
                    "a null-material context must clear a material retained by a pooled bolt.");
            }
            finally
            {
                var testTemplate = templateField.GetValue(null) as GameObject;
                if (testTemplate != null)
                    Object.DestroyImmediate(testTemplate);
                templateField.SetValue(null, originalTemplate);
                Object.DestroyImmediate(poolRoot);
            }
        }

        private static AbilityEffectContext CreateThunderLashVisualContext(AbilityEffectPool pool, Material abilityLineMaterial)
        {
            return new AbilityEffectContext(
                rng: new System.Random(1),
                getPlayerLeaderPosition: () => Vector2.zero,
                getPlayerDirection: () => Vector2.down,
                getPlayerHerdSize: () => 1,
                getBotSnapshots: () => System.Array.Empty<AbilityBotSnapshot>(),
                copyBotSegmentPositions: (_, results) => results.Clear(),
                getCurrentBattleScore: () => 0,
                addEffectNode: _ => { },
                spawnPopup: (_, _, _) => { },
                applyPlayerFoodTick: (_, _) => { },
                damageBotHerd: (_, _, _, _) => false,
                nudgeBotHerd: (_, _) => { },
                grantTimedShield: _ => { },
                refreshShieldVisual: () => { },
                createVisualEffectNodes: true,
                acquireEffectVisual: (template, _, lifetimeSeconds) =>
                {
                    var instance = pool.Acquire(template, Vector3.zero, Quaternion.identity);
                    instance.GetComponent<AbilityEffectLifetime>().Begin(pool, lifetimeSeconds);
                    return instance;
                },
                abilityLineMaterial: abilityLineMaterial);
        }

        private static void AddThunderLashVisual(AbilitySystem abilitySystem)
        {
            var method = typeof(AbilitySystem).GetMethod("AddThunderLashEffect",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, "AbilitySystem must retain its Thunder Lash visual path.");
            method.Invoke(abilitySystem, new object[] { Vector2.zero, Vector2.down, 100f, 10f, 0 });
        }
    }
}
