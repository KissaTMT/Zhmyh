using System.Collections.Generic;
using _root.Scripts;
using Components;
using UnityEngine;
using Zenject;

namespace _root.Scripts.Brains.AI
{
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    public class AIZhmyhBrian : MonoBehaviour, IBrian
    {
        public const int EXECUTION_ORDER = 121;

        private struct Instruction
        {
            public ZhmyhTreeAmbush.Command Command;
            public bool Pulling;
        }

        private const float AIM_DISTANCE = 32f;
        private const float COMBAT_DRAW = 0.8f;
        private const float SHOT_COOLDOWN = 3f;
        private const float DIRECTION_EPSILON_SQR = 0.0001f;

        private readonly ZhmyhTreeAmbush _ambush = new ZhmyhTreeAmbush();
        private readonly Stack<Instruction> _instructions = new Stack<Instruction>();

        private Zhmyh _unit;
        private Timeflow _timeflow;
        private Timeflow _playerTimeflow;
        private BackCarry _carry;
        private IImpactLookup _impacts;
        private BowPresentation _presentation = new BowPresentation();
        private Vector3 _forward;
        private Transform _target;
        private Collider _targetBody;
        private float _shotCooldown;
        private int _seenRounds;
        private bool _heldPull;
        private bool _reversing;
        private bool _clockReversed;

        public Transform Transform => _unit.Transform;

        public Zhmyh Unit => _unit;

        [Inject]
        public void Construct(IImpactLookup impacts)
        {
            _impacts = impacts;
        }

        public void Init(Timeflow playerTimeflow)
        {
            _playerTimeflow = playerTimeflow;
            _timeflow = new Timeflow().SetRelativeFlow(playerTimeflow).CalculateRelativeTimeflow();
            playerTimeflow.OnInverse += OnPlayerInverse;
            _unit = GetComponent<Zhmyh>().Init(_timeflow);
            _forward = Flat(_unit.NotZeroMovementDirection);
            _carry = GetComponent<BackCarry>();

            if (_carry == null)
                _carry = gameObject.AddComponent<BackCarry>();

            _carry.Mount(_unit.Root);
        }

        public void AimAt(Transform target)
        {
            _target = target;
            _targetBody = null;

            if (target == null)
                return;

            _targetBody = target.GetComponent<Collider>();
        }

        public void PerchOn(Transform branch)
        {
            _ambush.PerchOn(_unit, branch);
        }

        public void Arm(Bow bow)
        {
            if (bow == null || _carry == null)
                return;

            _carry.Take(bow);
            bow.SetImpacts(_impacts);
            bow.SetIgnored(_unit.Transform);
            bow.Bind(_unit.Timeflow);
        }

        private void OnDestroy()
        {
            if (_playerTimeflow == null)
                return;

            _playerTimeflow.OnInverse -= OnPlayerInverse;
        }

        private void OnPlayerInverse(int absolute)
        {
            _timeflow.CalculateRelativeTimeflow();
        }

        private void Update()
        {
            if (_shotCooldown > 0f)
                _shotCooldown -= Time.deltaTime;

            if (_reversing)
            {
                Reverse();
                return;
            }

            Forward();
        }

        private void Forward()
        {
            bool carried = _carry != null && _carry.HasBow;
            ZhmyhTreeAmbush.Command command = new ZhmyhTreeAmbush.Command();
            bool hunting = true;

            if (_ambush.IsReady)
            {
                command = _ambush.Tick(_unit, AimPoint(_unit.Transform.position));
                hunting = command.Hunt;

                if (command.Face.sqrMagnitude > DIRECTION_EPSILON_SQR)
                    _forward = command.Face;
            }
            else
            {
                TrackTarget();
            }

            bool pulling = hunting && _unit.IsClimbing == false && WantsPull(carried);
            NoteShot(carried, pulling);
            _heldPull = pulling;
            Instruction instruction = new Instruction();
            instruction.Command = command;
            instruction.Pulling = pulling;
            _instructions.Push(instruction);
            Apply(command, pulling, carried);

            if (_ambush.Rounds <= _seenRounds)
                return;

            _seenRounds = _ambush.Rounds;
            _reversing = true;
        }

        private void Reverse()
        {
            bool carried = _carry != null && _carry.HasBow;

            if (_clockReversed == false)
            {
                _timeflow.Inverse();
                _clockReversed = true;
            }

            if (_instructions.Count == 0)
            {
                _timeflow.Inverse();
                _clockReversed = false;
                _reversing = false;
                return;
            }

            Instruction instruction = _instructions.Pop();
            ZhmyhTreeAmbush.Command command = instruction.Command;

            if (command.Face.sqrMagnitude > DIRECTION_EPSILON_SQR)
                _forward = command.Face;

            _heldPull = instruction.Pulling;
            Apply(command, instruction.Pulling, carried);
        }

        private void Apply(ZhmyhTreeAmbush.Command command, bool pulling, bool carried)
        {
            _unit.SetLookDirection(_forward);
            _unit.SetMovementDirection(_ambush.IsReady ? command.Move : Vector3.zero);
            _unit.SetSurfaceInput(command.Surface, command.SurfaceRight, command.SurfaceUp, command.SurfaceForward);

            if (command.Jump)
                _unit.Jump();

            if (command.Hang)
                _unit.Hang();

            _unit.SetAimFacing(_forward);
            _unit.SetBowCarried(carried);
            _unit.SetPullHeld(pulling);
            _unit.Tick();
            _presentation.Present(_carry, _unit, pulling);
            FaceShot();
        }

        private void LateUpdate()
        {
            if (_presentation.CommitAim == false || _carry == null || _carry.Bow == null)
                return;

            if (_carry.Bow.ShootPoint == null)
                return;

            if (_reversing == false && _ambush.IsReady == false)
                TrackTarget();

            Vector3 end = AimPoint(_carry.Bow.ShootPoint.position);
            AimLine line = new AimLine(_carry.Bow.ShootPoint.position, end);
            _presentation.Aim(_carry, _unit, line);
            _unit.SetAimFacing(_forward);
        }

        private bool WantsPull(bool carried)
        {
            if (carried == false || _shotCooldown > 0f)
                return false;

            bool drawn = _carry.Bow.Draw >= COMBAT_DRAW;
            bool postShot = _unit.IsGripping && _unit.IsAiming == false && _heldPull == false;
            return postShot == false && drawn == false;
        }

        private void NoteShot(bool carried, bool pulling)
        {
            if (carried == false || _heldPull == false || pulling)
                return;

            if (_carry.Bow.Draw < COMBAT_DRAW)
                return;

            _shotCooldown = SHOT_COOLDOWN;
            _ambush.NoteShot();
        }

        private void FaceShot()
        {
            if (_unit.IsHanging == false || HasTarget() == false)
                return;

            Vector3 start = _unit.Transform.position;

            if (_carry != null && _carry.Bow != null && _carry.Bow.ShootPoint != null)
                start = _carry.Bow.ShootPoint.position;

            _unit.SetShotFacing(AimPoint(start) - start);
        }

        private void TrackTarget()
        {
            if (_unit == null || HasTarget() == false)
                return;

            Vector3 toTarget = AimPoint(_unit.Transform.position) - _unit.Transform.position;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return;

            _forward = toTarget.normalized;
        }

        private Vector3 AimPoint(Vector3 fallbackOrigin)
        {
            if (_targetBody != null)
                return _targetBody.bounds.center;

            if (_target != null)
                return _target.position;

            return fallbackOrigin + _forward * AIM_DISTANCE;
        }

        private bool HasTarget()
        {
            return _targetBody != null || _target != null;
        }

        private static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return Vector3.forward;

            return direction.normalized;
        }
    }
}
