using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    public static partial class MeshShape
    {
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
    }
}
