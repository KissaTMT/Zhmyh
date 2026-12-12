using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using Components;
using UnityEngine;

public sealed class HangTail
{
    private const string CHAIN_NAME = "Tail";
    private const float GRIP_PADDING = 0.05f;
    private const float TAIL_EXTENSION = 0.6f;
    private const float SWAY_DEGREES = 7f;
    private const float SWAY_SPEED = 1.5f;
    private const float SWAY_CROSS = 0.45f;
    private const float SWAY_CROSS_RATE = 0.6f;
    private const float AXIS_EPSILON_SQR = 0.0001f;
    private const int MIN_POINTS = 2;

    private Vector3[] _restPositions = new Vector3[0];
    private Quaternion[] _restRotations = new Quaternion[0];
    private float[] _segmentLengths = new float[0];
    private Vector3[] _positions = new Vector3[0];
    private Quaternion[] _rotations = new Quaternion[0];
    private bool _held;

    public void Seat(ArtMeshViewDriver driver, Transform root, ZhmyhHangState hang, Vector3 facing, int timeflow)
    {
        if (driver == null || root == null || hang == null)
            return;

        Vector3 tail;

        if (TryRestRoot(driver, out tail) == false)
            return;

        Vector3 grip = hang.GripPoint;
        Vector3 up = Vector3.up;
        Vector3 heldGrip;
        Vector3 heldUp;

        if (hang.HasCylinder && TailWrap.TryGrip(hang.GripPoint, hang.AxisOrigin, hang.AxisDirection, hang.CylinderRadius + GRIP_PADDING, out heldGrip, out heldUp))
        {
            grip = heldGrip;
            up = heldUp;
        }

        Vector3 seat = grip - up * TAIL_EXTENSION;
        seat = Swing(seat, grip, up, facing, timeflow);
        root.position += seat - tail;
    }

    public void Apply(ArtMeshViewDriver driver, ZhmyhHangState hang)
    {
        if (driver == null || hang == null || hang.HasCylinder == false)
        {
            Release(driver);
            return;
        }

        Transform space;
        ArtConnectionAsset asset;

        if (driver.TryChainMount(CHAIN_NAME, out space, out asset) == false || asset.Points == null)
        {
            Release(driver);
            return;
        }

        int count = asset.Points.Count;

        if (count < MIN_POINTS)
        {
            Release(driver);
            return;
        }

        Fit(count);
        asset.CopyWorldPose(_restPositions, _restRotations);
        Measure(space, count);

        Vector3 root = space.TransformPoint(_restPositions[0]);
        Quaternion rootRotation = space.rotation * _restRotations[0];
        float gripRadius = hang.CylinderRadius + GRIP_PADDING;
        bool wrapped = TailWrap.TryFill(
            root,
            rootRotation,
            hang.AxisOrigin,
            hang.AxisDirection,
            gripRadius,
            _segmentLengths,
            _positions,
            _rotations);

        if (wrapped == false)
        {
            Release(driver);
            return;
        }

        driver.HoldChain(CHAIN_NAME, _positions, _rotations, count);
        _held = true;
    }

    public void Release(ArtMeshViewDriver driver)
    {
        if (_held == false || driver == null)
            return;

        driver.ReleaseChain(CHAIN_NAME);
        _held = false;
    }

    private static Vector3 Swing(Vector3 seat, Vector3 grip, Vector3 up, Vector3 facing, int timeflow)
    {
        Vector3 flat = Vector3.ProjectOnPlane(facing, up);

        if (flat.sqrMagnitude <= AXIS_EPSILON_SQR)
            flat = Vector3.ProjectOnPlane(Vector3.forward, up);

        if (flat.sqrMagnitude <= AXIS_EPSILON_SQR)
            return seat;

        flat.Normalize();
        Vector3 side = Vector3.Cross(up, flat);

        if (side.sqrMagnitude <= AXIS_EPSILON_SQR)
            return seat;

        side.Normalize();
        int sign = timeflow < 0 ? -1 : 1;
        float clock = Time.time * sign;
        float along = Mathf.Sin(clock * SWAY_SPEED) * SWAY_DEGREES;
        float across = Mathf.Sin(clock * SWAY_SPEED * SWAY_CROSS_RATE) * (SWAY_DEGREES * SWAY_CROSS);
        Quaternion swing = Quaternion.AngleAxis(along, side) * Quaternion.AngleAxis(across, flat);
        return grip + swing * (seat - grip);
    }

    private bool TryRestRoot(ArtMeshViewDriver driver, out Vector3 world)
    {
        world = Vector3.zero;
        Transform space;
        ArtConnectionAsset asset;

        if (driver.TryChainMount(CHAIN_NAME, out space, out asset) == false || asset.Points == null)
            return false;

        int count = asset.Points.Count;

        if (count < MIN_POINTS)
            return false;

        Fit(count);
        asset.CopyWorldPose(_restPositions, _restRotations);
        world = space.TransformPoint(_restPositions[0]);
        return true;
    }

    private void Fit(int count)
    {
        if (_positions.Length >= count && _segmentLengths.Length >= count - 1)
            return;

        _restPositions = new Vector3[count];
        _restRotations = new Quaternion[count];
        _segmentLengths = new float[count - 1];
        _positions = new Vector3[count];
        _rotations = new Quaternion[count];
    }

    private void Measure(Transform space, int count)
    {
        Vector3 previous = space.TransformPoint(_restPositions[0]);

        for (int i = 1; i < count; i++)
        {
            Vector3 current = space.TransformPoint(_restPositions[i]);
            _segmentLengths[i - 1] = Vector3.Distance(previous, current);
            previous = current;
        }

        Lengthen(count);
    }

    private void Lengthen(int count)
    {
        float length = 0f;
        int segments = count - 1;

        for (int i = 0; i < segments; i++)
        {
            if (_segmentLengths[i] > 0f)
                length += _segmentLengths[i];
        }

        if (length <= 0f)
            return;

        float scale = (length + TAIL_EXTENSION) / length;

        for (int i = 0; i < segments; i++)
            _segmentLengths[i] *= scale;
    }
}
