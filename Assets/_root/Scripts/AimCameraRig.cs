using Unity.Cinemachine;
using UnityEngine;
using Zenject;

namespace _root.Scripts
{
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    public sealed class AimCameraRig : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 50;

        private const float SENSITIVITY = 6f;
        private const float PITCH_UP = -80f;
        private const float PITCH_DOWN = 55f;
        private const float FULL_TURN = 360f;
        private const float HALF_TURN = 180f;
        private const float DIRECTION_EPSILON = 0.0001f;
        private const float FLAT_EPSILON = 0.001f;

        private CinemachineCamera _camera;
        private CinemachineOrbitalFollow _orbit;
        private Transform _target;
        private Transform _anchor;
        private IInput _input;
        private float _yaw;
        private float _pitch;

        public bool IsSelected { get; private set; }

        [Inject]
        public void Construct(IInput input, PlayerZhmyhBrian player)
        {
            _input = input;
            _target = player.Transform;
            EnsureAnchor();
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
        }

        public void MatchForward(Vector3 worldForward)
        {
            if (_target == null || worldForward.sqrMagnitude <= DIRECTION_EPSILON)
                return;

            Vector3 local = Quaternion.Inverse(_target.rotation) * worldForward;
            float flat = new Vector2(local.x, local.z).magnitude;

            if (flat > FLAT_EPSILON)
                _yaw = WrapYaw(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg);

            float elevation = Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg;
            _pitch = Mathf.Clamp(-elevation, PITCH_UP, PITCH_DOWN);
            LockOrbit();
            PlaceAnchor();
        }

        private void Awake()
        {
            _camera = GetComponent<CinemachineCamera>();
            _orbit = GetComponent<CinemachineOrbitalFollow>();
            EnsureAnchor();
        }

        private void OnDestroy()
        {
            if (_anchor == null)
                return;

            Destroy(_anchor.gameObject);
        }

        private void LateUpdate()
        {
            LockOrbit();

            if (IsSelected && _input != null)
                ApplyLook(_input.GetLook());

            PlaceAnchor();
        }

        private void ApplyLook(Vector2 delta)
        {
            if (delta == Vector2.zero)
                return;

            _yaw = WrapYaw(_yaw + delta.x * SENSITIVITY * Time.deltaTime);
            _pitch = Mathf.Clamp(_pitch - delta.y * SENSITIVITY * Time.deltaTime, PITCH_UP, PITCH_DOWN);
        }

        private void LockOrbit()
        {
            if (_orbit == null)
                return;

            _orbit.HorizontalAxis.Value = 0f;
            _orbit.VerticalAxis.Value = 0f;
        }

        private void EnsureAnchor()
        {
            if (_anchor != null || _target == null || _camera == null)
                return;

            GameObject anchorObject = new GameObject("Aim Camera Anchor");
            _anchor = anchorObject.transform;
            _anchor.SetParent(_target, false);
            _camera.Follow = _anchor;
            _camera.LookAt = _anchor;
            PlaceAnchor();
        }

        private void PlaceAnchor()
        {
            if (_anchor == null)
                return;

            _anchor.localPosition = Vector3.zero;
            _anchor.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        private static float WrapYaw(float yaw)
        {
            return Mathf.Repeat(yaw + HALF_TURN, FULL_TURN) - HALF_TURN;
        }
    }
}
