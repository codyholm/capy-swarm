namespace CapySwarm.Types
{
    /// <summary>
    /// Public marker type for the CapySwarm.Core assembly. RngAuditTests reflects
    /// over this type's assembly to anchor its IL scan of Core alongside Runtime's,
    /// so a stray System.Random/UnityEngine.Random in Core can't evade the audit.
    /// </summary>
    public class RuntimeMarker
    {
    }
}
