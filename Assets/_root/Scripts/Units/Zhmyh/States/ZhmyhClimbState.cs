using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public abstract class ZhmyhClimbState : State, IContributable<Vector3>
{
    private readonly SurfaceClimber _probe;
    private readonly Transform _transform;
    private readonly CharacterController _controller;
    private readonly Gravity _gravity;
    private readonly ArtMeshPlayer _view;

    private Vector3 _result;
    private Vector3 _returnPivot;
    private bool _hasReturn;

    protected ZhmyhClimbState(
        Transform transform,
        CharacterController controller,
        SurfaceClimber probe,
        Gravity gravity,
        ArtMeshPlayer view)
    {
        _transform = transform;
        _controller = controller;
        _probe = probe;
        _gravity = gravity;
        _view = view;
    }

    public Vector3 Contribute => _result;

    public bool HasContact => _probe.HasContact;

    public bool IsVertical => _probe.IsVertical;

    public bool IsUpperFace => _probe.IsUpperFace;

    public Vector3 Point => _probe.Point;

    public Vector3 Normal => _probe.Normal;

    public Collider Bark => _probe.Bark;

    protected ArtMeshPlayer View => _view;

    protected Vector3 SkinCorrection => _probe.SkinCorrection;

    public void Probe()
    {
        _probe.Probe();
    }

    public void ReturnTo(Vector3 pivot)
    {
        _returnPivot = pivot;
        _hasReturn = true;
    }

    public override void OnEnter()
    {
        _gravity.Disable();

        if (_hasReturn)
        {
            Place(_returnPivot);
            _hasReturn = false;
            _probe.Probe();
        }

        PlayClip();
    }

    public override void OnExit()
    {
        _result = Vector3.zero;
    }

    public override void OnTick()
    {
        _gravity.Disable();

        if (_probe.IsVertical == false)
        {
            _result = Vector3.zero;
            return;
        }

        ApplyGrip();
    }

    protected void SetContribution(Vector3 contribution)
    {
        _result = contribution;
    }

    protected abstract void PlayClip();

    protected abstract void ApplyGrip();

    private void Place(Vector3 pivot)
    {
        _controller.enabled = false;
        _transform.position = pivot;
        _controller.enabled = true;
    }
}
