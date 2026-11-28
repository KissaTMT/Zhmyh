using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Считает точку привязки в осях ArtForms-детали: барицентрическая комбинация итоговых (деформированных) позиций
    /// вершин привязанного треугольника. Чистая функция; ArtForms только читается.
    /// </summary>
    public static class ArtDetailAnchorResolver
    {
        public static bool TryResolve(ArtFormsAsset asset, ArtFormsState state, ArtDetailBinding binding, out Vector3 anchor)
        {
            anchor = Vector3.zero;

            if (asset == null || asset.Mesh == null || state == null || binding == null || binding.IsBound == false)
                return false;

            ArtFormsGeometry geometry = asset.Geometry;

            if (geometry == null || geometry.IsValid == false || binding.VertexCount != geometry.VertexCount)
                return false;

            int triangleStart = binding.Triangle * 3;

            if (binding.Triangle < 0 || triangleStart + 2 >= geometry.Triangles.Length)
                return false;

            if (state.VertexDelta.Length != geometry.VertexCount)
                return false;

            Vector3 barycentric = binding.Barycentric;
            anchor = barycentric.x * ArtFormsEvaluator.FinalPos(asset, geometry, state, geometry.Triangles[triangleStart])
                + barycentric.y * ArtFormsEvaluator.FinalPos(asset, geometry, state, geometry.Triangles[triangleStart + 1])
                + barycentric.z * ArtFormsEvaluator.FinalPos(asset, geometry, state, geometry.Triangles[triangleStart + 2]);
            return true;
        }
    }
}
