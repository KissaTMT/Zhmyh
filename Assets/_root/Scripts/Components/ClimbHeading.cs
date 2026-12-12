using UnityEngine;

namespace Components
{
    public sealed class ClimbHeading
    {
        private const float CARRY_DEGREES = 1f;
        private const float AXIS_EPSILON_SQR = 0.0001f;

        private Vector3 _anchorNormal;
        private Vector3 _basisNormal;
        private Vector3 _basisRight;
        private Vector3 _basisUp;
        private bool _hasAnchor;
        private bool _carrying;

        public void Reset()
        {
            _anchorNormal = Vector3.zero;
            _basisNormal = Vector3.zero;
            _basisRight = Vector3.zero;
            _basisUp = Vector3.zero;
            _hasAnchor = false;
            _carrying = false;
        }

        public bool TryCarry(Vector3 normal, out Vector3 right, out Vector3 up)
        {
            right = Vector3.zero;
            up = Vector3.zero;

            if (_hasAnchor == false)
                return false;

            if (_carrying == false && Vector3.Angle(_anchorNormal, normal) <= CARRY_DEGREES)
                return false;

            if (TryTransport(normal, out right, out up) == false)
                return false;

            _carrying = true;
            return true;
        }

        public void Remember(Vector3 normal, Vector3 right, Vector3 up)
        {
            if (HasAxes(right, up) == false)
                return;

            if (_hasAnchor == false)
            {
                _anchorNormal = normal;
                _hasAnchor = true;
            }

            _basisNormal = normal;
            _basisRight = right;
            _basisUp = up;
        }

        private bool TryTransport(Vector3 normal, out Vector3 right, out Vector3 up)
        {
            right = Vector3.zero;
            up = Vector3.zero;

            if (HasAxes(_basisRight, _basisUp) == false)
                return false;

            Quaternion turn = Quaternion.FromToRotation(_basisNormal, normal);
            right = Vector3.ProjectOnPlane(turn * _basisRight, normal);
            up = Vector3.ProjectOnPlane(turn * _basisUp, normal);

            if (HasAxes(right, up) == false)
                return false;

            right.Normalize();
            up.Normalize();
            up = Vector3.ProjectOnPlane(up, right);

            if (up.sqrMagnitude < AXIS_EPSILON_SQR)
                return false;

            up.Normalize();
            return true;
        }

        private static bool HasAxes(Vector3 right, Vector3 up)
        {
            return right.sqrMagnitude >= AXIS_EPSILON_SQR && up.sqrMagnitude >= AXIS_EPSILON_SQR;
        }
    }
}
