using Unity.Cinemachine;
using UnityEngine;
using Zenject;

namespace _root.Scripts
{
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    public sealed class HangCameraRig : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 50;

        private const float SENSITIVITY = 6f;
        private const float PITCH_UP = 0f;
        private const float PITCH_DOWN = 80f;
        private const float EYE_FORWARD = 0.2f;
        private const float GAZE_DISTANCE = 8f;
        private const float FULL_TURN = 360f;
        private const float HALF_TURN = 180f;
        private const float DIRECTION_EPSILON = 0.0001f;
        private const float FLAT_EPSILON = 0.001f;

        private CinemachineCamera _camera;
        private CinemachineOrbitalFollow _orbit;
        private PlayerZhmyhBrian _player;
        private Transform _target;
        private Transform _anchor;
        private Transform _gaze;
        private IInput _input;
        private float _yaw;
        private float _pitch;

        public bool IsSelected { get; private set; }

        [Inject]
        public void Construct(IInput input, PlayerZhmyhBrian player)
        {
            _input = input;
            _player = player;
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

            GameObject anchorObject = new GameObject("Hang Camera Anchor");
            _anchor = anchorObject.transform;
            _anchor.SetParent(_target, false);
            GameObject gazeObject = new GameObject("Hang Camera Gaze");
            _gaze = gazeObject.transform;
            _gaze.SetParent(_anchor, false);
            _gaze.localPosition = new Vector3(0f, 0f, GAZE_DISTANCE);
            _camera.Follow = _anchor;
            _camera.LookAt = _gaze;
            PlaceAnchor();
        }

        private void PlaceAnchor()
        {
            if (_anchor == null || _target == null)
                return;

            Quaternion yaw = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 ahead = _target.rotation * (yaw * Vector3.forward);
            _anchor.position = HeadPosition() + ahead * EYE_FORWARD;
            _anchor.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        private Vector3 HeadPosition()
        {
            if (_player == null || _player.Unit == null || _player.Unit.Root == null)
                return _target.position;

            return _player.Unit.Root.position;
        }

        private static float WrapYaw(float yaw)
        {
            return Mathf.Repeat(yaw + HALF_TURN, FULL_TURN) - HALF_TURN;
        }
    }
}
