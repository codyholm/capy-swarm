namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    // Coverage guard for the icon atlas/sprite-asset build. These do
    // not judge drawing quality (that's a visual/QA-boundary concern); they guard the load-bearing
    // contract EmojiTextUtil depends on: every EmojiIconAtlas.Entries key must resolve to a real
    // sprite in both the built TMP_SpriteAsset and the sliced atlas texture, so a rename/re-slice/
    // recipe-dispatch gap never silently regresses a key back to tofu.
    [TestSuite]
    public class EmojiSpriteAssetCoverageTests
    {
        private const string SpriteAssetPath = "Assets/CapySwarm/Content/Fonts/Generated/EmojiSpriteAsset.asset";
        private const string AtlasPath = "Assets/CapySwarm/Content/Art/UI/Icons/EmojiIconAtlas.png";

        [TestCase]
        public void BuiltSpriteAsset_ContainsEveryCatalogEntry_NoTofu()
        {
            var spriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(SpriteAssetPath);
            // UnityEngine.Object subclasses steal AssertThat(object)'s overload resolution via their
            // implicit bool conversion — AssertBool(x != null) is the workaround (see EmojiTextUtilTests).
            AssertBool(spriteAsset != null).IsTrue();

            var characterNames = new HashSet<string>(spriteAsset.spriteCharacterTable.Select(c => c.name));
            foreach (var entry in EmojiIconAtlas.Entries)
                AssertBool(characterNames.Contains(entry.SpriteName)).IsTrue();
        }

        [TestCase]
        public void BuiltAtlas_SlicesEveryCatalogEntry_ByName()
        {
            Sprite[] slicedSprites = AssetDatabase.LoadAllAssetsAtPath(AtlasPath).OfType<Sprite>().ToArray();
            var slicedNames = new HashSet<string>(slicedSprites.Select(s => s.name));
            var catalogNames = new HashSet<string>(EmojiIconAtlas.Entries.Select(e => e.SpriteName));

            foreach (var name in catalogNames)
                AssertBool(slicedNames.Contains(name)).IsTrue();

            // Distinct-count equality (not just subset) guards against re-slice/rename/geometry drift
            // that adds or drops sprites without the catalog noticing.
            AssertInt(slicedNames.Count).IsEqual(catalogNames.Count);
        }
    }
}
