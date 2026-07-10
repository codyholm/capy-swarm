using UnityEngine;

namespace CapySwarm.UI
{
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
        /// per-edge inset pixel amounts relative to the full screen.</summary>
        public static Insets ComputeInsets(Rect safeArea, float screenWidth, float screenHeight)
        {
            float left = Mathf.Max(0f, safeArea.xMin);
            float right = Mathf.Max(0f, screenWidth - safeArea.xMax);
            float bottom = Mathf.Max(0f, safeArea.yMin);
            float top = Mathf.Max(0f, screenHeight - safeArea.yMax);
            return new Insets { Left = left, Right = right, Top = top, Bottom = bottom };
        }

        /// <summary>Adds <paramref name="insets"/> on top of whatever padding the RectTransform
        /// already had (<paramref name="baseOffsetMin"/>/<paramref name="baseOffsetMax"/>, captured
        /// once before any safe-area adjustment) rather than replacing it — so a panel authored with
        /// its own margin keeps that margin AND gets the notch/home-indicator inset added, instead of
        /// the inset silently overwriting hand-authored spacing.</summary>
        public static (Vector2 offsetMin, Vector2 offsetMax) ApplyInsets(Vector2 baseOffsetMin, Vector2 baseOffsetMax, Insets insets)
        {
            Vector2 offsetMin = baseOffsetMin + new Vector2(insets.Left, insets.Bottom);
            Vector2 offsetMax = baseOffsetMax - new Vector2(insets.Right, insets.Top);
            return (offsetMin, offsetMax);
        }
    }
}
