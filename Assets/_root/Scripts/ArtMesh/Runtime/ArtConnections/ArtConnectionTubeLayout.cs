using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>
    /// Кадры кольца и живая геометрия трубки. Шаблонный меш повторяет те же кольца и колпачки,
    /// вершинный шейдер ставит их по числам из блока свойств. Короткий кусок в шаблоне схлопывается.
    /// </summary>
    public static class ArtConnectionTubeLayout
    {
        public const float KIND_RING = 0f;
        public const float KIND_CAP_CENTER = 1f;
        public const float KIND_CAP_RIM = 2f;
        public const int MAX_TEMPLATE_VERTICES = (ArtMeshLimits.MAX_CHAIN_POINTS - 1) * (ArtConnectionAsset.MAX_SIDES * (RINGS_PER_SEGMENT + CAPS_PER_SEGMENT) + CAPS_PER_SEGMENT);
        public const int MAX_TEMPLATE_INDICES = (ArtMeshLimits.MAX_CHAIN_POINTS - 1) * ArtConnectionAsset.MAX_SIDES * INDICES_PER_SIDE;

        private const int RINGS_PER_SEGMENT = 2;
        private const int CAPS_PER_SEGMENT = 2;
        private const int QUAD_INDICES_PER_SIDE = 6;
        private const int CAP_INDICES_PER_SIDE = 3;
        private const int INDICES_PER_SIDE = QUAD_INDICES_PER_SIDE + CAPS_PER_SEGMENT * CAP_INDICES_PER_SIDE;
        private const float AXIS_EPSILON = 0.0001f;
        private const float FULL_TURN_FACTOR = 2f;
        private const int INDEX_16_LIMIT = 65535;

        public struct Frame
        {
            public Vector3 Tangent;
            public Vector3 Normal;
            public Vector3 Binormal;
        }

        public static bool IsLong(ArtConnectionChain chain, int segment)
        {
            Vector3 span = chain.Positions[segment + 1] - chain.Positions[segment];
            return span.sqrMagnitude >= ArtConnectionMeshBuilder.MIN_SEGMENT_LENGTH * ArtConnectionMeshBuilder.MIN_SEGMENT_LENGTH;
        }

        public static void BuildFrames(ArtConnectionChain chain, Frame[] frames)
        {
            for (int i = 0; i < chain.Count; i++)
                frames[i].Tangent = TangentAt(chain, i);

            frames[0].Normal = FirstNormal(frames[0].Tangent);
            frames[0].Binormal = Orthogonal(frames[0].Tangent, frames[0].Normal);
            frames[0].Normal = Orthogonal(frames[0].Binormal, frames[0].Tangent);

            for (int i = 1; i < chain.Count; i++)
            {
                frames[i].Normal = Transport(frames[i - 1].Normal, frames[i - 1].Tangent, frames[i].Tangent);
                frames[i].Binormal = Orthogonal(frames[i].Tangent, frames[i].Normal);
                frames[i].Normal = Orthogonal(frames[i].Binormal, frames[i].Tangent);
            }
        }

        public static void Collect(ArtConnectionChain chain, int sides, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            vertices.Clear();
            normals.Clear();
            triangles.Clear();

            if (chain == null || chain.Count < ArtConnectionAsset.MIN_POINTS)
                return;

            int sideCount = Mathf.Clamp(sides, ArtConnectionAsset.MIN_SIDES, ArtConnectionAsset.MAX_SIDES);
            Frame[] frames = new Frame[chain.Count];
            BuildFrames(chain, frames);

            for (int i = 0; i < chain.Count - 1; i++)
            {
                if (IsLong(chain, i) == false)
                    continue;

                int ringA = AddRing(chain, frames, i, sideCount, vertices, normals);
                int ringB = AddRing(chain, frames, i + 1, sideCount, vertices, normals);
                AddQuads(ringA, ringB, sideCount, triangles);
                bool capStart = i == 0 || IsLong(chain, i - 1) == false;
                bool capEnd = i == chain.Count - 2 || IsLong(chain, i + 1) == false;

                if (capStart)
                    AddCap(chain.Positions[i], frames[i].Tangent, ringA, sideCount, triangles, vertices, normals, true);

                if (capEnd)
                    AddCap(chain.Positions[i + 1], frames[i + 1].Tangent, ringB, sideCount, triangles, vertices, normals, false);
            }
        }

        public static void WriteTemplate(
            Mesh mesh,
            int pointCount,
            int sides,
            List<Vector3> vertices,
            List<Vector2> radial,
            List<Vector2> segmentEnd,
            List<Vector2> kind,
            List<int> triangles)
        {
            if (mesh == null)
                return;

            int sideCount = Mathf.Clamp(sides, ArtConnectionAsset.MIN_SIDES, ArtConnectionAsset.MAX_SIDES);
            int segments = Mathf.Max(0, pointCount - 1);
            int stride = TemplateStride(sideCount);
            int vertexCount = segments * stride;
            vertices.Clear();
            radial.Clear();
            segmentEnd.Clear();
            kind.Clear();
            triangles.Clear();
            float step = Mathf.PI * FULL_TURN_FACTOR / sideCount;

            for (int segment = 0; segment < segments; segment++)
            {
                int ringA = vertices.Count;
                AddTemplateRing(vertices, radial, segmentEnd, kind, segment, 0f, sideCount, step, KIND_RING);
                int ringB = vertices.Count;
                AddTemplateRing(vertices, radial, segmentEnd, kind, segment, 1f, sideCount, step, KIND_RING);
                AddQuads(ringA, ringB, sideCount, triangles);
                int capStart = vertices.Count;
                AddTemplateCap(vertices, radial, segmentEnd, kind, segment, 0f, sideCount, step);
                AddCapTriangles(capStart, sideCount, triangles, true);
                int capEnd = vertices.Count;
                AddTemplateCap(vertices, radial, segmentEnd, kind, segment, 1f, sideCount, step);
                AddCapTriangles(capEnd, sideCount, triangles, false);
            }

            mesh.Clear();
            mesh.indexFormat = vertexCount > INDEX_16_LIMIT ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, radial);
            mesh.SetUVs(1, segmentEnd);
            mesh.SetUVs(2, kind);
            mesh.SetTriangles(triangles, 0);
        }

        public static void Fill(
            ArtConnectionChain chain,
            int sides,
            Frame[] frames,
            Vector4[] centers,
            Vector4[] normals,
            Vector4[] binormals,
            Vector4[] tangents,
            Vector4[] segments)
        {
            int count = chain != null ? chain.Count : 0;

            for (int i = 0; i < centers.Length; i++)
            {
                centers[i] = Vector4.zero;
                normals[i] = Vector4.zero;
                binormals[i] = Vector4.zero;
                tangents[i] = Vector4.zero;
            }

            for (int i = 0; i < segments.Length; i++)
                segments[i] = Vector4.zero;

            if (chain == null || count < ArtConnectionAsset.MIN_POINTS || frames == null || frames.Length < count)
                return;

            BuildFrames(chain, frames);

            int used = count;

            if (used > centers.Length)
                used = centers.Length;

            for (int i = 0; i < used; i++)
            {
                Vector3 position = chain.Positions[i];
                float radius = Mathf.Max(0f, chain.Radii[i]);
                centers[i] = new Vector4(position.x, position.y, position.z, radius);
                normals[i] = frames[i].Normal;
                binormals[i] = frames[i].Binormal;
                tangents[i] = frames[i].Tangent;
            }

            int segmentCount = count - 1;

            if (segmentCount > segments.Length)
                segmentCount = segments.Length;

            for (int i = 0; i < segmentCount; i++)
            {
                bool alive = IsLong(chain, i);
                bool capStart = alive && (i == 0 || IsLong(chain, i - 1) == false);
                bool capEnd = alive && (i == count - 2 || IsLong(chain, i + 1) == false);
                Vector2 palette = i < chain.SegmentPalette.Length ? chain.SegmentPalette[i] : ArtConnectionAsset.DefaultPaletteUv;
                float flags = 0f;

                if (capStart)
                    flags += 1f;

                if (capEnd)
                    flags += 2f;

                segments[i] = new Vector4(palette.x, palette.y, alive ? 1f : 0f, flags);
            }
        }

        public static Bounds BoundsOf(ArtConnectionChain chain)
        {
            if (chain == null || chain.Count <= 0)
                return new Bounds(Vector3.zero, Vector3.zero);

            Vector3 min = chain.Positions[0];
            Vector3 max = chain.Positions[0];
            float radius = 0f;

            for (int i = 0; i < chain.Count; i++)
            {
                Vector3 position = chain.Positions[i];
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
                radius = Mathf.Max(radius, Mathf.Max(0f, chain.Radii[i]));
            }

            Vector3 pad = new Vector3(radius, radius, radius);
            min -= pad;
            max += pad;
            return new Bounds((min + max) * 0.5f, max - min);
        }

        public static bool AnyAlive(ArtConnectionChain chain)
        {
            if (chain == null || chain.Count < ArtConnectionAsset.MIN_POINTS)
                return false;

            for (int i = 0; i < chain.Count - 1; i++)
            {
                if (IsLong(chain, i))
                    return true;
            }

            return false;
        }

        private static int AddRing(ArtConnectionChain chain, Frame[] frames, int point, int sides, List<Vector3> vertices, List<Vector3> normals)
        {
            int start = vertices.Count;
            float radius = Mathf.Max(0f, chain.Radii[point]);
            Vector3 center = chain.Positions[point];
            Vector3 normal = frames[point].Normal;
            Vector3 binormal = frames[point].Binormal;
            float step = Mathf.PI * FULL_TURN_FACTOR / sides;

            for (int j = 0; j < sides; j++)
            {
                float angle = step * j;
                Vector3 radial = Mathf.Cos(angle) * normal + Mathf.Sin(angle) * binormal;
                vertices.Add(center + radius * radial);
                normals.Add(radial);
            }

            return start;
        }

        private static void AddQuads(int ringA, int ringB, int sides, List<int> triangles)
        {
            for (int j = 0; j < sides; j++)
            {
                int next = (j + 1) % sides;
                int a = ringA + j;
                int b = ringA + next;
                int c = ringB + j;
                int d = ringB + next;
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(d);
                triangles.Add(c);
            }
        }

        private static void AddCap(Vector3 center, Vector3 tangent, int ringStart, int sides, List<int> triangles, List<Vector3> vertices, List<Vector3> normals, bool startCap)
        {
            int centerIndex = vertices.Count;
            vertices.Add(center);
            normals.Add(startCap ? -tangent : tangent);

            for (int j = 0; j < sides; j++)
            {
                int current = ringStart + j;
                int next = ringStart + (j + 1) % sides;
                triangles.Add(centerIndex);

                if (startCap)
                {
                    triangles.Add(next);
                    triangles.Add(current);
                }
                else
                {
                    triangles.Add(current);
                    triangles.Add(next);
                }
            }
        }

        private static int TemplateStride(int sideCount)
        {
            return sideCount * (RINGS_PER_SEGMENT + CAPS_PER_SEGMENT) + CAPS_PER_SEGMENT;
        }

        private static void AddTemplateRing(List<Vector3> vertices, List<Vector2> radial, List<Vector2> segmentEnd, List<Vector2> kind, int segment, float end, int sides, float step, float vertexKind)
        {
            for (int j = 0; j < sides; j++)
            {
                float angle = step * j;
                vertices.Add(Vector3.zero);
                radial.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                segmentEnd.Add(new Vector2(segment, end));
                kind.Add(new Vector2(vertexKind, 0f));
            }
        }

        private static void AddTemplateCap(List<Vector3> vertices, List<Vector2> radial, List<Vector2> segmentEnd, List<Vector2> kind, int segment, float end, int sides, float step)
        {
            vertices.Add(Vector3.zero);
            radial.Add(Vector2.zero);
            segmentEnd.Add(new Vector2(segment, end));
            kind.Add(new Vector2(KIND_CAP_CENTER, 0f));
            AddTemplateRing(vertices, radial, segmentEnd, kind, segment, end, sides, step, KIND_CAP_RIM);
        }

        private static void AddCapTriangles(int centerIndex, int sides, List<int> triangles, bool startCap)
        {
            int ringStart = centerIndex + 1;

            for (int j = 0; j < sides; j++)
            {
                int current = ringStart + j;
                int next = ringStart + (j + 1) % sides;
                triangles.Add(centerIndex);

                if (startCap)
                {
                    triangles.Add(next);
                    triangles.Add(current);
                }
                else
                {
                    triangles.Add(current);
                    triangles.Add(next);
                }
            }
        }

        private static Vector3 TangentAt(ArtConnectionChain chain, int index)
        {
            Vector3 tangent;

            if (index <= 0)
                tangent = chain.Positions[1] - chain.Positions[0];
            else if (index >= chain.Count - 1)
                tangent = chain.Positions[index] - chain.Positions[index - 1];
            else
                tangent = chain.Positions[index + 1] - chain.Positions[index - 1];

            if (tangent.sqrMagnitude < AXIS_EPSILON)
                return Vector3.forward;

            return tangent.normalized;
        }

        private static Vector3 FirstNormal(Vector3 tangent)
        {
            Vector3 normal = Vector3.Cross(tangent, Vector3.up);

            if (normal.sqrMagnitude < AXIS_EPSILON)
                normal = Vector3.Cross(tangent, Vector3.right);

            if (normal.sqrMagnitude < AXIS_EPSILON)
                return Vector3.up;

            return normal.normalized;
        }

        private static Vector3 Transport(Vector3 previousNormal, Vector3 previousTangent, Vector3 tangent)
        {
            Quaternion turn = Quaternion.FromToRotation(previousTangent, tangent);
            Vector3 transported = turn * previousNormal;
            Vector3 projected = transported - tangent * Vector3.Dot(transported, tangent);

            if (projected.sqrMagnitude < AXIS_EPSILON)
                return FirstNormal(tangent);

            return projected.normalized;
        }

        private static Vector3 Orthogonal(Vector3 tangent, Vector3 axis)
        {
            Vector3 crossed = Vector3.Cross(tangent, axis);

            if (crossed.sqrMagnitude < AXIS_EPSILON)
                return FirstNormal(tangent);

            return crossed.normalized;
        }
    }
}
