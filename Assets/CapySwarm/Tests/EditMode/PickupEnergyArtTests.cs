namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using UnityEditor;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    // Proves the Energy pickup's baked art actually resolves, and
    // that PickupAssetBuilder's in-place overwrite really preserved energy.png's GUID/.meta: a
    // re-GUIDed energy.png would dangle the Energy prefab's Icon.sprite reference and fail the second
    // test here even though the PNG bytes on disk look fine.
    [TestSuite]
    public class PickupEnergyArtTests
    {
        private const string EnergyIconPath = "Assets/CapySwarm/Content/Art/Pickups/energy.png";
        private const string EnergyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Energy.prefab";

        [TestCase]
        public void EnergyIcon_ResolvesToSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnergyIconPath);
            // UnityEngine.Object's implicit bool conversion steals AssertThat(object) overload
            // resolution — AssertBool(x != null) is the established workaround (EmojiTextUtilTests).
            AssertBool(sprite != null).IsTrue();
        }

        [TestCase]
        public void EnergyPrefab_IconReferencesEnergySprite()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnergyPrefabPath);
            AssertBool(prefab != null).IsTrue();

            var pickup = prefab.GetComponent<Pickup>();
            AssertBool(pickup != null).IsTrue();

            Sprite sprite = pickup.Icon.sprite;
            AssertBool(sprite != null).IsTrue();
            AssertString(AssetDatabase.GetAssetPath(sprite)).IsEqual(EnergyIconPath);
        }
    }
}
