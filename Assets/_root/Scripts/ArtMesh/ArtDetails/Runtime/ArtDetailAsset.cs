using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>Данные детали: виды и визуальные части. Меши частей лежат под-ассетами этого файла.</summary>
    [CreateAssetMenu(menuName = "ArtDetails/Detail Asset", fileName = "NewDetail")]
    public sealed class ArtDetailAsset : ScriptableObject
    {
        public const int DEFAULT_GRID = 4;
        public const float MIN_WEIGHT_POWER = 0.5f;
        public const float MAX_WEIGHT_POWER = 12f;
        public const float DEFAULT_WEIGHT_POWER = 2f;

        [FormerlySerializedAs("blendMode")]
        public ArtDetailBlendMode BlendMode = ArtDetailBlendMode.Local;

        [Range(MIN_WEIGHT_POWER, MAX_WEIGHT_POWER)]
        [FormerlySerializedAs("weightPower")]
        public float WeightPower = DEFAULT_WEIGHT_POWER;

        [FormerlySerializedAs("parts")]
        public List<ArtDetailPart> Parts = new List<ArtDetailPart>();

        [FormerlySerializedAs("views")]
        public List<ArtDetailView> Views = new List<ArtDetailView>();

        public void EnsureData()
        {
            if (Parts == null)
                Parts = new List<ArtDetailPart>();

            if (Views == null)
                Views = new List<ArtDetailView>();

            for (int viewIndex = 0; viewIndex < Views.Count; viewIndex++)
                EnsureView(Views[viewIndex]);
        }

        private void EnsureView(ArtDetailView view)
        {
            if (view.PartDeltas == null)
                view.PartDeltas = new List<ArtDetailPartDelta>();

            while (view.PartDeltas.Count < Parts.Count)
                view.PartDeltas.Add(new ArtDetailPartDelta());

            while (view.PartDeltas.Count > Parts.Count)
                view.PartDeltas.RemoveAt(view.PartDeltas.Count - 1);

            for (int partIndex = 0; partIndex < Parts.Count; partIndex++)
            {
                ArtDetailPart part = Parts[partIndex];
                ArtDetailPartDelta delta = view.PartDeltas[partIndex];

                if (part.Mode != ArtDetailMeshMode.Grid)
                    continue;

                int vertexCount = part.GridVertexCount;

                if (delta.Lattice != null && delta.Lattice.Length != part.LatticeCount)
                    delta.Lattice = null;

                if (delta.Vertices != null && delta.Vertices.Length == vertexCount)
                    continue;

                Vector3[] vertices = new Vector3[vertexCount];

                if (partIndex == 0 && view.VertexDelta != null && view.VertexDelta.Length == vertexCount)
                    Array.Copy(view.VertexDelta, vertices, vertexCount);

                delta.Vertices = vertices;
            }
        }

        private void OnValidate()
        {
            EnsureData();
        }
    }
}
