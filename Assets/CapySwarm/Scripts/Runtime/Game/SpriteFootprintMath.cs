using System.Collections.Generic;
using UnityEngine;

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
