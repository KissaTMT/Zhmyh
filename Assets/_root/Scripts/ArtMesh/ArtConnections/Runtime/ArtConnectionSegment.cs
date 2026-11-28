using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Runtime
{
    /// <summary>Кусок между двумя точками. Цвет — центр текселя на общем листе.</summary>
    [Serializable]
    public sealed class ArtConnectionSegment
    {
        [FormerlySerializedAs("paletteUv")] public Vector2 PaletteUv = ArtConnectionAsset.DefaultPaletteUv;
    }
}
