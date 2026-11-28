using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Данные арт-меша (ScriptableObject): запечённый меш, раскладка вершин, конфиг сетки и все виды.
    /// Рантайм-компонент только читает этот ассет. Меш хранится как под-ассет этого же файла.
    /// Никаких данных редактора здесь нет: они лежат в ArtFormsAuthoring (сборка редактора).
    /// </summary>
    [CreateAssetMenu(menuName = "ArtForms/Form Asset", fileName = "NewArtForm")]
    public sealed class ArtFormsAsset : ScriptableObject
    {
        [Header("Mesh (created in ArtForms Editor → Mesh → Bake)")]
        [FormerlySerializedAs("mesh")] public Mesh Mesh;
        [FormerlySerializedAs("topology")] public ArtFormsTopology Topology = new ArtFormsTopology();

        [Header("Deformation lattice (editor only)")]
        [FormerlySerializedAs("latticeCols")] [Range(MIN_LATTICE_DIM, LatticeMath.MAX_DIM)] public int LatticeCols = DEFAULT_LATTICE_DIM;
        [FormerlySerializedAs("latticeRows")] [Range(MIN_LATTICE_DIM, LatticeMath.MAX_DIM)] public int LatticeRows = DEFAULT_LATTICE_DIM;
        [HideInInspector] [FormerlySerializedAs("latticeMin")] public Vector2 LatticeMin; // область сетки, задаётся при Bake
        [HideInInspector] [FormerlySerializedAs("latticeSize")] public Vector2 LatticeSize;
        [FormerlySerializedAs("paletteUv")] public Vector2 PaletteUv = new Vector2(DEFAULT_PALETTE_COORD, DEFAULT_PALETTE_COORD); // центр текселя на общем листе

        [Header("Views")]
        [FormerlySerializedAs("views")] public List<ArtFormsView> Views = new List<ArtFormsView>();

        private const int MIN_LATTICE_DIM = 2;
        private const int DEFAULT_LATTICE_DIM = 5;
        private const float DEFAULT_PALETTE_COORD = 0.5f;

        [NonSerialized] private ArtFormsGeometry _geometry;

        public int VertexCount => Mesh != null ? Mesh.vertexCount : 0;

        public int LatticeCount => LatticeCols * LatticeRows;

        /// <summary>Кэш геометрии для CPU-вычислений. Рантайму на GPU-пути не нужен.</summary>
        public ArtFormsGeometry Geometry
        {
            get
            {
                if (Mesh == null)
                    return null;

                if (_geometry == null || _geometry.IsFor(Mesh) == false)
                    _geometry = ArtFormsGeometry.FromMesh(Mesh);

                return _geometry;
            }
        }

        public void InvalidateGeometry()
        {
            _geometry = null;
        }

        /// <summary>
        /// Не трогает ещё не запечённую решётку. После миграции сбрасывает правки вершин, если сменилось число вершин.
        /// </summary>
        public bool EnsureViewData()
        {
            if (Views == null)
                Views = new List<ArtFormsView>();

            if (Topology == null)
                Topology = new ArtFormsTopology();

            bool changed = false;
            int vertexCount = VertexCount;

            for (int i = 0; i < Views.Count; i++)
            {
                ArtFormsView view = Views[i];

                if (view.LatticeDelta != null && view.LatticeDelta.Length > 0)
                    continue;

                if (view.VertexDelta != null && vertexCount > 0 && view.VertexDelta.Length != vertexCount)
                {
                    string viewName = view.Name;
                    Debug.LogWarning("ArtForms: vertex edits for view '" + viewName + "' were reset: mesh topology changed.", this);
                    view.VertexDelta = null;
                    changed = true;
                }
            }

            return changed;
        }

        private void OnValidate()
        {
            EnsureViewData();
        }
    }
}
