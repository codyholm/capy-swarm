using UnityEngine;

namespace CapySwarm.Rendering
{
    public readonly struct ResponsiveZoomResult
    {
        public readonly float Zoom;

        public readonly float VisibleHeight;

        public ResponsiveZoomResult(float zoom, float visibleHeight)
        {
            Zoom = zoom;
            VisibleHeight = visibleHeight;
        }
    }

    public static class ResponsiveZoomMath
    {
        public const float DesignWidth = 1080f;
        public const float DesignHeight = 1920f;
        public const float MinZoom = 0.90f;
        public const float MaxZoom = 1.35f;

        public const float ReferenceOrthographicSize = 7.5f;

        public static ResponsiveZoomResult Compute(float screenWidth, float screenHeight)
        {
            float w = Mathf.Max(1f, screenWidth);
            float h = Mathf.Max(1f, screenHeight);

            // "expand": pin whichever axis is more constrained to the design size EXACTLY, then derive
            // the other (expanded) axis with a single multiply-divide. Deliberately NOT computed as
            // "scale = min(w/DesignWidth, h/DesignHeight); visible = w/scale, h/scale" -- that
            // scale-then-invert round trip can miss the constrained axis's exact design value by a
            // sub-float-epsilon amount (two independent roundings instead of one), which then survives
            // Mathf.Floor as an off-by-one on exactly the "coincidence regime" devices this is supposed
            // to leave unchanged. Cross-multiplying (w*DesignHeight vs h*DesignWidth) picks the same
            // branch as scale comparison without introducing a division at all.
            float visibleWidth;
            float visibleHeight;
            if (w * DesignHeight <= h * DesignWidth)
            {
                // width-constrained: width pins to the design size exactly; height expands.
                visibleWidth = DesignWidth;
                visibleHeight = h * DesignWidth / w;
            }
            else
            {
                // height-constrained: height pins to the design size exactly; width expands.
                visibleWidth = w * DesignHeight / h;
                visibleHeight = DesignHeight;
            }

            visibleWidth = Mathf.Floor(visibleWidth);
            visibleHeight = Mathf.Floor(visibleHeight);

            float minDim = Mathf.Min(visibleWidth, visibleHeight);
            float zoom = Mathf.Clamp(minDim / DesignWidth, MinZoom, MaxZoom);

            return new ResponsiveZoomResult(zoom, visibleHeight);
        }
    }
}
