using System;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    public enum ArtDetailMeshMode
    {
        Quad = 0,
        Grid = 1,
        Sprite = 2
    }

    /// <summary>
    /// Визуальная часть детали. Лежит в ArtDetailAsset, своего ассета нет.
    /// Меш — под-ассет того же файла, UV уже на общем листе.
    /// </summary>
    [Serializable]
    public sealed class ArtDetailPart
    {
        public const float HALF_EXTENT = 0.5f;
        public const int MAX_GRID_DIMENSION = 16;
        public const int MIN_LATTICE_DIMENSION = 2;
        public static readonly Vector2 UnitMin = new Vector2(-HALF_EXTENT, -HALF_EXTENT);

        [FormerlySerializedAs("name")]
        public string Name = "Part";

        [FormerlySerializedAs("mode")]
        public ArtDetailMeshMode Mode = ArtDetailMeshMode.Quad;

        [FormerlySerializedAs("mesh")]
        public Mesh Mesh;

        [FormerlySerializedAs("material")]
        public Material Material;

        [FormerlySerializedAs("localPosition")]
        public Vector3 LocalPosition;

        [FormerlySerializedAs("localEuler")]
        public Vector3 LocalEuler;

        [FormerlySerializedAs("localScale")]
        public Vector3 LocalScale = Vector3.one;

        [FormerlySerializedAs("sortingOrder")]
        public int SortingOrder;

        [Range(1, MAX_GRID_DIMENSION)]
        [FormerlySerializedAs("columns")]
        public int Columns = ArtDetailAsset.DEFAULT_GRID;

        [Range(1, MAX_GRID_DIMENSION)]
        [FormerlySerializedAs("rows")]
        public int Rows = ArtDetailAsset.DEFAULT_GRID;

        [Range(MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM)]
        [FormerlySerializedAs("latticeColumns")]
        public int LatticeColumns = ArtDetailAsset.DEFAULT_GRID;

        [Range(MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM)]
        [FormerlySerializedAs("latticeRows")]
        public int LatticeRows = ArtDetailAsset.DEFAULT_GRID;

        [FormerlySerializedAs("latticeMin")]
        public Vector2 LatticeMin = UnitMin;

        [FormerlySerializedAs("latticeSize")]
        public Vector2 LatticeSize = Vector2.one;

        public int GridVertexCount
        {
            get
            {
                int columnCount = Mathf.Max(1, Columns);
                int rowCount = Mathf.Max(1, Rows);
                return (columnCount + 1) * (rowCount + 1);
            }
        }

        public int LatticeCount
        {
            get
            {
                int columnCount = Mathf.Clamp(LatticeColumns, MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
                int rowCount = Mathf.Clamp(LatticeRows, MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
                return columnCount * rowCount;
            }
        }
    }
}
