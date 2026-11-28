using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Направление «деталь → камера» в локальных осях детали. Углы: yaw 0…360 (0 = камера на оси +Z детали,
    /// 90 = на +X, 180 = сзади, 270 = на −X), pitch −90…90 (&gt; 0 = камера выше).
    /// </summary>
    public static class ArtFormsViewDirection
    {
        private const float MIN_DIRECTION_SQR_MAGNITUDE = 1e-12f;
        private const float FULL_CIRCLE_DEGREES = 360f;

        public static Vector3 FromCamera(Camera cam, Transform self, Transform space)
        {
            Vector3 toCam = cam.transform.position - self.position;
            Transform frame = space != null ? space : self;
            Vector3 l = frame.InverseTransformDirection(toCam);
            return l.sqrMagnitude > MIN_DIRECTION_SQR_MAGNITUDE ? l.normalized : Vector3.forward;
        }

        public static Vector3 FromAngles(float yawDeg, float pitchDeg)
        {
            float y = yawDeg * Mathf.Deg2Rad;
            float p = pitchDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
        }

        public static void ToAngles(Vector3 l, out float yaw, out float pitch)
        {
            yaw = Mathf.Repeat(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, FULL_CIRCLE_DEGREES);
            pitch = Mathf.Asin(Mathf.Clamp(l.y, -1f, 1f)) * Mathf.Rad2Deg;
        }
    }
}
