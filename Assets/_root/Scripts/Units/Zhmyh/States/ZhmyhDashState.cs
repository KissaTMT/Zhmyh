using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhDashState : State, IContributable<Vector3>
{
    private readonly Dasher _dasher;
    private readonly Transform _transform;
    private readonly Gravity _gravity;
    private readonly ArtMeshPlayer _view;
    private Vector3 _direction;
    private Vector3 _currentDirection;
    private Vector3 _result;
    private float _progress;

    public ZhmyhDashState(Transform transform, AnimationCurve dash, float distance, float duration, Gravity gravity, ArtMeshPlayer view)
    {
        _transform = transform;
        _dasher = new Dasher(dash, distance, duration);
        _gravity = gravity;
        _view = view;
    }

    public float Progress => Mathf.Clamp01(_progress);
    public Vector3 Contribute => _result;
    public Vector3 Direction => _currentDirection;

    public override void OnEnter()
    {
        _gravity.Zero();
        _currentDirection = _direction.normalized;
        _dasher.PerfomDash(_transform.position, _currentDirection);

        if (_view == null)
            return;

        _view.PlayDash();
    }

    public override void OnTick()
    {
        _dasher.Tick(Time.deltaTime);
        _progress = _dasher.Current;
        _result = _dasher.Contribute;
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
