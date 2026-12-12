using _root.Scripts.ArtMesh.Runtime;
using UnityEngine;

[DefaultExecutionOrder(130)]
public sealed class BackCarry : MonoBehaviour
{
    private const float WORLD_SCALE = 0.12f;
    private const float TAKE_RADIUS = 1.5f;
    private const float SCALE_EPSILON = 0.0001f;
    private const float ARM_DROP = 40f;
    private const float AIM_RAISE = 0.35f;
    private const float HAND_PITCH = 90f;
    private const float HAND_YAW = -90f;
    private const float AIM_WORLD_ROLL = 45f;
    private const float AIM_LIFT = 0.25f;
    private const string CONNECTIONS_NAME = "Connections";
    private const string LEFT_HAND_NAME = "Left hand";

    private static readonly Quaternion HAND_TURN = Quaternion.Euler(0f, HAND_YAW, 0f) * Quaternion.Euler(HAND_PITCH, 0f, 0f);
    private static readonly Quaternion AIM_LOCAL_ROLL = Quaternion.Inverse(HAND_TURN) * Quaternion.Euler(0f, 0f, AIM_WORLD_ROLL) * HAND_TURN;

    private static readonly Vector3 SEAT_POSITION = new Vector3(0f, -6f, 4);
    private static readonly Vector3 SEAT_EULER = new Vector3(0f, 0f, -45f);
    private static readonly Vector3 HANDS_POSITION = new Vector3(0f, 0f, -4f);
    private static readonly Vector3 HANDS_EULER = new Vector3(0f, 180f, 0f);

    [SerializeField] private Vector3 _seatPosition = SEAT_POSITION;
    [SerializeField] private Vector3 _seatEuler = SEAT_EULER;
    [SerializeField] private Vector3 _handsPosition = HANDS_POSITION;
    [SerializeField] private Vector3 _handsEuler = HANDS_EULER;
    [SerializeField] private float _worldScale = WORLD_SCALE;
    [SerializeField] private float _takeRadius = TAKE_RADIUS;

    private Transform _mount;
    private Transform _hands;
    private ArtMeshViewDriver _view;
    private Bow _bow;
    private Vector3 _storedScale;
    private Vector3 _aimPoint;
    private bool _inHands;
    private bool _trackAim;
    private float _aimBlend;

    public Bow Bow => _bow;
    public bool HasBow => _bow != null;

    public void Mount(Transform modelRoot)
    {
        if (modelRoot == null || _mount != null)
            return;

        Transform connections = FindNamed(modelRoot, CONNECTIONS_NAME);

        if (connections == null)
            return;

        GameObject socketObject = new GameObject("Back");
        _mount = socketObject.transform;
        _mount.SetParent(connections, false);
        _mount.localPosition = _seatPosition;
        _mount.localRotation = Quaternion.Euler(_seatEuler);
        _mount.localScale = Vector3.one;

        GameObject handsObject = new GameObject("Hands");
        _hands = handsObject.transform;
        _hands.SetParent(connections, false);
        _hands.localPosition = _handsPosition;
        _hands.localRotation = Quaternion.Euler(_handsEuler);
        _hands.localScale = Vector3.one;
        _view = modelRoot.GetComponent<ArtMeshViewDriver>();
    }

    public bool TryTakeNearby()
    {
        if (_bow != null || _mount == null)
            return false;

        Bow[] bows = Object.FindObjectsByType<Bow>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Bow nearest = null;
        float nearestSqr = _takeRadius * _takeRadius;
        Vector3 origin = transform.position;

        for (int i = 0; i < bows.Length; i++)
        {
            Bow bow = bows[i];
            float sqr = SqrDistance(bow, origin);

            if (sqr > nearestSqr)
                continue;

            nearest = bow;
            nearestSqr = sqr;
        }

        if (nearest == null)
            return false;

        Take(nearest);
        return true;
    }

    public void Take(Bow bow)
    {
        if (bow == null || _mount == null || _bow != null)
            return;

        _storedScale = bow.transform.localScale;
        _bow = bow;
        _inHands = false;
        Seat(_mount);
    }

    public void Drop()
    {
        if (_bow == null)
            return;

        Bow bow = _bow;
        _bow = null;
        _inHands = false;
        bow.transform.SetParent(null, true);
        bow.transform.localScale = _storedScale;
        bow.transform.position = transform.position;
    }

    public void Hold()
    {
        if (_bow == null || _hands == null || _inHands)
            return;

        Seat(_hands);
        _inHands = true;
    }

    public void Stow()
    {
        if (_bow == null || _mount == null || _inHands == false)
            return;

        Seat(_mount);
        _inHands = false;
    }

    public void SetAim(Vector3 worldPoint, bool tracking)
    {
        _aimPoint = worldPoint;
        _trackAim = tracking;
    }

    private void LateUpdate()
    {
        if (_inHands == false || _bow == null || _bow.ShootPoint == null || _hands == null)
        {
            _aimBlend = 0f;
            return;
        }

        if (_view == null || _view.TryChainTip(LEFT_HAND_NAME, out Vector3 hand, out _) == false)
            return;

        float target = _trackAim ? 1f : 0f;
        _aimBlend = Mathf.MoveTowards(_aimBlend, target, Time.deltaTime / AIM_RAISE);

        Vector3 local = _hands.InverseTransformPoint(hand);
        Vector3 centered = local;
        centered.x = 0f;
        centered += _hands.InverseTransformVector(Vector3.up * AimLift(hand));
        local = Vector3.Lerp(local, centered, _aimBlend);
        _bow.transform.localPosition = local;
        hand = _bow.transform.position;

        Vector3 direction = AimDirection(hand);

        if (direction.sqrMagnitude <= SCALE_EPSILON)
            return;

        Quaternion aim = Quaternion.LookRotation(direction, Vector3.up) * HAND_TURN * Quaternion.Slerp(Quaternion.identity, AIM_LOCAL_ROLL, _aimBlend);

        Quaternion world = aim * Quaternion.Inverse(_bow.ShootPoint.localRotation);
        _bow.transform.localRotation = Quaternion.Inverse(_hands.rotation) * world;
    }

    private void Seat(Transform socket)
    {
        _bow.transform.SetParent(socket, false);
        _bow.transform.localPosition = Vector3.zero;
        _bow.transform.localRotation = Quaternion.identity;

        float lossy = socket.lossyScale.x;

        if (lossy <= SCALE_EPSILON)
            lossy = 1f;

        float local = _worldScale / lossy;
        _bow.transform.localScale = new Vector3(local, local, local);
    }

    private float AimLift(Vector3 hand)
    {
        Vector3 direction = _aimPoint - hand;

        if (direction.sqrMagnitude <= SCALE_EPSILON)
            return 0f;

        return direction.normalized.y * AIM_LIFT;
    }

    private Vector3 AimDirection(Vector3 hand)
    {
        Vector3 lowered = LoweredDirection();

        if (_trackAim == false)
            return lowered;

        Vector3 aimed = _aimPoint - hand;

        if (aimed.sqrMagnitude <= SCALE_EPSILON)
            return lowered;

        return Vector3.Slerp(lowered, aimed.normalized, _aimBlend);
    }

    private Vector3 LoweredDirection()
    {
        if (_mount == null || _mount.parent == null)
            return transform.forward;

        Vector3 forward = -_mount.parent.TransformDirection(Vector3.forward);
        forward.y = 0f;

        if (forward.sqrMagnitude <= SCALE_EPSILON)
            return transform.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        return Quaternion.AngleAxis(ARM_DROP, right) * forward;
    }

    private static Transform FindNamed(Transform root, string name)
    {
        if (root.name == name)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindNamed(root.GetChild(i), name);

            if (found != null)
                return found;
        }

        return null;
    }

    private static float SqrDistance(Bow bow, Vector3 origin)
    {
        float nearest = (bow.transform.position - origin).sqrMagnitude;
        Renderer[] renderers = bow.GetComponentsInChildren<Renderer>();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];

            if (renderer == null)
                continue;

            Vector3 closest = renderer.bounds.ClosestPoint(origin);
            float sqr = (closest - origin).sqrMagnitude;

            if (sqr < nearest)
                nearest = sqr;
        }

        return nearest;
    }
}
