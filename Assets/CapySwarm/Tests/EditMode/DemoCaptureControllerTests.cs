namespace CapySwarm.Tests
{
    using System.IO;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class DemoCaptureControllerTests
    {
        [TestCase]
        public void CaptureNow_DoesNotConsumeOrRaisePeriodicCaptureLimit()
        {
            var controller = new DemoCaptureController();
            string captureDir = Path.Combine(Path.GetTempPath(), "capy_demo_capture_controller_tests");
            controller.Initialize(captureDir, everyFrames: 1, count: 1);

            controller.TickCapture(viewport: null, elapsedTime: 0f);

            AssertInt(controller.CaptureIndex).IsEqual(1);
            AssertInt(controller.PeriodicCaptureCount).IsEqual(1);
            AssertInt(controller.PeriodicCaptureLimit).IsEqual(1);

            controller.TickCapture(viewport: null, elapsedTime: 0.1f);

            AssertInt(controller.CaptureIndex).IsEqual(1);
            AssertInt(controller.PeriodicCaptureCount).IsEqual(1);
            AssertInt(controller.PeriodicCaptureLimit).IsEqual(1);

            controller.CaptureNow(viewport: null);

            AssertInt(controller.CaptureIndex).IsEqual(2);
            AssertInt(controller.PeriodicCaptureCount).IsEqual(1);
            AssertInt(controller.PeriodicCaptureLimit).IsEqual(1);
        }
    }
}
