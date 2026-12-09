using UnityEngine;

public class ZhmyhClimbState : State
{
    private readonly SurfaceClimber _climber;
    private Vector2 _direction;

    public ZhmyhClimbState(Transform transform, float climbForce)
    {
        _climber = new SurfaceClimber(transform, climbForce);
    }

    public SurfaceClimber Climber => _climber;

    public override void OnTick()
    {
        _climber.Climb(_direction);
    }

    public void SetDirection(Vector2 direction)
    {
        _direction = direction;
    }
}
