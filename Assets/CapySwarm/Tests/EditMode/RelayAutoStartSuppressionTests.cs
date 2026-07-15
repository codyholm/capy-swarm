namespace CapySwarm.Tests
{
    using System;
    using System.Reflection;
    using CapySwarm.Testing;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Guards CapySwarm.Editor.TestEnvironment.RelayAutoStartSuppressor, which stops the
    /// com.unity.ai.assistant relay from auto-starting in batchmode so its Error-severity connection
    /// logs stop failing whichever unrelated test's LogScope happens to be open.
    ///
    /// Two jobs. It asserts the mechanism actually engaged on this run, which is what makes a
    /// relay-free gate log attributable rather than lucky. And it asserts the reflected symbols still
    /// bind, so the day a package update moves them a named test goes red instead of the relay
    /// quietly resuming and the flakiness returning months later with the diagnosis lost.
    /// </summary>
    [TestSuite]
    public sealed class RelayAutoStartSuppressionTests
    {
        private const string AssistantPackageName = "com.unity.ai.assistant";
        private const string RelayServiceTypeName = "Unity.Relay.Editor.RelayService, Unity.AI.Assistant.Editor";
        private const string SuppressorPath = "Assets/CapySwarm/Scripts/Editor/TestEnvironment/RelayAutoStartSuppressor.cs";

        private const string InteractiveIgnoreReason =
            "Suppression is batchmode-only by design: the package's MCP service waits for the relay at " +
            "every editor load without starting it, so suppressing interactively would leave the " +
            "editor's registered MCP tooling uninitialized.";

        [TestCase]
        public void ReflectedRelaySymbols_StillBind()
        {
            var relayServiceType = ResolveRelayServiceType();

            var suppressMethod = relayServiceType.GetMethod(
                "SuppressAutoStart",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            AssertBinds(suppressMethod, "RelayService.SuppressAutoStart() (public static, no parameters)");

            var suppressedField = relayServiceType.GetField(
                "s_AutoStartSuppressed",
                BindingFlags.NonPublic | BindingFlags.Static);
            AssertBinds(suppressedField, "RelayService.s_AutoStartSuppressed (non-public static field)");

            var instanceProperty = relayServiceType.GetProperty(
                "Instance",
                BindingFlags.Public | BindingFlags.Static);
            AssertBinds(instanceProperty, "RelayService.Instance (public static property)");

            var stateProperty = instanceProperty.PropertyType.GetProperty(
                "State",
                BindingFlags.Public | BindingFlags.Instance);
            AssertBinds(stateProperty, "RelayService.State (public instance property)");

            var statusProperty = stateProperty.PropertyType.GetProperty(
                "Status",
                BindingFlags.Public | BindingFlags.Instance);
            AssertBinds(statusProperty, "RelayService.State.Status (public instance property)");
        }

        [TestCase]
        public void SuppressionFlag_IsSetInBatchmode()
        {
            if (!Application.isBatchMode)
            {
                NUnit.Framework.Assert.Ignore(InteractiveIgnoreReason);
            }

            var relayServiceType = ResolveRelayServiceType();
            var suppressedField = relayServiceType.GetField(
                "s_AutoStartSuppressed",
                BindingFlags.NonPublic | BindingFlags.Static);
            AssertBinds(suppressedField, "RelayService.s_AutoStartSuppressed (non-public static field)");

            AssertBool((bool)suppressedField.GetValue(null)).IsTrue();
        }

        [TestCase]
        public void RelayStatus_IsNotStartedInBatchmode()
        {
            if (!Application.isBatchMode)
            {
                NUnit.Framework.Assert.Ignore(InteractiveIgnoreReason);
            }

            var relayServiceType = ResolveRelayServiceType();

            // Deliberately not asserting that the s_Instance field is null: two other package
            // [InitializeOnLoadMethod]s construct the singleton at every domain load whether or not
            // auto-start was suppressed, so nullity would fail spuriously. Status is the real signal,
            // and reading Instance here is harmless for the same reason those initializers are — the
            // constructor only reads EditorPrefs and leaves the status at NotStarted; the subprocess
            // starts from Initialize()/StartAsync(), which suppression is what prevents.
            var instance = relayServiceType
                .GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
                .GetValue(null);
            var state = instance.GetType()
                .GetProperty("State", BindingFlags.Public | BindingFlags.Instance)
                .GetValue(instance);
            var status = state.GetType()
                .GetProperty("Status", BindingFlags.Public | BindingFlags.Instance)
                .GetValue(state);

            // Compared as text so the test does not need the package's internal RelayStatus enum type.
            AssertString(status.ToString()).IsEqual("NotStarted");
        }

        /// <summary>
        /// The package being absent is legitimate — it may be removed — and there is then nothing to
        /// suppress, so that case ignores. "Package installed but the type will not resolve" is the
        /// opposite case and must be loud: it is exactly the drift this fixture exists to catch, and
        /// treating it as absence would let suppression silently stop working while the gate stayed
        /// green. Presence is therefore established independently of the type name, so that a
        /// namespace, type-name, or containing-assembly change is not mistaken for an uninstall.
        /// </summary>
        private static Type ResolveRelayServiceType()
        {
            if (UnityEditor.PackageManager.PackageInfo.FindForPackageName(AssistantPackageName) == null)
            {
                NUnit.Framework.Assert.Ignore(
                    $"{AssistantPackageName} is not installed; there is no relay to suppress.");
            }

            var relayServiceType = Type.GetType(RelayServiceTypeName, throwOnError: false);
            AssertBinds(
                relayServiceType,
                $"The type \"{RelayServiceTypeName}\" ({AssistantPackageName} is installed, so a namespace, " +
                "type-name, or containing-assembly change is the cause, not an uninstall)");

            return relayServiceType;
        }

        private static void AssertBinds(object member, string description)
        {
            NUnit.Framework.Assert.IsNotNull(
                member,
                $"{description} no longer binds. The installed {AssistantPackageName} version moved or " +
                $"renamed the symbol; update {SuppressorPath} and this test together against " +
                $"Library/PackageCache/{AssistantPackageName}@*/Editor/Assistant/Relay/RelayService.cs.");
        }
    }
}
