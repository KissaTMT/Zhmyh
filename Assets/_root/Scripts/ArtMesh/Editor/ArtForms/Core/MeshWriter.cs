using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    public static partial class MeshShape
    {
        /// <summary>
        /// Записывает вершины и треугольники, затем UV обводки.
        /// Сначала сбрасывает раскладку каналов: иначе при другом числе вершин Unity выбрасывает старый UV.
        /// Вершина с выключенной обводкой не получает нормаль, если все её граничные рёбра сняты.
        /// </summary>
        public static void Write(ArtFormsAsset asset, Vector3[] vertices, int[] triangles)
        {
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null || vertices == null || triangles == null)
                return;

            if (triangles.Length % 3 != 0)
                return;

            for (int i = 0; i < triangles.Length; i++)
            {
                if (triangles[i] < 0 || triangles[i] >= vertices.Length)
                    return;
            }

            mesh.Clear(false);
            mesh.indexFormat = vertices.Length > INDEX_32_VERTEX_THRESHOLD
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 1;
            mesh.SetTriangles(triangles, 0, false);
            Vector2[] outline = OuterNormals(vertices, triangles, asset.VertexOutlined);
            mesh.SetUVs(0, outline);
            mesh.uv = outline;
            ApplyBounds(asset, vertices);
            asset.InvalidateGeometry();
            asset.MarkDataChanged();
            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(asset);
        }

        private static void Commit(ArtFormsAsset asset, List<Vector3> vertices, List<int> triangles)
        {
            Write(asset, vertices.ToArray(), triangles.ToArray());
        }

        private static void ApplyBounds(ArtFormsAsset asset, Vector3[] vertices)
        {
            float halfWidth = 0f;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;

            for (int i = 0; i < vertices.Length; i++)
            {
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(vertices[i].x));
                minY = Mathf.Min(minY, vertices[i].y);
                maxY = Mathf.Max(maxY, vertices[i].y);
                minZ = Mathf.Min(minZ, vertices[i].z);
                maxZ = Mathf.Max(maxZ, vertices[i].z);
            }

            float pad = Mathf.Max(MIN_LATTICE_PAD, (maxY - minY) * LATTICE_PAD_FRACTION);
            asset.LatticeMin = new Vector2(-halfWidth - pad, minY - pad);
            asset.LatticeSize = new Vector2(MIRROR_SPAN * (halfWidth + pad), maxY - minY + MIRROR_SPAN * pad);

            Bounds bounds = new Bounds();
            bounds.SetMinMax(new Vector3(-halfWidth, minY, minZ - BOUNDS_DEPTH), new Vector3(halfWidth, maxY, maxZ + BOUNDS_DEPTH));
            bounds.Expand(bounds.size.magnitude);
            asset.Mesh.bounds = bounds;
        }

        private static Vector2[] OuterNormals(Vector3[] points, int[] triangles, bool[] outlined)
        {
            Vector2[] normals = new Vector2[points.Length];
            Dictionary<long, int> winding = new Dictionary<long, int>();

            for (int triangle = 0; triangle < triangles.Length; triangle += 3)
            {
                AddEdge(winding, triangles[triangle], triangles[triangle + 1]);
                AddEdge(winding, triangles[triangle + 1], triangles[triangle + 2]);
                AddEdge(winding, triangles[triangle + 2], triangles[triangle]);
            }

            Vector2[] tangents = new Vector2[points.Length];

            foreach (KeyValuePair<long, int> edge in winding)
            {
                if (edge.Value == 0)
                    continue;

                int low = (int)(edge.Key >> 32);
                int high = (int)edge.Key;
                int from = edge.Value > 0 ? low : high;
                int to = edge.Value > 0 ? high : low;

                if (ArtFormsOutline.DrawsEdge(outlined, points.Length, from, to) == false)
                    continue;

                Vector2 direction = new Vector2(points[to].x - points[from].x, points[to].y - points[from].y);
                tangents[from] += direction;
                tangents[to] += direction;
            }

            for (int i = 0; i < points.Length; i++)
            {
                Vector2 tangent = tangents[i];

                if (tangent.sqrMagnitude <= NORMAL_EPSILON)
                    continue;

                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                normals[i] = normal.normalized;
            }

            return normals;
        }

        private static void AddEdge(Dictionary<long, int> winding, int from, int to)
        {
            int low = Mathf.Min(from, to);
            int high = Mathf.Max(from, to);
            long key = ((long)low << 32) | (uint)high;
            int sign = from < to ? 1 : -1;

            if (winding.TryGetValue(key, out int current))
                winding[key] = current + sign;
            else
                winding.Add(key, sign);
        }
    }
}
