using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Runtime
{
    /// <summary>Готовая цепочка в осях персонажа. Буфер переиспользуется, лишние ячейки не читаются.</summary>
    public sealed class ArtConnectionChain
    {
        public Vector3[] Positions = new Vector3[0];
        public Quaternion[] Rotations = new Quaternion[0];
        public float[] Radii = new float[0];
        public Vector2[] SegmentPalette = new Vector2[0];
        public int Count;

        public void Resize(int count)
        {
            Count = count;

            if (Positions.Length < count)
                Positions = new Vector3[count];

            if (Rotations.Length < count)
                Rotations = new Quaternion[count];

            if (Radii.Length < count)
                Radii = new float[count];

            int segmentCount = count > 0 ? count - 1 : 0;

            if (SegmentPalette.Length < segmentCount)
                SegmentPalette = new Vector2[segmentCount];
        }
    }
}
