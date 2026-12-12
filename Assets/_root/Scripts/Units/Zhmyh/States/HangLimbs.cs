using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEngine;

public sealed class HangLimbs
{
    private const string LEFT_HAND = "Left hand";
    private const string RIGHT_HAND = "Right hand";
    private const string LEFT_LEG = "Left leg";
    private const string RIGHT_LEG = "Right leg";
    private const float LEG_BACK = 0.35f;
    private const float DIRECTION_EPSILON_SQR = 0.0001f;
    private const int MIN_POINTS = 2;

    private Vector3[] _restPositions = new Vector3[0];
    private Quaternion[] _restRotations = new Quaternion[0];
    private Vector3[] _positions = new Vector3[0];
    private Quaternion[] _rotations = new Quaternion[0];

    public void Apply(ArtMeshViewDriver driver, Transform body, bool dropArms)
    {
        if (driver == null || body == null)
            return;

        if (dropArms)
        {
            Place(driver, LEFT_HAND, body.up, body.forward);
            Place(driver, RIGHT_HAND, body.up, body.forward);
        }
        else
        {
            Release(driver, LEFT_HAND);
            Release(driver, RIGHT_HAND);
        }

        Vector3 legs = Vector3.Slerp(-body.up, -body.forward, LEG_BACK);

        if (legs.sqrMagnitude <= DIRECTION_EPSILON_SQR)
            return;

        legs.Normalize();
        Place(driver, LEFT_LEG, legs, body.up);
        Place(driver, RIGHT_LEG, legs, body.up);
    }

    public void Release(ArtMeshViewDriver driver)
    {
        if (driver == null)
            return;

        Release(driver, LEFT_HAND);
        Release(driver, RIGHT_HAND);
        Release(driver, LEFT_LEG);
        Release(driver, RIGHT_LEG);
    }

    private void Place(ArtMeshViewDriver driver, string name, Vector3 direction, Vector3 upHint)
    {
        if (direction.sqrMagnitude <= DIRECTION_EPSILON_SQR)
            return;

        Transform space;
        ArtConnectionAsset asset;

        if (driver.TryChainMount(name, out space, out asset) == false || asset.Points == null)
            return;

        int count = asset.Points.Count;

        if (count < MIN_POINTS)
            return;

        Fit(count);
        asset.CopyWorldPose(_restPositions, _restRotations);
        Vector3 aim = direction.normalized;
        Vector3 previous = space.TransformPoint(_restPositions[0]);
        _positions[0] = previous;
        _rotations[0] = space.rotation * _restRotations[0];

        for (int i = 1; i < count; i++)
        {
            Vector3 current = space.TransformPoint(_restPositions[i]);
            float step = Vector3.Distance(previous, current);

            if (step < 0f)
                step = 0f;

            previous = current;
            _positions[i] = _positions[i - 1] + aim * step;
            _rotations[i] = Along(aim, upHint);
        }

        driver.HoldChain(name, _positions, _rotations, count);
    }

    private void Release(ArtMeshViewDriver driver, string name)
    {
        driver.ReleaseChain(name);
    }

    private void Fit(int count)
    {
        if (_positions.Length >= count)
            return;

        _restPositions = new Vector3[count];
        _restRotations = new Quaternion[count];
        _positions = new Vector3[count];
        _rotations = new Quaternion[count];
    }

    private static Quaternion Along(Vector3 direction, Vector3 upHint)
    {
        Vector3 up = upHint;

        if (Vector3.Cross(direction, up).sqrMagnitude <= DIRECTION_EPSILON_SQR)
            up = Vector3.Cross(direction, Vector3.right);

        if (up.sqrMagnitude <= DIRECTION_EPSILON_SQR)
            up = Vector3.up;

        return Quaternion.LookRotation(direction, up);
    }
}
