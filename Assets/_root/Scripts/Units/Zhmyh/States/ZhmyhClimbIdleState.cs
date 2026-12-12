using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public sealed class ZhmyhClimbIdleState : ZhmyhClimbState
{
    public ZhmyhClimbIdleState(
        Transform transform,
        CharacterController controller,
        SurfaceClimber probe,
        Gravity gravity,
        ArtMeshPlayer view)
        : base(transform, controller, probe, gravity, view)
    {
    }

    protected override void PlayClip()
    {
        if (View == null)
            return;

        ArtMeshClip clip = View.Idle;

        if (View.ClimbIdle != null)
            clip = View.ClimbIdle;

        View.Crossfade(clip);
    }

    protected override void ApplyGrip()
    {
        SetContribution(SkinCorrection);
    }
}
