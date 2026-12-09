using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.Environment.Editor
{
    public sealed class ClearingMeshDraft
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();

        public int AddVertex(Vector3 position, Vector3 normal, Vector2 uv, Color color)
        {
            int index = _vertices.Count;
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            _colors.Add(color);
            return index;
        }

        public void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 desiredNormal, Color color)
        {
            Vector3 face = Vector3.Cross(b - a, c - a);

            if (Vector3.Dot(face, desiredNormal) < 0f)
            {
                Vector3 swap = b;
                b = c;
                c = swap;
                face = -face;
            }

            Vector3 normal = face.sqrMagnitude > 0f ? face.normalized : desiredNormal.normalized;
            int indexA = AddVertex(a, normal, new Vector2(0f, 0f), color);
            int indexB = AddVertex(b, normal, new Vector2(1f, 0f), color);
            int indexC = AddVertex(c, normal, new Vector2(0.5f, 1f), color);
            AddTriangle(indexA, indexB, indexC);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 desiredNormal, Color color)
        {
            Vector3 face = Vector3.Cross(b - a, d - a);
            bool facesDesired = Vector3.Dot(face, desiredNormal) >= 0f;
            Vector3 normal = face.sqrMagnitude > 0f ? face.normalized : desiredNormal.normalized;

            if (facesDesired == false)
            {
                normal = -normal;
            }

            int indexA = AddVertex(a, normal, new Vector2(0f, 0f), color);
            int indexB = AddVertex(b, normal, new Vector2(1f, 0f), color);
            int indexC = AddVertex(c, normal, new Vector2(1f, 1f), color);
            int indexD = AddVertex(d, normal, new Vector2(0f, 1f), color);

            if (facesDesired)
            {
                AddTriangle(indexA, indexB, indexC);
                AddTriangle(indexA, indexC, indexD);
            }
            else
            {
                AddTriangle(indexA, indexD, indexC);
                AddTriangle(indexA, indexC, indexB);
            }
        }

        public Mesh ToMesh(string meshName)
        {
            Mesh mesh = new Mesh();
            mesh.name = meshName;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
