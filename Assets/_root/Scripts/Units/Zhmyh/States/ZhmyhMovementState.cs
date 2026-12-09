using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhMovementState : State, IContributable<Vector3>
{
    private readonly Mover _mover;
    private readonly ArtMeshPlayer _view;
    private Vector3 _result;

    public ZhmyhMovementState(ArtMeshPlayer view, float speed)
    {
        _mover = new Mover(speed);
        _view = view;
    }

    public Vector3 Contribute => _result;

    public override void OnEnter()
    {
        if (_view == null)
            return;

        _view.PlayRun();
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
        _mover.Tick(Time.deltaTime);
        _result = _mover.Contribute;
    }

    public void SetDirection(Vector3 direction)
    {
        _mover.SetDirection(direction);
    }
}
