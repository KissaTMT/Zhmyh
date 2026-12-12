using Components;
using UnityEngine;

namespace _root.Scripts.Brains.AI
{
    public sealed class ZhmyhTreeAmbush
    {
        public struct Command
        {
            public Vector3 Move;
            public Vector3 Face;
            public Vector2 Surface;
            public Vector3 SurfaceRight;
            public Vector3 SurfaceUp;
            public Vector3 SurfaceForward;
            public bool Jump;
            public bool Hang;
            public bool Hunt;
        }

        private enum Phase
        {
            Approach,
            Latch,
            Scale,
            Crest,
            Whistle,
            Perch,
            Drop,
            Ground
        }

        private struct Limb
        {
            public Vector3 Origin;
            public Vector3 Axis;
            public float Radius;
            public float Half;
        }

        private const string TRUNK_NAME = "Trunk";
        private const string DEFAULT_LAYER = "Default";
        private const string GROUND_LAYER = "Ground";
        private const float SPAWN_DISTANCE = 2f;
        private const float GROUND_DISTANCE = 3f;
        private const float PERCH_DISTANCE = 2f;
        private const float LATCH_GAP = 0.5f;
        private const float ARRIVE_DISTANCE = 0.3f;
        private const float ALIGN_DISTANCE = 0.12f;
        private const float BRAKE_DISTANCE = 1.25f;
        private const float LAUNCH_LEAD = 0.25f;
        private const float PASS_CLEARANCE = 0.55f;
        private const float HEAD_MARGIN = 0.45f;
        private const float FACE_DOT = 0.8f;
        private const float ORBIT_STICK = 1f;
        private const float FALLBACK_BODY_HEIGHT = 1f;
        private const float FALLBACK_BODY_RADIUS = 0.3f;
        private const float FOOT_SKIN = 0.05f;
        private const float GROUND_BAND = 0.45f;
        private const float AIR_MARK = 0.75f;
        private const float FLOOR_PROBE = 0.2f;
        private const float FLOOR_REACH = 24f;
        private const float RAY_START = 200f;
        private const float RAY_LENGTH = 400f;
        private const float DIRECTION_EPSILON_SQR = 0.0001f;
        private const float ARRIVE_SQR = ARRIVE_DISTANCE * ARRIVE_DISTANCE;
        private const int PERCH_SHOTS = 2;
        private const int GROUND_SHOTS = 2;
        private const int FLOOR_HITS = 8;
        private const int CAPSULE_X = 0;
        private const int CAPSULE_Z = 2;
        private const int AZIMUTH_SAMPLES = 8;
        private const float HALF = 0.5f;
        private const float HEIGHT_STEP = 0.5f;
        private const float ORBIT_PROBE = 0.4f;
        private const float ARC_STEP = 25f;
        private const float DESCEND_BAND = 0.2f;
        private static readonly float FULL_TURN = Mathf.PI * 2f;

        private readonly WhistleTone _whistle = new WhistleTone();
        private readonly RaycastHit[] _floorHits = new RaycastHit[FLOOR_HITS];

        private CharacterController _body;
        private Vector3 _trunkOrigin;
        private Vector3 _branchOrigin;
        private Vector3 _outward;
        private Vector3 _side;
        private Vector3 _latchPoint;
        private Vector3 _perchPoint;
        private Vector3 _groundPoint;
        private float _trunkRadius;
        private float _branchRadius;
        private Limb[] _limbs = new Limb[0];
        private float _groundY;
        private float _floorFallback;
        private float _clearHeight;
        private int _groundMask;
        private int _perchShots;
        private int _groundShots;
        private int _rounds;
        private Phase _phase;
        private bool _ready;
        private bool _latchJumped;
        private bool _hasLeftGround;
        private bool _crestRose;
        private bool _whistled;
        private bool _leaptOff;

        public bool IsReady => _ready;

        public int Rounds => _rounds;

        public void PerchOn(Zhmyh unit, Transform branch)
        {
            _ready = false;

            if (unit == null || TryBind(branch) == false)
                return;

            _body = unit.GetComponent<CharacterController>();
            _groundMask = LayerMask.GetMask(DEFAULT_LAYER, GROUND_LAYER);
            _clearHeight = _branchOrigin.y + _branchRadius + PASS_CLEARANCE;
            _side = ClearestSide();

            Vector3 spawn = Flat(_trunkOrigin) + _side * SPAWN_DISTANCE;
            _groundY = SampleHeight(spawn);
            spawn.y = _groundY + FOOT_SKIN;
            _groundPoint = Flat(_trunkOrigin) + _side * GROUND_DISTANCE;
            _latchPoint = Flat(_trunkOrigin) + _side * (_trunkRadius + LATCH_GAP);
            _perchPoint = Flat(_trunkOrigin) + _outward * PERCH_DISTANCE;
            Place(unit, spawn);
            _phase = Phase.Approach;
            _ready = true;
        }

        public Command Tick(Zhmyh unit, Vector3 lookPoint)
        {
            if (_ready == false || unit == null)
                return new Command { Hunt = true };

            if (_phase == Phase.Perch && _perchShots >= PERCH_SHOTS)
                BeginDrop();

            if (_phase == Phase.Ground && _groundShots >= GROUND_SHOTS)
                BeginApproach();

            switch (_phase)
            {
                case Phase.Approach:
                    return Approach(unit, lookPoint);

                case Phase.Latch:
                    return Latch(unit, lookPoint);

                case Phase.Scale:
                    return Scale(unit, lookPoint);

                case Phase.Crest:
                    return Crest(unit, lookPoint);

                case Phase.Whistle:
                    return Whistle(unit, lookPoint);

                case Phase.Perch:
                    return Stand(unit, lookPoint, true);

                case Phase.Drop:
                    return Drop(unit, lookPoint);

                case Phase.Ground:
                    return Stand(unit, lookPoint, true);

                default:
                    return Stand(unit, lookPoint, false);
            }
        }

        public void NoteShot()
        {
            if (_ready == false)
                return;

            if (_phase == Phase.Perch)
            {
                _perchShots++;
                return;
            }

            if (_phase == Phase.Ground)
                _groundShots++;
        }

        private Command Approach(Zhmyh unit, Vector3 lookPoint)
        {
            if (unit.IsClimbing)
            {
                _phase = Phase.Scale;
                return Scale(unit, lookPoint);
            }

            if (FlatSqr(_latchPoint - unit.Transform.position) <= ARRIVE_SQR)
            {
                _phase = Phase.Latch;
                return Latch(unit, lookPoint);
            }

            return Steer(unit, _latchPoint, lookPoint);
        }

        private Command Latch(Zhmyh unit, Vector3 lookPoint)
        {
            if (unit.IsClimbing)
            {
                _phase = Phase.Scale;
                return Scale(unit, lookPoint);
            }

            float floor;
            bool sampled = TrySampleFloor(unit, out floor);
            bool onFloor = sampled && unit.Transform.position.y <= floor + GROUND_BAND;

            if (_latchJumped && _hasLeftGround && onFloor)
            {
                _latchJumped = false;
                _hasLeftGround = false;
            }

            if (sampled && unit.Transform.position.y > floor + AIR_MARK)
                _hasLeftGround = true;

            Vector3 into = Horizontal(_trunkOrigin - unit.Transform.position);
            Command command = Stand(unit, unit.Transform.position + into, false);
            command.Move = into;

            if (into.sqrMagnitude > DIRECTION_EPSILON_SQR)
                command.Face = into;

            if (_latchJumped == false && onFloor)
            {
                command.Jump = true;
                _latchJumped = true;
            }

            return command;
        }

        private Command Scale(Zhmyh unit, Vector3 lookPoint)
        {
            if (unit.IsClimbing == false && IsOnFloor(unit))
            {
                BeginApproach();
                return Approach(unit, lookPoint);
            }

            Vector3 feet = unit.Transform.position;
            Vector3 radial = Radial(feet);
            bool above = feet.y >= _clearHeight;
            bool aligned = Vector3.Dot(radial, _outward) >= FACE_DOT;
            bool blocked = IsBlockedByBranch(feet);

            if (above && aligned && blocked == false)
            {
                if (feet.y > _clearHeight + DESCEND_BAND)
                    return Descend(radial);

                _phase = Phase.Crest;
                _crestRose = false;
                return Crest(unit, lookPoint);
            }

            if (blocked)
                return Grip(radial, true, EscapeStick(feet, radial));

            if (above && IsArcClear(radial, feet.y))
                return Grip(radial, true, TowardPerch(radial));

            return Grip(radial, false, 0f);
        }

        private Command Grip(Vector3 radial, bool orbit, float stick)
        {
            Command command = new Command();
            command.Move = -radial;
            command.Face = radial;
            command.SurfaceRight = Tangent(radial);
            command.SurfaceUp = Vector3.up;
            command.SurfaceForward = radial;
            command.Surface = orbit ? new Vector2(stick, 0f) : Vector2.up;
            return command;
        }

        private Command Descend(Vector3 radial)
        {
            Command command = Grip(radial, false, 0f);
            command.Surface = new Vector2(0f, -ORBIT_STICK);
            return command;
        }

        private Command Crest(Zhmyh unit, Vector3 lookPoint)
        {
            if (unit.IsHanging)
            {
                if (_whistled)
                {
                    BeginPerch();
                    return Stand(unit, lookPoint, true);
                }

                _phase = Phase.Whistle;
                return Whistle(unit, lookPoint);
            }

            if (unit.Transform.position.y > _clearHeight + AIR_MARK)
                _crestRose = true;

            if (HasFallenOff(unit))
            {
                BeginApproach();
                return Approach(unit, lookPoint);
            }

            Command command = Steer(unit, _perchPoint, lookPoint);
            command.Hang = true;

            if (unit.IsClimbing)
                command.Jump = true;

            return command;
        }

        private Command Whistle(Zhmyh unit, Vector3 lookPoint)
        {
            if (unit.IsHanging == false)
            {
                _whistle.Stop();
                BeginApproach();
                return Approach(unit, lookPoint);
            }

            if (_whistle.IsFinished)
            {
                _whistled = true;
                BeginPerch();
                return Stand(unit, lookPoint, true);
            }

            _whistle.Play(unit.Transform);
            return Stand(unit, lookPoint, false);
        }

        private Command Drop(Zhmyh unit, Vector3 lookPoint)
        {
            if (unit.IsHanging)
            {
                Command release = Steer(unit, _groundPoint, lookPoint);

                if (release.Move.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                {
                    release.Move = _side;
                    release.Face = _side;
                }

                release.Hang = true;
                return release;
            }

            if (_leaptOff == false)
            {
                if (unit.IsClimbing == false && IsOnFloor(unit) && unit.Transform.position.y < _clearHeight)
                {
                    BeginGround();
                    return Stand(unit, lookPoint, true);
                }

                Command leap = Steer(unit, _groundPoint, lookPoint);
                leap.Jump = true;
                _leaptOff = true;
                return leap;
            }

            if (unit.IsClimbing)
            {
                Command leap = Steer(unit, _groundPoint, lookPoint);
                leap.Jump = true;
                return leap;
            }

            if (IsOnFloor(unit))
            {
                BeginGround();
                return Stand(unit, lookPoint, true);
            }

            return Steer(unit, _groundPoint, lookPoint);
        }

        private Command Steer(Zhmyh unit, Vector3 point, Vector3 lookPoint)
        {
            Vector3 move = ApproachMove(point - unit.Transform.position);
            Vector3 facePoint = move.sqrMagnitude > DIRECTION_EPSILON_SQR ? unit.Transform.position + move : lookPoint;
            Command command = Stand(unit, facePoint, false);
            command.Move = move;
            return command;
        }

        private Command Stand(Zhmyh unit, Vector3 lookPoint, bool hunt)
        {
            Command command = new Command();
            Vector3 face = Horizontal(lookPoint - unit.Transform.position);

            if (face.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                face = _outward;

            command.Face = face;
            command.Hunt = hunt;
            command.SurfaceRight = _side;
            command.SurfaceUp = Vector3.up;
            command.SurfaceForward = _outward;
            return command;
        }

        private void BeginApproach()
        {
            if (_phase == Phase.Ground)
                _rounds++;

            _phase = Phase.Approach;
            _latchJumped = false;
            _hasLeftGround = false;
            _crestRose = false;
        }

        private bool HasFallenOff(Zhmyh unit)
        {
            if (unit.IsClimbing || unit.IsHanging || IsOnFloor(unit) == false)
                return false;

            if (_crestRose)
                return true;

            return unit.Transform.position.y < _clearHeight - LAUNCH_LEAD;
        }

        private void BeginPerch()
        {
            _phase = Phase.Perch;
            _perchShots = 0;
        }

        private void BeginDrop()
        {
            _phase = Phase.Drop;
            _leaptOff = false;
        }

        private void BeginGround()
        {
            _phase = Phase.Ground;
            _groundShots = 0;
        }

        private bool TryBind(Transform branch)
        {
            if (branch == null || branch.parent == null)
                return false;

            Transform trunk = branch.parent.Find(TRUNK_NAME);

            if (trunk == null)
                return false;

            Vector3 branchAxis;
            Vector3 trunkAxis;

            CapsuleCollider branchCapsule = branch.GetComponent<CapsuleCollider>();

            if (BarkCylinder.TryRead(branchCapsule, out _branchOrigin, out branchAxis, out _branchRadius) == false)
                return false;

            if (BarkCylinder.TryRead(trunk.GetComponent<Collider>(), out _trunkOrigin, out trunkAxis, out _trunkRadius) == false)
                return false;

            if (trunkAxis.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return false;

            Vector3 outward = Vector3.ProjectOnPlane(_branchOrigin - _trunkOrigin, Vector3.up);

            if (outward.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                outward = Vector3.ProjectOnPlane(branchAxis, Vector3.up);

            if (outward.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return false;

            _outward = outward.normalized;
            _side = Vector3.Cross(Vector3.up, _outward);

            if (_side.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return false;

            _side.Normalize();
            _floorFallback = branch.parent.position.y;
            return TryCollectLimbs(branch.parent, trunk);
        }

        private bool TryCollectLimbs(Transform tree, Transform trunk)
        {
            CapsuleCollider[] capsules = tree.GetComponentsInChildren<CapsuleCollider>();
            int count = 0;

            for (int i = 0; i < capsules.Length; i++)
            {
                if (capsules[i].transform == trunk)
                    continue;

                count++;
            }

            if (count == 0)
                return false;

            _limbs = new Limb[count];
            int index = 0;

            for (int i = 0; i < capsules.Length; i++)
            {
                CapsuleCollider capsule = capsules[i];

                if (capsule.transform == trunk)
                    continue;

                Vector3 origin;
                Vector3 axis;
                float radius;

                if (BarkCylinder.TryRead(capsule, out origin, out axis, out radius) == false)
                    continue;

                Limb limb = new Limb();
                limb.Origin = origin;
                limb.Axis = axis;
                limb.Radius = radius;
                limb.Half = HalfSpan(capsule, radius);
                _limbs[index] = limb;
                index++;
            }

            if (index == count)
                return true;

            Limb[] packed = new Limb[index];

            for (int i = 0; i < index; i++)
                packed[i] = _limbs[i];

            _limbs = packed;
            return index > 0;
        }

        private float SampleHeight(Vector3 flat)
        {
            RaycastHit hit;
            Vector3 origin = new Vector3(flat.x, RAY_START, flat.z);

            if (Physics.Raycast(origin, Vector3.down, out hit, RAY_LENGTH, _groundMask, QueryTriggerInteraction.Ignore) == false)
                return _floorFallback;

            return hit.point.y;
        }

        private bool IsOnFloor(Zhmyh unit)
        {
            float floor;

            if (TrySampleFloor(unit, out floor) == false)
                return false;

            return unit.Transform.position.y <= floor + GROUND_BAND;
        }

        private bool TrySampleFloor(Zhmyh unit, out float floor)
        {
            floor = _groundY;
            Vector3 origin = unit.Transform.position + Vector3.up * FLOOR_PROBE;
            int count = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                _floorHits,
                FLOOR_PROBE + FLOOR_REACH,
                _groundMask,
                QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                Collider collider = _floorHits[i].collider;

                if (collider == null)
                    continue;

                if (collider.transform == unit.Transform || collider.transform.IsChildOf(unit.Transform))
                    continue;

                if (_floorHits[i].distance >= nearest)
                    continue;

                nearest = _floorHits[i].distance;
                floor = _floorHits[i].point.y;
                found = true;
            }

            return found;
        }

        private void Place(Zhmyh unit, Vector3 position)
        {
            if (_body != null)
                _body.enabled = false;

            unit.Transform.position = position;

            if (_body != null)
                _body.enabled = true;
        }

        private float BodyHeight()
        {
            if (_body == null)
                return FALLBACK_BODY_HEIGHT;

            return _body.height;
        }

        private float BodyRadius()
        {
            if (_body == null)
                return FALLBACK_BODY_RADIUS;

            return _body.radius;
        }

        private bool IsBlockedByBranch(Vector3 feet)
        {
            return Clearance(feet) < 0f;
        }

        private bool IsArcClear(Vector3 radial, float feetY)
        {
            Vector3 from = Horizontal(radial);

            if (from.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return false;

            float angle = Vector3.Angle(from, _outward);
            int steps = Mathf.Max(1, Mathf.CeilToInt(angle / ARC_STEP));
            float reach = _trunkRadius + BodyRadius();
            float radians = angle * Mathf.Deg2Rad;
            Vector3 tangent = Tangent(radial) * TowardPerch(radial);

            for (int i = 1; i <= steps; i++)
            {
                float theta = radians * i / steps;
                Vector3 direction = from * Mathf.Cos(theta) + tangent * Mathf.Sin(theta);
                Vector3 feet = new Vector3(_trunkOrigin.x, feetY, _trunkOrigin.z) + direction * reach;

                if (Clearance(feet) < 0f)
                    return false;
            }

            return true;
        }

        private float Clearance(Vector3 feet)
        {
            float height = BodyHeight();
            float gap = SurfaceGap(feet);
            gap = Mathf.Min(gap, SurfaceGap(feet + Vector3.up * (height * HALF)));
            gap = Mathf.Min(gap, SurfaceGap(feet + Vector3.up * height));
            return Mathf.Min(gap, SurfaceGap(feet + Vector3.up * (height + HEAD_MARGIN)));
        }

        private float SurfaceGap(Vector3 point)
        {
            float gap = float.PositiveInfinity;

            for (int i = 0; i < _limbs.Length; i++)
            {
                Limb limb = _limbs[i];
                gap = Mathf.Min(gap, DistanceToLimb(point, limb) - limb.Radius - BodyRadius());
            }

            return gap;
        }

        private float EscapeStick(Vector3 feet, Vector3 radial)
        {
            Vector3 tangent = Tangent(radial);
            float ahead = Clearance(feet + tangent * ORBIT_PROBE);
            float back = Clearance(feet - tangent * ORBIT_PROBE);

            if (ahead >= back)
                return ORBIT_STICK;

            return -ORBIT_STICK;
        }

        private float TowardPerch(Vector3 radial)
        {
            if (Vector3.Dot(Tangent(radial), _outward) >= 0f)
                return ORBIT_STICK;

            return -ORBIT_STICK;
        }

        private Vector3 ClearestSide()
        {
            float best = float.NegativeInfinity;
            Vector3 side = _side;
            float reach = _trunkRadius + BodyRadius();
            float top = _clearHeight + BodyHeight() + HEAD_MARGIN;

            for (int i = 0; i < AZIMUTH_SAMPLES; i++)
            {
                float angle = FULL_TURN * i / AZIMUTH_SAMPLES;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float clearance = ColumnClearance(radial, reach, top);

                if (clearance <= best)
                    continue;

                best = clearance;
                side = radial;
            }

            return side;
        }

        private float ColumnClearance(Vector3 radial, float reach, float top)
        {
            float worst = float.PositiveInfinity;

            for (float y = _floorFallback; y <= top; y += HEIGHT_STEP)
            {
                Vector3 point = new Vector3(_trunkOrigin.x, y, _trunkOrigin.z) + radial * reach;
                worst = Mathf.Min(worst, SurfaceGap(point));
            }

            return worst;
        }

        private static float DistanceToLimb(Vector3 point, Limb limb)
        {
            Vector3 along = limb.Axis * limb.Half;
            Vector3 closest = Closest(point, limb.Origin - along, limb.Origin + along);
            return Vector3.Distance(point, closest);
        }

        private Vector3 Radial(Vector3 position)
        {
            Vector3 radial = Horizontal(position - _trunkOrigin);

            if (radial.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return _side;

            return radial;
        }

        private Vector3 Tangent(Vector3 radial)
        {
            Vector3 tangent = Vector3.Cross(Vector3.up, radial);

            if (tangent.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return _side;

            return tangent.normalized;
        }

        private static float HalfSpan(CapsuleCollider capsule, float radius)
        {
            Vector3 scale = capsule.transform.lossyScale;
            float along = Mathf.Abs(scale.y);

            if (capsule.direction == CAPSULE_X)
                along = Mathf.Abs(scale.x);
            else if (capsule.direction == CAPSULE_Z)
                along = Mathf.Abs(scale.z);

            return Mathf.Max(capsule.height * along * HALF - radius, 0f);
        }

        private static Vector3 Closest(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 segment = end - start;
            float lengthSqr = segment.sqrMagnitude;

            if (lengthSqr <= DIRECTION_EPSILON_SQR)
                return start;

            float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSqr);
            return start + segment * t;
        }

        private Vector3 ApproachMove(Vector3 offset)
        {
            offset.y = 0f;
            float sqr = offset.sqrMagnitude;

            if (sqr <= DIRECTION_EPSILON_SQR)
                return Vector3.zero;

            float distance = Mathf.Sqrt(sqr);

            if (distance <= ALIGN_DISTANCE)
                return Vector3.zero;

            float throttle = distance < BRAKE_DISTANCE ? distance / BRAKE_DISTANCE : 1f;
            return offset / distance * throttle;
        }

        private static float FlatSqr(Vector3 value)
        {
            value.y = 0f;
            return value.sqrMagnitude;
        }

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0f;
            return value;
        }

        private static Vector3 Horizontal(Vector3 direction)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return Vector3.zero;

            return direction.normalized;
        }
    }
}
