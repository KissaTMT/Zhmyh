using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Силуэт ArtForms как многоугольник в осях детали: итоговые позиции вершин внешнего кольца радиального меша.
    /// Считается в Refresh и следует за деформацией: правки вершин, решётка, scale и offset видов.
    /// </summary>
    public sealed class SilhouetteCalculator
    {
        public const int MIN_POINTS = 3;
        public const int MAX_POINTS = 128;    // ArtForms допускает до 128 лучей

        /// <summary>Записывает точки в buffer, возвращает их число (0, если силуэт получить нельзя).</summary>
        public int Compute(ArtFormsAsset asset, ArtFormsState state, Vector2[] buffer, ArtFormsRenderer renderer)
        {
            if (asset == null || asset.Mesh == null || state == null || buffer == null)
                return 0;

            ArtFormsGeometry geometry = asset.Geometry;
            ArtFormsTopology topology = asset.Topology;

            if (geometry == null || geometry.IsValid == false || topology.IsRadialFor(geometry.VertexCount) == false)
                return 0;

            if (state.VertexDelta.Length != geometry.VertexCount)
                return 0;

            int count = Mathf.Min(topology.Rays, buffer.Length);
            int first = 1 + (topology.Rings - 1) * topology.Rays;

            for (int ray = 0; ray < count; ray++)
            {
                int index = first + ray;
                Vector3 lattice = renderer != null ? renderer.EditorLatticeOffset(index) : Vector3.zero;
                Vector3 position = ArtFormsEvaluator.FinalPos(asset, geometry, state, index, lattice);
                buffer[ray] = new Vector2(position.x, position.y);
            }

            return count;
        }
    }
}
