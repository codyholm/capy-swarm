using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("CapySwarm.Tests.EditMode")]
// ResetForTests and GlobalState.ResetForTests (both `internal` test seams) from the PlayMode
[assembly: InternalsVisibleTo("CapySwarm.Tests.PlayMode")]
