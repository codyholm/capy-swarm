namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Rendering;

    [TestFixture]
    public sealed class DefeatBurstPrefabTests
    {
        private const string FlameTexturePath = "Assets/CapySwarm/Content/Art/VFX/flame_01.png";
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/VFX/DefeatBurst.prefab";
        private const string MaterialPath = "Assets/CapySwarm/Content/Prefabs/VFX/DefeatBurstMaterial.mat";

        // ============================== flame_01.png import preset ==============================

        [Test]
        public void FlameTexture_UsesEnforcedImportPreset()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(FlameTexturePath);
            Assert.IsNotNull(importer, $"No TextureImporter for {FlameTexturePath}.");

            Assert.AreEqual(TextureImporterType.Default, importer.textureType,
                "flame_01.png must import as Default (a ParticleSystemRenderer material reads it " +
                "directly via a shader property -- no Sprite sub-asset is ever consulted).");
            Assert.IsTrue(importer.alphaIsTransparency, "flame_01.png needs soft alpha edges, not a hard cutout.");
            Assert.IsFalse(importer.mipmapEnabled, "mipmaps must be off (matches every other art root's convention).");
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, "filter must be Bilinear.");
        }

        [Test]
        public void FlameTexture_Is512x512()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(FlameTexturePath);
            Assert.IsNotNull(tex, $"{FlameTexturePath} not found.");
            Assert.AreEqual(512, tex.width);
            Assert.AreEqual(512, tex.height);
        }

        // ============================== prefab structure ==============================

        [Test]
        public void Prefab_ExistsAndCarriesTheExpectedComponents()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"DefeatBurst prefab not found at {PrefabPath} (run DefeatBurstPrefabBuilder.BuildAll).");

            Assert.IsNotNull(prefab.GetComponent<ParticleSystem>(), "prefab must carry a ParticleSystem.");
            Assert.IsNotNull(prefab.GetComponent<ParticleSystemRenderer>(), "prefab must carry a ParticleSystemRenderer.");
            Assert.IsNotNull(prefab.GetComponent<AbilityEffectLifetime>(),
                "prefab must carry an AbilityEffectLifetime -- the existing pooled-effect idiom this reuses.");
        }

        [Test]
        public void Prefab_RootIsSavedInactive()
        {
            // Pool convention (AbilityEffectPoolTests' own throwaway prefabs do the same): a pooled
            // instance's first real activation happens through AbilityEffectPool.Acquire's
            // SetPositionAndRotation-then-SetActive(true), not at Instantiate time.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            Assert.IsFalse(prefab.activeSelf, "the prefab root must be saved INACTIVE.");
        }


        [Test]
        public void ParticleSystem_MainModule_UsesAuthoredParameters()
        {
            var ps = LoadParticleSystem();
            var main = ps.main;

            Assert.IsFalse(main.loop, "the one-shot effect must not loop.");
            Assert.IsFalse(main.playOnAwake,
                "playOnAwake must be false -- GameController.SpawnDefeatBurst explicitly Play()s on every " +
                "Acquire; true would fire a burst at the prefab's default position before repositioning.");
            Assert.AreEqual(40, main.maxParticles, "the effect must allow all 40 burst particles.");
            Assert.AreEqual(ParticleSystemSimulationSpace.World, main.simulationSpace);
            AssertFloat(main.gravityModifier.constant, 0f, "the effect must not add gravity.");

            const float lifetimeSeconds = 0.4f;
            const float lifetimeRandomness = 0.2f;
            AssertFloat(main.startLifetime.constantMin, lifetimeSeconds * (1f - lifetimeRandomness),
                "minimum lifetime must apply the authored one-sided randomness.");
            AssertFloat(main.startLifetime.constantMax, lifetimeSeconds,
                "maximum lifetime must remain the nominal value; randomness only shortens it.");

            const float minVelocityPxPerSec = 100f;
            const float maxVelocityPxPerSec = 200f;
            float ppu = ViewScale.PixelsPerUnit;
            AssertFloat(main.startSpeed.constantMin, minVelocityPxPerSec / ppu, "minimum speed must be 100 pixels per second.");
            AssertFloat(main.startSpeed.constantMax, maxVelocityPxPerSec / ppu, "maximum speed must be 200 pixels per second.");

            const float minScale = 0.5f;
            const float maxScale = 1.5f;
            var flameTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FlameTexturePath);
            Assert.IsNotNull(flameTexture, $"{FlameTexturePath} not found.");
            float nativeSizeUnits = flameTexture.width / ppu;
            AssertFloat(main.startSize.constantMin, minScale * nativeSizeUnits,
                "minimum size must be half the flame texture's native world width.");
            AssertFloat(main.startSize.constantMax, maxScale * nativeSizeUnits,
                "maximum size must be 1.5 times the flame texture's native world width.");

            AssertFloat(main.startRotation.constantMin, 0f, "minimum start rotation must be zero.");
            AssertFloat(main.startRotation.constantMax, 360f * Mathf.Deg2Rad, "maximum start rotation must cover a full turn.");
        }

        [Test]
        public void ParticleSystem_EmissionModule_IsASingleFortyParticleBurst()
        {
            var ps = LoadParticleSystem();
            var emission = ps.emission;

            Assert.IsTrue(emission.enabled);
            AssertFloat(emission.rateOverTime.constant, 0f, "rateOverTime must be 0 -- ALL 40 particles come from the burst.");

            var bursts = new ParticleSystem.Burst[emission.burstCount];
            emission.GetBursts(bursts);
            Assert.AreEqual(1, bursts.Length, "all particles must emit in one burst.");
            Assert.AreEqual(0f, bursts[0].time, 0.0001f);
            Assert.AreEqual(40, bursts[0].count.constant, "the burst must emit 40 particles.");
        }

        [Test]
        public void ParticleSystem_ShapeModule_UsesFilledRadialCircle()
        {
            var ps = LoadParticleSystem();
            var shape = ps.shape;

            Assert.IsTrue(shape.enabled);
            Assert.AreEqual(ParticleSystemShapeType.Circle, shape.shapeType, "the burst must emit radially in the 2D plane.");
            AssertFloat(shape.radius, 5f / ViewScale.PixelsPerUnit, "emission radius must be 5 pixels.");
            AssertFloat(shape.radiusThickness, 1f, "the emission circle must be filled.");
            AssertFloat(shape.arc, 360f, "the burst must cover the full radial arc.");
        }

        [Test]
        public void ParticleSystem_RotationOverLifetime_UsesAuthoredAngularVelocityRange()
        {
            var ps = LoadParticleSystem();
            var rot = ps.rotationOverLifetime;

            Assert.IsTrue(rot.enabled);
            AssertFloat(rot.z.constantMin, -180f * Mathf.Deg2Rad, "minimum angular velocity must be -180 degrees per second.");
            AssertFloat(rot.z.constantMax, 180f * Mathf.Deg2Rad, "maximum angular velocity must be 180 degrees per second.");
        }

        [Test]
        public void ParticleSystem_SizeOverLifetime_UsesAuthoredScaleCurve()
        {
            var ps = LoadParticleSystem();
            var sizeOverLifetime = ps.sizeOverLifetime;

            Assert.IsTrue(sizeOverLifetime.enabled);
            AssertFloat(sizeOverLifetime.size.curveMultiplier, 1f, "multiplier must be 1 -- startSize alone carries the 0.5-1.5 random range.");

            var keys = sizeOverLifetime.size.curve.keys;
            Assert.AreEqual(3, keys.Length, "the size curve must have exactly three points.");
            AssertKeyframe(keys[0], 0f, 0f);
            AssertKeyframe(keys[1], 0.5f, 0.25f);
            AssertKeyframe(keys[2], 1f, 1f);
        }

        [Test]
        public void ParticleSystem_ColorOverLifetime_UsesAuthoredThreeStopGradient()
        {
            var ps = LoadParticleSystem();
            var colorOverLifetime = ps.colorOverLifetime;

            Assert.IsTrue(colorOverLifetime.enabled);
            var gradient = colorOverLifetime.color.gradient;
            Assert.IsNotNull(gradient);

            var colorKeys = gradient.colorKeys;
            Assert.AreEqual(3, colorKeys.Length, "the gradient must have exactly three color stops.");
            AssertColorClose(colorKeys[0].color, new Color(1f, 0.2f, 0f));
            AssertFloat(colorKeys[0].time, 0f, "first color stop offset.");
            AssertColorClose(colorKeys[1].color, new Color(1f, 0.5f, 0f));
            AssertFloat(colorKeys[1].time, 0.5f, "second color stop offset.");
            AssertColorClose(colorKeys[2].color, new Color(0.5f, 0f, 0f));
            AssertFloat(colorKeys[2].time, 1f, "third color stop offset.");

            var alphaKeys = gradient.alphaKeys;
            Assert.AreEqual(3, alphaKeys.Length, "the gradient must have exactly three alpha stops.");
            AssertFloat(alphaKeys[0].alpha, 1f, "first stop is fully opaque.");
            AssertFloat(alphaKeys[1].alpha, 1f, "second stop is fully opaque.");
            AssertFloat(alphaKeys[2].alpha, 0f, "third stop is fully transparent (the fade-out end).");
        }

        // ============================== renderer + material ==============================

        [Test]
        public void Renderer_IsBillboardedAndRendersAboveGameplaySprites()
        {
            var renderer = LoadRenderer();
            Assert.AreEqual(ParticleSystemRenderMode.Billboard, renderer.renderMode);
            Assert.AreEqual(10, renderer.sortingOrder,
                "must render above every gameplay sprite (highest existing budget entry is HerdView.HeroBodySortingOrder+1 = 3).");
        }

        [Test]
        public void Material_UsesTheUrpParticlesUnlitShader_AdditivelyBlended()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, $"DefeatBurst material not found at {MaterialPath}.");
            Assert.AreEqual("Universal Render Pipeline/Particles/Unlit", material.shader.name);

            Assert.AreEqual(1f, material.GetFloat("_Surface"), "Surface Type must be Transparent (1).");
            Assert.AreEqual(2f, material.GetFloat("_Blend"), "Blend Mode must be Additive (2).");

            // Additive blend factors SetupMaterialBlendMode derives from _Surface/_Blend above --
            // pinned directly so a future edit to those two floats without re-running
            // SetupMaterialBlendMode (e.g. a hand-edit in the Inspector that skips the dropdown) is caught.
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.SrcAlpha, material.GetFloat("_SrcBlend"));
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, material.GetFloat("_DstBlend"));
        }

        [Test]
        public void Renderer_UsesTheDefeatBurstMaterial_WithTheFlameTextureAssigned()
        {
            var renderer = LoadRenderer();
            var material = renderer.sharedMaterial;
            Assert.IsNotNull(material);
            Assert.AreEqual(MaterialPath, AssetDatabase.GetAssetPath(material));

            var texture = material.GetTexture("_BaseMap");
            Assert.IsNotNull(texture, "material's _BaseMap must be assigned.");
            Assert.AreEqual(FlameTexturePath, AssetDatabase.GetAssetPath(texture));
        }

        // ============================== helpers ==============================

        private static ParticleSystem LoadParticleSystem()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"DefeatBurst prefab not found at {PrefabPath}.");
            var ps = prefab.GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, "prefab must carry a ParticleSystem.");
            return ps;
        }

        private static ParticleSystemRenderer LoadRenderer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"DefeatBurst prefab not found at {PrefabPath}.");
            var renderer = prefab.GetComponent<ParticleSystemRenderer>();
            Assert.IsNotNull(renderer, "prefab must carry a ParticleSystemRenderer.");
            return renderer;
        }

        private static void AssertFloat(float actual, float expected, string message)
        {
            Assert.AreEqual(expected, actual, 0.0005f, message);
        }

        private static void AssertKeyframe(Keyframe key, float expectedTime, float expectedValue)
        {
            Assert.AreEqual(expectedTime, key.time, 0.0005f, $"keyframe time (expected {expectedTime}).");
            Assert.AreEqual(expectedValue, key.value, 0.0005f, $"keyframe value at t={expectedTime} (expected {expectedValue}).");
        }

        private static void AssertColorClose(Color actual, Color expected)
        {
            Assert.AreEqual(expected.r, actual.r, 0.005f, "color R channel.");
            Assert.AreEqual(expected.g, actual.g, 0.005f, "color G channel.");
            Assert.AreEqual(expected.b, actual.b, 0.005f, "color B channel.");
        }
    }
}
