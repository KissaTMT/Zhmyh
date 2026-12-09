using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Scene
{
    /// <summary>
    /// Гизмо детали: точка привязки (красная сфера), привязанный треугольник (оранжевый) и силуэт-маска (зелёный).
    /// Рисуется у выбранной детали или у всех, если окно ArtDetails включило AlwaysVisible.
    /// </summary>
    public static class DetailGizmos
    {
        public static bool AlwaysVisible;

        private const float ANCHOR_RADIUS = 0.02f;

        private static readonly Color _silhouetteColor = new Color(0.2f, 1f, 0.4f, 0.9f);
        private static readonly Color _anchorColor = new Color(1f, 0.15f, 0.15f);
        private static readonly Color _triangleColor = new Color(1f, 0.55f, 0.1f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(ArtDetail detail, GizmoType type)
        {
            if (AlwaysVisible == false && (type & GizmoType.Selected) == 0)
                return;

            ArtFormsRenderer target = detail.Target;

            if (target == null)
                return;

            Gizmos.matrix = target.transform.localToWorldMatrix;
            DrawSilhouette(target);
            DrawBinding(detail, target);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private static void DrawSilhouette(ArtFormsRenderer target)
        {
            int count = SilhouetteCache.Get(target.Form, out Vector2[] points);

            if (count < SilhouetteCalculator.MIN_POINTS)
                return;

            Gizmos.color = _silhouetteColor;

            for (int i = 0; i < count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % count];
                Gizmos.DrawLine(new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, 0f));
            }
        }

        private static void DrawBinding(ArtDetail detail, ArtFormsRenderer target)
        {
            if (detail.HasAnchor == false)
                return;

            Gizmos.color = _anchorColor;
            Gizmos.DrawSphere(detail.Anchor, ANCHOR_RADIUS);
            ArtFormsAsset asset = target.Asset;
            ArtFormsGeometry geometry = asset != null ? asset.Geometry : null;
            ArtDetailBinding binding = detail.Binding;

            if (geometry == null || geometry.IsValid == false || binding.Triangle * 3 + 2 >= geometry.Triangles.Length)
                return;

            ArtFormsState state = target.State;
            int i0 = geometry.Triangles[binding.Triangle * 3];
            int i1 = geometry.Triangles[binding.Triangle * 3 + 1];
            int i2 = geometry.Triangles[binding.Triangle * 3 + 2];
            Vector3 p0 = ArtFormsEvaluator.FinalPos(asset, geometry, state, i0, target.EditorLatticeOffset(i0));
            Vector3 p1 = ArtFormsEvaluator.FinalPos(asset, geometry, state, i1, target.EditorLatticeOffset(i1));
            Vector3 p2 = ArtFormsEvaluator.FinalPos(asset, geometry, state, i2, target.EditorLatticeOffset(i2));
            Gizmos.color = _triangleColor;
            Gizmos.DrawLine(p0, p1);
            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p2, p0);
        }
    }
}
