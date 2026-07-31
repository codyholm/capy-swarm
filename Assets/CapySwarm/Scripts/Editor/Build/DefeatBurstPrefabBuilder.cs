using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using CapySwarm.Game.Abilities;
using CapySwarm.Rendering;

namespace CapySwarm.Editor.Build
{
    /// <summary>Builds the pooled one-shot defeat particle prefab and its material.</summary>
    public static class DefeatBurstPrefabBuilder
    {
        private const float PPU = ViewScale.PixelsPerUnit;

        private const string FlameTexturePath = "Assets/CapySwarm/Content/Art/VFX/flame_01.png";
        private const string PrefabDir = "Assets/CapySwarm/Content/Prefabs/VFX";
        private const string MaterialPath = PrefabDir + "/DefeatBurstMaterial.mat";
        private const string PrefabPath = PrefabDir + "/DefeatBurst.prefab";

        // Renders above every gameplay sprite -- the highest entry in the existing sortingOrder budget
        // is HerdView.HeroBodySortingOrder+1 (3); a defeat burst should read as the most prominent thing
        // on screen for its brief lifetime.
        private const int DefeatBurstSortingOrder = 10;

        private const int BurstCount = 40;
        private const float LifetimeSeconds = 0.4f;
        private const float LifetimeRandomness = 0.2f;
        private const float MinSpeedPxPerSec = 100f;
        private const float MaxSpeedPxPerSec = 200f;
        private const float MinScale = 0.5f;
        private const float MaxScale = 1.5f;
        private const float EmissionRadiusPx = 5f;
        private const float MinAngularVelocityDeg = -180f;
        private const float MaxAngularVelocityDeg = 180f;

        public const float MaxLifetimeSeconds = LifetimeSeconds;

        [MenuItem("CapySwarm/Rebuild DefeatBurst Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("DefeatBurstPrefabBuilder: rebuilt DefeatBurst.prefab.");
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
                Debug.Log("DefeatBurstPrefabBuilder: BuildAll complete (DefeatBurst.prefab).");
                Console.WriteLine("defeat_burst_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"DefeatBurstPrefabBuilder: FAILED {e}");
                Console.WriteLine($"defeat_burst_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
                exit = 1;
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void BuildInternal()
        {
            EnsureFolder(PrefabDir);

            var texture = LoadRequired<Texture2D>(FlameTexturePath);
            var material = BuildMaterial(texture);
            BuildPrefab(material, texture);
        }

        /// <summary>
        /// Configures the URP Particles/Unlit shader's Surface Type = Transparent, Blend Mode =
        /// Additive -- the same end state <c>UnityEditor.BaseShaderGUI.SetupMaterialBlendMode</c>
        /// (the Inspector's Blend Mode dropdown) would produce, replicated by hand here rather than
        /// referencing that Editor-only URP assembly (avoids widening CapySwarm.Editor.asmdef for one
        /// helper call). Values below are read DIRECTLY off <c>BaseShaderGUI.cs</c>'s own
        /// <c>case BlendMode.Additive:</c> block (srcBlendRGB=SrcAlpha, dstBlendRGB=One, srcBlendA=One,
        /// dstBlendA=dstBlendRGB=One, zwrite=false, keyword _SURFACE_TYPE_TRANSPARENT on,
        /// _ALPHAPREMULTIPLY_ON/_ALPHAMODULATE_ON off, RenderType=Transparent, queue=Transparent),
        /// not guessed -- so this can't silently drift from what "Additive" actually means in this
        /// shader/URP version. One exception: <c>_BlendOp=Add</c> is NOT one of the values
        /// <c>SetupMaterialBlendModeInternal</c> touches for any BlendMode case (it never sets
        /// <c>_BlendOp</c> at all) -- Add is simply the shader's own default, set here as an assumed-safe
        /// explicit value rather than left to chance.
        /// </summary>
        private static Material BuildMaterial(Texture2D texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                throw new InvalidOperationException(
                    "Shader 'Universal Render Pipeline/Particles/Unlit' not found -- is URP installed?");

            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var material = existing != null ? existing : new Material(shader) { name = "DefeatBurstMaterial" };
            material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white); // the ColorOverLifetime module carries the actual tint.

            const float surfaceTransparent = 1f;
            const float blendAdditive = 2f;
            material.SetFloat("_Surface", surfaceTransparent);
            material.SetFloat("_Blend", blendAdditive);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_BlendOp", (float)UnityEngine.Rendering.BlendOp.Add);
            material.SetFloat("_ZWrite", 0f);
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            if (existing == null)
                AssetDatabase.CreateAsset(material, MaterialPath);
            else
                EditorUtility.SetDirty(material);

            return material;
        }

        private static void BuildPrefab(Material material, Texture2D texture)
        {
            var root = new GameObject("DefeatBurst");
            try
            {
                var ps = root.AddComponent<ParticleSystem>();
                ConfigureParticleSystem(ps, texture);

                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = material;
                renderer.sortingOrder = DefeatBurstSortingOrder;

                root.AddComponent<AbilityEffectLifetime>();

                // Pool convention (see class doc): first real activation happens through
                // AbilityEffectPool.Acquire, not at Instantiate time.
                root.SetActive(false);

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save prefab '{PrefabPath}'.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureParticleSystem(ParticleSystem ps, Texture2D texture)
        {
            float minSpeedUnits = MinSpeedPxPerSec / PPU;
            float maxSpeedUnits = MaxSpeedPxPerSec / PPU;
            float minLifetime = LifetimeSeconds * (1f - LifetimeRandomness);
            float maxLifetime = MaxLifetimeSeconds;

            float nativeSizeUnits = texture.width / PPU;

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false; // GameController.SpawnDefeatBurst explicitly Play()s on every Acquire.
            main.duration = maxLifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLifetime, maxLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeedUnits, maxSpeedUnits);
            main.startSize = new ParticleSystem.MinMaxCurve(MinScale * nativeSizeUnits, MaxScale * nativeSizeUnits);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = BurstCount;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, BurstCount) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = EmissionRadiusPx / PPU;
            shape.radiusThickness = 1f;
            shape.arc = 360f;

            var rotationOverLifetime = ps.rotationOverLifetime;
            rotationOverLifetime.enabled = true;
            rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(
                MinAngularVelocityDeg * Mathf.Deg2Rad, MaxAngularVelocityDeg * Mathf.Deg2Rad);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, BuildScaleCurve());

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(BuildColorGradient());
        }

        internal static AnimationCurve BuildScaleCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.5f, 0.25f),
                new Keyframe(1f, 1f));
        }

        internal static Gradient BuildColorGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.2f, 0f), 0f),
                    new GradientColorKey(new Color(1f, 0.5f, 0f), 0.5f),
                    new GradientColorKey(new Color(0.5f, 0f, 0f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 0.5f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }

        private static T LoadRequired<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                throw new FileNotFoundException(
                    $"DefeatBurstPrefabBuilder: required asset missing at {path} (type {typeof(T).Name}).");
            return asset;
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
