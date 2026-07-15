using System;

namespace CapySwarm.Game
{
    /// <summary>
    /// Seam over the process command-line arguments, so DemoMode's flag parsing can be tested
    /// with injected arrays instead of the real process args. Mirrors the DemoRng/CapyTestLog
    /// lazy-delegate pattern.
    /// </summary>
    public interface IArgsProvider
    {
        string[] GetArgs();
    }

    public sealed class EnvironmentArgsProvider : IArgsProvider
    {
        public string[] GetArgs() => Environment.GetCommandLineArgs();
    }

    /// <summary>
    /// Test-harness provider for <c>CAPY_DEMO_ARGS</c>. The env-var value is split on single
    /// spaces only; quoted strings and escapes are intentionally unsupported, so flag values such
    /// as report paths must not contain spaces.
    /// </summary>
    public sealed class CapyDemoArgsProvider : IArgsProvider
    {
        public const string EnvironmentVariableName = "CAPY_DEMO_ARGS";

        private readonly Func<string> _getValue;

        public CapyDemoArgsProvider()
            : this(() => Environment.GetEnvironmentVariable(EnvironmentVariableName))
        {
        }

        public CapyDemoArgsProvider(Func<string> getValue)
        {
            _getValue = getValue ?? throw new ArgumentNullException(nameof(getValue));
        }

        public string[] GetArgs()
        {
            string value = _getValue();
            if (string.IsNullOrWhiteSpace(value))
                return Array.Empty<string>();

            return value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
