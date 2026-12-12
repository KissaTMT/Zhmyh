using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhJumpState : State, IContributable<Vector3>
{
    private const float TAKEOFF_VELOCITY = 4f;

    private readonly Jumper _jumper;
    private readonly Mover _air;
    private readonly ArtMeshPlayer _view;
    private readonly Gravity _gravity;
    private readonly Timeflow _timeflow;
    private Vector3 _direction;
    private Vector3 _result;
    private float _progress;
    private bool _ticked;
    private bool _ascending;
    private bool _hasRisen;

    public ZhmyhJumpState(AnimationCurve curve, float speedInAir, float height, float duration, ArtMeshPlayer view, Gravity gravity, Timeflow timeflow)
    {
        _jumper = new Jumper(curve, height, duration);
        _air = new Mover(speedInAir);
        _view = view;
        _gravity = gravity;
        _timeflow = timeflow;
    }

    public float Progress => _progress;

    public Vector3 Contribute => _result;

    public bool IsAscending => _ascending;

    public bool IsComplete(bool grounded, float landProgress)
    {
        if (_timeflow.Absolute < 0)
            return _ticked && _progress <= 0f;

        return _progress > landProgress && grounded;
    }

    public override void OnEnter()
    {
        _ticked = false;
        _ascending = true;
        _hasRisen = false;
        _gravity.SetVelocity(TAKEOFF_VELOCITY);
        _jumper.PerfomJump(_timeflow.Absolute);

        if (_view == null)
            return;

        _view.Play(_view.Jump);
    }

    public override void OnExit()
    {
        _ascending = false;
        _hasRisen = false;
        _result = Vector3.zero;
    }

    public override void OnTick()
    {
        _jumper.Tick(Time.deltaTime);
        _progress = _jumper.Current;
        _air.SetDirection(_direction);
        _air.SetTimeflow(_timeflow.Absolute);
        _air.Tick(Time.deltaTime);
        _result = _jumper.Contribute + _air.Contribute;
        _ticked = true;

        float rise = _result.y + _gravity.Contribute.y;

        if (rise > 0f)
            _hasRisen = true;

        if (_hasRisen && rise < 0f)
            _ascending = false;
    }

    public void SetDirection(Vector3 direction)
    {
        _direction = direction;
    }
}
