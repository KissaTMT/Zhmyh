using UnityEngine;

namespace Components
{
    public sealed class SurfaceClimber
    {
        private const float REACH_PADDING = 0.35f;
        private const float HOLD_BONUS = 0.2f;
        private const float HANGABLE_NORMAL_Y = 0.7f;
        private const float UPRIGHT_AXIS_Y = 0.7f;
        private const float SKIN = 0.02f;
        private const float NORMAL_EPSILON_SQR = 0.0001f;
        private const int AXIS_X = 0;
        private const int AXIS_Z = 2;
        private const int HIT_CAPACITY = 8;

        private readonly Transform _transform;
        private readonly CharacterController _controller;
        private readonly Collider[] _overlaps;
        private readonly int _mask;

        private Collider _held;
        private Vector3 _point;
        private Vector3 _normal;
        private Vector3 _skinCorrection;
        private bool _hasContact;
        private bool _isUpperFace;
        private bool _isVertical;

        public SurfaceClimber(Transform transform, CharacterController controller)
        {
            _transform = transform;
            _controller = controller;
            _overlaps = new Collider[HIT_CAPACITY];
            _mask = LayerMask.GetMask("Climb");
        }

        public bool HasContact => _hasContact;

        public bool IsUpperFace => _isUpperFace;

        public bool IsVertical => _isVertical;

        public Vector3 Point => _point;

        public Vector3 Normal => _normal;

        public Vector3 SkinCorrection => _skinCorrection;

        public Collider Bark => _held;

        public void Probe()
        {
            Vector3 center = _transform.TransformPoint(_controller.center);
            float half = Mathf.Max(_controller.height * 0.5f - _controller.radius, 0f);
            Vector3 axis = _transform.up * half;
            float radius = _controller.radius + REACH_PADDING;
            int count = Physics.OverlapCapsuleNonAlloc(
                center - axis,
                center + axis,
                radius,
                _overlaps,
                _mask,
                QueryTriggerInteraction.Ignore);

            Collider nearest = null;
            Vector3 nearestPoint = Vector3.zero;
            float nearestScore = float.MaxValue;
            Collider wall = null;
            Vector3 wallPoint = Vector3.zero;
            float wallScore = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider collider = _overlaps[i];

                if (collider == null)
                    continue;

                Vector3 point = collider.ClosestPoint(center);
                Vector3 away = center - point;

                if (away.sqrMagnitude < NORMAL_EPSILON_SQR)
                    continue;

                float score = away.magnitude;

                if (collider == _held)
                    score -= HOLD_BONUS;

                if (score < nearestScore)
                {
                    nearestScore = score;
                    nearest = collider;
                    nearestPoint = point;
                }

                Vector3 normal = away / away.magnitude;

                if (IsWall(normal) == false || IsUpright(collider) == false || score >= wallScore)
                    continue;

                wallScore = score;
                wall = collider;
                wallPoint = point;
            }

            Collider chosen = wall != null ? wall : nearest;
            Vector3 chosenPoint = wall != null ? wallPoint : nearestPoint;

            if (chosen == null)
            {
                Clear();
                return;
            }

            Vector3 chosenNormal = center - chosenPoint;
            chosenNormal.Normalize();
            _held = chosen;
            _point = chosenPoint;
            _normal = chosenNormal;
            _hasContact = true;
            _isUpperFace = chosenNormal.y >= HANGABLE_NORMAL_Y;
            _isVertical = wall != null;
            _skinCorrection = chosenNormal * (Support(chosenNormal) - Vector3.Dot(center - chosenPoint, chosenNormal));
        }

        private bool IsWall(Vector3 normal)
        {
            float walkable = Mathf.Cos(_controller.slopeLimit * Mathf.Deg2Rad);

            return normal.y < walkable && normal.y > -walkable;
        }

        private static bool IsUpright(Collider collider)
        {
            CapsuleCollider capsule = collider as CapsuleCollider;

            if (capsule == null)
                return true;

            return Mathf.Abs(Axis(capsule).y) >= UPRIGHT_AXIS_Y;
        }

        private static Vector3 Axis(CapsuleCollider capsule)
        {
            if (capsule.direction == AXIS_X)
                return capsule.transform.right;

            if (capsule.direction == AXIS_Z)
                return capsule.transform.forward;

            return capsule.transform.up;
        }

        private float Support(Vector3 normal)
        {
            float halfExtent = Mathf.Max(_controller.height * 0.5f - _controller.radius, 0f);
            return _controller.radius + halfExtent * Mathf.Abs(normal.y) + SKIN;
        }

        private void Clear()
        {
            _held = null;
            _point = Vector3.zero;
            _normal = Vector3.zero;
            _skinCorrection = Vector3.zero;
            _hasContact = false;
            _isUpperFace = false;
            _isVertical = false;
        }
    }
}
