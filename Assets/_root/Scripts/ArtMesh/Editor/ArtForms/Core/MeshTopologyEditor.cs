using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    public static partial class MeshShape
    {
        public static bool TrySetTriangle(ArtFormsAsset asset, int triangle, int a, int b, int c, out string error)
        {
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;
            int[] triangles = mesh != null ? mesh.triangles : null;
            int vertexCount = mesh != null ? mesh.vertexCount : 0;
            int start = triangle * 3;

            if (mesh == null || triangles == null || start < 0 || start + 2 >= triangles.Length)
            {
                error = "No triangle is selected.";
                return false;
            }

            if (Fits(a, b, c, vertexCount) == false)
            {
                error = "Triangle indices are outside the vertex list.";
                return false;
            }

            triangles[start] = a;
            triangles[start + 1] = b;
            triangles[start + 2] = c;
            Undo.RecordObject(mesh, "Edit shape triangle");
            Undo.RecordObject(asset, "Edit shape triangle");
            Commit(asset, new List<Vector3>(mesh.vertices), new List<int>(triangles));
            return true;
        }

        public static bool TryAddTriangle(ArtFormsAsset asset, int a, int b, int c, out string error)
        {
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null)
            {
                error = "The mesh is not built.";
                return false;
            }

            if (Fits(a, b, c, mesh.vertexCount) == false)
            {
                error = "Triangle indices are outside the vertex list.";
                return false;
            }

            List<int> triangles = new List<int>(mesh.triangles);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            Undo.RecordObject(mesh, "Add shape triangle");
            Undo.RecordObject(asset, "Add shape triangle");
            Commit(asset, new List<Vector3>(mesh.vertices), triangles);
            return true;
        }

        public static bool TryRemoveTriangle(ArtFormsAsset asset, int triangle, out string error)
        {
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;
            int[] current = mesh != null ? mesh.triangles : null;
            int start = triangle * 3;

            if (mesh == null || current == null || start < 0 || start + 2 >= current.Length)
            {
                error = "No triangle is selected.";
                return false;
            }

            List<int> triangles = new List<int>(current.Length - 3);

            for (int i = 0; i < current.Length; i++)
            {
                if (i >= start && i < start + 3)
                    continue;

                triangles.Add(current[i]);
            }

            Undo.RecordObject(mesh, "Remove shape triangle");
            Undo.RecordObject(asset, "Remove shape triangle");
            Commit(asset, new List<Vector3>(mesh.vertices), triangles);
            return true;
        }

        private static bool Fits(int a, int b, int c, int vertexCount)
        {
            return a >= 0 && b >= 0 && c >= 0 && a < vertexCount && b < vertexCount && c < vertexCount && a != b && b != c && c != a;
        }

        public static bool TrySplitEdge(ArtFormsAsset asset, int first, int second, Vector3 position, out string error)
        {
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null)
            {
                error = "The mesh is not built.";
                return false;
            }

            int[] triangles = mesh.triangles;
            Vector3[] vertices = mesh.vertices;

            if (first < 0 || second < 0 || first >= vertices.Length || second >= vertices.Length || first == second)
            {
                error = "Pick an edge of the mesh.";
                return false;
            }

            bool found = false;

            for (int triangle = 0; triangle < triangles.Length; triangle += 3)
            {
                if (UsesEdge(triangles, triangle, first, second))
                {
                    found = true;
                    break;
                }
            }

            if (found == false)
            {
                error = "These vertices are not connected by an edge.";
                return false;
            }

            List<Vector3> nextVertices = new List<Vector3>(vertices);
            nextVertices.Add(position);
            int inserted = vertices.Length;
            List<int> nextTriangles = new List<int>(triangles.Length + 6);

            for (int triangle = 0; triangle < triangles.Length; triangle += 3)
            {
                int a = triangles[triangle];
                int b = triangles[triangle + 1];
                int c = triangles[triangle + 2];

                if (UsesEdge(triangles, triangle, first, second) == false)
                {
                    nextTriangles.Add(a);
                    nextTriangles.Add(b);
                    nextTriangles.Add(c);
                    continue;
                }

                int third = a != first && a != second ? a : b != first && b != second ? b : c;
                int start = EdgeStart(a, b, c, first, second);
                int end = start == first ? second : first;
                nextTriangles.Add(start);
                nextTriangles.Add(inserted);
                nextTriangles.Add(third);
                nextTriangles.Add(inserted);
                nextTriangles.Add(end);
                nextTriangles.Add(third);
            }

            bool drew = ArtFormsOutline.DrawsEdge(asset.VertexOutlined, vertices.Length, first, second);
            Undo.RecordObject(mesh, "Add shape vertex");
            Undo.RecordObject(asset, "Add shape vertex");
            GrowDeltas(asset, vertices.Length, inserted + 1);
            GrowOutline(asset, vertices.Length, inserted + 1);

            if (drew == false)
            {
                SetBare(asset, inserted + 1, inserted);
            }

            Commit(asset, nextVertices, nextTriangles);
            return true;
        }

        public static bool TryRemove(ArtFormsAsset asset, int index, out string error)
        {
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null)
            {
                error = "The mesh is not built.";
                return false;
            }

            Vector3[] vertices = mesh.vertices;

            if (vertices.Length <= 3)
            {
                error = "At least three vertices have to stay.";
                return false;
            }

            if (index < 0 || index >= vertices.Length)
            {
                error = "No vertex is selected.";
                return false;
            }

            int[] triangles = mesh.triangles;
            bool referenced = References(triangles, index);
            List<int> loop = null;
            bool closed = false;

            if (referenced && TryLink(triangles, index, out loop, out closed) == false)
            {
                error = "The vertex is not part of a single outline.";
                return false;
            }

            List<int> nextTriangles = new List<int>();

            for (int triangle = 0; triangle < triangles.Length; triangle += 3)
            {
                int a = triangles[triangle];
                int b = triangles[triangle + 1];
                int c = triangles[triangle + 2];

                if (a == index || b == index || c == index)
                    continue;

                nextTriangles.Add(a);
                nextTriangles.Add(b);
                nextTriangles.Add(c);
            }

            if (closed)
                Fill(vertices, loop, nextTriangles);

            List<Vector3> nextVertices = new List<Vector3>(vertices.Length - 1);
            int[] remap = new int[vertices.Length];

            for (int i = 0; i < vertices.Length; i++)
            {
                if (i == index)
                {
                    remap[i] = -1;
                    continue;
                }

                remap[i] = nextVertices.Count;
                nextVertices.Add(vertices[i]);
            }

            List<int> remapped = new List<int>();

            for (int i = 0; i < nextTriangles.Count; i += 3)
            {
                int a = remap[nextTriangles[i]];
                int b = remap[nextTriangles[i + 1]];
                int c = remap[nextTriangles[i + 2]];

                if (a < 0 || b < 0 || c < 0)
                    continue;

                remapped.Add(a);
                remapped.Add(b);
                remapped.Add(c);
            }

            Undo.RecordObject(mesh, "Remove shape vertex");
            Undo.RecordObject(asset, "Remove shape vertex");
            ShrinkDeltas(asset, index);
            ShrinkOutline(asset, index);
            Commit(asset, nextVertices, remapped);
            return true;
        }

        /// <summary>
        /// На радиальной сетке из одного кольца вставляет вершины на вертикали x = 0
        /// и заново зашивает левую и правую половины к этой линии.
        /// </summary>
        public static bool TryInsertDivider(ArtFormsAsset asset, out int[] seamIndices, out int[] positiveRim, out int[] negativeRim, out string error)
        {
            seamIndices = null;
            positiveRim = null;
            negativeRim = null;
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;
            ArtFormsTopology topology = asset != null ? asset.Topology : null;

            if (mesh == null || topology == null)
            {
                error = "The mesh is not built.";
                return false;
            }

            int rays = topology.Rays;
            int rings = topology.Rings;

            if (rings != 1 || rays < 4 || (rays % 2) != 0 || topology.IsRadialFor(mesh.vertexCount) == false)
            {
                error = "The divider needs a radial mesh with one ring and an even ray count.";
                return false;
            }

            Vector3[] source = mesh.vertices;
            int top = 1;
            int bottom = 1 + rays / 2;
            source[0].x = 0f;
            source[top].x = 0f;
            source[bottom].x = 0f;
            float topY = source[top].y;
            float bottomY = source[bottom].y;

            if (topY - bottomY <= Y_MERGE)
            {
                error = "The mesh has no vertical span.";
                return false;
            }

            List<Vector3> vertices = new List<Vector3>(source);
            List<int> seam = new List<int>();

            for (int i = 0; i < source.Length; i++)
            {
                if (Mathf.Abs(source[i].x) <= SEAM_EPSILON && source[i].y >= bottomY - Y_MERGE && source[i].y <= topY + Y_MERGE)
                    seam.Add(i);
            }

            for (int ray = 0; ray < rays; ray++)
            {
                float y = source[1 + ray].y;

                if (y <= bottomY + Y_MERGE || y >= topY - Y_MERGE)
                    continue;

                if (HasSeamY(vertices, seam, y))
                    continue;

                seam.Add(vertices.Count);
                vertices.Add(new Vector3(0f, y, 0f));
            }

            seam.Sort((left, right) => vertices[right].y.CompareTo(vertices[left].y));
            List<int> right = new List<int> { seam[0] };

            for (int ray = 1; ray < rays / 2; ray++)
                right.Add(1 + ray);

            right.Add(seam[seam.Count - 1]);
            List<int> left = new List<int> { seam[0] };

            for (int ray = rays - 1; ray > rays / 2; ray--)
                left.Add(1 + ray);

            left.Add(seam[seam.Count - 1]);
            List<int> triangles = new List<int>();
            Stitch(vertices, triangles, seam, right);
            Stitch(vertices, triangles, seam, left);

            if (triangles.Count < 3)
            {
                error = "The halves could not be stitched.";
                return false;
            }

            seamIndices = seam.ToArray();
            positiveRim = RayRange(1, rays / 2 - 1);
            negativeRim = RayRange(rays - 1, rays / 2 + 1);
            Undo.RecordObject(mesh, "Insert shape divider");
            Undo.RecordObject(asset, "Insert shape divider");
            GrowDeltas(asset, source.Length, vertices.Count);
            GrowOutline(asset, source.Length, vertices.Count);
            Commit(asset, vertices, triangles);
            return true;
        }
    }
}
