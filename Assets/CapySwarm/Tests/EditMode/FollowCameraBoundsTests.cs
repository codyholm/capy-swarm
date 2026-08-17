namespace CapySwarm.Tests
{
    using CapySwarm.Rendering;
    using NUnit.Framework;
    using UnityEngine;

    [TestFixture]
    public sealed class FollowCameraBoundsTests
    {
        private static readonly Rect ArenaBounds = new Rect(-50f, -50f, 100f, 100f);

        [Test]
        public void ClampCenterToBounds_KeepsViewportInsideArenaAtEdges()
        {
            Vector2 clamped = FollowCamera.ClampCenterToBounds(
                ArenaBounds,
                new Vector2(100f, -100f),
                orthographicSize: 10f,
                aspect: 0.5f);

            Assert.AreEqual(45f, clamped.x, 0.0001f);
            Assert.AreEqual(-40f, clamped.y, 0.0001f);
        }

        [Test]
        public void ClampCenterToBounds_CentersAxisWhenViewportExceedsArena()
        {
            Vector2 clamped = FollowCamera.ClampCenterToBounds(
                ArenaBounds,
                new Vector2(30f, -30f),
                orthographicSize: 60f,
                aspect: 1f);

            Assert.AreEqual(ArenaBounds.center, clamped);
        }

        [Test]
        public void CaptureViewport_AfterTargetAspectSetup_ReclampsAndRestoresProductionCameraState()
        {
            var cameraObject = new GameObject("FollowCamera_CaptureViewportTest");
            RenderTexture captureTarget = null;
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                FollowCamera followCamera = cameraObject.AddComponent<FollowCamera>();
                // EditMode's headless runner does not reliably invoke Awake for a freshly added
                // MonoBehaviour; production scene loading does, so initialize the same camera seam
                // explicitly before exercising it here.
                typeof(FollowCamera).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(followCamera, null);
                followCamera.SetBounds(ArenaBounds);
                followCamera.RestoreProductionViewport();

                float productionAspect = camera.aspect;
                float productionSize = camera.orthographicSize;
                cameraObject.transform.position = new Vector3(100f, 100f, -10f);

                // Mirror DemoCaptureController.RenderCameraToPngBytes: the explicit target and
                // aspect are established before the FollowCamera capture seam runs.
                captureTarget = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = captureTarget;
                camera.aspect = 1080f / 1920f;
                followCamera.PrepareCaptureViewport(1080f, 1920f);

                Assert.AreEqual(1080f / 1920f, camera.aspect, 0.0001f);
                AssertViewportInsideArena(camera, cameraObject.transform.position, ArenaBounds);

                camera.targetTexture = null;
                camera.ResetAspect();
                followCamera.RestoreProductionViewport();

                Assert.AreEqual(productionAspect, camera.aspect, 0.0001f);
                Assert.AreEqual(productionSize, camera.orthographicSize, 0.0001f);
                AssertViewportInsideArena(camera, cameraObject.transform.position, ArenaBounds);
            }
            finally
            {
                if (captureTarget != null)
                {
                    captureTarget.Release();
                    Object.DestroyImmediate(captureTarget);
                }
                Object.DestroyImmediate(cameraObject);
            }
        }

        private static void AssertViewportInsideArena(Camera camera, Vector3 position, Rect bounds)
        {
            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * camera.aspect;
            Assert.GreaterOrEqual(position.x - halfWidth, bounds.xMin - 0.0001f);
            Assert.LessOrEqual(position.x + halfWidth, bounds.xMax + 0.0001f);
            Assert.GreaterOrEqual(position.y - halfHeight, bounds.yMin - 0.0001f);
            Assert.LessOrEqual(position.y + halfHeight, bounds.yMax + 0.0001f);
        }
    }
}
