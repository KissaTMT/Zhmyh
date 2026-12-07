using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>Настройки маски: деталь не выходит за силуэт меша, на котором она стоит.</summary>
    [Serializable]
    public sealed class ArtDetailMaskSettings
    {
        [FormerlySerializedAs("enabled")]
        public bool Enabled = true;

        [Min(0f)]
        [FormerlySerializedAs("inset")]
        public float Inset = 0f;       // насколько отступать внутрь от границы силуэта (локальные единицы)
    }
}
