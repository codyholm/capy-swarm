using UnityEngine;

namespace CapySwarm.Game
{
    /// <summary>
    /// Builds a single herd segment (one capybara/enemy body) PROGRAMMATICALLY at runtime — a
    /// SpriteRenderer + a baked-ellipse shadow child — rather than instantiating a prefab asset.
    ///
    /// A code factory, NOT a Segment.prefab: the build pipeline runs with the editor CLOSED
    /// (batchmode gates only), so a prefab would need an ArenaPrefabBuilder-style -executeMethod
    /// authoring pass; a runtime factory keeps the herd fully headless-buildable, needs no asset
    /// wiring, and pools trivially (segments are pure visuals — no colliders: only the hero body is
    /// physics). The shadow reuses the baked <c>Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png</c> (wired
    /// onto HerdView as a serialized Sprite) — no new bake needed.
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
            // Y-depth transparency sorting must key on the FEET, not the height-dependent canvas
            // center: bodies are Bottom-Center-pivoted, so the pivot IS the feet, and a taller
            // species would otherwise sort as if it stood further back at the same ground line. The
            // shadow child keeps the default Center point — its sprite is center-pivoted (Pivot ==
            // Center, so setting it would be a no-op) and shadows sort a full order below bodies.
            body.spriteSortPoint = SpriteSortPoint.Pivot;

            // Baked soft-ellipse shadow child. Placement/size are applied by the caller's
            // composition-apply (HerdView.ApplyComposition) right after Create returns — this
            // factory only wires the sprite/color/sorting.
            var shadowGo = new GameObject(ShadowChildName);
            shadowGo.transform.SetParent(root.transform, false);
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
