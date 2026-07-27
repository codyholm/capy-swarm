namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// <see cref="BottomNavBar"/>: 3-tab active/inactive styling (background panel AND label font
    /// color), the <see cref="BottomNavBar.TabSelected"/> event, and
    /// <see cref="BottomNavBar.SetActiveTab"/>'s "external override" API — the bar self-wires its
    /// own active-tab styling in C#, so SetActiveTab is how a screen overrides it.
    /// </summary>
    [TestSuite]
    public class BottomNavBarTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        private (BottomNavBar navBar, Button home, Button skins, Button settings,
            GlowPanel homePanel, GlowPanel skinsPanel, GlowPanel settingsPanel,
            TextMeshProUGUI homeLabel, TextMeshProUGUI skinsLabel, TextMeshProUGUI settingsLabel) BuildNavBar()
        {
            _go = new GameObject("BottomNavBar");
            var (homeButton, homePanel, homeLabel) = CreateTab(_go.transform, "HomeTab");
            var (skinsButton, skinsPanel, skinsLabel) = CreateTab(_go.transform, "SkinsTab");
            var (settingsButton, settingsPanel, settingsLabel) = CreateTab(_go.transform, "SettingsTab");

            var navBar = _go.AddComponent<BottomNavBar>();
            var so = new SerializedObject(navBar);
            so.FindProperty("_homeButton").objectReferenceValue = homeButton;
            so.FindProperty("_skinsButton").objectReferenceValue = skinsButton;
            so.FindProperty("_settingsButton").objectReferenceValue = settingsButton;
            so.FindProperty("_homePanel").objectReferenceValue = homePanel;
            so.FindProperty("_skinsPanel").objectReferenceValue = skinsPanel;
            so.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            so.FindProperty("_homeLabel").objectReferenceValue = homeLabel;
            so.FindProperty("_skinsLabel").objectReferenceValue = skinsLabel;
            so.FindProperty("_settingsLabel").objectReferenceValue = settingsLabel;
            so.ApplyModifiedPropertiesWithoutUndo();

            // BottomNavBar wires its button listeners in Awake(); EditMode's headless batch runner
            // does not reliably invoke Awake for a freshly AddComponent'd MonoBehaviour (same caveat
            // GlobalStateTests/CreateGlobalState's doc calls out) — invoke it directly via reflection
            // rather than depending on that timing.
            typeof(BottomNavBar).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(navBar, null);

            return (navBar, homeButton, skinsButton, settingsButton, homePanel, skinsPanel, settingsPanel, homeLabel, skinsLabel, settingsLabel);
        }

        private static (Button, GlowPanel, TextMeshProUGUI) CreateTab(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(parent, false);
            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            return (button, panel, label);
        }

        [TestCase]
        public void SetActiveTab_StylesOnlyTheActiveTabWithBottomNavStyle_OthersGetNone()
        {
            var (navBar, _, _, _, homePanel, skinsPanel, settingsPanel, _, _, _) = BuildNavBar();
            var bottomNavStyle = StyleFactory.BottomNav();

            navBar.SetActiveTab(BottomNavBar.SkinsTabIndex);

            AssertBool(homePanel.CurrentStyle.Equals(GlowStyle.None)).IsTrue();
            AssertBool(skinsPanel.CurrentStyle.Equals(bottomNavStyle)).IsTrue();
            AssertBool(settingsPanel.CurrentStyle.Equals(GlowStyle.None)).IsTrue();
        }

        [TestCase]
        public void SetActiveTab_ColorsOnlyTheActiveLabelCyan_OthersGetInactiveWhite()
        {
            var (navBar, _, _, _, _, _, _, homeLabel, skinsLabel, settingsLabel) = BuildNavBar();
            var activeColor = new Color(0f, 0.83f, 0.83f, 1f);
            var inactiveColor = new Color(1f, 1f, 1f, 0.75f);

            navBar.SetActiveTab(BottomNavBar.SettingsTabIndex);

            AssertColorApprox(homeLabel.color, inactiveColor);
            AssertColorApprox(skinsLabel.color, inactiveColor);
            AssertColorApprox(settingsLabel.color, activeColor);
        }

        private static void AssertColorApprox(Color actual, Color expected)
        {
            const float tol = 0.01f;
            AssertFloat(actual.r).IsBetween(expected.r - tol, expected.r + tol);
            AssertFloat(actual.g).IsBetween(expected.g - tol, expected.g + tol);
            AssertFloat(actual.b).IsBetween(expected.b - tol, expected.b + tol);
            AssertFloat(actual.a).IsBetween(expected.a - tol, expected.a + tol);
        }

        [TestCase]
        public void ButtonClick_FiresTabSelected_WithCorrectIndex_AndUpdatesActiveTabIndex()
        {
            var (navBar, homeButton, skinsButton, settingsButton, _, _, _, _, _, _) = BuildNavBar();

            var fired = new List<int>();
            navBar.TabSelected += index => fired.Add(index);

            homeButton.onClick.Invoke();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.HomeTabIndex);

            skinsButton.onClick.Invoke();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.SkinsTabIndex);

            settingsButton.onClick.Invoke();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.SettingsTabIndex);

            AssertInt(fired.Count).IsEqual(3);
            AssertInt(fired[0]).IsEqual(BottomNavBar.HomeTabIndex);
            AssertInt(fired[1]).IsEqual(BottomNavBar.SkinsTabIndex);
            AssertInt(fired[2]).IsEqual(BottomNavBar.SettingsTabIndex);
        }

        [TestCase]
        public void SetActiveTab_DoesNotFireTabSelected()
        {
            var (navBar, _, _, _, _, _, _, _, _, _) = BuildNavBar();

            int fireCount = 0;
            navBar.TabSelected += _ => fireCount++;

            navBar.SetActiveTab(BottomNavBar.SettingsTabIndex);

            AssertInt(fireCount).IsEqual(0);
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.SettingsTabIndex);
        }

        [TestCase]
        public void TabIndexConstants_MatchHomeSkinsSettingsOrder()
        {
            AssertInt(BottomNavBar.HomeTabIndex).IsEqual(0);
            AssertInt(BottomNavBar.SkinsTabIndex).IsEqual(1);
            AssertInt(BottomNavBar.SettingsTabIndex).IsEqual(2);
        }
    }
}
