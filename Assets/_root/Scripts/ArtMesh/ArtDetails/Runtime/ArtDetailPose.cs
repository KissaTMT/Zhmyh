using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Поза детали (только Transform): позиция относительно точки привязки, поворот, масштаб.
    /// Позиция задана в осях ArtForms-детали, к которой привязана деталь.
    /// </summary>
    public struct ArtDetailPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;

        public ArtDetailPose(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }

        public static ArtDetailPose Identity => new ArtDetailPose(Vector3.zero, Quaternion.identity, Vector3.one);

        /// <summary>Интерполяция поз: позиция и масштаб линейно, поворот по кратчайшей дуге.</summary>
        public static ArtDetailPose Lerp(ArtDetailPose a, ArtDetailPose b, float t)
        {
            return new ArtDetailPose(
                Vector3.Lerp(a.Position, b.Position, t),
                Quaternion.Slerp(a.Rotation, b.Rotation, t),
                Vector3.Lerp(a.Scale, b.Scale, t));
        }
    }
}
