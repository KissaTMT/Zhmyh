using System.Collections.Generic;

using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Граничные рёбра меша для обводки. Длина нормали в UV для этого не годится:
    /// если у треугольника нет внутренней вершины, длина равна 1 по всей грани и заливка становится чёрной.
    /// Вершина с выключенной обводкой снимает каждое своё граничное ребро, меш при этом остаётся плоским.
    /// </summary>
    public sealed class ArtFormsOutline
    {
        private const int EDGE_BC = 1;
        private const int EDGE_CA = 2;
        private const int EDGE_AB = 4;
        private const int HASH_PRIME = 31;
        private const int VERTEX_STRIDE = 16;
        private const int TRIANGLE_STRIDE = 16;
        private const int EMPTY_COUNT = 1;

        private static readonly int _idVertices = Shader.PropertyToID("_ArtVertices");
        private static readonly int _idTriangles = Shader.PropertyToID("_ArtTriangles");
        private static readonly int _idCount = Shader.PropertyToID("_ArtTriangleCount");

        private readonly Dictionary<long, int> _winding = new Dictionary<long, int>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        private Vector4[] _vertexData = System.Array.Empty<Vector4>();
        private Vector4[] _triangleData = System.Array.Empty<Vector4>();
        private ComputeBuffer _vertexBuffer;
        private ComputeBuffer _triangleBuffer;
        private bool[] _outlined;
        private Mesh _sourceMesh;
        private Vector4[] _preparedVertices;
        private int _outlineStamp;
        private int _triangleCount;

        public void Upload(Mesh mesh, Vector3[] vertices, int[] triangles, bool[] outlined, MaterialPropertyBlock block)
        {
            if (mesh == null || vertices == null || triangles == null || vertices.Length == 0 || triangles.Length == 0)
            {
                _triangleCount = 0;
                _sourceMesh = null;
                _outlineStamp = 0;
                _outlined = null;
                Bind(block);
                return;
            }

            int stamp = OutlineStamp(outlined, vertices.Length);

            if (_sourceMesh == mesh && _outlineStamp == stamp && _vertexBuffer != null)
            {
                Bind(block);
                return;
            }

            _sourceMesh = mesh;
            _outlineStamp = stamp;
            _outlined = outlined;
            _vertices.Clear();
            _indices.Clear();

            for (int i = 0; i < vertices.Length; i++)
                _vertices.Add(vertices[i]);

            for (int i = 0; i < triangles.Length; i++)
                _indices.Add(triangles[i]);

            Rebuild();
            Bind(block);
        }

        public void UploadPrepared(Vector4[] vertices, Vector4[] triangles, int triangleCount, MaterialPropertyBlock block)
        {
            if (vertices == null || triangles == null || vertices.Length == 0 || triangleCount <= 0)
            {
                _triangleCount = 0;
                _preparedVertices = null;
                _sourceMesh = null;
                Bind(block);
                return;
            }

            if (_preparedVertices == vertices && _triangleCount == triangleCount && _vertexBuffer != null)
            {
                Bind(block);
                return;
            }

            _preparedVertices = vertices;
            _sourceMesh = null;
            _outlineStamp = int.MinValue;
            _triangleCount = triangleCount;
            _vertexData = vertices;
            _triangleData = triangles;
            Replace(ref _vertexBuffer, vertices.Length, VERTEX_STRIDE);
            Replace(ref _triangleBuffer, triangles.Length, TRIANGLE_STRIDE);
            _vertexBuffer.SetData(vertices);
            _triangleBuffer.SetData(triangles);
            Bind(block);
        }

        public void CopyBake(Vector3[] vertices, int[] triangles, bool[] outlined, out Vector4[] vertexData, out Vector4[] triangleData, out int triangleCount)
        {
            vertexData = System.Array.Empty<Vector4>();
            triangleData = System.Array.Empty<Vector4>();
            triangleCount = 0;

            if (vertices == null || triangles == null || vertices.Length == 0 || triangles.Length == 0)
                return;

            _sourceMesh = null;
            _outlined = outlined;
            _vertices.Clear();
            _indices.Clear();

            for (int i = 0; i < vertices.Length; i++)
                _vertices.Add(vertices[i]);

            for (int i = 0; i < triangles.Length; i++)
                _indices.Add(triangles[i]);

            Rebuild();

            if (_triangleCount <= 0 || _vertexData.Length == 0)
                return;

            vertexData = (Vector4[])_vertexData.Clone();
            triangleData = (Vector4[])_triangleData.Clone();
            triangleCount = _triangleCount;
        }

        public void Dispose()
        {
            Release(ref _vertexBuffer);
            Release(ref _triangleBuffer);
            _sourceMesh = null;
            _outlineStamp = 0;
            _triangleCount = 0;
            _outlined = null;
        }

        /// <summary>Нет маски или другая длина — вершина обводится. Иначе берётся её флаг.</summary>
        public static bool IsOutlined(bool[] outlined, int vertexCount, int index)
        {
            if (outlined == null || outlined.Length != vertexCount)
                return true;

            if (index < 0 || index >= vertexCount)
                return true;

            return outlined[index];
        }

        /// <summary>Ребро обводится, только если обводка включена на обоих концах.</summary>
        public static bool DrawsEdge(bool[] outlined, int vertexCount, int from, int to)
        {
            return IsOutlined(outlined, vertexCount, from) && IsOutlined(outlined, vertexCount, to);
        }

        private void Rebuild()
        {
            int vertexCount = _vertices.Count;
            int triangleCount = _indices.Count / 3;
            _triangleCount = triangleCount;
            Ensure(ref _vertexData, Mathf.Max(vertexCount, EMPTY_COUNT));
            Ensure(ref _triangleData, Mathf.Max(triangleCount, EMPTY_COUNT));
            _winding.Clear();

            for (int triangle = 0; triangle < _indices.Count; triangle += 3)
            {
                AddEdge(_indices[triangle], _indices[triangle + 1]);
                AddEdge(_indices[triangle + 1], _indices[triangle + 2]);
                AddEdge(_indices[triangle + 2], _indices[triangle]);
            }

            for (int i = 0; i < vertexCount; i++)
            {
                Vector3 position = _vertices[i];
                _vertexData[i] = new Vector4(position.x, position.y, position.z, 0f);
            }

            for (int triangle = 0; triangle < triangleCount; triangle++)
            {
                int start = triangle * 3;
                int a = _indices[start];
                int b = _indices[start + 1];
                int c = _indices[start + 2];
                int mask = 0;

                if (Fits(a, b, c, vertexCount) == false)
                {
                    _triangleData[triangle] = Vector4.zero;
                    continue;
                }

                if (IsBoundary(b, c) && DrawsEdge(_outlined, vertexCount, b, c))
                    mask |= EDGE_BC;

                if (IsBoundary(c, a) && DrawsEdge(_outlined, vertexCount, c, a))
                    mask |= EDGE_CA;

                if (IsBoundary(a, b) && DrawsEdge(_outlined, vertexCount, a, b))
                    mask |= EDGE_AB;

                _triangleData[triangle] = new Vector4(a, b, c, mask);
            }

            Replace(ref _vertexBuffer, _vertexData.Length, VERTEX_STRIDE);
            Replace(ref _triangleBuffer, _triangleData.Length, TRIANGLE_STRIDE);
            _vertexBuffer.SetData(_vertexData);
            _triangleBuffer.SetData(_triangleData);
        }

        private void Bind(MaterialPropertyBlock block)
        {
            if (_vertexBuffer == null || _triangleBuffer == null)
            {
                Ensure(ref _vertexData, EMPTY_COUNT);
                Ensure(ref _triangleData, EMPTY_COUNT);
                Replace(ref _vertexBuffer, EMPTY_COUNT, VERTEX_STRIDE);
                Replace(ref _triangleBuffer, EMPTY_COUNT, TRIANGLE_STRIDE);
                _vertexBuffer.SetData(_vertexData);
                _triangleBuffer.SetData(_triangleData);
            }

            block.SetBuffer(_idVertices, _vertexBuffer);
            block.SetBuffer(_idTriangles, _triangleBuffer);
            block.SetFloat(_idCount, _triangleCount);
        }

        private void AddEdge(int from, int to)
        {
            int low = Mathf.Min(from, to);
            int high = Mathf.Max(from, to);
            long key = ((long)low << 32) | (uint)high;
            int sign = from < to ? 1 : -1;

            if (_winding.TryGetValue(key, out int current))
                _winding[key] = current + sign;
            else
                _winding.Add(key, sign);
        }

        private bool IsBoundary(int from, int to)
        {
            int low = Mathf.Min(from, to);
            int high = Mathf.Max(from, to);
            long key = ((long)low << 32) | (uint)high;

            if (_winding.TryGetValue(key, out int winding) == false)
                return false;

            return winding != 0;
        }

        private static bool Fits(int a, int b, int c, int vertexCount)
        {
            return a >= 0 && b >= 0 && c >= 0 && a < vertexCount && b < vertexCount && c < vertexCount;
        }

        private static int OutlineStamp(bool[] outlined, int vertexCount)
        {
            if (outlined == null || outlined.Length != vertexCount)
                return 0;

            unchecked
            {
                int stamp = 0;

                for (int i = 0; i < vertexCount; i++)
                {
                    if (outlined[i] == false)
                        stamp = stamp * HASH_PRIME + i + 1;
                }

                return stamp;
            }
        }

        private static void Ensure(ref Vector4[] data, int count)
        {
            if (data != null && data.Length == count)
                return;

            data = new Vector4[count];
        }

        private static void Replace(ref ComputeBuffer buffer, int count, int stride)
        {
            if (buffer != null && buffer.count == count && buffer.stride == stride)
                return;

            Release(ref buffer);
            buffer = new ComputeBuffer(count, stride);
        }

        private static void Release(ref ComputeBuffer buffer)
        {
            if (buffer == null)
                return;

            buffer.Release();
            buffer = null;
        }
    }
}
