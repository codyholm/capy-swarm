using System.IO;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Bakes the shared arena prop shadow and solid-white sprites into
    /// <c>Assets/CapySwarm/Content/Art/Arenas/Shared</c>. Each operation is idempotent, so arena builders can invoke it
    /// without depending on build order. Pickup glow assets remain owned by <c>PickupAssetBuilder</c>.
    /// </summary>
    internal static class ArenaSharedAssets
    {
        public const string ShadowPath = "Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png";
        public const string SolidWhitePath = "Assets/CapySwarm/Content/Art/Arenas/Shared/solid_white.png";

        /// <summary>Bakes the shared soft-ellipse prop shadow once. No-op once it exists.</summary>
        public static void EnsureShadowSprite()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(ShadowPath) != null)
                return;

            EnsureFolder("Assets/CapySwarm/Content/Art/Arenas/Shared");

            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w) * 2f - 1f;
                    float ny = ((y + 0.5f) / h) * 2f - 1f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float a = Mathf.Clamp01(1f - d);
                    a *= a; // soft falloff
                    pixels[(y * w) + x] = new Color(0f, 0f, 0f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(Path.GetFullPath(ShadowPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ShadowPath, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>Bakes a single 1x1 white pixel, shared by any flat-color decor prop (Ohio's
        /// StreetLight Post/Light and NightMarket's flat-color background).
        /// No-op once it exists.</summary>
        public static void EnsureSolidWhiteSprite()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(SolidWhitePath) != null)
                return;

            EnsureFolder("Assets/CapySwarm/Content/Art/Arenas/Shared");

            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();

            File.WriteAllBytes(Path.GetFullPath(SolidWhitePath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SolidWhitePath, ImportAssetOptions.ForceUpdate);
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
