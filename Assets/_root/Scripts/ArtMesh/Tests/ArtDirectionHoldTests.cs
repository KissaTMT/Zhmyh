using _root.Scripts.ArtMesh.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Tests
{
    public sealed class ArtDirectionHoldTests
    {
        private const float TOLERANCE = 0.0001f;
        private const int SPACE_ID = 1;
        private const float NEAR_DEGREES = 1f;
        private const float FAR_DEGREES = 5f;

        [Test]
        public void NearDirectionStaysAndFarDirectionReplaces()
        {
            ArtDirectionHold hold = new ArtDirectionHold();
            Vector3 remembered = Direction(0f);
            hold.Filter(SPACE_ID, remembered);

            Vector3 near = hold.Filter(SPACE_ID, Direction(NEAR_DEGREES));
            Vector3 far = hold.Filter(SPACE_ID, Direction(FAR_DEGREES));

            AssertClose(remembered, near);
            AssertClose(Direction(FAR_DEGREES), far);
        }

        private static Vector3 Direction(float yawDegrees)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        }

        private static void AssertClose(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, TOLERANCE);
            Assert.AreEqual(expected.y, actual.y, TOLERANCE);
            Assert.AreEqual(expected.z, actual.z, TOLERANCE);
        }
    }
}
