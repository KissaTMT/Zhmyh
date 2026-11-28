using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>Прочитанные из меша данные для CPU-вычислений: базовые позиции и треугольники.</summary>
    public sealed class ArtFormsGeometry
    {
        public readonly Mesh Mesh;
        public readonly Vector3[] BasePos;
        public readonly int[] Triangles;

        private ArtFormsGeometry(Mesh mesh, Vector3[] basePositions, int[] triangles)
        {
            Mesh = mesh;
            BasePos = basePositions;
            Triangles = triangles;
        }

        public int VertexCount => BasePos.Length;

        public bool IsValid => BasePos.Length > 0;

        public bool IsFor(Mesh m) => m != null && Mesh == m && m.vertexCount == BasePos.Length;

        public static ArtFormsGeometry FromMesh(Mesh m) => new ArtFormsGeometry(m, m.vertices, m.GetTriangles(0));
    }
}
