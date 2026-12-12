using UnityEngine;

namespace Components
{
    public static class BarkCylinder
    {
        private const float AXIS_EPSILON_SQR = 0.0001f;
        private const int AXIS_X = 0;
        private const int AXIS_Z = 2;

        public static bool TryRead(Collider collider, out Vector3 origin, out Vector3 axis, out float radius)
        {
            origin = Vector3.zero;
            axis = Vector3.up;
            radius = 0f;

            CapsuleCollider capsule = collider as CapsuleCollider;

            if (capsule == null)
                return false;

            axis = Axis(capsule);

            if (axis.sqrMagnitude < AXIS_EPSILON_SQR)
                return false;

            axis.Normalize();
            origin = capsule.transform.TransformPoint(capsule.center);
            radius = capsule.radius * RadiusScale(capsule);

            return radius > 0f;
        }

        private static Vector3 Axis(CapsuleCollider capsule)
        {
            if (capsule.direction == AXIS_X)
                return capsule.transform.right;

            if (capsule.direction == AXIS_Z)
                return capsule.transform.forward;

            return capsule.transform.up;
        }

        private static float RadiusScale(CapsuleCollider capsule)
        {
            Vector3 scale = capsule.transform.lossyScale;
            float x = Mathf.Abs(scale.x);
            float y = Mathf.Abs(scale.y);
            float z = Mathf.Abs(scale.z);

            if (capsule.direction == AXIS_X)
                return Mathf.Max(y, z);

            if (capsule.direction == AXIS_Z)
                return Mathf.Max(x, y);

            return Mathf.Max(x, z);
        }
    }
}
