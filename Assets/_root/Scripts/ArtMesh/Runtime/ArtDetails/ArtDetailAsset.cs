using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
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

        }

        private void OnValidate()
        {
            EnsureData();
        }
    }
}
