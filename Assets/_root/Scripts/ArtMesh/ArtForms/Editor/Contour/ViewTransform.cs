using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>Перевод между пространством формы (точки до трансформа вида) и пространством детали (после scale/offset).</summary>
    public static class ViewTransform
    {
        private const float SCALE_EPSILON = 1e-4f;

        /// <summary>
        /// Точка вершины там, где её видно: база, правка вершины и решётка, затем scale/offset вида.
        /// Решётка считается в базовой точке, как у прокси и у шейдера.
        /// </summary>
        public static Vector2 VertexDisplay(ArtFormsAsset asset, ArtFormsGeometry geometry, ArtFormsView view, int index)
        {
            Vector3 basis = geometry.BasePos[index];
            Vector3 shape = basis;

            if (view.VertexDelta != null && index < view.VertexDelta.Length)
                shape += view.VertexDelta[index];

            shape += ArtFormsLatticeBake.At(asset, view.LatticeDelta, new Vector2(basis.x, basis.y));
            return ToDisplay(view, shape);
        }

        public static Vector2 ToDisplay(ArtFormsView view, Vector3 shape)
        {
            return new Vector2(shape.x * view.Scale.x + view.Offset.x, shape.y * view.Scale.y + view.Offset.y);
        }

        public static Vector3 ToShapeDelta(ArtFormsView view, Vector2 displayDelta)
        {
            float x = Mathf.Abs(view.Scale.x) > SCALE_EPSILON ? displayDelta.x / view.Scale.x : 0f;
            float y = Mathf.Abs(view.Scale.y) > SCALE_EPSILON ? displayDelta.y / view.Scale.y : 0f;
            return new Vector3(x, y, 0f);
        }
    }
}
