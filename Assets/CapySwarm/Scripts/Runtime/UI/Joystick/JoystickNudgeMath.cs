using UnityEngine;

namespace CapySwarm.UI
{
    /// <summary>
    /// Pure presentation-only geometry (never touches input values): computes the minimal inward
    /// offset that keeps a square of half-extent <paramref name="baseHalfExtent"/>, centered at
    /// <paramref name="originCanvasLocal"/>, inside <paramref name="safeRectCanvasLocal"/>. Zero on
    /// both axes when the square is already inside. Used once, on Dynamic-mode acquisition, to
    /// offset <c>DynamicVisualRoot</c> so the base art never renders past the safe-area edge. Both
    /// the origin and the rect must already be expressed in the same local coordinate space --
    /// <c>DynamicVisualRoot</c>'s own local space, which is canvas-local by construction.
    /// </summary>
    public static class JoystickNudgeMath
    {
        public static Vector2 ComputeNudge(Vector2 originCanvasLocal, float baseHalfExtent, Rect safeRectCanvasLocal)
        {
            float dx = 0f;
            float left = originCanvasLocal.x - baseHalfExtent;
            float right = originCanvasLocal.x + baseHalfExtent;
            if (left < safeRectCanvasLocal.xMin)
                dx = safeRectCanvasLocal.xMin - left;
            else if (right > safeRectCanvasLocal.xMax)
                dx = safeRectCanvasLocal.xMax - right;

            float dy = 0f;
            float bottom = originCanvasLocal.y - baseHalfExtent;
            float top = originCanvasLocal.y + baseHalfExtent;
            if (bottom < safeRectCanvasLocal.yMin)
                dy = safeRectCanvasLocal.yMin - bottom;
            else if (top > safeRectCanvasLocal.yMax)
                dy = safeRectCanvasLocal.yMax - top;

            return new Vector2(dx, dy);
        }
    }
}
