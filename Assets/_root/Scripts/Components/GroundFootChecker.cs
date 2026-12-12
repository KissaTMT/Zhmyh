using UnityEngine;

namespace Components
{
    public class GroundFootChecker : IGroundChecker
    {
        private const float SURFACE_CLEARANCE = 0.05f;
        private const float CAST_DISTANCE = SURFACE_CLEARANCE * 2f;
        private const float CONTACT_EPSILON_SQR = 0.000001f;
        private const int HIT_BUFFER_SIZE = 16;

        private readonly LayerMask _layerMask;
        private readonly Transform _ignore;
        private readonly float _minWalkableDot;
        private readonly Collider[] _hits;
        private readonly RaycastHit[] _contacts;
        private readonly IFootSurface[] _surfaces;

        private int _contactCount;
        private bool _hasCast;

        public GroundFootChecker(LayerMask layerMask, Transform ignore, float slopeLimit)
        {
            _layerMask = layerMask;
            _ignore = ignore;
            _minWalkableDot = Mathf.Cos(slopeLimit * Mathf.Deg2Rad);
            _hits = new Collider[HIT_BUFFER_SIZE];
            _contacts = new RaycastHit[HIT_BUFFER_SIZE];
            _surfaces = new IFootSurface[]
            {
                new BoxFootSurface(),
                new SphereFootSurface(),
                new CapsuleFootSurface(),
            };
        }

        public bool Check(Vector3 point, float radius)
        {
            _hasCast = false;
            float reach = radius + SURFACE_CLEARANCE;
            int count = Physics.OverlapSphereNonAlloc(point, reach, _hits, _layerMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider hit = _hits[i];

                if (IsIgnored(hit))
                    continue;

                if (IsWalkable(point, hit, radius, reach))
                    return true;
            }

            return false;
        }

        private bool IsIgnored(Collider hit)
        {
            if (_ignore == null)
                return false;

            Transform hitTransform = hit.transform;

            return hitTransform == _ignore || hitTransform.IsChildOf(_ignore);
        }

        // ClosestPoint allocates on non-convex meshes and terrain.
        private bool IsWalkable(Vector3 center, Collider hit, float radius, float reach)
        {
            Vector3 closest;

            for (int i = 0; i < _surfaces.Length; i++)
            {
                if (_surfaces[i].TryClosestPoint(hit, center, out closest) == false)
                    continue;

                return IsContactWalkable(center, closest, reach);
            }

            return IsCastWalkable(hit, center, radius);
        }

        private bool IsContactWalkable(Vector3 center, Vector3 closest, float reach)
        {
            Vector3 offset = center - closest;
            float distanceSqr = offset.sqrMagnitude;

            if (distanceSqr <= CONTACT_EPSILON_SQR)
                return true;

            if (distanceSqr > reach * reach)
                return false;

            float upDot = offset.y / Mathf.Sqrt(distanceSqr);

            return upDot >= _minWalkableDot;
        }

        private bool IsCastWalkable(Collider hit, Vector3 center, float radius)
        {
            if (_hasCast == false)
                CastFoot(center, radius);

            for (int i = 0; i < _contactCount; i++)
            {
                RaycastHit contact = _contacts[i];

                if (contact.collider != hit)
                    continue;

                if (Vector3.Dot(contact.normal, Vector3.up) >= _minWalkableDot)
                    return true;
            }

            return false;
        }

        private void CastFoot(Vector3 center, float radius)
        {
            Vector3 origin = center + Vector3.up * SURFACE_CLEARANCE;

            _contactCount = Physics.SphereCastNonAlloc(
                origin,
                radius,
                Vector3.down,
                _contacts,
                CAST_DISTANCE,
                _layerMask,
                QueryTriggerInteraction.Ignore);
            _hasCast = true;
        }

        private interface IFootSurface
        {
            bool TryClosestPoint(Collider collider, Vector3 center, out Vector3 closest);
        }

        private sealed class BoxFootSurface : IFootSurface
        {
            private const float HALF_EXTENT = 0.5f;

            public bool TryClosestPoint(Collider collider, Vector3 center, out Vector3 closest)
            {
                BoxCollider box = collider as BoxCollider;

                if (box == null)
                {
                    closest = default;
                    return false;
                }

                Transform space = box.transform;
                Vector3 local = space.InverseTransformPoint(center) - box.center;
                Vector3 half = box.size * HALF_EXTENT;
                Vector3 clamped = new Vector3(
                    Mathf.Clamp(local.x, -half.x, half.x),
                    Mathf.Clamp(local.y, -half.y, half.y),
                    Mathf.Clamp(local.z, -half.z, half.z));

                closest = space.TransformPoint(clamped + box.center);
                return true;
            }
        }

        private sealed class SphereFootSurface : IFootSurface
        {
            public bool TryClosestPoint(Collider collider, Vector3 center, out Vector3 closest)
            {
                SphereCollider sphere = collider as SphereCollider;

                if (sphere == null)
                {
                    closest = default;
                    return false;
                }

                Transform space = sphere.transform;
                Vector3 scale = space.lossyScale;
                float scaleMax = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                float radius = sphere.radius * scaleMax;
                Vector3 origin = space.TransformPoint(sphere.center);
                Vector3 offset = center - origin;
                float distanceSqr = offset.sqrMagnitude;

                if (distanceSqr <= radius * radius)
                {
                    closest = center;
                    return true;
                }

                closest = origin + offset * (radius / Mathf.Sqrt(distanceSqr));
                return true;
            }
        }

        private sealed class CapsuleFootSurface : IFootSurface
        {
            private const int AXIS_X = 0;
            private const int AXIS_Z = 2;
            private const float HALF = 0.5f;
            private const float MIN_HEIGHT_IN_RADII = 2f;

            public bool TryClosestPoint(Collider collider, Vector3 center, out Vector3 closest)
            {
                CapsuleCollider capsule = collider as CapsuleCollider;

                if (capsule == null)
                {
                    closest = default;
                    return false;
                }

                Vector3 pointA;
                Vector3 pointB;
                float radius;
                WorldSegment(capsule, out pointA, out pointB, out radius);
                Vector3 segmentPoint = ClosestOnSegment(pointA, pointB, center);
                Vector3 offset = center - segmentPoint;
                float distanceSqr = offset.sqrMagnitude;

                if (distanceSqr <= radius * radius)
                {
                    closest = center;
                    return true;
                }

                closest = segmentPoint + offset * (radius / Mathf.Sqrt(distanceSqr));
                return true;
            }

            private static void WorldSegment(CapsuleCollider capsule, out Vector3 pointA, out Vector3 pointB, out float radius)
            {
                Transform space = capsule.transform;
                Vector3 scale = space.lossyScale;
                Vector3 axis;
                float heightScale;
                float radiusScale;

                switch (capsule.direction)
                {
                    case AXIS_X:
                        axis = space.right;
                        heightScale = Mathf.Abs(scale.x);
                        radiusScale = Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                        break;

                    case AXIS_Z:
                        axis = space.forward;
                        heightScale = Mathf.Abs(scale.z);
                        radiusScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
                        break;

                    default:
                        axis = space.up;
                        heightScale = Mathf.Abs(scale.y);
                        radiusScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                        break;
                }

                radius = capsule.radius * radiusScale;
                float height = Mathf.Max(capsule.height * heightScale, radius * MIN_HEIGHT_IN_RADII);
                float halfSegment = height * HALF - radius;
                Vector3 origin = space.TransformPoint(capsule.center);
                pointA = origin + axis * halfSegment;
                pointB = origin - axis * halfSegment;
            }

            private static Vector3 ClosestOnSegment(Vector3 start, Vector3 end, Vector3 point)
            {
                Vector3 segment = end - start;
                float lengthSqr = segment.sqrMagnitude;

                if (lengthSqr <= CONTACT_EPSILON_SQR)
                    return start;

                float t = Vector3.Dot(point - start, segment) / lengthSqr;

                if (t <= 0f)
                    return start;

                if (t >= 1f)
                    return end;

                return start + segment * t;
            }
        }
    }
}
