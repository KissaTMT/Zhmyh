using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using Zenject;

public class OrbitalCameraControllerMono : MonoBehaviour
{
    private const float SENSITIVITY = 12f;
    private const float ROTATION_DURATION = 0.3f;
    private const int VERTICAL_SEARCH_STEPS = 16;
    private const float DIRECTION_EPSILON = 0.0001f;
    private const float FLAT_EPSILON = 0.001f;

    public Transform Transform => _transform;
    public bool IsSelected { get; private set; } = true;
    public CinemachineOrbitalFollow Orbit => _orbitalFollow;

    private CinemachineCamera _cinemachineCamera;
    private CinemachineOrbitalFollow _orbitalFollow;
    private CinemachineRotationComposer _rotationComposer;

    private Transform _target;
    private IInput _input;
    private Transform _transform;

    private bool _locked;
    private Vector3 _rotationOffset;
    private Coroutine _rotateRoutine;

    [Inject]
    public void Construct(IInput input, PlayerZhmyhBrian player)
    {
        _target = player.Transform;
        _input = input;
        _input.CameraReset += SetCameraDirectionToLookDirectionOfUnit;
    }

    public void SetSelected(bool selected)
    {
        IsSelected = selected;
    }

    public void MatchForward(Vector3 worldForward)
    {
        if (_orbitalFollow == null || _target == null || _rotationComposer == null)
            return;

        if (worldForward.sqrMagnitude <= DIRECTION_EPSILON)
            return;

        Vector3 local = Quaternion.Inverse(_target.rotation) * worldForward;
        float flat = new Vector2(local.x, local.z).magnitude;

        if (flat > FLAT_EPSILON)
        {
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            _orbitalFollow.HorizontalAxis.Value = _orbitalFollow.HorizontalAxis.ClampValue(yaw);
            UpdateRotationOffset();
        }

        _orbitalFollow.VerticalAxis.Value = FindVertical(worldForward);

        if (_cinemachineCamera != null)
            _cinemachineCamera.PreviousStateIsValid = false;
    }

    private void Awake()
    {
        _cinemachineCamera = GetComponent<CinemachineCamera>();
        _orbitalFollow = GetComponent<CinemachineOrbitalFollow>();
        _rotationComposer = GetComponent<CinemachineRotationComposer>();

        _transform = GetComponent<Transform>();

        _cinemachineCamera.Follow = _target;

        _rotationOffset = _rotationComposer.TargetOffset;
    }

    private void OnDisable()
    {
        _input.CameraReset -= SetCameraDirectionToLookDirectionOfUnit;
        _rotationComposer.TargetOffset = _rotationOffset;
    }

    private void LateUpdate()
    {
        if (IsSelected == false || _locked)
            return;

        Vector2 delta = _input.GetLook();

        if (delta == Vector2.zero)
            return;

        ApplyInput(delta);
    }
    private void SetCameraDirectionToLookDirectionOfUnit()
    {
        if (IsSelected == false)
            return;

        if (_rotateRoutine == null)
            _rotateRoutine = StartCoroutine(SetCameraDirectionToLookDirectionOfUnitRoutine());
    }

    private void ApplyInput(Vector2 delta)
    {
        float horizontal = _orbitalFollow.HorizontalAxis.Value + delta.x * SENSITIVITY * Time.deltaTime;
        _orbitalFollow.HorizontalAxis.Value = _orbitalFollow.HorizontalAxis.ClampValue(horizontal);

        float vertical = _orbitalFollow.VerticalAxis.Value - delta.y * SENSITIVITY * Time.deltaTime;
        _orbitalFollow.VerticalAxis.Value = _orbitalFollow.VerticalAxis.ClampValue(vertical);

        UpdateRotationOffset();
    }

    private void UpdateRotationOffset()
    {
        var angle = _orbitalFollow.HorizontalAxis.Value * Mathf.Deg2Rad;
        var sin = Mathf.Sin(angle);
        var cos = Mathf.Cos(angle);
        _rotationComposer.TargetOffset = new Vector3(
            cos * _rotationOffset.x + sin * _rotationOffset.z,
            _rotationOffset.y,
            -sin * _rotationOffset.x + cos * _rotationOffset.z);
    }

    private float FindVertical(Vector3 worldForward)
    {
        float desired = Elevation(worldForward);
        float low = _orbitalFollow.VerticalAxis.Range.x;
        float high = _orbitalFollow.VerticalAxis.Range.y;

        for (int step = 0; step < VERTICAL_SEARCH_STEPS; step++)
        {
            float mid = (low + high) * 0.5f;
            float elevation = Elevation(LookDirection(mid));

            if (elevation > desired)
                low = mid;
            else
                high = mid;
        }

        return _orbitalFollow.VerticalAxis.ClampValue((low + high) * 0.5f);
    }

    private Vector3 LookDirection(float vertical)
    {
        Quaternion orient = _target.rotation;
        float distance = _orbitalFollow.Radius * _orbitalFollow.RadialAxis.Value;
        Vector3 orbit = Quaternion.Euler(vertical, _orbitalFollow.HorizontalAxis.Value, 0f) * new Vector3(0f, 0f, -distance);
        Vector3 camera = _target.position + orient * (_orbitalFollow.TargetOffset + orbit);
        Vector3 look = _target.position + orient * _rotationComposer.TargetOffset;

        return look - camera;
    }

    private static float Elevation(Vector3 direction)
    {
        float flat = new Vector2(direction.x, direction.z).magnitude;

        return Mathf.Atan2(direction.y, flat);
    }

    private IEnumerator SetCameraDirectionToLookDirectionOfUnitRoutine()
    {
        _locked = true;

        var targetAngle = CalculateBehindAngle();
        var startAngle = _orbitalFollow.HorizontalAxis.Value;

        var elapsedTime = 0f;
        while (elapsedTime < ROTATION_DURATION)
        {
            elapsedTime += Time.deltaTime;
            var t = elapsedTime / ROTATION_DURATION;
            var currentAngle = Mathf.LerpAngle(startAngle, targetAngle, t);
            _orbitalFollow.HorizontalAxis.Value = currentAngle;
            UpdateRotationOffset();
            yield return null;
        }

        _orbitalFollow.HorizontalAxis.Value = targetAngle;
        UpdateRotationOffset();
        _rotateRoutine = null;
        _locked = false;
    }

    private float CalculateBehindAngle()
    {
        var cameraForward = _cinemachineCamera.transform.forward;
        cameraForward.y = 0;
        cameraForward.Normalize();
        
        var unitForward = _target.GetComponent<Zhmyh>().NotZeroMovementDirection;
        unitForward.y = 0;
        unitForward.Normalize();
        
        var dot = Mathf.Clamp(Vector3.Dot(cameraForward, unitForward), -1f, 1f);
        var angleBetween = Mathf.Acos(dot) * Mathf.Rad2Deg;
        var cross = Vector3.Cross(cameraForward, unitForward);
        var direction = Mathf.Sign(cross.y);
        
        return _orbitalFollow.HorizontalAxis.Value + angleBetween * direction;
    }
}