using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Measures the largest on-screen footprint (in pixels) across a set of sprites.
///
/// walked a <c>SpriteFrames</c> animation resource and read each frame texture's width/height.
/// The Unity equivalent takes the already-resolved <c>UnityEngine.Sprite</c> frames and reads
/// <c>Sprite.rect</c> (the sprite's pixel rectangle in its atlas). Same intent: the max of
/// (width, height) over every frame, used to derive formation spacing.
/// </summary>
public static class SpriteFootprintMath
{
    public static float MeasureMaxFootprintPx(IEnumerable<Sprite> sprites)
    {
        if (sprites == null)
            return 0f;

        float maxDim = 0f;

        foreach (var sprite in sprites)
        {
            if (sprite == null)
                continue;

            Rect rect = sprite.rect;
            float w = rect.width;
            float h = rect.height;
            if (w <= 0f || h <= 0f)
                continue;

            float dim = Mathf.Max(w, h);
            if (dim > maxDim)
                maxDim = dim;
        }

        return maxDim;
    }

    /// <summary>
    /// Tallest frame canvas (in pixels) across a set of sprites. Used to recenter bottom-pivoted
    /// character bodies on the sim position — see <c>HerdView.MeasureAndApplyFootprints</c>.
    /// </summary>
    public static float MeasureMaxHeightPx(IEnumerable<Sprite> sprites)
    {
        if (sprites == null)
            return 0f;

        float maxHeight = 0f;

        foreach (var sprite in sprites)
        {
            if (sprite == null)
                continue;

            float h = sprite.rect.height;
            if (h > maxHeight)
                maxHeight = h;
        }

        return maxHeight;
    }
}
