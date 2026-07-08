using System;
using System.IO;
using CapySwarm.Game;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class PickupAssetBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        // --- asset paths ------------------------------------------------------------------------
        private const string PickupArtDir = "Assets/CapySwarm/Content/Art/Pickups";
        private const string FoodArtDir = PickupArtDir + "/Food";
        private const string CoinIconPath = PickupArtDir + "/coin.png";
        private const string ShieldIconPath = PickupArtDir + "/shield.png";
        private const string EnergyIconPath = PickupArtDir + "/energy.png";
        private const string GlowPath = PickupArtDir + "/glow.png";
        private const string ShadowPath = "Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png";

        private const string PickupPrefabDir = "Assets/CapySwarm/Content/Prefabs/Pickups";

        private static readonly Vector2 ShadowScale = new Vector2(0.8f, 0.4f);
        private static readonly Vector2 ShadowOffsetPx = new Vector2(2f, 4f);
        private const float ShadowAlpha = 0.3f;

        private const int IconSortingOrder = 0;
        private const int GlowSortingOrder = -1;
        private const int ShadowSortingOrder = -2;

        private sealed class PickupSpec
        {
            public PickupType Type;
            public string IconPath;            // default/primary icon (the only one for non-Food types)
            public string[] FoodVariantPaths;   // null except Food
            public float IconScale;
            public Color IconModulate;
            public Color GlowColor;
            public float CollisionRadiusPx;
        }

        private static readonly PickupSpec[] Specs =
        {
            new PickupSpec
            {
                Type = PickupType.Food,
                IconPath = FoodArtDir + "/tomato.png",
                FoodVariantPaths = new[]
                {
                    FoodArtDir + "/tomato.png", FoodArtDir + "/cabbage.png",
                    FoodArtDir + "/corn.png",   FoodArtDir + "/turnip.png",
                },
                IconScale = 0.65f,
                IconModulate = Color.white,
                GlowColor = new Color(0.2f, 0.8f, 0.2f, 0.35f),
                CollisionRadiusPx = 14f,
            },
            new PickupSpec
            {
                Type = PickupType.Coin,
                IconPath = CoinIconPath,
                IconScale = 0.4f,
                IconModulate = new Color(1f, 0.9f, 0f, 1f),
                GlowColor = new Color(1f, 0.8f, 0f, 0.6f),
                CollisionRadiusPx = 12f,
            },
            new PickupSpec
            {
                Type = PickupType.Shield,
                IconPath = ShieldIconPath,
                IconScale = 0.85f,
                IconModulate = new Color(0.2f, 1f, 1f, 1f),
                GlowColor = new Color(0f, 0.8f, 0.8f, 0.6f),
                CollisionRadiusPx = 16f,
            },
            new PickupSpec
            {
                Type = PickupType.Energy,
                IconPath = EnergyIconPath,
                IconScale = 0.6f,
                IconModulate = new Color(0.4f, 0.6f, 1f, 1f),
                GlowColor = new Color(0.2f, 0.4f, 1f, 0.6f),
                CollisionRadiusPx = 16f,
            },
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Pickup Prefabs")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("PickupAssetBuilder: rebuilt Food/Coin/Shield/Energy pickup prefabs.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll()
        {
            int exit = 1;
            try
            {
                BuildInternal();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("PickupAssetBuilder: BuildAll complete (Food/Coin/Shield/Energy).");
                Console.WriteLine("pickup_asset_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"PickupAssetBuilder: FAILED {e}");
                Console.WriteLine($"pickup_asset_builder: ERROR {e.GetType().Name}: {e.Message}");
                exit = 1;
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        // ======================================================================================
        //  Build pipeline
        // ======================================================================================
        private static void BuildInternal()
        {
            EnsureFolder(PickupPrefabDir);

            BakeEnergyIcon();
            BakeGlowTexture();
            ForceReimportPickupArt();
            AssetDatabase.Refresh();

            var shadowSprite = LoadSprite(ShadowPath);
            var glowSprite = LoadSprite(GlowPath);

            foreach (var spec in Specs)
                BuildPickupPrefab(spec, shadowSprite, glowSprite);
        }

        private static GameObject BuildPickupPrefab(PickupSpec spec, Sprite shadowSprite, Sprite glowSprite)
        {
            var root = new GameObject(spec.Type.ToString());
            try
            {
                var iconGo = new GameObject(Pickup.IconChildName);
                iconGo.transform.SetParent(root.transform, false);
                iconGo.transform.localScale = new Vector3(spec.IconScale, spec.IconScale, 1f);
                var iconSr = iconGo.AddComponent<SpriteRenderer>();
                iconSr.sprite = LoadSprite(spec.IconPath);
                iconSr.color = spec.IconModulate;
                iconSr.sortingOrder = IconSortingOrder;

                var shadowGo = new GameObject(Pickup.ShadowChildName);
                shadowGo.transform.SetParent(root.transform, false);
                shadowGo.transform.localScale = new Vector3(ShadowScale.x, ShadowScale.y, 1f);
                shadowGo.transform.localPosition = PixelOffsetToWorld(ShadowOffsetPx);
                var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                shadowSr.sprite = shadowSprite;
                shadowSr.color = new Color(0f, 0f, 0f, ShadowAlpha);
                shadowSr.sortingOrder = ShadowSortingOrder;

                float glowRadiusPx = spec.CollisionRadiusPx * 2f;
                float glowScale = glowRadiusPx / 32f;
                var glowGo = new GameObject(Pickup.GlowChildName);
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localScale = new Vector3(glowScale, glowScale, 1f);
                var glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.color = spec.GlowColor;
                glowSr.sortingOrder = GlowSortingOrder;

                var pickup = root.AddComponent<Pickup>();
                var so = new SerializedObject(pickup);
                so.FindProperty("_type").enumValueIndex = (int)spec.Type;
                so.FindProperty("_icon").objectReferenceValue = iconSr;
                so.FindProperty("_shadow").objectReferenceValue = shadowSr;
                so.FindProperty("_glow").objectReferenceValue = glowSr;

                if (spec.FoodVariantPaths != null && spec.FoodVariantPaths.Length > 0)
                {
                    var variants = so.FindProperty("_foodVariantIcons");
                    variants.arraySize = spec.FoodVariantPaths.Length;
                    for (int i = 0; i < spec.FoodVariantPaths.Length; i++)
                        variants.GetArrayElementAtIndex(i).objectReferenceValue = LoadSprite(spec.FoodVariantPaths[i]);
                }

                so.ApplyModifiedPropertiesWithoutUndo();

                string path = $"{PickupPrefabDir}/{spec.Type}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save pickup prefab '{path}'.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }


        private static void BakeEnergyIcon()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(EnergyIconPath) != null)
                return;

            const int size = 64;
            float cx = (size - 1) / 2f;
            float cy = (size - 1) / 2f;
            float r = size * 0.44f;

            var bolt = new Vector2[]
            {
                new Vector2(-0.10f, -0.95f),
                new Vector2( 0.35f, -0.95f),
                new Vector2( 0.05f, -0.15f),
                new Vector2( 0.42f, -0.15f),
                new Vector2(-0.32f,  0.95f),
                new Vector2(-0.05f,  0.20f),
                new Vector2(-0.42f,  0.20f),
            };

            var mask = new bool[size, size];
            for (int topDownY = 0; topDownY < size; topDownY++)
            {
                float ny = (topDownY - cy) / r;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - cx) / r;
                    mask[x, topDownY] = PointInPolygon(new Vector2(nx, ny), bolt);
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int topDownY = 0; topDownY < size; topDownY++)
            {
                int unityRow = size - 1 - topDownY; // top-down -> bottom-up flip (see doc comment)
                for (int x = 0; x < size; x++)
                {
                    Color c;
                    if (!mask[x, topDownY])
                    {
                        c = new Color(0f, 0f, 0f, 0f);
                    }
                    else
                    {
                        bool edge = HasOutsideNeighbor(mask, size, x, topDownY);
                        float value = edge ? 0.55f : 0.95f;
                        c = new Color(value, value, value, 1f);
                    }
                    pixels[(unityRow * size) + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            EnsureFolder(PickupArtDir);
            File.WriteAllBytes(Path.GetFullPath(EnergyIconPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(EnergyIconPath, ImportAssetOptions.ForceUpdate);
        }

        private static void BakeGlowTexture()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(GlowPath) != null)
                return;

            const int size = 64;
            const float radius = 30f;
            const float centerX = 32f;
            const float centerY = 32f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = y - centerY;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - centerX;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = dist <= radius ? Mathf.Pow(1f - (dist / radius), 1.5f) : 0f;
                    pixels[(y * size) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            EnsureFolder(PickupArtDir);
            File.WriteAllBytes(Path.GetFullPath(GlowPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GlowPath, ImportAssetOptions.ForceUpdate);
        }

        // Pickup icon geometry helpers (point-in-polygon via ray casting; mask-edge detection).
        private static bool PointInPolygon(Vector2 point, Vector2[] polygon)
        {
            bool inside = false;
            int count = polygon.Length;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                Vector2 pi = polygon[i];
                Vector2 pj = polygon[j];

                bool intersect = ((pi.y > point.y) != (pj.y > point.y))
                                  && (point.x < (((pj.x - pi.x) * (point.y - pi.y)) / ((pj.y - pi.y) + 1e-6f)) + pi.x);
                if (intersect)
                    inside = !inside;
            }
            return inside;
        }

        private static bool HasOutsideNeighbor(bool[,] mask, int size, int x, int y)
        {
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (ox == 0 && oy == 0) continue;

                    int nx = x + ox;
                    int ny = y + oy;
                    if (nx < 0 || ny < 0 || nx >= size || ny >= size)
                        return true;
                    if (!mask[nx, ny])
                        return true;
                }
            }
            return false;
        }

        // ======================================================================================
        //  Conversion + asset helpers
        // ======================================================================================

        private static Vector3 PixelOffsetToWorld(Vector2 offsetPx)
            => new Vector3(offsetPx.x / PPU, -offsetPx.y / PPU, 0f);

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                throw new InvalidOperationException(
                    $"Expected a Sprite at '{path}' (is the texture imported as Sprite type?).");
            return sprite;
        }

        private static void ForceReimportPickupArt()
        {
            if (!AssetDatabase.IsValidFolder(PickupArtDir))
                throw new InvalidOperationException($"Pickup art folder not found: '{PickupArtDir}'.");

            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PickupArtDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
