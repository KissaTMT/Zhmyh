using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// CPU-аналог вершинного шейдера. Конвейер: база → дельты вершин → решётка → scale/offset.
    /// Чистые функции без зависимостей от компонентов. Решётка приходит аргументом.
    /// </summary>
    public static class ArtFormsEvaluator
    {
        /// <summary>Базовая позиция вершины до правок и до трансформа вида.</summary>
        public static Vector3 ShapeBase(ArtFormsAsset a, ArtFormsGeometry g, ArtFormsState s, int i)
        {
            if (a == null || g == null || s == null)
                return Vector3.zero;

            Vector2 p = g.BasePos[i];
            return new Vector3(p.x, p.y, 0f);
        }

        /// <summary>Форма с правками вершин, до трансформа вида.</summary>
        public static Vector3 ShapeFinal(ArtFormsAsset a, ArtFormsGeometry g, ArtFormsState s, int i)
        {
            Vector3 q = ShapeBase(a, g, s, i);
            q += VertexOffset(a, s, i);
            return q;
        }

        /// <summary>Итоговая позиция в локальном пространстве детали (без обводки и без решётки).</summary>
        public static Vector3 FinalPos(ArtFormsAsset a, ArtFormsGeometry g, ArtFormsState s, int i)
            => FinalPos(a, g, s, i, Vector3.zero);

        /// <summary>
        /// Позиция, которую рисует шейдер: решётка добавляется к правке вершины до scale и offset.
        /// </summary>
        public static Vector3 FinalPos(ArtFormsAsset a, ArtFormsGeometry g, ArtFormsState s, int i, Vector3 latticeOffset)
        {
            Vector3 shape = ShapeFinal(a, g, s, i) + latticeOffset;
            return Vector3.Scale(shape, s.Scale) + s.Offset;
        }

        private static Vector3 VertexOffset(ArtFormsAsset asset, ArtFormsState state, int index)
        {
            if (state.UsesPackedKeys)
                return PackedDelta(asset, state, index);

            if (index >= 0 && index < state.VertexDelta.Length)
                return state.VertexDelta[index];

            return Vector3.zero;
        }

        private static Vector3 PackedDelta(ArtFormsAsset asset, ArtFormsState state, int index)
        {
            if (asset == null || asset.Views == null)
                return Vector3.zero;

            Vector3[] baked = ArtFormsKeyAtlas.Deltas(asset);

            if (baked != null && asset.VertexCount > 0)
            {
                Vector3 deltaFromRows = Vector3.zero;
                int countFromRows = state.KeyCount;
                int width = asset.VertexCount;

                if (countFromRows > ArtFormsState.MAX_KEYS)
                    countFromRows = ArtFormsState.MAX_KEYS;

                for (int key = 0; key < countFromRows; key++)
                {
                    int viewIndex = state.KeyIndex[key];

                    if (viewIndex < 0 || viewIndex >= asset.Views.Count)
                        continue;

                    int texel = viewIndex * width + index;

                    if (texel < 0 || texel >= baked.Length)
                        continue;

                    deltaFromRows += state.KeyWeight[key] * baked[texel];
                }

                return deltaFromRows;
            }

            Vector3 delta = Vector3.zero;
            int count = state.KeyCount;
            ArtFormsGeometry geometry = asset.Geometry;
            bool hasPoint = geometry != null && index >= 0 && index < geometry.VertexCount;
            Vector2 point = Vector2.zero;

            if (hasPoint)
            {
                Vector3 position = geometry.BasePos[index];
                point = new Vector2(position.x, position.y);
            }

            if (count > ArtFormsState.MAX_KEYS)
                count = ArtFormsState.MAX_KEYS;

            for (int key = 0; key < count; key++)
            {
                int viewIndex = state.KeyIndex[key];

                if (viewIndex < 0 || viewIndex >= asset.Views.Count)
                    continue;

                ArtFormsView view = asset.Views[viewIndex];

                if (view == null)
                    continue;

                float weight = state.KeyWeight[key];

                if (view.VertexDelta != null && index >= 0 && index < view.VertexDelta.Length)
                    delta += weight * view.VertexDelta[index];

                if (hasPoint)
                    delta += weight * ArtFormsLatticeBake.At(asset, view.LatticeDelta, point);
            }

            return delta;
        }
    }
}
