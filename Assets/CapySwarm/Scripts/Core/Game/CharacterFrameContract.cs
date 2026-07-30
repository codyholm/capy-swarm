namespace CapySwarm.Game
{
    /// <summary>
    /// Shared character-frame geometry. Player frames use a fixed canvas with a grounded bottom
    /// margin; enemy frames use the union of each direction's opaque bounds expanded by the same
    /// margin on every side. Keeping the margin here prevents import validation and runtime
    /// feet/shadow placement from drifting apart.
    /// </summary>
    public static class CharacterFrameContract
    {
        public const int MarginPx = 2;
        public const int PlayerCanvasSizePx = 64;
        public const int PlayerOpaqueBottomExclusivePx = PlayerCanvasSizePx - MarginPx;
        public const int PlayerGroundRowPx = PlayerOpaqueBottomExclusivePx - 1;
    }
}
