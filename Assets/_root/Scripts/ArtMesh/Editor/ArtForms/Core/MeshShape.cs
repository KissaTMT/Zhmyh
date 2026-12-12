using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>
    /// Правка базового меша: сдвиг, вставка на ребро и удаление вершины.
    /// Дельты видов сохраняются для оставшихся вершин: новая вершина получает нулевую дельту.
    /// </summary>
    public static partial class MeshShape
    {
        private const float SEAM_EPSILON = 1e-4f;
        private const float Y_MERGE = 1e-3f;
        private const float AREA_EPSILON = 1e-10f;
        private const float BOUNDS_DEPTH = 0.1f;
        private const float MIN_LATTICE_PAD = 0.05f;
        private const float LATTICE_PAD_FRACTION = 0.15f;
        private const float MIRROR_SPAN = 2f;
        private const float NORMAL_EPSILON = 1e-12f;
        private const int INSIDE_EPSILON_SCALE = 1;
        private const int INDEX_32_VERTEX_THRESHOLD = 65000;

        public static void Move(ArtFormsAsset asset, int index, Vector3 position)
        {
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null)
                return;

            Vector3[] vertices = mesh.vertices;

            if (index < 0 || index >= vertices.Length)
                return;

            if (vertices[index] == position)
                return;

            vertices[index] = position;
            ApplyPositions(asset, vertices);
        }

        public static void ApplyPositions(ArtFormsAsset asset, Vector3[] vertices)
        {
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null || vertices == null || vertices.Length != mesh.vertexCount)
                return;

            Undo.RecordObject(mesh, "Move shape vertices");
            Undo.RecordObject(asset, "Move shape vertices");
            int[] triangles = mesh.triangles;
            Write(asset, vertices, triangles);
        }

        public static int Add(ArtFormsAsset asset, Vector3 position)
        {
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null)
                return -1;

            List<Vector3> vertices = new List<Vector3>(mesh.vertices);
            int index = vertices.Count;
            vertices.Add(position);
            Undo.RecordObject(mesh, "Add shape vertex");
            Undo.RecordObject(asset, "Add shape vertex");
            GrowDeltas(asset, index, vertices.Count);
            GrowOutline(asset, index, vertices.Count);
            Commit(asset, vertices, new List<int>(mesh.triangles));
            return index;
        }
    }
}
