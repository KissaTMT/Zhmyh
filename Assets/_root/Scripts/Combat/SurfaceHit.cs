using UnityEngine;

namespace _root.Scripts.Combat
{
    public static class SurfaceHit
    {
        private const float BACKSTEP = 0.05f;
        private const float REACH = 0.2f;
        private const float DIRECTION_EPSILON = 0.0001f;

        public static Vector3 Normal(Vector3 point, Vector3 impulse, LayerMask mask)
        {
            if (impulse.sqrMagnitude <= DIRECTION_EPSILON)
                return Vector3.up;

            Vector3 direction = impulse.normalized;
            Vector3 origin = point - direction * BACKSTEP;

            if (Physics.Raycast(origin, direction, out RaycastHit hit, REACH, mask, QueryTriggerInteraction.Ignore) == false)
                return -direction;

            if (hit.normal.sqrMagnitude <= DIRECTION_EPSILON)
                return -direction;

            return hit.normal;
        }
    }
}
