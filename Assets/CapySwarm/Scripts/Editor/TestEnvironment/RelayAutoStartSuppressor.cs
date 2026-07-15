using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.TestEnvironment
{
    /// <summary>
    /// Stops the com.unity.ai.assistant package from auto-starting its relay subprocess in batchmode
    /// editor processes.
    ///
    /// The relay opens a WebSocket at editor load and traces its connection state through
    /// Unity.AI.Tracing at Error severity ("connection.state_change ... newState=Failed"). Unity's
    /// test framework records any Error-severity log into the LogScope of whichever test happens to
    /// be running and fails that test at teardown unless the message was declared with
    /// LogAssert.Expect. The relay and our tests are unrelated, so the victim is arbitrary and the
    /// gate's pass/fail signal stops meaning anything. The package publishes SuppressAutoStart() for
    /// exactly this case; auto-start is skipped and the relay still lazy-initializes on genuine use.
    ///
    /// This goes through reflection because the declaring type is internal in
    /// Unity.AI.Assistant.Editor, which is autoReferenced: false and shares internals only inside its
    /// own package family — a direct call cannot compile. Do not "clean this up" into one.
    ///
    /// This is batchmode-only on purpose. The package's McpInitializer waits for the relay at every
    /// editor load without ever starting it, so suppressing in an interactive editor would leave the
    /// Assistant's MCP service — and the Unity MCP tooling registered against this editor —
    /// uninitialized until something else started the relay. The interactive editor and the gate
    /// therefore differ in this one named respect.
    /// </summary>
    internal static class RelayAutoStartSuppressor
    {
        private const string RelayServiceTypeName = "Unity.Relay.Editor.RelayService, Unity.AI.Assistant.Editor";
        private const string SuppressMethodName = "SuppressAutoStart";
        private const string BindingFailureConsequence =
            "the relay will auto-start and its connection failures can fail unrelated tests";

        [InitializeOnLoadMethod]
        private static void SuppressRelayAutoStart()
        {
            if (!Application.isBatchMode)
            {
                return;
            }

            // Absent package is legitimate (it may be removed); absent symbol is not.
            var relayServiceType = Type.GetType(RelayServiceTypeName, throwOnError: false);
            if (relayServiceType == null)
            {
                return;
            }

            var suppressMethod = relayServiceType.GetMethod(
                SuppressMethodName,
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);

            if (suppressMethod == null)
            {
                Debug.LogWarning(
                    $"{nameof(RelayAutoStartSuppressor)}: could not bind {RelayServiceTypeName} method " +
                    $"{SuppressMethodName}(); {BindingFailureConsequence}.");
                return;
            }

            // A throwing [InitializeOnLoadMethod] surfaces as a console error and destabilises editor
            // load, and an error here would itself be the unexpected-Error class this type removes.
            try
            {
                suppressMethod.Invoke(null, null);
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"{nameof(RelayAutoStartSuppressor)}: {SuppressMethodName}() threw; " +
                    $"{BindingFailureConsequence}. {exception}");
                return;
            }

            // The package's own confirmation goes through InternalLog, which is
            // [Conditional("ASSISTANT_INTERNAL")] and compiled out here, so suppression is otherwise
            // silent. This marker is what makes a relay-free gate log attributable rather than lucky.
            Debug.Log(
                $"{nameof(RelayAutoStartSuppressor)}: suppressed AI Assistant relay auto-start for this " +
                "batchmode editor process.");
        }
    }
}
