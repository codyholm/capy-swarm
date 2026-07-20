using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    /// <summary>
    /// Makes a rectangular raycast target (the Fixed-mode <see cref="JoystickActivationSurface"/>'s
    /// invisible Image) behave as a circular hit region matching the visible circular base art --
    /// art-independent (no alpha hit testing, so no texture read/write requirement on the vendor
    /// sprites). Accepts a point when its normalized distance from the rect's center is at most 0.5
    /// (boundary inclusive), i.e. inside the circle inscribed in the rect.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CircularHitFilter : MonoBehaviour, ICanvasRaycastFilter
    {
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            var rectTransform = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 localPoint))
                return false;

            Rect rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f)
                return false;

            Vector2 center = rect.center;
            float normalizedX = (localPoint.x - center.x) / rect.width;
            float normalizedY = (localPoint.y - center.y) / rect.height;

            return normalizedX * normalizedX + normalizedY * normalizedY <= 0.25f; // 0.5^2
        }
    }
}
