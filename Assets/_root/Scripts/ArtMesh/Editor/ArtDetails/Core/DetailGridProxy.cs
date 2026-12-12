using System;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    /// <summary>
    /// Прокси регулярной сетки выбранной части. Смещения пишутся на вид и переживают сессию редактора.
    /// Рантайм их не читает. В вершины они попадают только по явной записи.
    /// </summary>
    public static class DetailGridProxy
    {
        private const string ROOT_NAME = "Detail Lattice";
        private const float OFFSET_EPSILON = 1e-10f;
        private const float CELL_CENTER = 0.5f;
        private const HideFlags HIDE_FLAGS = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

        private static Transform _root;
        private static ArtDetail _detail;
        private static int _viewIndex = -1;
        private static int _partIndex = -1;
        private static Vector3[] _lattice;

        public static void Create(ArtDetail detail, int viewIndex, int partIndex)
        {
            Destroy();

            if (detail == null || detail.Asset == null || detail.Asset.Parts == null)
                return;

            if (viewIndex < 0 || viewIndex >= detail.Asset.Views.Count)
                return;

            if (partIndex < 0 || partIndex >= detail.Asset.Parts.Count)
                return;

            ArtDetailPart part = detail.Asset.Parts[partIndex];

            if (part.Mode != ArtDetailMeshMode.Grid)
                return;

            detail.Asset.EnsureData();
            _detail = detail;
            _viewIndex = viewIndex;
            _partIndex = partIndex;
            int columns = Mathf.Clamp(part.LatticeColumns, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
            int rows = Mathf.Clamp(part.LatticeRows, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
            _lattice = new Vector3[columns * rows];
            ArtDetailAuthoring authoring = ArtDetailAuthoringRepository.GetOrCreate(detail.Asset);
            Vector3[] saved = authoring != null ? authoring.Delta(detail.Asset, viewIndex, partIndex).Lattice : null;

            if (saved != null && saved.Length == _lattice.Length)
                Array.Copy(saved, _lattice, _lattice.Length);

            _root = new GameObject(ROOT_NAME) { hideFlags = HIDE_FLAGS }.transform;
            _root.SetParent(detail.transform, false);
            Place(columns, rows);
        }

        public static bool Capture()
        {
            return Store(false);
        }

        public static void WriteBack()
        {
            Store(true);
            ArtDetailPart part = Part();

            if (part == null || _lattice == null)
                return;

            Place(
                Mathf.Clamp(part.LatticeColumns, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM),
                Mathf.Clamp(part.LatticeRows, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM));
        }

        public static void Destroy()
        {
            Store(false);

            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root.gameObject);

            _root = null;
            _detail = null;
            _viewIndex = -1;
            _partIndex = -1;
            _lattice = null;
        }

        /// <summary>true — добавить сетку к вершинам и забыть её. false — только записать смещения на вид.</summary>
        private static bool Store(bool bake)
        {
            ArtDetailPart part = Part();

            if (_root == null || part == null || _lattice == null || _viewIndex < 0)
                return false;

            int columns = Mathf.Clamp(part.LatticeColumns, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
            int rows = Mathf.Clamp(part.LatticeRows, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);

            if (columns * rows != _lattice.Length)
                return false;

            Read(columns, rows);
            ArtDetailAsset asset = _detail.Asset;
            asset.EnsureData();

            if (_viewIndex >= asset.Views.Count)
                return false;

            ArtDetailAuthoring authoring = ArtDetailAuthoringRepository.GetOrCreate(asset);
            ArtDetailPartDelta delta = authoring != null ? authoring.Delta(asset, _viewIndex, _partIndex) : null;

            if (delta == null)
                return false;
            bool hasOffset = HasOffset(_lattice);

            if (bake == false && Same(delta.Lattice, _lattice))
                return false;

            if (bake && hasOffset == false && (delta.Lattice == null || delta.Lattice.Length == 0))
                return false;

            if (bake)
            {
                int vertexCount = part.GridVertexCount;

                if (delta.Vertices == null || delta.Vertices.Length != vertexCount)
                    delta.Vertices = new Vector3[vertexCount];

                Undo.RecordObject(asset, "Bake detail lattice");

                if (hasOffset)
                    ArtDetailLatticeBake.Add(part, delta.Vertices, _lattice);
            }

            if (hasOffset == false || bake)
                delta.Lattice = null;
            else
                delta.Lattice = (Vector3[])_lattice.Clone();

            EditorUtility.SetDirty(asset);

            if (authoring != null)
                EditorUtility.SetDirty(authoring);

            if (bake)
            {
                for (int i = 0; i < _lattice.Length; i++)
                    _lattice[i] = Vector3.zero;
            }

            return true;
        }

        private static void Place(int columns, int rows)
        {
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int index = row * columns + column;
                    Vector3 position = Cell(columns, rows, column, row) + _lattice[index];
                    Transform point = index < _root.childCount ? _root.GetChild(index) : null;

                    if (point == null)
                    {
                        string pointName = column + "," + row;
                        GameObject created = new GameObject(pointName) { hideFlags = HIDE_FLAGS };
                        created.transform.SetParent(_root, false);
                        point = created.transform;
                    }

                    point.localPosition = position;
                }
            }
        }

        private static void Read(int columns, int rows)
        {
            int count = Mathf.Min(_root.childCount, _lattice.Length);

            for (int i = 0; i < count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                Vector3 position = _root.GetChild(i).localPosition;
                _lattice[i] = position - Cell(columns, rows, column, row);
            }
        }

        private static Vector3 Cell(int columns, int rows, int column, int row)
        {
            ArtDetailPart part = Part();
            float x = columns > 1 ? column / (float)(columns - 1) : CELL_CENTER;
            float y = rows > 1 ? row / (float)(rows - 1) : CELL_CENTER;
            Vector2 cell = part.LatticeMin + Vector2.Scale(part.LatticeSize, new Vector2(x, y));
            return new Vector3(cell.x, cell.y, 0f);
        }

        private static ArtDetailPart Part()
        {
            if (_detail == null || _detail.Asset == null || _detail.Asset.Parts == null)
                return null;

            if (_partIndex < 0 || _partIndex >= _detail.Asset.Parts.Count)
                return null;

            return _detail.Asset.Parts[_partIndex];
        }

        private static bool Same(Vector3[] saved, Vector3[] current)
        {
            bool currentHasOffset = HasOffset(current);

            if (saved == null || saved.Length != current.Length)
                return currentHasOffset == false;

            for (int i = 0; i < current.Length; i++)
            {
                if ((saved[i] - current[i]).sqrMagnitude > OFFSET_EPSILON)
                    return false;
            }

            return true;
        }

        private static bool HasOffset(Vector3[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i].sqrMagnitude > OFFSET_EPSILON)
                    return true;
            }

            return false;
        }
    }
}
