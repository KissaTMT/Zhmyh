using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Runtime
{
    /// <summary>Старая позиция начала. Нужна только чтобы один раз перенести её на первую точку.</summary>
    [Serializable]
    public sealed class ArtConnectionPin
    {
        [FormerlySerializedAs("position")] public Vector3 Position;
        [FormerlySerializedAs("rotation")] public Quaternion Rotation = Quaternion.identity;
    }
}
