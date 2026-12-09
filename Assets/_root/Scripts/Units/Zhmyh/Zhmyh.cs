using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class Zhmyh : Unit
{
    public Timeflow Timeflow;

    private const float COYOTE_TIME = 0.15f;
    private const float GROUND_PROBE = 0.05f;
    private const float FALL_VELOCITY = 4f;
    private const float AIR_SPEED_FACTOR = 0.9f;
    private const float MOVE_EPSILON_SQR = 0.01f;
    private const float FACING_EPSILON_SQR = 0.0001f;
    private const float JUMP_LAND_PROGRESS = 0.2f;

    [SerializeField] private float _maxHealth;
    [SerializeField] private float _movementSpeed;
    [SerializeField] private float _climbSpeed;
    [SerializeField] private float _dashDistance;
    [SerializeField] private float _dashDuration;
    [SerializeField] private float _jumpHeight;
    [SerializeField] private float _jumpDuration;
    [SerializeField] private AnimationCurve _dashCurve;
    [SerializeField] private AnimationCurve _jumpCurve;

    private Transform _root;
    private Quaternion _rootBindLocal;
    private ArtMeshPlayer _view;
    private StateMachine _stateMachine;
    private CharacterController _characterController;
    private IMovementHandler _movementHandler;
    private Gravity _gravity;
    private IGroundChecker _groundChecker;

    private ZhmyhIdleState _idleState;
    private ZhmyhMovementState _movementState;
    private ZhmyhClimbState _climbState;
    private ZhmyhAimingState _aimingState;
    private ZhmyhDashState _dashState;
    private ZhmyhJumpState _jumpState;

    private Vector3 _movementDirection = Vector3.zero;
    private Vector3 _lookDirection = Vector3.zero;
    private bool _isClimbing = false;
    private bool _isDashing = false;
    private bool _isJumping = false;
    private bool _isGrounded = false;
    private float _coyoteTime;

    public State CurrentState => _stateMachine.CurrentState;
    public Transform Root => _root;
    public Vector3 NotZeroMovementDirection { get; protected set; }

    public override void Tick()
    {
        _isGrounded = IsOnGround();

        if (_isGrounded)
        {
            _gravity.Disable();
            _coyoteTime = 0;
        }
        else
        {
            _coyoteTime += Time.deltaTime;

            if (_gravity.Enabled == false)
                _gravity.SetVelocity(FALL_VELOCITY);

            _gravity.Enable();
        }

        _stateMachine.Tick();

        if (_gravity.Enabled)
            _gravity.Tick(Time.deltaTime);

        _movementHandler.Tick(Time.deltaTime);
    }

    public void SetMovementDirection(Vector3 input)
    {
        if (_movementDirection == input)
            return;

        _movementDirection = input;
        _movementState.SetDirection(_movementDirection);
        _climbState.SetDirection(new Vector2(_movementDirection.x, _movementDirection.z));
        _dashState.SetDirection(_movementDirection);
        _jumpState.SetDirection(_movementDirection);

        if (_movementDirection == Vector3.zero)
            return;

        NotZeroMovementDirection = _movementDirection;
    }

    public void SetLookDirection(Vector3 input)
    {
        if (_lookDirection == input)
            return;

        _lookDirection = input;
        // _aimingState.SetLookDirection(input);
    }

    public void SetShootDirection(Vector3 input)
    {
        // _aimingState.SetShootDirection(input);
    }

    public void Dash()
    {
        if (CurrentState is ZhmyhDashState dashState && dashState.Progress < 1f)
            return;

        _isDashing = true;
    }

    public void Jump()
    {
        if (_coyoteTime > COYOTE_TIME)
            return;

        _isJumping = true;
    }

    public void Climb()
    {
        if (_isClimbing)
            _isClimbing = false;
        else if (_climbState.Climber.IsClimb())
            _isClimbing = true;
    }

    public void SetAim(bool isAiming)
    {
        // _isAiming = isAiming;
    }

    public void Pull(bool isPull)
    {
        // if (CurrentState is ZhmyhAimingState == false) SetAim(isPull);
        // _aimingState.SetPull(isPull);
        // if (isPull == false) SetAim(false);
    }

    protected override void OnInit()
    {
        _root = transform.GetChild(0);
        _rootBindLocal = _root.localRotation;
        _view = _root.GetComponent<ArtMeshPlayer>();
        _characterController = GetComponent<CharacterController>();
        health = new Health(_maxHealth);

        Vector3 forward = _root.forward;
        forward.y = 0f;
        NotZeroMovementDirection = forward.sqrMagnitude > FACING_EPSILON_SQR ? forward.normalized : Vector3.forward;

        _movementHandler = new CCMovementHandler(_characterController);
        _gravity = new Gravity();
        _groundChecker = new GroundSphereOverlapChecker(LayerMask.GetMask("Default", "Ground"), transform);

        SetupStateMachine();
    }

    private void LateUpdate()
    {
        _isDashing = false;
        _isJumping = false;

        if (_stateMachine == null)
            return;

        Face(Facing());
    }

    private bool IsOnGround()
    {
        return _groundChecker.Check(transform.position + Vector3.down * GROUND_PROBE, GROUND_PROBE);
    }

    private void SetupStateMachine()
    {
        _stateMachine = new StateMachine();

        _idleState = new ZhmyhIdleState(_view);
        _movementState = new ZhmyhMovementState(_view, _movementSpeed);
        _climbState = new ZhmyhClimbState(transform, _climbSpeed);
        _aimingState = new ZhmyhAimingState();
        _dashState = new ZhmyhDashState(transform, _dashCurve, _dashDistance, _dashDuration, _gravity, _view);
        _jumpState = new ZhmyhJumpState(_jumpCurve, _movementSpeed * AIR_SPEED_FACTOR, _jumpHeight, _jumpDuration, _view, _gravity);

        _movementHandler.Add(_idleState);
        _movementHandler.Add(_movementState);
        _movementHandler.Add(_dashState);
        _movementHandler.Add(_jumpState);
        _movementHandler.Add(_gravity);

        _stateMachine.AddTransition(_idleState, _movementState, IdleToMovement);
        _stateMachine.AddTransition(_movementState, _idleState, MovementToIdle);
        _stateMachine.AddTransition(_idleState, _jumpState, ToJump);
        _stateMachine.AddTransition(_movementState, _jumpState, ToJump);
        _stateMachine.AddAnyTransition(_climbState, ToClimb);
        _stateMachine.AddTransition(_jumpState, _idleState, JumpToIdle);
        _stateMachine.AddTransition(_jumpState, _movementState, JumpToMovement);
        _stateMachine.AddTransition(_jumpState, _dashState, JumpToDash);
        _stateMachine.AddTransition(_climbState, _idleState, ClimbToIdle);
        _stateMachine.AddTransition(_idleState, _aimingState, ToAim, Empty);
        _stateMachine.AddTransition(_movementState, _aimingState, ToAim, _movementState.Move);
        _stateMachine.AddTransition(_aimingState, _movementState, AimToMovement);
        _stateMachine.AddTransition(_aimingState, _idleState, AimToIdle);
        _stateMachine.AddTransition(_movementState, _dashState, MovementToDash);
        _stateMachine.AddTransition(_dashState, _movementState, DashToMovement);
        _stateMachine.AddTransition(_dashState, _idleState, DashToIdle);

        _stateMachine.SetState(_idleState);

        bool IdleToMovement() => _movementDirection.sqrMagnitude > MOVE_EPSILON_SQR;
        bool MovementToIdle() => IdleToMovement() == false;
        bool ToClimb() => _isClimbing == true;
        bool ClimbToIdle() => ToClimb() == false;
        bool ToAim() => false;
        bool AimToIdle() => ToAim() == false && MovementToIdle();
        bool AimToMovement() => ToAim() == false && IdleToMovement();
        bool MovementToDash() => ToDash();
        bool DashTo() => _dashState.Progress == 1;
        bool DashToMovement() => DashTo() && IdleToMovement();
        bool DashToIdle() => DashTo() && IdleToMovement() == false;
        bool ToJump() => _isJumping;
        bool ToDash() => IdleToMovement() && _isDashing == true;
        bool JumpTo() => _jumpState.Progress > JUMP_LAND_PROGRESS && _isGrounded;
        bool JumpToIdle() => JumpTo() && IdleToMovement() == false;
        bool JumpToMovement() => JumpTo() && IdleToMovement();
        bool JumpToDash() => IdleToMovement() && ToDash();
        void Empty() { }
    }

    private Vector3 Facing()
    {
        if (CurrentState is ZhmyhDashState dash && dash.Direction.sqrMagnitude > FACING_EPSILON_SQR)
            return dash.Direction;

        if (_movementDirection.sqrMagnitude > MOVE_EPSILON_SQR)
            return _movementDirection;

        return NotZeroMovementDirection;
    }

    private void Face(Vector3 worldDirection)
    {
        worldDirection.y = 0f;

        if (_root == null || _root.parent == null || worldDirection.sqrMagnitude < FACING_EPSILON_SQR)
            return;

        Vector3 bindForward = _root.parent.rotation * (_rootBindLocal * Vector3.forward);
        bindForward.y = 0f;

        if (bindForward.sqrMagnitude < FACING_EPSILON_SQR)
            bindForward = Vector3.forward;
        else
            bindForward.Normalize();

        Quaternion facing = Quaternion.LookRotation(worldDirection.normalized, Vector3.up);
        Quaternion bindYaw = Quaternion.LookRotation(bindForward, Vector3.up);
        _root.rotation = facing * Quaternion.Inverse(bindYaw) * (_root.parent.rotation * _rootBindLocal);
    }
}
