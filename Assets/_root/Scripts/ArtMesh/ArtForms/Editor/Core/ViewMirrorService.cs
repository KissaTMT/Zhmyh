using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Отражает уже существующий вид по выбранным осям. Это инструмент редактора: в рантайме понятия зеркала нет.
    /// Offset меняет знак по выбранным осям. Вершины перестраиваются в зеркальную форму вокруг offset.
    /// Углы: по X yaw' = 360 − yaw (90° ↔ 270°), по Y pitch меняет знак. Повтор с теми же осями возвращает вид назад.
    /// </summary>
    public static class ViewMirrorService
    {
        private const float FULL_TURN = 360f;
        private const float PITCH_MIN = -90f;
        private const float PITCH_MAX = 90f;
        private const float SCALE_EPSILON = 1e-4f;

        public static bool Apply(ArtFormsAsset asset, int index, bool mirrorX, bool mirrorY, bool mirrorOffset, bool mirrorVertices, bool mirrorAngles, out string error)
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

            if (TryMirror(asset, asset.Views[index], mirrorX, mirrorY, mirrorOffset, mirrorVertices, mirrorAngles, out error) == false)
                return false;

            EditorUtility.SetDirty(asset);
            return true;
        }

        /// <summary>Отражает данные вида по тем же правилам, что кнопка Mirror. Не пишет Undo.</summary>
        public static bool TryMirror(ArtFormsAsset asset, ArtFormsView view, bool mirrorX, bool mirrorY, bool mirrorOffset, bool mirrorVertices, bool mirrorAngles, out string error)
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
                int[] partner = MirrorPermutation.Build(asset, mirrorX, mirrorY, out error);

                if (partner == null)
                    return false;

                asset.EnsureViewData();
                deltas = MirroredDeltas(asset, view, mirrorX, mirrorY, partner);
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
                view.VertexDelta = deltas;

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
        private static Vector3[] MirroredDeltas(ArtFormsAsset asset, ArtFormsView source, bool mirrorX, bool mirrorY, int[] partner)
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
                Vector3 local = Vector3.Scale(ArtFormsEvaluator.ShapeFinal(asset, geometry, sourceState, partner[i]), source.Scale);

                if (mirrorX)
                    local.x = -local.x;

                if (mirrorY)
                    local.y = -local.y;

                Vector3 basis = ArtFormsEvaluator.ShapeBase(asset, geometry, sourceState, i);
                Vector3 shape = basis;

                if (Mathf.Abs(source.Scale.x) > SCALE_EPSILON)
                    shape.x = local.x / source.Scale.x;

                if (Mathf.Abs(source.Scale.y) > SCALE_EPSILON)
                    shape.y = local.y / source.Scale.y;

                if (Mathf.Abs(source.Scale.z) > SCALE_EPSILON)
                    shape.z = local.z / source.Scale.z;

                deltas[i] = shape - basis;
            }

            return deltas;
        }
    }
}
