using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public sealed class ZhmyhClimbMoveState : ZhmyhClimbState
{
    private const float FLAT_UP_SQR = 0.04f;
    private const float TANGENT_EPSILON_SQR = 0.0001f;
    private const float STICK_EPSILON_SQR = 0.01f;

    private readonly Mover _mover;
    private readonly Timeflow _timeflow;
    private readonly ClimbHeading _heading;

    private Vector2 _move;
    private Vector3 _cameraRight = Vector3.right;
    private Vector3 _cameraUp = Vector3.up;
    private Vector3 _cameraForward = Vector3.forward;

    public ZhmyhClimbMoveState(
        Transform transform,
        CharacterController controller,
        SurfaceClimber probe,
        float speed,
        Gravity gravity,
        ArtMeshPlayer view,
        Timeflow timeflow)
        : base(transform, controller, probe, gravity, view)
    {
        _mover = new Mover(speed);
        _timeflow = timeflow;
        _heading = new ClimbHeading();
    }

    public void SetSurface(Vector2 move, Vector3 cameraRight, Vector3 cameraUp, Vector3 cameraForward)
    {
        _move = move;
        _cameraRight = cameraRight;
        _cameraUp = cameraUp;
        _cameraForward = cameraForward;
    }

    public override void OnExit()
    {
        _heading.Reset();
        base.OnExit();
    }

    public override void OnTick()
    {
        if (IsVertical == false)
            _heading.Reset();

        base.OnTick();
    }

    protected override void PlayClip()
    {
        if (View == null)
            return;

        ArtMeshClip clip = View.Idle;

        if (View.ClimbMove != null)
            clip = View.ClimbMove;

        View.Crossfade(clip);
    }

    protected override void ApplyGrip()
    {
        if (_move.sqrMagnitude <= STICK_EPSILON_SQR)
        {
            _heading.Reset();
            Drive(Vector3.zero);
            return;
        }

        Vector3 right = _cameraRight;
        Vector3 up = _cameraUp;
        Vector3 carriedRight;
        Vector3 carriedUp;

        if (_heading.TryCarry(Normal, out carriedRight, out carriedUp))
        {
            right = carriedRight;
            up = carriedUp;
        }

        Vector3 usedRight;
        Vector3 usedUp;
        Vector3 direction = Steer(_move, right, up, _cameraForward, Normal, out usedRight, out usedUp);
        _heading.Remember(Normal, usedRight, usedUp);
        Drive(direction);
    }

    private void Drive(Vector3 direction)
    {
        _mover.SetDirection(direction);
        _mover.SetTimeflow(_timeflow.Absolute);
        _mover.Tick(Time.deltaTime);
        SetContribution(_mover.Contribute + SkinCorrection);
    }

    private static Vector3 Steer(
        Vector2 move,
        Vector3 cameraRight,
        Vector3 cameraUp,
        Vector3 cameraForward,
        Vector3 normal,
        out Vector3 usedRight,
        out Vector3 usedUp)
    {
        usedRight = Vector3.zero;
        usedUp = Vector3.zero;
        Vector3 right = Vector3.ProjectOnPlane(cameraRight, normal);
        Vector3 up = Vector3.ProjectOnPlane(cameraUp, normal);

        if (up.sqrMagnitude < FLAT_UP_SQR)
            up = Vector3.ProjectOnPlane(cameraForward, normal);

        if (right.sqrMagnitude < TANGENT_EPSILON_SQR || up.sqrMagnitude < TANGENT_EPSILON_SQR)
            return Vector3.zero;

        right.Normalize();
        up.Normalize();
        usedRight = right;
        usedUp = up;
        return right * move.x + up * move.y;
    }
}
