using UnityEngine;

namespace CapySwarm.Game
{
    /// <summary>
    /// Builds a single herd segment (one capybara/enemy body) PROGRAMMATICALLY at runtime — a
    /// SpriteRenderer + a baked-ellipse shadow child — rather than instantiating a prefab asset.
    ///
    /// the editor CLOSED (batchmode gates only), so a prefab would need an ArenaPrefabBuilder-style
    /// -executeMethod authoring pass; a runtime factory keeps the herd fully headless-buildable, needs
    /// no asset wiring, and pools trivially (segments are pure visuals — no colliders, per mapping 02
    /// <c>Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png</c> (wired onto HerdView as a serialized Sprite in
    /// </summary>
    internal static class HerdSegmentFactory
    {
        internal const string ShadowChildName = "Shadow";
        internal const string SpriteChildName = "Sprite";

        internal struct Segment
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public SpriteRenderer Shadow;
        }

        internal static Segment Create(
            string name,
            Transform parent,
            Sprite shadowSprite,
            string sortingLayer,
            int bodySortingOrder,
            int shadowSortingOrder,
            float shadowScale,
            Vector2 shadowOffsetUnits,
            float shadowAlpha)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            // Body sprite child (kept as a child so a future per-body offset/z-lift is local).
            var bodyGo = new GameObject(SpriteChildName);
            bodyGo.transform.SetParent(root.transform, false);
            var body = bodyGo.AddComponent<SpriteRenderer>();
            if (!string.IsNullOrEmpty(sortingLayer))
                body.sortingLayerName = sortingLayer;
            body.sortingOrder = bodySortingOrder;

            // Baked soft-ellipse shadow child.
            var shadowGo = new GameObject(ShadowChildName);
            shadowGo.transform.SetParent(root.transform, false);
            shadowGo.transform.localPosition = new Vector3(shadowOffsetUnits.x, shadowOffsetUnits.y, 0f);
            shadowGo.transform.localScale = new Vector3(shadowScale, shadowScale, 1f);
            var shadow = shadowGo.AddComponent<SpriteRenderer>();
            shadow.sprite = shadowSprite;
            shadow.color = new Color(0f, 0f, 0f, shadowAlpha);
            if (!string.IsNullOrEmpty(sortingLayer))
                shadow.sortingLayerName = sortingLayer;
            shadow.sortingOrder = shadowSortingOrder;

            return new Segment { Root = root, Body = body, Shadow = shadow };
        }
    }
}
