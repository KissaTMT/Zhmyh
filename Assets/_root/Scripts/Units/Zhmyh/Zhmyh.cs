using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Components;
using UnityEngine;

public class Zhmyh : Unit
{
    private const float COYOTE_TIME = 0.15f;
    private const float FALL_VELOCITY = 4f;
    private const float AIR_SPEED_FACTOR = 0.9f;
    private const float MOVE_EPSILON_SQR = 0.01f;
    private const float FACING_EPSILON_SQR = 0.0001f;
    private const float JUMP_LAND_PROGRESS = 0.2f;
    private const float AIM_HOLD = 0.2f;
    private const float GRIP_AFTER_SHOT = 1.25f;
    private const float FACE_TURN_SHARPNESS = 16f;
    private const float FACE_SNAP_DEGREES = 0.5f;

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
    private Vector3 _rootBindLocalPosition;
    private Vector3 _lookLocal = Vector3.forward;
    private ArtMeshPlayer _view;
    private ArtMeshViewDriver _driver;
    private HangTail _hangTail;
    private HangLimbs _hangLimbs;
    private StateMachine _stateMachine;
    private CharacterController _characterController;
    private IMovementHandler _movementHandler;
    private Gravity _gravity;
    private IGroundChecker _groundChecker;

    private ZhmyhIdleState _idleState;
    private ZhmyhMovementState _movementState;
    private ZhmyhClimbIdleState _climbIdleState;
    private ZhmyhClimbMoveState _climbMoveState;
    private ZhmyhHangState _hangState;
    private ZhmyhDashState _dashState;
    private ZhmyhJumpState _jumpState;
    private ZhmyhAimingState _aimingState;

    private Vector3 _movementDirection = Vector3.zero;
    private Vector3 _lookDirection = Vector3.zero;
    private Vector3 _surfaceForward = Vector3.forward;
    private bool _isDashing = false;
    private bool _isJumping = false;
    private bool _wantsHang = false;
    private bool _isGrounded = false;
    private bool _pullHeld = false;
    private bool _bowCarried = false;
    private bool _wantsAim = false;
    private bool _gripping = false;
    private float _coyoteTime;
    private float _pullTime;
    private float _stowTime;
    private Vector3 _aimFacing;
    private Vector3 _shotFacing;

    public Timeflow Timeflow { get; private set; }
    public State CurrentState => _stateMachine.CurrentState;
    public Transform Root => _root;
    public bool IsAiming => CurrentState is ZhmyhAimingState;

    public bool IsClimbing => CurrentState is ZhmyhClimbState;

    public bool IsHanging => ActiveState() is ZhmyhHangState;

    public bool IsGripping => _gripping;
    public Vector3 NotZeroMovementDirection { get; protected set; }

    public Zhmyh Init(Timeflow timeflow)
    {
        Timeflow = timeflow;
        base.Init();
        return this;
    }

    public override void Tick()
    {
        if (_view != null)
            _view.SetTimeflow(Timeflow.Absolute);

        _gravity.SetTimeflow(Timeflow.Absolute);

        UpdateGrip();

        if (_wantsAim == false && CurrentState is ZhmyhAimingState)
            _stateMachine.SetState(ActiveState());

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

        _climbIdleState.Probe();
        _stateMachine.Tick();

        if (_gravity.Enabled)
            _gravity.Tick(Time.deltaTime);

        _movementHandler.Tick(Time.deltaTime);
        PresentHands();
    }

    public void SetMovementDirection(Vector3 input)
    {
        if (_movementDirection == input)
            return;

        _movementDirection = input;
        _movementState.SetDirection(_movementDirection);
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
    }

    public void SetSurfaceInput(Vector2 move, Vector3 cameraRight, Vector3 cameraUp, Vector3 cameraForward)
    {
        _surfaceForward = cameraForward;
        _climbMoveState.SetSurface(move, cameraRight, cameraUp, cameraForward);
    }

    public void Dash()
    {
        if (IsClimbing || IsHanging)
            return;

        if (CurrentState is ZhmyhDashState dashState && dashState.Progress < 1f)
            return;

        _isDashing = true;
    }

    public void Jump()
    {
        if (IsClimbing == false && IsHanging == false && _coyoteTime > COYOTE_TIME)
            return;

        _isJumping = true;
    }

    public void Hang()
    {
        _wantsHang = true;
    }

    public void BeginHang(Collider bark)
    {
        if (bark == null || _hangState == null || _stateMachine == null)
            return;

        if (BarkCylinder.TryRead(bark, out Vector3 origin, out Vector3 axis, out float radius) == false)
            return;

        Vector3 top = origin + Vector3.up * radius;
        Vector3 along = Vector3.ProjectOnPlane(axis, Vector3.up);

        if (along.sqrMagnitude <= FACING_EPSILON_SQR)
            along = Vector3.forward;

        _hangState.Capture(transform.position, top, Vector3.up, along, bark);
        _stateMachine.SetState(_hangState);
    }

    public void SetPullHeld(bool held)
    {
        _pullHeld = held;
    }

    public void SetBowCarried(bool carried)
    {
        _bowCarried = carried;
    }

    public void SetAimFacing(Vector3 worldDirection)
    {
        worldDirection.y = 0f;
        _aimFacing = worldDirection;

        if (worldDirection.sqrMagnitude <= FACING_EPSILON_SQR)
            return;

        NotZeroMovementDirection = worldDirection.normalized;
    }

    public void SetShotFacing(Vector3 worldDirection)
    {
        worldDirection.y = 0f;

        if (worldDirection.sqrMagnitude <= FACING_EPSILON_SQR)
            return;

        _shotFacing = worldDirection.normalized;
    }

    protected override void OnInit()
    {
        _root = transform.GetChild(0);
        _rootBindLocal = _root.localRotation;
        _rootBindLocalPosition = _root.localPosition;
        _lookLocal = LookLocal(_root);
        _view = _root.GetComponent<ArtMeshPlayer>();
        _driver = _root.GetComponent<ArtMeshViewDriver>();

        if (_driver == null)
            _driver = _root.GetComponentInChildren<ArtMeshViewDriver>(true);

        _hangTail = new HangTail();
        _hangLimbs = new HangLimbs();
        _characterController = GetComponent<CharacterController>();
        health = new Health(_maxHealth);

        Vector3 forward = _root.TransformDirection(_lookLocal);
        forward.y = 0f;
        NotZeroMovementDirection = forward.sqrMagnitude > FACING_EPSILON_SQR ? forward.normalized : Vector3.forward;

        _movementHandler = new CCMovementHandler(_characterController);
        _gravity = new Gravity();
        _groundChecker = new GroundFootChecker(
            LayerMask.GetMask("Default", "Ground", "Climb"),
            transform,
            _characterController.slopeLimit);

        SetupStateMachine();
    }

    private void LateUpdate()
    {
        _isDashing = false;
        _isJumping = false;
        _wantsHang = false;

        if (_stateMachine == null || _root == null)
            return;

        _root.localPosition = _rootBindLocalPosition;

        if (CurrentState is ZhmyhClimbState climb && climb.HasContact)
        {
            Turn(BarkPose.Climb(_lookLocal, climb.Normal, _surfaceForward));
            ReleaseHang();
            _shotFacing = Vector3.zero;
            return;
        }

        if (IsHanging)
        {
            Vector3 face = _shotFacing.sqrMagnitude > FACING_EPSILON_SQR ? _shotFacing : _hangState.AlongBranch;
            Turn(BarkPose.Hang(_lookLocal, face));

            if (_hangTail != null)
            {
                _hangTail.Seat(_driver, _root, _hangState, face, Timeflow.Absolute);
                _hangTail.Apply(_driver, _hangState);
            }

            if (_hangLimbs != null)
                _hangLimbs.Apply(_driver, _root, _bowCarried == false);

            return;
        }

        _shotFacing = Vector3.zero;
        ReleaseHang();
        Face(Facing());
    }

    private bool IsOnGround()
    {
        float halfHeight = _characterController.height * 0.5f;
        Vector3 localFootCenter = _characterController.center + Vector3.down * (halfHeight - _characterController.radius);
        Vector3 footCenter = transform.TransformPoint(localFootCenter);

        return _groundChecker.Check(footCenter, _characterController.radius);
    }

    private void SetupStateMachine()
    {
        _stateMachine = new StateMachine();

        _idleState = new ZhmyhIdleState(_view, Timeflow);
        _movementState = new ZhmyhMovementState(_view, _movementSpeed, Timeflow);
        SurfaceClimber climber = new SurfaceClimber(transform, _characterController);
        _climbIdleState = new ZhmyhClimbIdleState(transform, _characterController, climber, _gravity, _view);
        _climbMoveState = new ZhmyhClimbMoveState(transform, _characterController, climber, _climbSpeed, _gravity, _view, Timeflow);
        _hangState = new ZhmyhHangState(transform, _characterController, _gravity, _view);
        _dashState = new ZhmyhDashState(transform, _dashCurve, _dashDistance, _dashDuration, _gravity, _view, Timeflow);
        _jumpState = new ZhmyhJumpState(_jumpCurve, _movementSpeed * AIR_SPEED_FACTOR, _jumpHeight, _jumpDuration, _view, _gravity, Timeflow);
        _aimingState = new ZhmyhAimingState();

        _movementHandler.Add(_idleState);
        _movementHandler.Add(_movementState);
        _movementHandler.Add(_dashState);
        _movementHandler.Add(_jumpState);
        _movementHandler.Add(_climbIdleState);
        _movementHandler.Add(_climbMoveState);
        _movementHandler.Add(_hangState);
        _movementHandler.Add(_gravity);

        _stateMachine.AddTransition(_idleState, _movementState, IdleToMovement);
        _stateMachine.AddTransition(_idleState, _jumpState, ToJump);
        _stateMachine.AddTransition(_idleState, _aimingState, ToAim);
        _stateMachine.AddTransition(_idleState, _hangState, ToHang);
        _stateMachine.AddTransition(_movementState, _idleState, MovementToIdle);
        _stateMachine.AddTransition(_movementState, _jumpState, ToJump);
        _stateMachine.AddTransition(_movementState, _dashState, MovementToDash);
        _stateMachine.AddTransition(_movementState, _aimingState, ToAim);
        _stateMachine.AddTransition(_movementState, _hangState, ToHang);
        _stateMachine.AddAnyTransition(_climbMoveState, CanLatchMove);
        _stateMachine.AddAnyTransition(_climbIdleState, CanLatchIdle);
        _stateMachine.AddTransition(_jumpState, _aimingState, ToAim);
        _stateMachine.AddTransition(_jumpState, _idleState, JumpToIdle);
        _stateMachine.AddTransition(_jumpState, _movementState, JumpToMovement);
        _stateMachine.AddTransition(_jumpState, _dashState, JumpToDash);
        AddClimbExits(_climbIdleState);
        AddClimbExits(_climbMoveState);
        _stateMachine.AddTransition(_climbIdleState, _climbMoveState, Moving);
        _stateMachine.AddTransition(_climbMoveState, _climbIdleState, ClimbMoveToIdle);
        _stateMachine.AddTransition(_hangState, _jumpState, HangToJump);
        _stateMachine.AddTransition(_hangState, _climbMoveState, HangToClimbMove);
        _stateMachine.AddTransition(_hangState, _climbIdleState, HangToClimbIdle);
        _stateMachine.AddTransition(_hangState, _aimingState, ToAim);
        _stateMachine.AddTransition(_dashState, _aimingState, ToAim);
        _stateMachine.AddTransition(_dashState, _movementState, DashToMovement);
        _stateMachine.AddTransition(_dashState, _idleState, DashToIdle);

        _stateMachine.SetState(_idleState);

        bool Moving() => _movementDirection.sqrMagnitude > MOVE_EPSILON_SQR;
        bool IdleToMovement() => Moving();
        bool MovementToIdle() => Moving() == false;
        void AddClimbExits(ZhmyhClimbState climb)
        {
            _stateMachine.AddTransition(climb, _jumpState, ClimbToJump);
            _stateMachine.AddTransition(climb, _hangState, ClimbToHang);
            _stateMachine.AddTransition(climb, _movementState, ClimbToMovement);
            _stateMachine.AddTransition(climb, _idleState, ClimbToIdle);
        }
        bool CanLatch() => _isJumping == false && _isGrounded == false && IsOnBark() == false && IsDashState() == false && IsAscending() == false && _climbIdleState.IsVertical;
        bool CanLatchMove() => CanLatch() && Moving();
        bool CanLatchIdle() => CanLatch() && Moving() == false;
        bool ClimbToJump() => _isJumping;
        bool ToHang()
        {
            if (_wantsHang == false || _climbIdleState.HasContact == false || _climbIdleState.IsUpperFace == false)
                return false;

            if (IsClimbing == false && _isGrounded == false)
                return false;

            Vector3 along = BarkPose.HeadDirection(_climbIdleState.Normal, _surfaceForward);
            _hangState.Capture(transform.position, _climbIdleState.Point, _climbIdleState.Normal, along, _climbIdleState.Bark);
            return true;
        }
        bool ClimbToHang() => ToHang();
        bool LeavesClimb() => _isGrounded || _climbIdleState.IsVertical == false;
        bool ClimbToMovement() => _isJumping == false && LeavesClimb() && Moving();
        bool ClimbToIdle() => _isJumping == false && LeavesClimb() && Moving() == false;
        bool ClimbMoveToIdle() => Moving() == false;
        bool HangToJump() => _isJumping;
        bool HangToClimbMove()
        {
            if (_wantsHang == false || Moving() == false)
                return false;

            _climbMoveState.ReturnTo(_hangState.MountPivot);
            return true;
        }
        bool HangToClimbIdle()
        {
            if (_wantsHang == false || Moving())
                return false;

            _climbIdleState.ReturnTo(_hangState.MountPivot);
            return true;
        }
        bool MovementToDash() => ToDash();
        bool DashTo() => _dashState.IsComplete;
        bool DashToMovement() => DashTo() && Moving();
        bool DashToIdle() => DashTo() && Moving() == false;
        bool ToJump() => _isJumping;
        bool ToDash() => Moving() && _isDashing == true;
        bool JumpTo() => _jumpState.IsComplete(_isGrounded, JUMP_LAND_PROGRESS);
        bool JumpToIdle() => JumpTo() && Moving() == false;
        bool JumpToMovement() => JumpTo() && Moving();
        bool JumpToDash() => ToDash();
        bool ToAim() => _wantsAim && _bowCarried && CurrentState is ZhmyhAimingState == false;
    }

    private Vector3 Facing()
    {
        if (CurrentState is ZhmyhAimingState && _aimFacing.sqrMagnitude > FACING_EPSILON_SQR)
            return _aimFacing;

        if (CurrentState is ZhmyhDashState dash && dash.Direction.sqrMagnitude > FACING_EPSILON_SQR)
            return dash.Direction;

        if (_movementDirection.sqrMagnitude > MOVE_EPSILON_SQR)
            return _movementDirection;

        return NotZeroMovementDirection;
    }

    private void ReleaseHang()
    {
        ReleaseTail();

        if (_hangLimbs == null)
            return;

        _hangLimbs.Release(_driver);
    }

    private void ReleaseTail()
    {
        if (_hangTail == null)
            return;

        _hangTail.Release(_driver);
    }

    private void Face(Vector3 worldDirection)
    {
        worldDirection.y = 0f;

        if (_root == null || _root.parent == null || worldDirection.sqrMagnitude < FACING_EPSILON_SQR)
            return;

        Vector3 bindForward = _root.parent.rotation * (_rootBindLocal * _lookLocal);
        bindForward.y = 0f;

        if (bindForward.sqrMagnitude < FACING_EPSILON_SQR)
            bindForward = Vector3.forward;
        else
            bindForward.Normalize();

        Quaternion facing = Quaternion.LookRotation(worldDirection.normalized, Vector3.up);
        Quaternion bindYaw = Quaternion.LookRotation(bindForward, Vector3.up);
        Quaternion target = facing * Quaternion.Inverse(bindYaw) * (_root.parent.rotation * _rootBindLocal);

        Turn(target);
    }

    private void Turn(Quaternion target)
    {
        if (Quaternion.Angle(_root.rotation, target) <= FACE_SNAP_DEGREES)
        {
            _root.rotation = target;
            return;
        }

        float blend = 1f - Mathf.Exp(-FACE_TURN_SHARPNESS * Time.deltaTime);
        _root.rotation = Quaternion.Slerp(_root.rotation, target, blend);
    }

    private State ActiveState()
    {
        ZhmyhAimingState aiming = CurrentState as ZhmyhAimingState;

        if (aiming != null && aiming.BaseState != null)
            return aiming.BaseState;

        return CurrentState;
    }

    private bool IsOnBark()
    {
        State active = ActiveState();

        return active is ZhmyhClimbState || active is ZhmyhHangState;
    }

    private bool IsDashState()
    {
        return ActiveState() is ZhmyhDashState;
    }

    private bool IsAscending()
    {
        if (ActiveState() is ZhmyhJumpState)
            return _jumpState.IsAscending;

        return false;
    }

    private static Vector3 LookLocal(Transform root)
    {
        ArtMeshViewDriver driver = root.GetComponent<ArtMeshViewDriver>();
        Transform viewSpace;

        if (driver == null || driver.TryViewSpace(out viewSpace) == false)
            return Vector3.forward;

        Vector3 local = root.InverseTransformDirection(viewSpace.forward);
        local.y = 0f;

        if (local.sqrMagnitude < FACING_EPSILON_SQR)
            return Vector3.forward;

        return local.normalized;
    }

    private void UpdateGrip()
    {
        float step = Time.deltaTime * Timeflow.Absolute;

        if (_bowCarried == false)
        {
            _gripping = false;
            _wantsAim = false;
            _pullTime = 0f;
            _stowTime = 0f;
            return;
        }

        if (Timeflow.Absolute < 0)
        {
            _gripping = _pullHeld;
            _wantsAim = _pullHeld;
            _pullTime = 0f;
            _stowTime = 0f;
            return;
        }

        if (_pullHeld)
        {
            _gripping = true;
            _stowTime = 0f;
            _pullTime += step;

            if (_pullTime < 0f)
                _pullTime = 0f;

            _wantsAim = _pullTime >= AIM_HOLD;

            return;
        }

        bool released = _pullTime > 0f || _wantsAim;
        _wantsAim = false;
        _pullTime = 0f;

        if (released)
            _stowTime = GRIP_AFTER_SHOT;

        if (_stowTime <= 0f)
            return;

        _stowTime -= step;

        if (_stowTime > 0f)
            return;

        _stowTime = 0f;
        _gripping = false;
    }

    private void PresentHands()
    {
        if (_view == null || _view.Aim == null)
            return;

        if (_gripping == false)
        {
            _view.StopOverlay(_view.Aim);
            return;
        }

        _view.PlayOverlay(_view.Aim);
        _view.SetOverlayNormalized(IsAiming ? 1f : 0f);
    }
}
