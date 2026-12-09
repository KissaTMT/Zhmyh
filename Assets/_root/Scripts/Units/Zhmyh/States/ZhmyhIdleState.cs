using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class ZhmyhIdleState : State, IContributable<Vector3>
{
    private readonly ArtMeshPlayer _view;

    public ZhmyhIdleState(ArtMeshPlayer view)
    {
        _view = view;
    }

    public Vector3 Contribute => Vector3.zero;

    public override void OnEnter()
    {
        if (_view == null)
            return;

        _view.PlayIdle();
    }
}
