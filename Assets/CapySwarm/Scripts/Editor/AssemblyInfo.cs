using System.Runtime.CompilerServices;

// Build-tooling helpers are `internal` to the editor assembly -- a build-time-only concern that
// gameplay never references. EditMode tests still need to exercise the authored editor contract, so
// grant them visibility rather than widening those helpers to `public`, mirroring the Core/Runtime
// "internal to production, exposed for testing only" grants.
[assembly: InternalsVisibleTo("CapySwarm.Tests.EditMode")]
