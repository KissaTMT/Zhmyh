using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// CPU-аналог вершинного шейдера. Конвейер: база → дельты вершин → scale/offset.
    /// Чистые функции без зависимостей от компонентов.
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

            if (i < s.VertexDelta.Length)
                q += s.VertexDelta[i];

            return q;
        }

        /// <summary>Итоговая позиция в локальном пространстве детали (без обводки).</summary>
        public static Vector3 FinalPos(ArtFormsAsset a, ArtFormsGeometry g, ArtFormsState s, int i)
            => Vector3.Scale(ShapeFinal(a, g, s, i), s.Scale) + s.Offset;
    }
}
