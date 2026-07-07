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
}
