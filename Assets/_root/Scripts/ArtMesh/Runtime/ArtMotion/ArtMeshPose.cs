using System;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Добавка позы. Нулевая добавка не сдвигает базу: позиция 0, поворот 0, масштаб 1.
    /// </summary>
    [Serializable]
    public struct ArtMeshPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
        public float Yaw;
        public float Pitch;
        public float Roll;

        public static ArtMeshPose Identity
        {
            get
            {
                return new ArtMeshPose
                {
                    Position = Vector3.zero,
                    Rotation = Quaternion.identity,
                    Scale = Vector3.one,
                    Yaw = 0f,
                    Pitch = 0f,
                    Roll = 0f
                };
            }
        }

        public static ArtMeshPose Lerp(ArtMeshPose from, ArtMeshPose to, float weight)
        {
            return new ArtMeshPose
            {
                Position = Vector3.Lerp(from.Position, to.Position, weight),
                Rotation = Quaternion.Slerp(from.Rotation, to.Rotation, weight),
                Scale = Vector3.Lerp(from.Scale, to.Scale, weight),
                Yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, weight),
                Pitch = Mathf.Lerp(from.Pitch, to.Pitch, weight),
                Roll = Mathf.LerpAngle(from.Roll, to.Roll, weight)
            };
        }

        public static ArtMeshPose Add(ArtMeshPose basePose, ArtMeshPose extra)
        {
            return new ArtMeshPose
            {
                Position = basePose.Position + extra.Position,
                Rotation = basePose.Rotation * extra.Rotation,
                Scale = Vector3.Scale(basePose.Scale, extra.Scale),
                Yaw = basePose.Yaw + extra.Yaw,
                Pitch = basePose.Pitch + extra.Pitch,
                Roll = basePose.Roll + extra.Roll
            };
        }
    }
}
