using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public sealed class ZhmyhHangState : State, IContributable<Vector3>
{
    private const float THICKNESS_SEARCH = 3f;
    private const float HANG_GAP = 0.12f;
    private const float GRIP_CLEARANCE = 0.04f;

    private readonly Transform _transform;
    private readonly CharacterController _controller;
    private readonly Gravity _gravity;
    private readonly ArtMeshPlayer _view;

    private Vector3 _result;
    private Vector3 _mountPivot;
    private Vector3 _anchor;
    private Vector3 _gripPoint;
    private Vector3 _alongBranch = Vector3.forward;
    private Vector3 _topPoint;
    private Vector3 _topNormal = Vector3.up;
    private Vector3 _axisOrigin;
    private Vector3 _axisDirection = Vector3.up;
    private float _cylinderRadius;
    private bool _hasCylinder;
    private Collider _bark;

    public ZhmyhHangState(Transform transform, CharacterController controller, Gravity gravity, ArtMeshPlayer view)
    {
        _transform = transform;
        _controller = controller;
        _gravity = gravity;
        _view = view;
    }

    public Vector3 Contribute => _result;

    public Vector3 MountPivot => _mountPivot;

    public Vector3 GripPoint => _gripPoint;

    public Vector3 AlongBranch => _alongBranch;

    public bool HasCylinder => _hasCylinder;

    public Vector3 AxisOrigin => _axisOrigin;

    public Vector3 AxisDirection => _axisDirection;

    public float CylinderRadius => _cylinderRadius;

    public void Capture(Vector3 mountPivot, Vector3 topPoint, Vector3 topNormal, Vector3 alongBranch, Collider bark)
    {
        _mountPivot = mountPivot;
        _topPoint = topPoint;
        _topNormal = topNormal.sqrMagnitude > 0f ? topNormal.normalized : Vector3.up;
        _alongBranch = alongBranch.sqrMagnitude > 0f ? alongBranch.normalized : Vector3.forward;
        _bark = bark;
        _hasCylinder = BarkCylinder.TryRead(bark, out _axisOrigin, out _axisDirection, out _cylinderRadius);
    }

    public override void OnEnter()
    {
        _gravity.Disable();
        _anchor = UndersidePivot();
        Place(_anchor);
        _result = Vector3.zero;

        if (_view == null)
            return;

        _view.Crossfade(_view.Idle);
    }

    public override void OnExit()
    {
        _result = Vector3.zero;
    }

    public override void OnTick()
    {
        _gravity.Disable();
        _result = _anchor - _transform.position;
    }

    private Vector3 UndersidePivot()
    {
        Vector3 fallback = _topPoint - _topNormal * (_controller.height + HANG_GAP);
        _gripPoint = _topPoint - _topNormal * GRIP_CLEARANCE;

        if (_bark == null)
            return fallback;

        Ray ray = new Ray(_topPoint - _topNormal * THICKNESS_SEARCH, _topNormal);
        RaycastHit hit;

        if (_bark.Raycast(ray, out hit, THICKNESS_SEARCH) == false)
            return fallback;

        _gripPoint = hit.point + hit.normal * GRIP_CLEARANCE;
        return hit.point + hit.normal * (_controller.height + HANG_GAP);
    }

    private void Place(Vector3 pivot)
    {
        _controller.enabled = false;
        _transform.position = pivot;
        _controller.enabled = true;
    }
}
