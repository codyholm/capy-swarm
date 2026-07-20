using UnityEngine;

namespace CapySwarm.UI
{
    /// <summary>
    /// Pure math half of <see cref="SafeAreaFitter"/>, separated so inset conversion is EditMode-testable
    /// without live Screen or RectTransform state. Insets are applied relative to captured base offsets
    /// so panels preserve their authored margins.
    /// </summary>
    public static class SafeAreaMath
    {
        public struct Insets
        {
            public float Left;
            public float Right;
            public float Top;
            public float Bottom;
        }

        /// <summary>Converts Unity's <see cref="Screen.safeArea"/> (bottom-left origin, Y up) into
        /// per-edge canvas-local insets relative to the full screen.</summary>
        public static Insets ComputeInsets(Rect safeArea, float screenWidth, float screenHeight, float canvasScaleFactor)
        {
            float inverseCanvasScaleFactor = 1f / canvasScaleFactor;
            float left = Mathf.Max(0f, safeArea.xMin) * inverseCanvasScaleFactor;
            float right = Mathf.Max(0f, screenWidth - safeArea.xMax) * inverseCanvasScaleFactor;
            float bottom = Mathf.Max(0f, safeArea.yMin) * inverseCanvasScaleFactor;
            float top = Mathf.Max(0f, screenHeight - safeArea.yMax) * inverseCanvasScaleFactor;
            return new Insets { Left = left, Right = right, Top = top, Bottom = bottom };
        }

        /// <summary>Adds <paramref name="insets"/> on top of whatever padding the RectTransform
        /// already had (<paramref name="baseOffsetMin"/>/<paramref name="baseOffsetMax"/>, captured
        /// once before any safe-area adjustment) rather than replacing it, preserving both authored
        /// margins and safe-area spacing.</summary>
        public static (Vector2 offsetMin, Vector2 offsetMax) ApplyInsets(Vector2 baseOffsetMin, Vector2 baseOffsetMax, Insets insets)
        {
            Vector2 offsetMin = baseOffsetMin + new Vector2(insets.Left, insets.Bottom);
            Vector2 offsetMax = baseOffsetMax - new Vector2(insets.Right, insets.Top);
            return (offsetMin, offsetMax);
        }
    }
}
