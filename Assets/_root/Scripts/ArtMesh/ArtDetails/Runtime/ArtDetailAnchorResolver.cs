using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Считает точку привязки в осях ArtForms-детали: барицентрическая комбинация позиций вершин треугольника,
    /// как их рисует шейдер. Решётка берётся у рендерера; без него её нет.
    /// </summary>
    public static class ArtDetailAnchorResolver
    {
        public static bool TryResolve(ArtFormsAsset asset, ArtFormsState state, ArtDetailBinding binding, ArtFormsRenderer renderer, out Vector3 anchor)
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
            int i0 = geometry.Triangles[triangleStart];
            int i1 = geometry.Triangles[triangleStart + 1];
            int i2 = geometry.Triangles[triangleStart + 2];
            anchor = barycentric.x * Position(asset, geometry, state, renderer, i0)
                + barycentric.y * Position(asset, geometry, state, renderer, i1)
                + barycentric.z * Position(asset, geometry, state, renderer, i2);
            return true;
        }

        private static Vector3 Position(ArtFormsAsset asset, ArtFormsGeometry geometry, ArtFormsState state, ArtFormsRenderer renderer, int index)
        {
            Vector3 lattice = renderer != null ? renderer.EditorLatticeOffset(index) : Vector3.zero;
            return ArtFormsEvaluator.FinalPos(asset, geometry, state, index, lattice);
        }
    }
}
