using UnityEngine;

namespace _root.Scripts.Brains.Player
{
    public static class PlayerCrosshairAim
    {
        private const float RANGE = 32f;
        private const int HIT_CAPACITY = 16;

        private static readonly RaycastHit[] _hits = new RaycastHit[HIT_CAPACITY];

        public static Vector3 Target(Camera camera, Vector2 screenPosition, Transform ignored)
        {
            Ray ray = camera.ScreenPointToRay(screenPosition);
            int count = Physics.RaycastNonAlloc(
                ray,
                _hits,
                RANGE,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float nearest = RANGE;
            bool found = false;
            Vector3 point = ray.GetPoint(RANGE);

            for (int i = 0; i < count; i++)
            {
                Transform hit = _hits[i].transform;

                if (hit == null)
                    continue;

                if (ignored != null && hit.IsChildOf(ignored))
                    continue;

                if (_hits[i].distance >= nearest)
                    continue;

                nearest = _hits[i].distance;
                point = _hits[i].point;
                found = true;
            }

            if (found == false)
                return ray.GetPoint(RANGE);

            return point;
        }
    }
}
