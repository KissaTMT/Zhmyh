using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Добавляет смещения решётки к дельтам вершин. Catmull-Rom линеен по узлам, поэтому форма не меняется.
    /// </summary>
    public static class ArtFormsLatticeBake
    {
        public static void Add(ArtFormsAsset asset, Vector3[] vertexDelta, Vector3[] lattice)
        {
            if (asset == null || vertexDelta == null || lattice == null || lattice.Length == 0)
                return;

            ArtFormsGeometry geometry = asset.Geometry;

            if (geometry == null || geometry.IsValid == false)
                return;

            if (lattice.Length != asset.LatticeCount)
                return;

            int count = Mathf.Min(vertexDelta.Length, geometry.VertexCount);

            for (int i = 0; i < count; i++)
            {
                Vector3 position = geometry.BasePos[i];
                vertexDelta[i] += LatticeMath.Eval(
                    lattice,
                    asset.LatticeCols,
                    asset.LatticeRows,
                    asset.LatticeMin,
                    asset.LatticeSize,
                    new Vector2(position.x, position.y));
            }
        }
    }
}
