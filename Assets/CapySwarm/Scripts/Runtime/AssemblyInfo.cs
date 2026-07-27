using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("CapySwarm.Tests.EditMode")]
// GlobalStatePlayModeTests needs SavePathProvider.SetOverrideDirectoryForTests/
// ResetForTests and GlobalState.ResetForTests (both `internal` test seams) from the PlayMode
// assembly too, not just EditMode.
[assembly: InternalsVisibleTo("CapySwarm.Tests.PlayMode")]
