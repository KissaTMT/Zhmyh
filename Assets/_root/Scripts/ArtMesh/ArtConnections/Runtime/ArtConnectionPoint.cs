using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Runtime
{
    /// <summary>
    /// Точка цепочки. Позиция и поворот считаются от предыдущей точки.
    /// У первой точки это оси персонажа.
    /// </summary>
    [Serializable]
    public sealed class ArtConnectionPoint
    {
        public const float ROTATION_SQUARE_MIN = 0.5f;

        [FormerlySerializedAs("offset")] [FormerlySerializedAs("position")] public Vector3 Position;
        [FormerlySerializedAs("rotation")] public Quaternion Rotation = Quaternion.identity;
        [FormerlySerializedAs("radius")] public float Radius = ArtConnectionAsset.DEFAULT_RADIUS;

        public static Quaternion NormalizeRotation(Quaternion rotation)
        {
            float square = rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w;

            if (square < ROTATION_SQUARE_MIN)
                return Quaternion.identity;

            return Quaternion.Normalize(rotation);
        }
    }
}
