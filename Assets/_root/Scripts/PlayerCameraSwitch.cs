using Unity.Cinemachine;
using UnityEngine;
using Zenject;

namespace _root.Scripts
{
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    public sealed class PlayerCameraSwitch : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 140;

        private const int HANG_PRIORITY = 20;
        private const int AIM_PRIORITY = 10;
        private const int IDLE_PRIORITY = 0;
        private const float BLEND_TIME = 0.5f;

        private enum View
        {
            Orbital,
            Aim,
            Hang
        }

        private CinemachineCamera _orbitalCamera;
        private CinemachineCamera _aimCamera;
        private CinemachineCamera _hangCamera;
        private OrbitalCameraControllerMono _orbitalRig;
        private AimCameraRig _aimRig;
        private HangCameraRig _hangRig;
        private PlayerZhmyhBrian _player;
        private View _view;
        private View _applied;

        [Inject]
        public void Construct(PlayerZhmyhBrian player)
        {
            _player = player;
        }

        private void Awake()
        {
            _orbitalCamera = SceneCamera<OrbitalCameraControllerMono>();
            _aimCamera = SceneCamera<AimCameraRig>();
            _hangCamera = SceneCamera<HangCameraRig>();

            if (_orbitalCamera != null)
                _orbitalRig = _orbitalCamera.GetComponent<OrbitalCameraControllerMono>();

            if (_aimCamera != null)
                _aimRig = _aimCamera.GetComponent<AimCameraRig>();

            if (_hangCamera != null)
                _hangRig = _hangCamera.GetComponent<HangCameraRig>();

            Apply(View.Orbital);
        }

        private void OnEnable()
        {
            CinemachineCore.GetBlendOverride += BlendOwnPair;
        }

        private void OnDisable()
        {
            CinemachineCore.GetBlendOverride -= BlendOwnPair;
        }

        private void Update()
        {
            View wanted = Wanted();

            if (wanted != View.Orbital)
                _view = wanted;

            if (_view != _applied && _view != View.Orbital)
                MatchEntering(_view);

            Apply(_view);
            _applied = _view;
        }

        private void LateUpdate()
        {
            if (Wanted() != View.Orbital || _view == View.Orbital)
                return;

            MatchLeaving(_view);
            _view = View.Orbital;
            Apply(_view);
            _applied = _view;
        }

        private void Apply(View view)
        {
            SetPriority(_hangCamera, view == View.Hang ? HANG_PRIORITY : IDLE_PRIORITY);
            SetPriority(_aimCamera, view == View.Aim ? AIM_PRIORITY : IDLE_PRIORITY);

            if (view == View.Hang && _hangCamera != null)
                _hangCamera.Prioritize();
            else if (view == View.Aim && _aimCamera != null)
                _aimCamera.Prioritize();
            else if (_orbitalCamera != null)
                _orbitalCamera.Prioritize();

            if (_hangRig != null)
                _hangRig.SetSelected(view == View.Hang);

            if (_aimRig != null)
                _aimRig.SetSelected(view == View.Aim);

            if (_orbitalRig != null)
                _orbitalRig.SetSelected(view == View.Orbital);
        }

        private void MatchEntering(View next)
        {
            Vector3 forward = ForwardOf(_applied);

            if (next == View.Hang && _hangRig != null)
                _hangRig.MatchForward(forward);

            if (next == View.Aim && _aimRig != null)
                _aimRig.MatchForward(forward);
        }

        private void MatchLeaving(View from)
        {
            if (_orbitalRig == null)
                return;

            _orbitalRig.MatchForward(ForwardOf(from));
        }

        private Vector3 ForwardOf(View view)
        {
            if (view == View.Hang && _hangCamera != null)
                return _hangCamera.transform.forward;

            if (view == View.Aim && _aimCamera != null)
                return _aimCamera.transform.forward;

            if (_orbitalCamera != null)
                return _orbitalCamera.transform.forward;

            return Vector3.forward;
        }

        private View Wanted()
        {
            if (IsHanging() && _hangRig != null)
                return View.Hang;

            if (IsAiming())
                return View.Aim;

            return View.Orbital;
        }

        private bool IsAiming()
        {
            return _player != null && _player.Unit != null && _player.Unit.IsAiming;
        }

        private bool IsHanging()
        {
            return _player != null && _player.Unit != null && _player.Unit.IsHanging;
        }

        private CinemachineBlendDefinition BlendOwnPair(
            ICinemachineCamera from,
            ICinemachineCamera to,
            CinemachineBlendDefinition blend,
            Object _)
        {
            if (IsOwn(from) && IsOwn(to) && ReferenceEquals(from, to) == false)
                return new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, BLEND_TIME);

            return blend;
        }

        private bool IsOwn(ICinemachineCamera camera)
        {
            return IsCamera(camera, _orbitalCamera) || IsCamera(camera, _aimCamera) || IsCamera(camera, _hangCamera);
        }

        private static void SetPriority(CinemachineCamera camera, int priority)
        {
            if (camera == null)
                return;

            camera.Priority = priority;
        }

        private static bool IsCamera(ICinemachineCamera camera, CinemachineCamera rig)
        {
            return camera != null && rig != null && ReferenceEquals(camera, rig);
        }

        private static CinemachineCamera SceneCamera<TRig>() where TRig : Component
        {
            TRig rig = Object.FindAnyObjectByType<TRig>(FindObjectsInactive.Include);

            if (rig == null)
                return null;

            return rig.GetComponent<CinemachineCamera>();
        }
    }
}
