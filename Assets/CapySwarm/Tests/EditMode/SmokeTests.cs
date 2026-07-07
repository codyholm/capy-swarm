using NUnit.Framework;
using CapySwarm.Types;
using static CapySwarm.Testing.Assertions;

namespace CapySwarm.Tests.EditMode
{
    [TestFixture]
    public class SmokeTests
    {
        [Test]
        public void Gate_IsWired()
        {
            AssertBool(true).IsTrue();
            AssertInt(2).IsEqual(2).IsGreater(1).IsBetween(0, 5);
        }

        [Test]
        public void RuntimeAssembly_IsReferenceable()
        {
            var marker = new RuntimeMarker();
            AssertThat(marker).IsNotNull().IsInstanceOf<RuntimeMarker>();
        }
    }
}
