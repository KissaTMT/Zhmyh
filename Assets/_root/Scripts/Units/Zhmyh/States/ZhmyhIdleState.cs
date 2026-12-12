using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using _root.Scripts.Units.Zhmyh;
using Components;
using UnityEngine;

public class ZhmyhIdleState : State, IContributable<Vector3>
{
    private readonly ArtMeshPlayer _view;
    private readonly ZhmyhIdleGestures _gestures;
    private readonly Timeflow _timeflow;

    public ZhmyhIdleState(ArtMeshPlayer view, Timeflow timeflow)
    {
        _view = view;
        _gestures = new ZhmyhIdleGestures(view);
        _timeflow = timeflow;
    }

    public Vector3 Contribute => Vector3.zero;

    public override void OnEnter()
    {
        _gestures.Reset();

        if (_view == null)
            return;

        _view.Crossfade(_view.Idle);
    }

    public override void OnTick()
    {
        _gestures.Tick(Time.deltaTime * _timeflow.Absolute);
    }
}
