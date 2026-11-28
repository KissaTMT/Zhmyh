using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Добавляет смещения решётки части к дельтам вершин её сетки. Пустой массив не трогает.
    /// </summary>
    public static class ArtDetailLatticeBake
    {
        public static void Add(ArtDetailPart part, Vector3[] vertexDelta, Vector3[] lattice)
        {
            if (part == null || vertexDelta == null || lattice == null || lattice.Length == 0)
                return;

            if (lattice.Length != part.LatticeCount)
                return;

            int columns = Mathf.Max(1, part.Columns);
            int rows = Mathf.Max(1, part.Rows);
            int stride = columns + 1;
            int count = Mathf.Min(vertexDelta.Length, part.GridVertexCount);
            int latticeColumns = Mathf.Clamp(part.LatticeColumns, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
            int latticeRows = Mathf.Clamp(part.LatticeRows, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);

            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                {
                    int index = row * stride + column;

                    if (index >= count)
                        return;

                    float u = column / (float)columns;
                    float v = row / (float)rows;
                    Vector2 point = part.LatticeMin + Vector2.Scale(part.LatticeSize, new Vector2(u, v));
                    vertexDelta[index] += LatticeMath.Eval(
                        lattice,
                        latticeColumns,
                        latticeRows,
                        part.LatticeMin,
                        part.LatticeSize,
                        point);
                }
            }
        }
    }
}
