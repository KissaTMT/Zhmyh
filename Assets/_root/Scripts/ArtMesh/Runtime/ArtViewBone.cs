using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Yaw и pitch пустого Transform относительно viewSpace.
    /// Нулевые углы оставляют направление камеры как есть.
    /// </summary>
    public static class ArtViewBone
    {
        private const float FULL_TURN = 360f;
        private const float MIN_PITCH = -90f;
        private const float MAX_PITCH = 90f;
        private const float MIN_DIRECTION_SQR = 1e-8f;
        private const float PARALLEL_DOT = 0.999f;

        public static void Read(Transform bone, Transform viewSpace, out float yaw, out float pitch)
        {
            if (bone == null || viewSpace == null)
            {
                yaw = 0f;
                pitch = 0f;
                return;
            }

            Vector3 forward = viewSpace.InverseTransformDirection(bone.forward);
            ArtFormsViewDirection.ToAngles(forward, out yaw, out pitch);
        }

        public static void SetAngles(Transform bone, Transform viewSpace, float yaw, float pitch)
        {
            if (bone == null || viewSpace == null)
                return;

            Vector3 forward = viewSpace.TransformDirection(ArtFormsViewDirection.FromAngles(yaw, pitch));

            if (forward.sqrMagnitude <= MIN_DIRECTION_SQR)
                return;

            Vector3 up = viewSpace.up;

            if (Mathf.Abs(Vector3.Dot(forward.normalized, up)) >= PARALLEL_DOT)
                up = viewSpace.right;

            bone.rotation = Quaternion.LookRotation(forward, up);
        }

        public static Vector3 Combine(Vector3 cameraDirection, float boneYaw, float bonePitch)
        {
            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(cameraDirection, out yaw, out pitch);
            yaw = Mathf.Repeat(yaw + boneYaw, FULL_TURN);
            pitch = Mathf.Clamp(pitch + bonePitch, MIN_PITCH, MAX_PITCH);
            return ArtFormsViewDirection.FromAngles(yaw, pitch);
        }
    }
}
