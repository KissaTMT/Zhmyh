using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhJumpState : State, IContributable<Vector3>
{
    private const float TAKEOFF_VELOCITY = 4f;

    private readonly Jumper _jumper;
    private readonly ArtMeshPlayer _view;
    private readonly float _speedInAir;
    private readonly Gravity _gravity;
    private Vector3 _direction;
    private Vector3 _result;
    private float _progress;

    public ZhmyhJumpState(AnimationCurve curve, float speedInAir, float height, float duration, ArtMeshPlayer view, Gravity gravity)
    {
        _jumper = new Jumper(curve, height, duration);
        _speedInAir = speedInAir;
        _view = view;
        _gravity = gravity;
    }

    public float Progress => _progress;
    public Vector3 Contribute => _result;

    public override void OnEnter()
    {
        _gravity.SetVelocity(TAKEOFF_VELOCITY);
        _jumper.PerfomJump();

        if (_view == null)
            return;

        _view.PlayJump();
    }

    public override void OnExit()
    {
        _result = Vector3.zero;
    }

    public override void OnTick()
    {
        _jumper.Tick(Time.deltaTime);
        _progress = _jumper.Current;
        _result = _jumper.Contribute + _direction * _speedInAir * Time.deltaTime;
    }

    public void SetDirection(Vector3 direction)
    {
        _direction = direction;
    }
}
