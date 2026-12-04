using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Правка базового меша: сдвиг, вставка на ребро и удаление вершины.
    /// Дельты видов сохраняются для оставшихся вершин: новая вершина получает нулевую дельту.
    /// </summary>
    public static class MeshShape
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

        /// <summary>
        /// Добавляет отдельную половину: свои вершины и треугольники, без общих рёбер с уже построенной радиальной сеткой.
        /// Шов и внешний край возвращаются индексами новой части.
        /// </summary>
        public static bool TryAppendProfile(ArtFormsAsset asset, out int[] seam, out int[] rim, out string error)
        {
            seam = null;
            rim = null;
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;
            ArtFormsTopology topology = asset != null ? asset.Topology : null;

            if (mesh == null || topology == null || topology.IsRadialFor(mesh.vertexCount) == false)
            {
                error = "The profile needs a radial mesh.";
                return false;
            }

            int rays = topology.Rays;

            if (topology.Rings != 1 || rays < 4 || (rays % 2) != 0)
            {
                error = "The profile needs one ring and an even ray count.";
                return false;
            }

            Vector3[] source = mesh.vertices;
            int top = 1;
            int bottom = 1 + rays / 2;
            float topY = source[top].y;
            float bottomY = source[bottom].y;

            if (topY - bottomY <= Y_MERGE)
            {
                error = "The mesh has no vertical span.";
                return false;
            }

            List<float> heights = new List<float>();

            for (int ray = 0; ray < rays; ray++)
            {
                float y = source[1 + ray].y;

                if (y <= bottomY + Y_MERGE || y >= topY - Y_MERGE)
                    continue;

                if (ContainsHeight(heights, y))
                    continue;

                heights.Add(y);
            }

            heights.Sort((left, right) => right.CompareTo(left));
            List<Vector3> vertices = new List<Vector3>(source);
            List<int> seamList = new List<int>();
            seamList.Add(vertices.Count);
            vertices.Add(new Vector3(0f, topY, 0f));

            for (int i = 0; i < heights.Count; i++)
            {
                seamList.Add(vertices.Count);
                vertices.Add(new Vector3(0f, heights[i], 0f));
            }

            seamList.Add(vertices.Count);
            vertices.Add(new Vector3(0f, bottomY, 0f));
            int[] radialRim = RayRange(1, rays / 2 - 1);
            int[] profileRim = new int[radialRim.Length];

            for (int i = 0; i < radialRim.Length; i++)
            {
                profileRim[i] = vertices.Count;
                vertices.Add(source[radialRim[i]]);
            }

            List<int> edge = new List<int> { seamList[0] };
            edge.AddRange(profileRim);
            edge.Add(seamList[seamList.Count - 1]);
            List<int> triangles = new List<int>(mesh.triangles);
            int triangleCount = triangles.Count;
            Stitch(vertices, triangles, seamList, edge);

            if (triangles.Count <= triangleCount)
            {
                error = "The profile could not be stitched.";
                return false;
            }

            seam = seamList.ToArray();
            rim = profileRim;
            Undo.RecordObject(mesh, "Append profile");
            Undo.RecordObject(asset, "Append profile");
            GrowDeltas(asset, source.Length, vertices.Count);
            asset.VertexOutlined = OpenSeamOutline(vertices.Count, seam, asset.VertexOutlined);
            Commit(asset, vertices, triangles);
            return true;
        }

        /// <summary>Профиль без радиальной сетки: шов и копии правого края, индексы внутри возвращённых вершин.</summary>
        public static bool TryBuildProfile(Vector3[] radial, int rays, out Vector3[] vertices, out int[] triangles, out int[] seam, out int[] rim, out string error)
        {
            vertices = null;
            triangles = null;
            seam = null;
            rim = null;
            error = null;

            if (radial == null || rays < 4 || (rays % 2) != 0 || radial.Length < 1 + rays)
            {
                error = "The profile needs one ring and an even ray count.";
                return false;
            }

            int top = 1;
            int bottom = 1 + rays / 2;
            float topY = radial[top].y;
            float bottomY = radial[bottom].y;

            if (topY - bottomY <= Y_MERGE)
            {
                error = "The mesh has no vertical span.";
                return false;
            }

            List<float> heights = new List<float>();

            for (int ray = 0; ray < rays; ray++)
            {
                float y = radial[1 + ray].y;

                if (y <= bottomY + Y_MERGE || y >= topY - Y_MERGE)
                    continue;

                if (ContainsHeight(heights, y))
                    continue;

                heights.Add(y);
            }

            heights.Sort((left, right) => right.CompareTo(left));
            List<Vector3> profile = new List<Vector3>();
            List<int> seamList = new List<int>();
            seamList.Add(profile.Count);
            profile.Add(new Vector3(0f, topY, 0f));

            for (int i = 0; i < heights.Count; i++)
            {
                seamList.Add(profile.Count);
                profile.Add(new Vector3(0f, heights[i], 0f));
            }

            seamList.Add(profile.Count);
            profile.Add(new Vector3(0f, bottomY, 0f));
            int[] radialRim = RayRange(1, rays / 2 - 1);
            int[] profileRim = new int[radialRim.Length];

            for (int i = 0; i < radialRim.Length; i++)
            {
                profileRim[i] = profile.Count;
                profile.Add(radial[radialRim[i]]);
            }

            List<int> edge = new List<int> { seamList[0] };
            edge.AddRange(profileRim);
            edge.Add(seamList[seamList.Count - 1]);
            List<int> profileTriangles = new List<int>();
            Stitch(profile, profileTriangles, seamList, edge);

            if (profileTriangles.Count < 3)
            {
                error = "The profile could not be stitched.";
                return false;
            }

            vertices = profile.ToArray();
            triangles = profileTriangles.ToArray();
            seam = seamList.ToArray();
            rim = profileRim;
            return true;
        }

        public static void Overwrite(ArtFormsAsset asset, Vector3[] vertices, int[] triangles)
        {
            Overwrite(asset, vertices, triangles, asset != null ? asset.VertexOutlined : null);
        }

        /// <summary>Заменяет меш и маску обводки. Маска пишется после Undo, чтобы отмена вернула прежнюю.</summary>
        public static void Overwrite(ArtFormsAsset asset, Vector3[] vertices, int[] triangles, bool[] outlined)
        {
            Mesh mesh = asset.Mesh;
            bool created = mesh == null || AssetDatabase.IsSubAsset(mesh) == false;

            if (created)
            {
                mesh = new Mesh { name = asset.name + "_Mesh" };
                AssetDatabase.AddObjectToAsset(mesh, asset);
                asset.Mesh = mesh;
            }

            Undo.RecordObject(mesh, "Compose forms");
            Undo.RecordObject(asset, "Compose forms");
            asset.VertexOutlined = outlined;
            mesh.name = asset.name + "_Mesh";
            Write(asset, vertices, triangles);
        }

        /// <summary>Обводка включена. Нет маски или другая длина — тоже включена.</summary>
        public static bool IsOutlined(ArtFormsAsset asset, int index)
        {
            int count = asset != null && asset.Mesh != null ? asset.Mesh.vertexCount : 0;
            bool[] outlined = asset != null ? asset.VertexOutlined : null;
            return ArtFormsOutline.IsOutlined(outlined, count, index);
        }

        /// <summary>Включает или выключает обводку. Ребро рисуется, только если она включена на обоих концах.</summary>
        public static void SetOutlined(ArtFormsAsset asset, List<int> indices, bool outlined)
        {
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null || indices == null || indices.Count == 0)
                return;

            int count = mesh.vertexCount;
            bool changed = false;

            for (int i = 0; i < indices.Count; i++)
            {
                int index = indices[i];

                if (index < 0 || index >= count)
                    continue;

                if (ArtFormsOutline.IsOutlined(asset.VertexOutlined, count, index) == outlined)
                    continue;

                changed = true;
                break;
            }

            if (changed == false)
            {
                return;
            }

            Undo.RecordObject(mesh, "Edit outline");
            Undo.RecordObject(asset, "Edit outline");
            bool[] mask = EnsureOutline(asset, count);

            for (int i = 0; i < indices.Count; i++)
            {
                int index = indices[i];

                if (index < 0 || index >= count)
                    continue;

                mask[index] = outlined;
            }

            if (AnyBare(mask) == false)
                asset.VertexOutlined = null;

            Write(asset, mesh.vertices, mesh.triangles);
        }

        /// <summary>
        /// Маска для половины: внутренние вершины шва без обводки, крайние остаются,
        /// чтобы обводка внешнего края доходила до углов. existing короче нового меша дополняется включёнными.
        /// </summary>
        public static bool[] OpenSeamOutline(int vertexCount, int[] seam, bool[] existing)
        {
            if (vertexCount <= 0)
                return null;

            bool[] mask = new bool[vertexCount];

            for (int i = 0; i < vertexCount; i++)
            {
                bool keep = true;

                if (existing != null && i < existing.Length)
                    keep = existing[i];

                mask[i] = keep;
            }

            if (seam != null && seam.Length >= 3)
            {
                for (int i = 1; i < seam.Length - 1; i++)
                {
                    int index = seam[i];

                    if (index < 0 || index >= vertexCount)
                        continue;

                    mask[index] = false;
                }
            }

            if (AnyBare(mask) == false)
                return null;

            return mask;
        }

        private static bool ContainsHeight(List<float> heights, float y)
        {
            for (int i = 0; i < heights.Count; i++)
            {
                if (Mathf.Abs(heights[i] - y) <= Y_MERGE)
                    return true;
            }

            return false;
        }

        private static int[] RayRange(int firstRay, int lastRay)
        {
            int step = firstRay <= lastRay ? 1 : -1;
            int count = Mathf.Abs(lastRay - firstRay) + 1;
            int[] indices = new int[count];

            for (int i = 0; i < count; i++)
                indices[i] = 1 + firstRay + i * step;

            return indices;
        }

        private static void Stitch(List<Vector3> vertices, List<int> triangles, List<int> seam, List<int> rim)
        {
            int seamIndex = 0;
            int rimIndex = 0;

            while (seamIndex < seam.Count - 1 || rimIndex < rim.Count - 1)
            {
                bool canSeam = seamIndex < seam.Count - 1;
                bool canRim = rimIndex < rim.Count - 1;
                bool advanceSeam;

                if (canSeam == false)
                    advanceSeam = false;
                else if (canRim == false)
                    advanceSeam = true;
                else
                {
                    float seamT = (float)(seamIndex + 1) / (seam.Count - 1);
                    float rimT = (float)(rimIndex + 1) / (rim.Count - 1);
                    advanceSeam = seamT <= rimT;
                }

                if (advanceSeam)
                {
                    AddClockwise(vertices, triangles, seam[seamIndex], seam[seamIndex + 1], rim[rimIndex]);
                    seamIndex++;
                }
                else
                {
                    AddClockwise(vertices, triangles, seam[seamIndex], rim[rimIndex], rim[rimIndex + 1]);
                    rimIndex++;
                }
            }
        }

        private static bool HasSeamY(List<Vector3> vertices, List<int> seam, float y)
        {
            for (int i = 0; i < seam.Count; i++)
            {
                if (Mathf.Abs(vertices[seam[i]].y - y) <= Y_MERGE)
                    return true;
            }

            return false;
        }

        private static bool References(int[] triangles, int vertex)
        {
            for (int i = 0; i < triangles.Length; i++)
            {
                if (triangles[i] == vertex)
                    return true;
            }

            return false;
        }

        private static bool TryLink(int[] triangles, int vertex, out List<int> loop, out bool closed)
        {
            loop = null;
            closed = false;
            Dictionary<int, int> next = new Dictionary<int, int>();

            for (int triangle = 0; triangle < triangles.Length; triangle += 3)
            {
                int a = triangles[triangle];
                int b = triangles[triangle + 1];
                int c = triangles[triangle + 2];

                if (a != vertex && b != vertex && c != vertex)
                    continue;

                int from;
                int to;

                if (a == vertex)
                {
                    from = b;
                    to = c;
                }
                else if (b == vertex)
                {
                    from = c;
                    to = a;
                }
                else
                {
                    from = a;
                    to = b;
                }

                if (next.ContainsKey(from))
                    return false;

                next.Add(from, to);
            }

            if (next.Count == 0)
                return false;

            HashSet<int> pointed = new HashSet<int>();

            foreach (int value in next.Values)
                pointed.Add(value);

            int start = -1;

            foreach (int key in next.Keys)
            {
                if (pointed.Contains(key) == false)
                {
                    start = key;
                    break;
                }
            }

            if (start < 0)
            {
                foreach (int key in next.Keys)
                {
                    start = key;
                    break;
                }
            }

            List<int> chain = new List<int>();
            int cursor = start;
            int guard = next.Count + 2;

            while (guard-- > 0)
            {
                chain.Add(cursor);

                if (next.TryGetValue(cursor, out int following) == false)
                    break;

                cursor = following;

                if (cursor == start)
                {
                    closed = true;
                    loop = chain;
                    return true;
                }
            }

            loop = chain;
            closed = false;
            return chain.Count > 0;
        }

        private static void Fill(Vector3[] vertices, List<int> loop, List<int> triangles)
        {
            List<Vector3> points = new List<Vector3>(vertices);
            List<int> ring = new List<int>(loop);

            if (SignedArea(points, ring) > 0f)
                ring.Reverse();

            int guard = ring.Count * ring.Count;

            while (ring.Count > 3 && guard-- > 0)
            {
                bool clipped = false;

                for (int i = 0; i < ring.Count; i++)
                {
                    int previous = ring[(i + ring.Count - 1) % ring.Count];
                    int current = ring[i];
                    int next = ring[(i + 1) % ring.Count];

                    if (IsRightTurn(points, previous, current, next) == false)
                        continue;

                    if (ContainsPoint(points, ring, previous, current, next))
                        continue;

                    AddClockwise(points, triangles, previous, current, next);
                    ring.RemoveAt(i);
                    clipped = true;
                    break;
                }

                if (clipped == false)
                    break;
            }

            if (ring.Count == 3)
            {
                AddClockwise(points, triangles, ring[0], ring[1], ring[2]);
                return;
            }

            for (int i = 1; i < ring.Count - 1; i++)
                AddClockwise(points, triangles, ring[0], ring[i], ring[i + 1]);
        }

        private static bool IsRightTurn(List<Vector3> points, int a, int b, int c)
        {
            Vector3 pa = points[a];
            Vector3 pb = points[b];
            Vector3 pc = points[c];
            float cross = (pb.x - pa.x) * (pc.y - pb.y) - (pb.y - pa.y) * (pc.x - pb.x);
            return cross < -AREA_EPSILON;
        }

        private static bool ContainsPoint(List<Vector3> points, List<int> ring, int a, int b, int c)
        {
            Vector3 pa = points[a];
            Vector3 pb = points[b];
            Vector3 pc = points[c];

            for (int i = 0; i < ring.Count; i++)
            {
                int index = ring[i];

                if (index == a || index == b || index == c)
                    continue;

                if (Inside(points[index], pa, pb, pc))
                    return true;
            }

            return false;
        }

        private static bool Inside(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
        {
            float area = Cross(a, b, c);
            float ab = Cross(a, b, point);
            float bc = Cross(b, c, point);
            float ca = Cross(c, a, point);
            float epsilon = AREA_EPSILON * INSIDE_EPSILON_SCALE;

            if (area < 0f)
                return ab < -epsilon && bc < -epsilon && ca < -epsilon;

            return ab > epsilon && bc > epsilon && ca > epsilon;
        }

        private static float Cross(Vector3 a, Vector3 b, Vector3 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        }

        private static float SignedArea(List<Vector3> points, List<int> ring)
        {
            float area = 0f;

            for (int i = 0; i < ring.Count; i++)
            {
                Vector3 current = points[ring[i]];
                Vector3 next = points[ring[(i + 1) % ring.Count]];
                area += current.x * next.y - next.x * current.y;
            }

            return area;
        }

        private static void AddClockwise(List<Vector3> points, List<int> triangles, int a, int b, int c)
        {
            if (a == b || b == c || c == a)
                return;

            Vector3 pa = points[a];
            Vector3 pb = points[b];
            Vector3 pc = points[c];
            float area = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);

            if (Mathf.Abs(area) < AREA_EPSILON)
                return;

            if (area > 0f)
            {
                int swap = b;
                b = c;
                c = swap;
            }

            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private static bool UsesEdge(int[] triangles, int triangle, int first, int second)
        {
            int a = triangles[triangle];
            int b = triangles[triangle + 1];
            int c = triangles[triangle + 2];
            int hits = 0;

            if (a == first || a == second)
                hits++;

            if (b == first || b == second)
                hits++;

            if (c == first || c == second)
                hits++;

            return hits == 2;
        }

        private static int EdgeStart(int a, int b, int c, int first, int second)
        {
            if (a == first && b == second)
                return first;

            if (b == first && c == second)
                return first;

            if (c == first && a == second)
                return first;

            return second;
        }

        private static void GrowOutline(ArtFormsAsset asset, int oldCount, int newCount)
        {
            bool[] source = asset.VertexOutlined;

            if (source == null || source.Length != oldCount || newCount <= oldCount)
                return;

            bool[] grown = new bool[newCount];

            for (int i = 0; i < oldCount; i++)
                grown[i] = source[i];

            for (int i = oldCount; i < newCount; i++)
                grown[i] = true;

            asset.VertexOutlined = grown;
        }

        private static void ShrinkOutline(ArtFormsAsset asset, int removed)
        {
            bool[] source = asset.VertexOutlined;

            if (source == null || removed < 0 || removed >= source.Length)
                return;

            if (source.Length == 1)
            {
                asset.VertexOutlined = null;
                return;
            }

            bool[] shrunk = new bool[source.Length - 1];
            int write = 0;
            bool anyBare = false;

            for (int i = 0; i < source.Length; i++)
            {
                if (i == removed)
                    continue;

                shrunk[write] = source[i];

                if (source[i] == false)
                    anyBare = true;

                write++;
            }

            asset.VertexOutlined = anyBare ? shrunk : null;
        }

        private static bool[] EnsureOutline(ArtFormsAsset asset, int count)
        {
            bool[] mask = asset.VertexOutlined;

            if (mask != null && mask.Length == count)
                return mask;

            bool[] filled = new bool[count];

            for (int i = 0; i < count; i++)
                filled[i] = true;

            asset.VertexOutlined = filled;
            return filled;
        }

        private static void SetBare(ArtFormsAsset asset, int count, int index)
        {
            bool[] mask = EnsureOutline(asset, count);

            if (index < 0 || index >= mask.Length)
                return;

            mask[index] = false;
        }

        private static bool AnyBare(bool[] mask)
        {
            if (mask == null)
                return false;

            for (int i = 0; i < mask.Length; i++)
            {
                if (mask[i] == false)
                    return true;
            }

            return false;
        }

        private static void GrowDeltas(ArtFormsAsset asset, int oldCount, int newCount)
        {
            if (asset.Views == null)
                return;

            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtFormsView view = asset.Views[i];

                if (view.VertexDelta == null || view.VertexDelta.Length == 0)
                    continue;

                if (view.VertexDelta.Length != oldCount)
                {
                    view.VertexDelta = null;
                    continue;
                }

                Vector3[] grown = new Vector3[newCount];
                System.Array.Copy(view.VertexDelta, grown, oldCount);
                view.VertexDelta = grown;
            }
        }

        private static void ShrinkDeltas(ArtFormsAsset asset, int removed)
        {
            if (asset.Views == null)
                return;

            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtFormsView view = asset.Views[i];
                Vector3[] source = view.VertexDelta;

                if (source == null || source.Length == 0)
                    continue;

                if (removed < 0 || removed >= source.Length)
                {
                    view.VertexDelta = null;
                    continue;
                }

                Vector3[] shrunk = new Vector3[source.Length - 1];
                int write = 0;

                for (int index = 0; index < source.Length; index++)
                {
                    if (index == removed)
                        continue;

                    shrunk[write] = source[index];
                    write++;
                }

                view.VertexDelta = shrunk;
            }
        }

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
