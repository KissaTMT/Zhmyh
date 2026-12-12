using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhDashState : State, IContributable<Vector3>
{
    private readonly Dasher _dasher;
    private readonly Transform _transform;
    private readonly Gravity _gravity;
    private readonly ArtMeshPlayer _view;
    private readonly Timeflow _timeflow;
    private Vector3 _direction;
    private Vector3 _currentDirection;
    private Vector3 _result;
    private float _progress;
    private bool _ticked;

    public ZhmyhDashState(Transform transform, AnimationCurve dash, float distance, float duration, Gravity gravity, ArtMeshPlayer view, Timeflow timeflow)
    {
        _transform = transform;
        _dasher = new Dasher(dash, distance, duration);
        _gravity = gravity;
        _view = view;
        _timeflow = timeflow;
    }

    public float Progress => Mathf.Clamp01(_progress);
    public Vector3 Contribute => _result;
    public Vector3 Direction => _currentDirection;

    public bool IsComplete
    {
        get
        {
            if (_timeflow.Absolute < 0)
                return _ticked && _progress <= 0f;

            return _progress == 1f;
        }
    }

    public override void OnEnter()
    {
        _ticked = false;
        _gravity.Zero();
        _currentDirection = _direction.normalized;
        _dasher.PerfomDash(_transform.position, _currentDirection, _timeflow.Absolute);

        if (_view == null)
            return;

        _view.Play(_view.Dash);
    }

    public override void OnTick()
    {
        _dasher.Tick(Time.deltaTime);
        _progress = _dasher.Current;
        _result = _dasher.Contribute;
        _ticked = true;
    }

    public override void OnExit()
    {
        _result = Vector3.zero;
    }

    public void SetDirection(Vector3 direction)
    {
        _direction = direction;
    }
}
