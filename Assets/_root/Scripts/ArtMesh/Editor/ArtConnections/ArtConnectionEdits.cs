using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>Правка точек цепи. Рантайм эти операции не публикует.</summary>
    public static class ArtConnectionEdits
    {
        public static void ApplyWorldPose(ArtConnectionAsset asset, Vector3[] positions, Quaternion[] rotations)
        {
            if (asset == null)
                return;

            asset.ApplyWorldPose(positions, rotations);
        }

        public static void ApplyStep(ArtConnectionAsset asset, Vector3 step)
        {
            if (asset == null)
                return;

            asset.ApplyStep(step);
        }

        public static void ApplyRadiusSpan(ArtConnectionAsset asset, int from, int to, float startRadius, float endRadius)
        {
            if (asset == null)
                return;

            asset.ApplyRadiusSpan(from, to, startRadius, endRadius);
        }

        public static void AddPoint(ArtConnectionAsset asset)
        {
            if (asset == null)
                return;

            asset.AddPoint();
        }

        public static void RemovePointAt(ArtConnectionAsset asset, int index)
        {
            if (asset == null)
                return;

            asset.RemovePointAt(index);
        }

        public static void ApplyPointOrder(ArtConnectionAsset asset, ArtConnectionPoint[] previousOrder, Vector3[] worldPositions, Quaternion[] worldRotations)
        {
            if (asset == null)
                return;

            asset.ApplyPointOrder(previousOrder, worldPositions, worldRotations);
        }
    }
}
