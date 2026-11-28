using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>Перевод между пространством формы (точки до трансформа вида) и пространством детали (после scale/offset).</summary>
    public static class ViewTransform
    {
        private const float SCALE_EPSILON = 1e-4f;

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
