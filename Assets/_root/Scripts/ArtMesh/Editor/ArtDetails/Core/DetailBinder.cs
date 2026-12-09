using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    /// <summary>
    /// Привязывает деталь к месту на меше ArtForms: ищет треугольник под текущей позицией детали (в деформированной форме)
    /// и записывает барицентрические координаты. Перепривязка находит место по позиции в базовой форме.
    /// </summary>
    public static class DetailBinder
    {
        /// <summary>Привязка к точке меша, над которой сейчас стоит деталь (в осях ArtForms-детали).</summary>
        public static bool BindAtDetailPosition(ArtDetail detail, out string error)
        {
            ArtFormsAsset asset;
            ArtFormsGeometry geometry;
            ArtFormsState state;

            if (Prepare(detail, out asset, out geometry, out state, out error) == false)
                return false;

            Vector3 localPosition = detail.Target.transform.InverseTransformPoint(detail.transform.position);
            Vector2[] positions = new Vector2[geometry.VertexCount];

            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 lattice = detail.Target.EditorLatticeOffset(i);
                Vector3 finalPosition = ArtFormsEvaluator.FinalPos(asset, geometry, state, i, lattice);
                positions[i] = new Vector2(finalPosition.x, finalPosition.y);
            }

            int triangle;
            Vector3 barycentric;

            if (TriangleLocator.Locate(positions, geometry.Triangles, new Vector2(localPosition.x, localPosition.y), out triangle, out barycentric) == false)
            {
                error = "Could not find a triangle under the detail.";
                return false;
            }

            Write(detail, geometry, triangle, barycentric);
            detail.Refresh();
            return true;
        }

        /// <summary>Перепривязка после перепекания меша: место ищется по позиции в базовой форме.</summary>
        public static bool Rebind(ArtDetail detail, out string error)
        {
            ArtFormsGeometry geometry;

            if (Prepare(detail, out _, out geometry, out _, out error) == false)
                return false;

            if (detail.Binding.IsBound == false)
            {
                error = "The detail was not bound.";
                return false;
            }

            Vector2[] positions = new Vector2[geometry.VertexCount];

            for (int i = 0; i < positions.Length; i++)
                positions[i] = geometry.BasePos[i];

            int triangle;
            Vector3 barycentric;

            if (TriangleLocator.Locate(positions, geometry.Triangles, detail.Binding.BasePosition, out triangle, out barycentric) == false)
            {
                error = "Could not find the binding place on the new mesh.";
                return false;
            }

            Write(detail, geometry, triangle, barycentric);
            detail.Refresh();
            return true;
        }

        public static void Unbind(ArtDetail detail)
        {
            Undo.RecordObject(detail, "Unbind detail");
            detail.Binding.IsBound = false;
            EditorUtility.SetDirty(detail);
            detail.Refresh();
        }

        private static bool Prepare(
            ArtDetail detail,
            out ArtFormsAsset asset,
            out ArtFormsGeometry geometry,
            out ArtFormsState state,
            out string error)
        {
            asset = null;
            geometry = null;
            state = null;
            error = null;

            if (detail == null || detail.Target == null)
            {
                error = "The detail has no target (ArtFormsRenderer).";
                return false;
            }

            asset = detail.Target.Asset;

            if (asset == null || asset.Mesh == null)
            {
                error = "The target has no baked mesh.";
                return false;
            }

            geometry = asset.Geometry;

            if (geometry == null || geometry.IsValid == false)
            {
                error = "The target mesh is not readable (enable Read/Write on the mesh).";
                return false;
            }

            detail.Target.Refresh();
            state = detail.Target.State;

            if (state.VertexDelta.Length != geometry.VertexCount)
            {
                error = "The target state is not evaluated (is the target missing a material?).";
                return false;
            }

            return true;
        }

        private static void Write(ArtDetail detail, ArtFormsGeometry geometry, int triangle, Vector3 barycentric)
        {
            Undo.RecordObject(detail, "Bind detail");
            ArtDetailBinding binding = detail.Binding;
            binding.IsBound = true;
            binding.Triangle = triangle;
            binding.Barycentric = barycentric;
            binding.VertexCount = geometry.VertexCount;
            int triangleStart = triangle * 3;
            Vector2 p0 = geometry.BasePos[geometry.Triangles[triangleStart]];
            Vector2 p1 = geometry.BasePos[geometry.Triangles[triangleStart + 1]];
            Vector2 p2 = geometry.BasePos[geometry.Triangles[triangleStart + 2]];
            binding.BasePosition = barycentric.x * p0 + barycentric.y * p1 + barycentric.z * p2;
            EditorUtility.SetDirty(detail);
        }
    }
}
