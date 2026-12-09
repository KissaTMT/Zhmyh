using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Scene
{
    /// <summary>Каркас итоговой формы (CPU-вычисление того же, что делает шейдер). Рисуется у выбранной детали или всегда, если включён Enabled.</summary>
    public static class WireframeGizmo
    {
        /// <summary>Окно включает его на время редактирования вида (чтобы каркас был виден, когда выбраны прокси).</summary>
        public static bool Enabled;

        private const int TRIANGLE_STRIDE = 3;

        private static readonly Color _wireColor = new Color(.1f, .1f, .1f, .85f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(ArtFormsRenderer renderer, GizmoType type)
        {
            if (Enabled == false && (type & GizmoType.Selected) == 0)
                return;

            ArtFormsAsset asset = renderer.Asset;

            if (asset == null || asset.Mesh == null)
                return;

            ArtFormsGeometry geometry = asset.Geometry;

            if (geometry == null || geometry.IsValid == false)
                return;

            ArtFormsState state = renderer.State;

            if (state.VertexDelta.Length != geometry.VertexCount)
                return;

            Vector3[] positions = new Vector3[geometry.VertexCount];

            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = ArtFormsEvaluator.FinalPos(asset, geometry, state, i, renderer.EditorLatticeOffset(i));
            }

            Gizmos.matrix = renderer.transform.localToWorldMatrix;
            Gizmos.color = _wireColor;
            int[] triangles = geometry.Triangles;

            for (int i = 0; i < triangles.Length; i += TRIANGLE_STRIDE)
            {
                Vector3 p0 = positions[triangles[i]];
                Vector3 p1 = positions[triangles[i + 1]];
                Vector3 p2 = positions[triangles[i + 2]];
                Gizmos.DrawLine(p0, p1);
                Gizmos.DrawLine(p1, p2);
                Gizmos.DrawLine(p2, p0);
            }

            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
