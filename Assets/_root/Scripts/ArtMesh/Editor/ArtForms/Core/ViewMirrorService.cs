using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>
    /// Отражает уже существующий вид по выбранным осям. Это инструмент редактора: в рантайме понятия зеркала нет.
    /// Offset меняет знак через начало детали — так боковой вид уходит на другую сторону.
    /// Вершины и решётка отражаются вокруг выбранной точки пересечения осей. В режиме Part Origin это по-прежнему (0, 0).
    /// Углы: по X yaw' = 360 − yaw (90° ↔ 270°), по Y pitch меняет знак. Повтор с теми же осями возвращает вид назад.
    /// </summary>
    public static class ViewMirrorService
    {
        private const float FULL_TURN = 360f;
        private const float PITCH_MIN = -90f;
        private const float PITCH_MAX = 90f;
        private const float SCALE_EPSILON = 1e-4f;

        public static bool Apply(ArtFormsAsset asset, int index, bool mirrorX, bool mirrorY, bool mirrorOffset, bool mirrorVertices, bool mirrorAngles, MirrorFrame frame, out string error)
        {
            error = null;

            if (asset == null || index < 0 || index >= asset.Views.Count)
            {
                error = "No view is selected.";
                return false;
            }

            if (mirrorX == false && mirrorY == false)
            {
                error = "Pick at least one mirror axis.";
                return false;
            }

            if (mirrorOffset == false && mirrorVertices == false && mirrorAngles == false)
            {
                error = "Pick offset, vertices, or angles.";
                return false;
            }

            Undo.RecordObject(asset, "Mirror view");

            if (TryMirror(asset, asset.Views[index], mirrorX, mirrorY, mirrorOffset, mirrorVertices, mirrorAngles, frame, out error) == false)
                return false;

            asset.MarkDataChanged();
            EditorUtility.SetDirty(asset);
            return true;
        }

        /// <summary>Отражает данные вида по тем же правилам, что кнопка Mirror. Не пишет Undo.</summary>
        public static bool TryMirror(ArtFormsAsset asset, ArtFormsView view, bool mirrorX, bool mirrorY, bool mirrorOffset, bool mirrorVertices, bool mirrorAngles, MirrorFrame frame, out string error)
        {
            error = null;

            if (view == null)
            {
                error = "No view is selected.";
                return false;
            }

            Vector3[] deltas = null;

            if (mirrorVertices)
            {
                int[] partner = MirrorPermutation.Build(asset, mirrorX, mirrorY, frame, out error);

                if (partner == null)
                    return false;

                asset.EnsureViewData();
                deltas = MirroredDeltas(asset, view, mirrorX, mirrorY, frame, partner);
            }

            if (mirrorOffset)
            {
                Vector3 offset = view.Offset;

                if (mirrorX)
                    offset.x = -offset.x;

                if (mirrorY)
                    offset.y = -offset.y;

                view.Offset = offset;
            }

            if (mirrorVertices)
            {
                view.VertexDelta = deltas;
                MirrorLattice(asset, view, mirrorX, mirrorY, frame);
            }

            if (mirrorAngles)
            {
                if (mirrorX)
                    view.Yaw = Mathf.Repeat(FULL_TURN - view.Yaw, FULL_TURN);

                if (mirrorY)
                    view.Pitch = Mathf.Clamp(-view.Pitch, PITCH_MIN, PITCH_MAX);
            }

            return true;
        }

        // Локальная позиция соседки отражается по выбранным осям. Считается до записи в вид.
        private static Vector3[] MirroredDeltas(ArtFormsAsset asset, ArtFormsView source, bool mirrorX, bool mirrorY, MirrorFrame frame, int[] partner)
        {
            ArtFormsGeometry geometry = asset.Geometry;
            int vertexCount = geometry.VertexCount;
            ArtFormsViewBlender blender = new ArtFormsViewBlender();
            ArtFormsState sourceState = new ArtFormsState();
            sourceState.Resize(vertexCount);
            blender.FromView(source, sourceState);
            Vector3[] deltas = new Vector3[vertexCount];

            for (int i = 0; i < vertexCount; i++)
            {
                Vector3 reflected = frame.ReflectPoint(ArtFormsEvaluator.ShapeFinal(asset, geometry, sourceState, partner[i]), mirrorX, mirrorY);
                Vector3 basis = ArtFormsEvaluator.ShapeBase(asset, geometry, sourceState, i);
                Vector3 shape = basis;

                if (Mathf.Abs(source.Scale.x) > SCALE_EPSILON)
                    shape.x = reflected.x;

                if (Mathf.Abs(source.Scale.y) > SCALE_EPSILON)
                    shape.y = reflected.y;

                if (Mathf.Abs(source.Scale.z) > SCALE_EPSILON)
                    shape.z = reflected.z;

                deltas[i] = shape - basis;
            }

            return deltas;
        }

        private static void MirrorLattice(ArtFormsAsset asset, ArtFormsView view, bool mirrorX, bool mirrorY, MirrorFrame frame)
        {
            Vector3[] source = view.LatticeDelta;
            int columns = asset.LatticeCols;
            int rows = asset.LatticeRows;

            if (source == null || (mirrorX == false && mirrorY == false))
                return;

            if (columns < 1 || rows < 1 || source.Length != columns * rows)
                return;

            if (frame.IsPartOrigin)
            {
                MirrorLatticeAtOrigin(view, source, columns, rows, mirrorX, mirrorY);
                return;
            }

            if (columns < 2 || rows < 2)
                return;

            Vector2[] nodes = new Vector2[source.Length];

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    float x = asset.LatticeMin.x + column / (float)(columns - 1) * asset.LatticeSize.x;
                    float y = asset.LatticeMin.y + row / (float)(rows - 1) * asset.LatticeSize.y;
                    nodes[row * columns + column] = new Vector2(x, y);
                }
            }

            int[] partner = new int[nodes.Length];
            MirrorPermutation.PairByReflection(nodes, frame, mirrorX, mirrorY, partner);
            Vector3[] mirrored = new Vector3[source.Length];

            for (int i = 0; i < source.Length; i++)
                mirrored[i] = frame.ReflectVector(source[partner[i]], mirrorX, mirrorY);

            view.LatticeDelta = mirrored;
        }

        private static void MirrorLatticeAtOrigin(ArtFormsView view, Vector3[] source, int columns, int rows, bool mirrorX, bool mirrorY)
        {
            Vector3[] mirrored = new Vector3[source.Length];

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int sourceColumn = mirrorX ? columns - 1 - column : column;
                    int sourceRow = mirrorY ? rows - 1 - row : row;
                    Vector3 value = source[sourceRow * columns + sourceColumn];

                    if (mirrorX)
                        value.x = -value.x;

                    if (mirrorY)
                        value.y = -value.y;

                    mirrored[row * columns + column] = value;
                }
            }

            view.LatticeDelta = mirrored;
        }
    }
}
