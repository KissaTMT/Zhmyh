using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using NUnit.Framework;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Tests
{
    public sealed class ArtMeshSamplerTests
    {
        private const float TOLERANCE = 0.0001f;

        [Test]
        public void EmptyTrackStaysIdentity()
        {
            ArtMeshPose pose = ArtMeshSampler.Sample(new ArtMeshTrack(), 0.5f, true);

            Assert.AreEqual(Vector3.zero, pose.Position);
            Assert.AreEqual(Quaternion.identity, pose.Rotation);
            Assert.AreEqual(Vector3.one, pose.Scale);
        }

        [Test]
        public void SingleKeyHolds()
        {
            ArtMeshTrack track = Track(Key(0.2f, Position(3f)));
            ArtMeshPose pose = ArtMeshSampler.Sample(track, 0.9f, true);

            Assert.AreEqual(3f, pose.Position.x, TOLERANCE);
        }

        [Test]
        public void LoopWrapsFromLastKeyToFirst()
        {
            ArtMeshTrack track = Track(Key(0f, Position(0f)), Key(0.5f, Position(10f)));
            ArtMeshPose pose = ArtMeshSampler.Sample(track, 0.75f, true);

            Assert.AreEqual(5f, pose.Position.x, TOLERANCE);
        }

        [Test]
        public void OpenClipHoldsOutsideAndBlendsInside()
        {
            ArtMeshTrack track = Track(Key(0.25f, Position(0f)), Key(0.75f, Position(10f)));

            Assert.AreEqual(0f, ArtMeshSampler.Sample(track, 0f, false).Position.x, TOLERANCE);
            Assert.AreEqual(5f, ArtMeshSampler.Sample(track, 0.5f, false).Position.x, TOLERANCE);
            Assert.AreEqual(10f, ArtMeshSampler.Sample(track, 1f, false).Position.x, TOLERANCE);
        }

        [Test]
        public void CrossfadeUsesPoseLerp()
        {
            ArtMeshPose blended = ArtMeshPose.Lerp(Position(0f), Position(10f), 0.25f);

            Assert.AreEqual(2.5f, blended.Position.x, TOLERANCE);
            Assert.AreEqual(10f, ArtMeshPose.Lerp(Position(0f), Position(10f), 1f).Position.x, TOLERANCE);
        }

        [Test]
        public void AdditivesSumAfterTheBase()
        {
            ArtMeshPose sum = ArtMeshPose.Add(Position(2f), Position(3f));
            ArtMeshPose wide = ArtMeshPose.Identity;
            wide.Scale = new Vector3(2f, 2f, 2f);
            ArtMeshPose narrow = ArtMeshPose.Identity;
            narrow.Scale = new Vector3(0.5f, 1f, 1f);
            ArtMeshPose scaled = ArtMeshPose.Add(wide, narrow);

            Assert.AreEqual(5f, sum.Position.x, TOLERANCE);
            Assert.AreEqual(1f, scaled.Scale.x, TOLERANCE);
            Assert.AreEqual(2f, scaled.Scale.y, TOLERANCE);
            Assert.AreEqual(2f, scaled.Scale.z, TOLERANCE);
        }

        [Test]
        public void NormalizedRunsFromEndToStart()
        {
            ArtMeshClip clip = ScriptableObject.CreateInstance<ArtMeshClip>();
            clip.SetTiming(2f, false, 1f);

            Assert.AreEqual(1f, ArtMeshSampler.Normalized(clip, 2f), TOLERANCE);
            Assert.AreEqual(0.5f, ArtMeshSampler.Normalized(clip, 1f), TOLERANCE);
            Assert.AreEqual(0f, ArtMeshSampler.Normalized(clip, 0f), TOLERANCE);

            UnityEngine.Object.DestroyImmediate(clip);
        }

        [Test]
        public void PoseBoneRollIsAroundForward()
        {
            float roll = ArtMeshPoseMath.RollOf(Quaternion.AngleAxis(30f, Vector3.forward));

            Assert.AreEqual(30f, roll, TOLERANCE);
        }

        [Test]
        public void CardRollAfterYawKeepsLocalDepth()
        {
            const float YAW_DEGREES = 90f;
            const float ROLL_DEGREES = 30f;
            Vector3 local = new Vector3(2f, -8f, 0.5f);
            GameObject cardObject = new GameObject("card");
            GameObject oldParentObject = new GameObject("old-parent");
            GameObject oldCardObject = new GameObject("old-card");

            try
            {
                Transform card = cardObject.transform;
                card.localRotation = Quaternion.Euler(0f, YAW_DEGREES, 0f);
                Vector3 viewForward = card.forward;
                float depth = DepthAlong(card, local, viewForward);

                ArtMeshPoseMath.ApplyCardRoll(card, ROLL_DEGREES);

                Assert.AreEqual(depth, DepthAlong(card, local, card.forward), TOLERANCE);

                Transform oldCard = oldCardObject.transform;
                oldCard.SetParent(oldParentObject.transform, false);
                oldParentObject.transform.localRotation = Quaternion.AngleAxis(ROLL_DEGREES, Vector3.forward);
                oldCard.localRotation = Quaternion.Euler(0f, YAW_DEGREES, 0f);

                Assert.Greater(Mathf.Abs(DepthAlong(oldCard, local, viewForward) - depth), TOLERANCE);
            }
            finally
            {
                Object.DestroyImmediate(cardObject);
                Object.DestroyImmediate(oldCardObject);
                Object.DestroyImmediate(oldParentObject);
            }
        }

        [Test]
        public void ChainPointDeltaIsAddedBeforeTheTube()
        {
            ArtConnectionAsset asset = ScriptableObject.CreateInstance<ArtConnectionAsset>();

            try
            {
                asset.Points.Add(Point(Vector3.zero, Quaternion.identity));
                asset.Points.Add(Point(new Vector3(0f, 0f, 1f), Quaternion.identity));
                Vector3[] positions = new Vector3[2];
                Quaternion[] rotations = new Quaternion[2];
                Vector3[] positionDeltas = { Vector3.zero, new Vector3(0f, 1f, 0f) };
                Quaternion[] rotationDeltas = { Quaternion.identity, Quaternion.identity };
                asset.CopyWorldPoseAdditive(positionDeltas, rotationDeltas, positions, rotations);

                Assert.AreEqual(0f, positions[1].x, TOLERANCE);
                Assert.AreEqual(1f, positions[1].y, TOLERANCE);
                Assert.AreEqual(1f, positions[1].z, TOLERANCE);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        private static float DepthAlong(Transform card, Vector3 local, Vector3 forward)
        {
            return Vector3.Dot(card.TransformDirection(local), forward);
        }

        private static ArtMeshTrack Track(params ArtMeshKey[] keys)
        {
            ArtMeshTrack track = new ArtMeshTrack();

            for (int i = 0; i < keys.Length; i++)
                track.Keys.Add(keys[i]);

            return track;
        }

        private static ArtMeshKey Key(float time, ArtMeshPose pose)
        {
            return new ArtMeshKey { Time = time, Pose = pose };
        }

        private static ArtMeshPose Position(float x)
        {
            ArtMeshPose pose = ArtMeshPose.Identity;
            pose.Position = new Vector3(x, 0f, 0f);
            return pose;
        }

        private static ArtConnectionPoint Point(Vector3 position, Quaternion rotation)
        {
            ArtConnectionPoint point = new ArtConnectionPoint();
            point.Position = position;
            point.Rotation = rotation;
            return point;
        }
    }
}
