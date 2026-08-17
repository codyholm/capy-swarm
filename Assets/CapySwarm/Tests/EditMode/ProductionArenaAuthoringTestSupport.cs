namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Rendering;
    using CapySwarm.Types;

    public sealed class ProductionArenaAuthoringCase
    {
        public string Name;
        public ArenaId ArenaId;
        public string PrefabPath;
        public int ObstacleCount;
        public int TotalPropCount;
        public int DecorCount;
        public float MinObstacleX;
        public float MaxObstacleX;
        public float MinObstacleY;
        public float MaxObstacleY;
        public bool ExtentUsesLoadedBounds;
        public string AnchorName;
        public Vector2 AnchorLocalPosition;
        public string UnrotatedName;
        public string DisplayName;
        public EnemyType[] EnemyTypes = System.Array.Empty<EnemyType>();
        public bool AssertMergedRoster = true;
        public bool RequiresCircleColliders;
        public string[] DecorWithoutCollider = System.Array.Empty<string>();
        public SortingExpectation[] Sorting = System.Array.Empty<SortingExpectation>();
        public string[] NonGlowProps = System.Array.Empty<string>();
        public string YAboveName;
        public string YBelowName;
        public Color BackgroundColor;
        public RadiusExpectation[] Radii = System.Array.Empty<RadiusExpectation>();
        public ConfigPixelsExpectation[] ConfigPixels = System.Array.Empty<ConfigPixelsExpectation>();
        public ConfigLocalExpectation[] ConfigLocal = System.Array.Empty<ConfigLocalExpectation>();
        public LocalExpectation[] Local = System.Array.Empty<LocalExpectation>();
        public RotationExpectation[] Rotations = System.Array.Empty<RotationExpectation>();
        public RotationExpectation[] DirectRotations = System.Array.Empty<RotationExpectation>();
        public BoxExpectation[] Boxes = System.Array.Empty<BoxExpectation>();
        public CircleExpectation[] Circles = System.Array.Empty<CircleExpectation>();
        public ShadowAlphaExpectation[] ShadowAlpha = System.Array.Empty<ShadowAlphaExpectation>();
        public ShadowTransformExpectation[] ShadowTransforms = System.Array.Empty<ShadowTransformExpectation>();
        public SpriteExpectation[] Sprites = System.Array.Empty<SpriteExpectation>();
        public GlowExpectation[] Glows = System.Array.Empty<GlowExpectation>();

        public override string ToString() => Name ?? ArenaId.ToString();
    }

    public sealed class RadiusExpectation
    {
        public string Name;
        public float Radius;
    }

    public sealed class ConfigPixelsExpectation
    {
        public string Name;
        public float X;
        public float Y;
        public float Radius;
    }

    public sealed class ConfigLocalExpectation
    {
        public string Name;
        public float X;
        public float Y;
        public float Radius;
    }

    public sealed class LocalExpectation
    {
        public string Name;
        public float X;
        public float Y;
    }

    public sealed class RotationExpectation
    {
        public string Name;
        public float Degrees;
    }

    public sealed class BoxExpectation
    {
        public string Name;
        public float WidthPx;
        public float HeightPx;
    }

    public sealed class CircleExpectation
    {
        public string Name;
        public float RadiusPx;
    }

    public sealed class ShadowAlphaExpectation
    {
        public string Name;
        public float Alpha;
    }

    public sealed class ShadowTransformExpectation
    {
        public string Name;
        public float ScaleX;
        public float ScaleY;
        public float OffsetXPx;
        public float OffsetYPx;
    }

    public sealed class SpriteExpectation
    {
        public string Name;
        public string Texture;
        public float Scale;
    }

    public sealed class GlowExpectation
    {
        public string Name;
        public Color Color;
        public float NodeScale;
        public float PulseSpeed;
        public float PulseAmount;
        public float FinalScale;
        public int SortingOrder;
    }

    public sealed class SortingExpectation
    {
        public string PropName;
        public string ChildName;
        public int SortingOrder;
    }

    internal static class ProductionArenaAuthoringTestSupport
    {
        public static RadiusExpectation Radius(string name, float radius)
            => new RadiusExpectation { Name = name, Radius = radius };

        public static ConfigPixelsExpectation ConfigPixels(string name, float x, float y, float radius)
            => new ConfigPixelsExpectation { Name = name, X = x, Y = y, Radius = radius };

        public static ConfigLocalExpectation ConfigLocal(string name, float x, float y, float radius)
            => new ConfigLocalExpectation { Name = name, X = x, Y = y, Radius = radius };

        public static LocalExpectation Local(string name, float x, float y)
            => new LocalExpectation { Name = name, X = x, Y = y };

        public static RotationExpectation Rotation(string name, float degrees)
            => new RotationExpectation { Name = name, Degrees = degrees };

        public static BoxExpectation Box(string name, float widthPx, float heightPx)
            => new BoxExpectation { Name = name, WidthPx = widthPx, HeightPx = heightPx };

        public static CircleExpectation Circle(string name, float radiusPx)
            => new CircleExpectation { Name = name, RadiusPx = radiusPx };

        public static ShadowAlphaExpectation ShadowAlpha(string name, float alpha)
            => new ShadowAlphaExpectation { Name = name, Alpha = alpha };

        public static ShadowTransformExpectation ShadowTransform(string name, float scaleX, float scaleY, float offsetXPx, float offsetYPx)
            => new ShadowTransformExpectation { Name = name, ScaleX = scaleX, ScaleY = scaleY, OffsetXPx = offsetXPx, OffsetYPx = offsetYPx };

        public static SpriteExpectation Sprite(string name, string texture, float scale)
            => new SpriteExpectation { Name = name, Texture = texture, Scale = scale };

        public static GlowExpectation Glow(string name, Color color)
            => new GlowExpectation { Name = name, Color = color, NodeScale = 2f, PulseSpeed = 1.5f, PulseAmount = 0.3f, FinalScale = 1.5f, SortingOrder = int.MinValue };

        public static GlowExpectation Glow(string name, Color color, float nodeScale, float pulseSpeed, float pulseAmount)
            => new GlowExpectation { Name = name, Color = color, NodeScale = nodeScale, PulseSpeed = pulseSpeed, PulseAmount = pulseAmount, FinalScale = nodeScale * 0.75f, SortingOrder = -1 };

        public static GameObject Instantiate(ProductionArenaAuthoringCase data)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(data.PrefabPath);
            Assert.IsNotNull(prefab, $"{data}: prefab not found at {data.PrefabPath}.");
            return Object.Instantiate(prefab);
        }

        public static void AssertDefinition(ProductionArenaAuthoringCase data)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(data.PrefabPath);
            Assert.IsNotNull(prefab, $"{data}: prefab not found at {data.PrefabPath}.");
            var definition = prefab.GetComponent<ArenaDefinition>();
            Assert.IsNotNull(definition, $"{data}: prefab root must carry an ArenaDefinition.");
            Assert.AreEqual(data.ArenaId, definition.Id, $"{data}: ArenaDefinition.Id mismatch.");
            Rect bounds = definition.WorldBounds;
            Assert.AreEqual(101.25f, bounds.width, 1e-3f, $"{data}: WorldBounds width mismatch.");
            Assert.AreEqual(101.25f, bounds.height, 1e-3f, $"{data}: WorldBounds height mismatch.");
            Assert.AreEqual(0f, bounds.center.x, 1e-3f, $"{data}: WorldBounds center.x mismatch.");
            Assert.AreEqual(0f, bounds.center.y, 1e-3f, $"{data}: WorldBounds center.y mismatch.");
        }

        public static void AssertIdentity(ProductionArenaAuthoringCase data)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(data.PrefabPath);
            Assert.IsNotNull(prefab, $"{data}: prefab not found at {data.PrefabPath}.");
            Assert.AreEqual(Vector3.zero, prefab.transform.localPosition, $"{data}: root position must be zero.");
            Assert.AreEqual(Quaternion.identity, prefab.transform.localRotation, $"{data}: root rotation must be identity.");
            Assert.AreEqual(Vector3.one, prefab.transform.localScale, $"{data}: root scale must be one.");
        }

        public static void AssertBounds(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            Assert.AreEqual(9720f, loaded.WidthPx, 1e-2f, $"{data}: loaded width mismatch.");
            Assert.AreEqual(9720f, loaded.HeightPx, 1e-2f, $"{data}: loaded height mismatch.");
        }

        public static void AssertObstacleCount(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            Assert.AreEqual(data.ObstacleCount, loaded.Obstacles.Count, $"{data}: obstacle scan count mismatch.");
        }

        public static void AssertPropsCount(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            Assert.AreEqual(data.TotalPropCount, props.childCount, $"{data}: total prop count mismatch.");
            int decorCount = 0;
            foreach (Transform child in props)
                if (child.GetComponent<ArenaObstacle>() == null)
                    decorCount++;
            Assert.AreEqual(data.DecorCount, decorCount, $"{data}: decor count mismatch.");
        }

        public static void AssertRadii(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            var byId = ToDictionary(loaded);
            foreach (var expected in data.Radii)
            {
                Assert.IsTrue(byId.TryGetValue(expected.Name, out var obstacle), $"{data}: obstacle '{expected.Name}' not found.");
                Assert.AreEqual(expected.Radius, obstacle.Radius, 0.5f, $"{data}/{expected.Name}: radius mismatch.");
            }
        }

        public static void AssertExtent(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            var minX = data.ExtentUsesLoadedBounds ? 0f : data.MinObstacleX;
            var maxX = data.ExtentUsesLoadedBounds ? loaded.WidthPx : data.MaxObstacleX;
            var minY = data.ExtentUsesLoadedBounds ? 0f : data.MinObstacleY;
            var maxY = data.ExtentUsesLoadedBounds ? loaded.HeightPx : data.MaxObstacleY;
            foreach (var obstacle in loaded.Obstacles)
            {
                Assert.That(obstacle.X, Is.InRange(minX, maxX), $"{data}/{obstacle.Id}: X outside authored extent.");
                Assert.That(obstacle.Y, Is.InRange(minY, maxY), $"{data}/{obstacle.Id}: Y outside authored extent.");
            }
        }

        public static void AssertAnchor(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            ArenaWorldPositionTestSupport.AssertLocal(props, data.AnchorName, data.AnchorLocalPosition.x, data.AnchorLocalPosition.y);
        }

        public static void AssertPropCloud(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            ArenaWorldPositionTestSupport.AssertPropCloudSpansHalfArena(props);
        }

        public static void AssertCenterClearance(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            ArenaWorldPositionTestSupport.AssertObstaclesClearCenterRadius(loaded.Obstacles, 768f);
        }

        public static void AssertConfigPixels(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            var byId = ToDictionary(loaded);
            foreach (var expected in data.ConfigPixels)
            {
                Assert.IsTrue(byId.TryGetValue(expected.Name, out var obstacle), $"{data}: obstacle '{expected.Name}' not found.");
                Assert.AreEqual(expected.X, obstacle.X, 0.5f, $"{data}/{expected.Name}: config X mismatch.");
                Assert.AreEqual(expected.Y, obstacle.Y, 0.5f, $"{data}/{expected.Name}: config Y mismatch.");
                Assert.AreEqual(expected.Radius, obstacle.Radius, 0.5f, $"{data}/{expected.Name}: config radius mismatch.");
            }
        }

        public static void AssertConfigLocal(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            var byId = ToDictionary(loaded);
            foreach (var expected in data.ConfigLocal)
                ArenaWorldPositionTestSupport.AssertConfig(byId, expected.Name, expected.X, expected.Y, expected.Radius);
        }

        public static void AssertDuplicateLocal(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Local)
                ArenaWorldPositionTestSupport.AssertLocal(props, expected.Name, expected.X, expected.Y);
        }

        public static void AssertRotations(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Rotations)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                float actual = prop.localRotation.eulerAngles.z;
                Assert.AreEqual(0f, Mathf.DeltaAngle(expected.Degrees, actual), 0.1f, $"{data}/{expected.Name}: rotation mismatch.");
            }
            foreach (var expected in data.DirectRotations)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                float actual = prop.localRotation.eulerAngles.z;
                Assert.AreEqual(0f, Mathf.DeltaAngle(expected.Degrees, actual), 0.1f, $"{data}/{expected.Name}: rotation mismatch.");
            }
        }

        public static void AssertUnrotated(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            var prop = props.Find(data.UnrotatedName);
            Assert.IsNotNull(prop, $"{data}: unrotated representative prop not found.");
            Assert.AreEqual(Quaternion.identity, prop.localRotation, $"{data}/{prop.name}: rotation must be identity.");
        }

        public static void AssertMerge(ProductionArenaAuthoringCase data, LoadedArena loaded)
        {
            ArenaConfig config = ArenaConfigAssembler.Merge(loaded, Arenas.BaseArenas[data.ArenaId]);
            Assert.AreEqual(data.ArenaId, config.Id, $"{data}: merged id mismatch.");
            Assert.AreEqual(9720f, config.Width, 1e-2f, $"{data}: merged width mismatch.");
            Assert.AreEqual(data.ObstacleCount, config.ObstacleConfigs.Count, $"{data}: merged obstacle count mismatch.");
            Assert.AreEqual(data.DisplayName, config.DisplayName, $"{data}: display name mismatch.");
            if (data.AssertMergedRoster)
                CollectionAssert.AreEqual(data.EnemyTypes, config.EnemyTypes, $"{data}: enemy roster mismatch.");
        }

        public static void AssertPhysics(ProductionArenaAuthoringCase data, GameObject instance)
        {
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            foreach (var obstacle in instance.GetComponentsInChildren<ArenaObstacle>())
            {
                Assert.AreEqual(obstacleLayer, obstacle.gameObject.layer, $"{data}/{obstacle.name}: obstacle layer mismatch.");
                if (data.RequiresCircleColliders)
                    Assert.IsNotNull(obstacle.GetComponent<CircleCollider2D>(), $"{data}/{obstacle.name}: CircleCollider2D required.");
                else
                    Assert.IsNotNull(obstacle.GetComponent<Collider2D>(), $"{data}/{obstacle.name}: collider required.");
            }
        }

        public static void AssertDecor(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (string name in data.DecorWithoutCollider)
            {
                var decor = props.Find(name);
                Assert.IsNotNull(decor, $"{data}/{name}: decor prop not found.");
                Assert.IsNull(decor.GetComponent<ArenaObstacle>(), $"{data}/{name}: decor must not carry ArenaObstacle.");
                Assert.IsNull(decor.GetComponent<Collider2D>(), $"{data}/{name}: decor must not carry collider.");
            }
        }

        public static void AssertBoxes(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Boxes)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                var box = prop.GetComponent<BoxCollider2D>();
                Assert.IsNotNull(box, $"{data}/{expected.Name}: BoxCollider2D required.");
                Assert.IsNull(prop.GetComponent<CircleCollider2D>(), $"{data}/{expected.Name}: unexpected CircleCollider2D.");
                Assert.AreEqual(expected.WidthPx / ViewScale.PixelsPerUnit, box.size.x, 1e-3f, $"{data}/{expected.Name}: box width mismatch.");
                Assert.AreEqual(expected.HeightPx / ViewScale.PixelsPerUnit, box.size.y, 1e-3f, $"{data}/{expected.Name}: box height mismatch.");
            }
        }

        public static void AssertCircles(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Circles)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                var circle = prop.GetComponent<CircleCollider2D>();
                Assert.IsNotNull(circle, $"{data}/{expected.Name}: CircleCollider2D required.");
                Assert.IsNull(prop.GetComponent<BoxCollider2D>(), $"{data}/{expected.Name}: unexpected BoxCollider2D.");
                Assert.AreEqual(expected.RadiusPx / ViewScale.PixelsPerUnit, circle.radius, 1e-3f, $"{data}/{expected.Name}: circle radius mismatch.");
            }
        }

        public static void AssertCollidersAtRoot(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            for (int i = 0; i < props.childCount; i++)
            {
                var prop = props.GetChild(i);
                foreach (var collider in prop.GetComponentsInChildren<Collider2D>(includeInactive: true))
                    Assert.IsTrue(collider.transform == prop, $"{data}/{prop.name}: collider must live on the prop root.");
            }
        }

        public static void AssertShadowAlphaValues(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.ShadowAlpha)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                var shadow = prop.Find("Shadow");
                Assert.IsNotNull(shadow, $"{data}/{expected.Name}: Shadow child not found.");
                var renderer = shadow.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(renderer, $"{data}/{expected.Name}: Shadow SpriteRenderer not found.");
                Assert.AreEqual(expected.Alpha, renderer.color.a, 1e-3f, $"{data}/{expected.Name}: shadow alpha mismatch.");
            }
        }

        public static void AssertSorting(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Sorting)
            {
                var prop = props.Find(expected.PropName);
                Assert.IsNotNull(prop, $"{data}/{expected.PropName}: prop not found.");
                var child = prop.Find(expected.ChildName);
                Assert.IsNotNull(child, $"{data}/{expected.PropName}/{expected.ChildName}: child not found.");
                var renderer = child.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(renderer, $"{data}/{expected.PropName}/{expected.ChildName}: SpriteRenderer not found.");
                Assert.AreEqual(expected.SortingOrder, renderer.sortingOrder, $"{data}/{expected.PropName}/{expected.ChildName}: sorting order mismatch.");
            }
        }

        public static void AssertShadowTransforms(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.ShadowTransforms)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                var shadow = prop.Find("Shadow");
                Assert.IsNotNull(shadow, $"{data}/{expected.Name}: Shadow child not found.");
                Assert.AreEqual(expected.ScaleX, shadow.localScale.x, 1e-3f, $"{data}/{expected.Name}: shadow scale.x mismatch.");
                Assert.AreEqual(expected.ScaleY, shadow.localScale.y, 1e-3f, $"{data}/{expected.Name}: shadow scale.y mismatch.");
                Assert.AreEqual(expected.OffsetXPx / ViewScale.PixelsPerUnit, shadow.localPosition.x, 1e-3f, $"{data}/{expected.Name}: shadow offset.x mismatch.");
                Assert.AreEqual(-expected.OffsetYPx / ViewScale.PixelsPerUnit, shadow.localPosition.y, 1e-3f, $"{data}/{expected.Name}: shadow offset.y mismatch.");
            }
        }

        public static void AssertSprites(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Sprites)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                var sprite = prop.Find("Sprite");
                Assert.IsNotNull(sprite, $"{data}/{expected.Name}: Sprite child not found.");
                var renderer = sprite.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(renderer, $"{data}/{expected.Name}: SpriteRenderer not found.");
                Assert.IsNotNull(renderer.sprite, $"{data}/{expected.Name}: SpriteRenderer has no sprite.");
                Assert.AreEqual(expected.Texture, renderer.sprite.name, $"{data}/{expected.Name}: texture mismatch.");
                Assert.AreEqual(expected.Scale, sprite.localScale.x, 1e-4f, $"{data}/{expected.Name}: sprite scale.x mismatch.");
                Assert.AreEqual(expected.Scale, sprite.localScale.y, 1e-4f, $"{data}/{expected.Name}: sprite scale.y mismatch.");
            }
        }

        public static void AssertGlows(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (var expected in data.Glows)
            {
                var prop = props.Find(expected.Name);
                Assert.IsNotNull(prop, $"{data}/{expected.Name}: prop not found.");
                var glow = prop.Find("Glow");
                Assert.IsNotNull(glow, $"{data}/{expected.Name}: Glow child not found.");
                var renderer = glow.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(renderer, $"{data}/{expected.Name}: Glow SpriteRenderer not found.");
                Assert.AreEqual(expected.Color.r, renderer.color.r, 1e-3f, $"{data}/{expected.Name}: glow color.r mismatch.");
                Assert.AreEqual(expected.Color.g, renderer.color.g, 1e-3f, $"{data}/{expected.Name}: glow color.g mismatch.");
                Assert.AreEqual(expected.Color.b, renderer.color.b, 1e-3f, $"{data}/{expected.Name}: glow color.b mismatch.");
                Assert.AreEqual(expected.Color.a, renderer.color.a, 1e-3f, $"{data}/{expected.Name}: glow color.a mismatch.");
                if (expected.SortingOrder != int.MinValue)
                    Assert.AreEqual(expected.SortingOrder, renderer.sortingOrder, $"{data}/{expected.Name}: glow sorting order mismatch.");
                Assert.AreEqual(expected.FinalScale, glow.localScale.x, 1e-3f, $"{data}/{expected.Name}: glow scale.x mismatch.");
                Assert.AreEqual(expected.FinalScale, glow.localScale.y, 1e-3f, $"{data}/{expected.Name}: glow scale.y mismatch.");
                var pulse = glow.GetComponent<GlowPulse>();
                Assert.IsNotNull(pulse, $"{data}/{expected.Name}: GlowPulse not found.");
                var serialized = new SerializedObject(pulse);
                Assert.AreEqual(expected.PulseSpeed, serialized.FindProperty("_pulseSpeed").floatValue, 1e-3f, $"{data}/{expected.Name}: pulse speed mismatch.");
                Assert.AreEqual(expected.PulseAmount, serialized.FindProperty("_pulseAmount").floatValue, 1e-3f, $"{data}/{expected.Name}: pulse amount mismatch.");
            }
        }

        public static void AssertNonGlow(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            foreach (string name in data.NonGlowProps)
            {
                var prop = props.Find(name);
                Assert.IsNotNull(prop, $"{data}/{name}: prop not found.");
                Assert.IsNull(prop.Find("Glow"), $"{data}/{name}: prop must not have a Glow child.");
            }
        }

        public static void AssertYOrdering(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props, $"{data}: prefab must have a Props child.");
            var above = props.Find(data.YAboveName);
            var below = props.Find(data.YBelowName);
            Assert.IsNotNull(above, $"{data}/{data.YAboveName}: prop not found.");
            Assert.IsNotNull(below, $"{data}/{data.YBelowName}: prop not found.");
            Assert.Greater(above.localPosition.y, below.localPosition.y, $"{data}: authored Y ordering mismatch.");
        }

        public static void AssertBackground(ProductionArenaAuthoringCase data, GameObject instance)
        {
            var background = instance.transform.Find("Background");
            Assert.IsNotNull(background, $"{data}: Background child not found.");
            var renderer = background.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(renderer, $"{data}: Background SpriteRenderer not found.");
            Assert.AreEqual(SpriteDrawMode.Simple, renderer.drawMode, $"{data}: Background must be flat.");
            Assert.AreEqual(data.BackgroundColor.r, renderer.color.r, 1e-3f, $"{data}: background color.r mismatch.");
            Assert.AreEqual(data.BackgroundColor.g, renderer.color.g, 1e-3f, $"{data}: background color.g mismatch.");
            Assert.AreEqual(data.BackgroundColor.b, renderer.color.b, 1e-3f, $"{data}: background color.b mismatch.");
        }

        private static Dictionary<string, ObstacleConfig> ToDictionary(LoadedArena loaded)
        {
            var result = new Dictionary<string, ObstacleConfig>();
            foreach (var obstacle in loaded.Obstacles)
                result.Add(obstacle.Id, obstacle);
            return result;
        }
    }

}
