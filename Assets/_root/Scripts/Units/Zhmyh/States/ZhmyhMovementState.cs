using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhMovementState : State, IContributable<Vector3>
{
    private readonly Mover _mover;
    private readonly ArtMeshPlayer _view;
    private readonly Timeflow _timeflow;
    private Vector3 _result;

    public ZhmyhMovementState(ArtMeshPlayer view, float speed, Timeflow timeflow)
    {
        _mover = new Mover(speed);
        _view = view;
        _timeflow = timeflow;
    }

    public Vector3 Contribute => _result;

    public override void OnEnter()
    {
        if (_view == null)
            return;

        _view.Crossfade(_view.Run);
    }

    public override void OnExit()
    {
        _result = Vector3.zero;
    }

    public override void OnTick()
    {
        Move();
    }

    public void Move()
    {
        _mover.SetTimeflow(_timeflow.Absolute);
        _mover.Tick(Time.deltaTime);
        _result = _mover.Contribute;
    }

    public void SetDirection(Vector3 direction)
    {
        _mover.SetDirection(direction);
    }
}
