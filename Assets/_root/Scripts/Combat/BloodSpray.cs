using UnityEngine;

namespace _root.Scripts.Combat
{
    public sealed class BloodSpray
    {
        private const int SPRAY_RAYS = 18;
        private const int CLUSTER = 2;
        private const int HIT_BUFFER = 8;
        private const int GROUND_STRIDE = 3;
        private const float SPRAY_DISTANCE = 3.2f;
        private const float CLUSTER_OFFSET = 0.22f;
        private const float ORIGIN_LIFT = 0.12f;
        private const float OUTWARD = 0.2f;
        private const float DOWN_BIAS = 1.35f;
        private const float GROUND_DOWN = 2.4f;
        private const float SPREAD = 0.85f;
        private const float FULL_TURN = 360f;
        private const float STEP = FULL_TURN / SPRAY_RAYS;
        private const float DIRECTION_EPSILON = 0.0001f;

        private readonly BloodDroplets _droplets;
        private readonly BloodStainPool _stains;
        private readonly LayerMask _mask;
        private readonly RaycastHit[] _hits = new RaycastHit[HIT_BUFFER];

        public BloodSpray(BloodDroplets droplets, BloodStainPool stains)
        {
            _droplets = droplets;
            _stains = stains;
            _mask = LayerMask.GetMask("Default", "Hitbox", "Ground");
        }

        public int Spray(Vector3 point, Vector3 impulse, Collider collider, int[] stains)
        {
            if (stains == null || stains.Length == 0 || collider == null || _stains == null)
                return 0;

            Vector3 normal = SurfaceHit.Normal(point, impulse, _mask);
            _droplets.Emit(point, normal);

            int count = 0;
            Vector3 origin = point + normal * ORIGIN_LIFT;

            for (int i = 0; i < SPRAY_RAYS && count < stains.Length; i++)
            {
                Vector3 direction = SprayDirection(normal, i);

                if (TrySurface(origin, direction, out RaycastHit hit) == false)
                    continue;

                count = PlaceCluster(stains, count, hit);
            }

            return count;
        }

        public void Release(int id)
        {
            if (_stains == null)
                return;

            _stains.Release(id);
        }

        private int PlaceCluster(int[] stains, int count, RaycastHit hit)
        {
            Transform host = hit.collider.transform;

            for (int i = 0; i < CLUSTER && count < stains.Length; i++)
            {
                Vector3 point = hit.point;

                if (i > 0)
                    point += TangentShift(hit.normal);

                count = TryPlace(stains, count, point, hit.normal, host);
            }

            return count;
        }

        private bool TrySurface(Vector3 origin, Vector3 direction, out RaycastHit closest)
        {
            closest = default;
            int found = Physics.RaycastNonAlloc(origin, direction, _hits, SPRAY_DISTANCE, _mask, QueryTriggerInteraction.Ignore);

            if (found == 0)
                return false;

            float best = SPRAY_DISTANCE;
            bool hit = false;

            for (int i = 0; i < found; i++)
            {
                Collider collider = _hits[i].collider;

                if (collider == null || IsCharacter(collider))
                    continue;

                if (_hits[i].distance >= best)
                    continue;

                best = _hits[i].distance;
                closest = _hits[i];
                hit = true;
            }

            return hit;
        }

        private int TryPlace(int[] stains, int count, Vector3 point, Vector3 normal, Transform host)
        {
            if (count >= stains.Length)
                return count;

            int id = _stains.Place(point, normal, host);

            if (id == 0)
                return count;

            stains[count] = id;
            return count + 1;
        }

        private static bool IsCharacter(Collider collider)
        {
            return collider.GetComponentInParent<Unit>() != null;
        }

        private static Vector3 TangentShift(Vector3 normal)
        {
            Axes(normal, out Vector3 tangent, out Vector3 bitangent);
            return tangent * Random.Range(-CLUSTER_OFFSET, CLUSTER_OFFSET) + bitangent * Random.Range(-CLUSTER_OFFSET, CLUSTER_OFFSET);
        }

        private static Vector3 SprayDirection(Vector3 normal, int index)
        {
            Axes(normal, out Vector3 tangent, out Vector3 bitangent);
            float turn = (index * STEP + Random.Range(0f, STEP)) * Mathf.Deg2Rad;
            Vector3 around = tangent * Mathf.Cos(turn) + bitangent * Mathf.Sin(turn);
            float down = index % GROUND_STRIDE == 0 ? GROUND_DOWN : DOWN_BIAS;
            Vector3 direction = normal * OUTWARD + Vector3.down * down + around * SPREAD;

            if (direction.sqrMagnitude <= DIRECTION_EPSILON)
                return Vector3.down;

            return direction.normalized;
        }

        private static void Axes(Vector3 normal, out Vector3 tangent, out Vector3 bitangent)
        {
            tangent = Vector3.Cross(normal, Vector3.up);

            if (tangent.sqrMagnitude <= DIRECTION_EPSILON)
                tangent = Vector3.Cross(normal, Vector3.right);

            tangent.Normalize();
            bitangent = Vector3.Cross(normal, tangent);
        }
    }
}
