using System;

using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>Параметры построения радиального меша. Только редактор; раскладка вершин после построения хранится в ArtFormsTopology.</summary>
    [Serializable]
    public sealed class ArtFormsBuildSettings
    {
        [Range(MIN_RAYS, MAX_RAYS)]
        [FormerlySerializedAs("rays")]
        public int Rays = DEFAULT_RAYS;                 // лучей от якоря (вершин на кольце)

        [Range(1, MAX_RINGS)]
        [FormerlySerializedAs("rings")]
        public int Rings = DEFAULT_RINGS;                  // колец от якоря до контура

        [Range(MIN_ALPHA, MAX_ALPHA)]
        [FormerlySerializedAs("alphaThreshold")]
        public float AlphaThreshold = DEFAULT_ALPHA;

        [Range(MIN_RING_BIAS, MAX_RING_BIAS)]
        [FormerlySerializedAs("ringBias")]
        public float RingBias = 1f;         // < 1 — кольца гуще у контура

        [Range(0, MAX_RIM_SMOOTH)]
        [FormerlySerializedAs("rimSmooth")]
        public int RimSmooth = 1;               // проходы сглаживания контура

        private const int MIN_RAYS = 8;
        private const int MAX_RAYS = 128;
        private const int DEFAULT_RAYS = 64;
        private const int MAX_RINGS = 24;
        private const int DEFAULT_RINGS = 7;
        private const float MIN_ALPHA = 0.01f;
        private const float MAX_ALPHA = 0.99f;
        private const float DEFAULT_ALPHA = 0.2f;
        private const float MIN_RING_BIAS = 0.3f;
        private const float MAX_RING_BIAS = 2f;
        private const int MAX_RIM_SMOOTH = 4;
    }
}
