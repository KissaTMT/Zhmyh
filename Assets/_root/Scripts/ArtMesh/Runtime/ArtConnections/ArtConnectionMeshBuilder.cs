using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>
    /// Строит круглую трубку по цепочке. Кадр кольца переносится вдоль точек, торцы закрыты,
    /// у каждого куска свой цвет. Короткий кусок пропускается.
    /// </summary>
    public sealed class ArtConnectionMeshBuilder
    {
        public const float MIN_SEGMENT_LENGTH = 0.0001f;

        private const float AXIS_EPSILON = 0.0001f;
        private const int INDEX_16_LIMIT = 65535;
        private const float FULL_TURN_FACTOR = 2f;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _palette = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();
        private Vector3[] _tangents = new Vector3[0];
        private Vector3[] _frameNormals = new Vector3[0];
        private Vector3[] _binormals = new Vector3[0];
        private Mesh _dynamicMesh;

        public void Build(ArtConnectionChain chain, int sides, Mesh mesh)
        {
            _vertices.Clear();
            _normals.Clear();
            _palette.Clear();
            _triangles.Clear();

            if (mesh == null)
                return;

            if (chain == null || chain.Count < ArtConnectionAsset.MIN_POINTS)
            {
                mesh.Clear();
                return;
            }

            int sideCount = Mathf.Clamp(sides, ArtConnectionAsset.MIN_SIDES, ArtConnectionAsset.MAX_SIDES);
            PrepareFrames(chain);
            bool any = false;

            for (int i = 0; i < chain.Count - 1; i++)
            {
                if (IsLong(chain, i) == false)
                    continue;

                any = true;
                Vector2 palette = i < chain.SegmentPalette.Length ? chain.SegmentPalette[i] : ArtConnectionAsset.DefaultPaletteUv;
                int ringA = AddRing(chain, i, sideCount, palette);
                int ringB = AddRing(chain, i + 1, sideCount, palette);
                AddQuads(ringA, ringB, sideCount);
                bool capStart = i == 0 || IsLong(chain, i - 1) == false;
                bool capEnd = i == chain.Count - 2 || IsLong(chain, i + 1) == false;

                if (capStart)
                    AddCap(chain.Positions[i], _tangents[i], ringA, sideCount, palette, true);

                if (capEnd)
                    AddCap(chain.Positions[i + 1], _tangents[i + 1], ringB, sideCount, palette, false);
            }

            if (any == false)
            {
                mesh.Clear();
                return;
            }

            Upload(mesh);
        }

        private void PrepareFrames(ArtConnectionChain chain)
        {
            EnsureFrames(chain.Count);

            for (int i = 0; i < chain.Count; i++)
                _tangents[i] = TangentAt(chain, i);

            _frameNormals[0] = FirstNormal(_tangents[0]);
            _binormals[0] = Orthogonal(_tangents[0], _frameNormals[0]);
            _frameNormals[0] = Orthogonal(_binormals[0], _tangents[0]);

            for (int i = 1; i < chain.Count; i++)
            {
                _frameNormals[i] = Transport(_frameNormals[i - 1], _tangents[i - 1], _tangents[i]);
                _binormals[i] = Orthogonal(_tangents[i], _frameNormals[i]);
                _frameNormals[i] = Orthogonal(_binormals[i], _tangents[i]);
            }
        }

        private void EnsureFrames(int count)
        {
            if (_tangents.Length >= count)
                return;

            _tangents = new Vector3[count];
            _frameNormals = new Vector3[count];
            _binormals = new Vector3[count];
        }

        private static bool IsLong(ArtConnectionChain chain, int segment)
        {
            Vector3 span = chain.Positions[segment + 1] - chain.Positions[segment];
            return span.sqrMagnitude >= MIN_SEGMENT_LENGTH * MIN_SEGMENT_LENGTH;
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

        private int AddRing(ArtConnectionChain chain, int point, int sides, Vector2 palette)
        {
            int start = _vertices.Count;
            float radius = Mathf.Max(0f, chain.Radii[point]);
            Vector3 center = chain.Positions[point];
            Vector3 normal = _frameNormals[point];
            Vector3 binormal = _binormals[point];
            float step = Mathf.PI * FULL_TURN_FACTOR / sides;

            for (int j = 0; j < sides; j++)
            {
                float angle = step * j;
                Vector3 radial = Mathf.Cos(angle) * normal + Mathf.Sin(angle) * binormal;
                _vertices.Add(center + radius * radial);
                _normals.Add(radial);
                _palette.Add(palette);
            }

            return start;
        }

        private void AddQuads(int ringA, int ringB, int sides)
        {
            for (int j = 0; j < sides; j++)
            {
                int next = (j + 1) % sides;
                int a = ringA + j;
                int b = ringA + next;
                int c = ringB + j;
                int d = ringB + next;
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(c);
                _triangles.Add(b);
                _triangles.Add(d);
                _triangles.Add(c);
            }
        }

        private void AddCap(Vector3 center, Vector3 tangent, int ringStart, int sides, Vector2 palette, bool startCap)
        {
            int centerIndex = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(startCap ? -tangent : tangent);
            _palette.Add(palette);

            for (int j = 0; j < sides; j++)
            {
                int current = ringStart + j;
                int next = ringStart + (j + 1) % sides;
                _triangles.Add(centerIndex);

                if (startCap)
                {
                    _triangles.Add(next);
                    _triangles.Add(current);
                }
                else
                {
                    _triangles.Add(current);
                    _triangles.Add(next);
                }
            }
        }

        private void Upload(Mesh mesh)
        {
            if (_vertices.Count == 0)
            {
                if (mesh.vertexCount != 0)
                    mesh.Clear();

                return;
            }

            int indexCount = _triangles.Count;
            bool hasIndices = mesh.subMeshCount > 0;
            bool sameTopology = hasIndices
                && mesh.vertexCount == _vertices.Count
                && mesh.GetIndexCount(0) == (uint)indexCount;

            if (sameTopology == false)
            {
                mesh.Clear();
                mesh.indexFormat = _vertices.Count > INDEX_16_LIMIT ? IndexFormat.UInt32 : IndexFormat.UInt16;
            }

            if (_dynamicMesh != mesh)
            {
                mesh.MarkDynamic();
                _dynamicMesh = mesh;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _palette);
            mesh.SetUVs(1, _palette);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
