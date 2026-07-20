namespace CapySwarm.Game
{
    /// <summary>
    /// The character frame import contract: every direction's canvas equals the union of that
    /// direction's opaque-art bounding boxes, expanded by this margin on all four sides (enforced by
    /// devtools/art/normalize_character_frames.py + CharacterImportValidatorTests). Single source for
    /// the value so the validator and the runtime feet/shadow derivation (HerdView) can never drift
    /// apart.
    /// </summary>
    public static class CharacterFrameContract
    {
        public const int MarginPx = 2;
    }
}
