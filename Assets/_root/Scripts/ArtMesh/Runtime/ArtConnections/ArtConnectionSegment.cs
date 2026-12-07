using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>Кусок между двумя точками. Цвет — центр текселя на общем листе.</summary>
    [Serializable]
    public sealed class ArtConnectionSegment
    {
        [FormerlySerializedAs("paletteUv")] public Vector2 PaletteUv = ArtConnectionAsset.DefaultPaletteUv;
    }
}
