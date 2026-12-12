using _root.Scripts;
using _root.Scripts.Brains.Player;
using Components;
using R3;
using System;
using UnityEngine;
using Zenject;

[DefaultExecutionOrder(EXECUTION_ORDER)]
public class PlayerZhmyhBrian : MonoBehaviour, IBrian
{
    public const int EXECUTION_ORDER = 120;
    public Transform Transform => _unit.Transform;
    public Zhmyh Unit => _unit;

    private Zhmyh _unit;
    private Camera _cameraMain;
    private Cursor _cursor;
    private Transform _cameraTransform;

    private IInput _input;
    private BackCarry _carry;
    private IImpactLookup _impacts;
    private BowPresentation _presentation = new BowPresentation();
    private bool _isPull;
    private bool _pullPressed;

    [Inject]
    public void Construct(IInput input, Cursor cursor, IImpactLookup impacts)
    {
        _input = input;
        _cursor = cursor;
        _impacts = impacts;

        _input.Dash += Dash;
        _input.Hang += Hang;
        _input.Jump += Jump;
        _input.Pulling += SetPull;
        _input.Interact += Interact;
    }
    public void Init()
    {
        _unit = GetComponent<Zhmyh>().Init(new Timeflow());
        _carry = GetComponent<BackCarry>();

        if (_carry == null)
            _carry = gameObject.AddComponent<BackCarry>();

        _carry.Mount(_unit.Root);
        _cursor.Init(_input);
        _cameraMain = Camera.main;
        _cameraTransform = _cameraMain.GetComponent<Transform>();
    }
    private void OnDisable()
    {
        _input.Dash -= Dash;
        _input.Hang -= Hang;
        _input.Jump -= Jump;
        _input.Pulling -= SetPull;
        _input.Interact -= Interact;
    }
    private void SetPull(bool isPull)
    {
        _isPull = isPull;

        if (isPull)
            _pullPressed = true;
    }

    private void Interact()
    {
        if (_carry == null)
            return;

        if (_carry.HasBow)
        {
            _carry.Bow.StopPull();
            _carry.Drop();
            return;
        }

        if (_carry.TryTakeNearby() == false)
            return;

        _carry.Bow.SetImpacts(_impacts);
        _carry.Bow.SetIgnored(_unit.Transform);
        _carry.Bow.Bind(_unit.Timeflow);
    }
    private void Dash()
    {
        _unit.Dash();
    }

    private void Hang()
    {
        _unit.Hang();
    }
    private void Jump()
    {
        _unit.Jump();
    }
    private Vector3 CalculateMovementDirection()
    {
        var input = _input.GetMove();

        var angle = _cameraTransform.eulerAngles.y * Mathf.Deg2Rad;

        var cos = Mathf.Cos(angle);
        var sin = Mathf.Sin(angle);

        var x = input.x * cos + input.y * sin;
        var z = -input.x * sin + input.y * cos;

        return new Vector3(x, 0f, z);
    }
    private Vector2 CalculateLookDirection()
    {
        return _cursor.ScreenPosition - (Vector2)_cameraMain.WorldToScreenPoint(Transform.position);
    }
    private void Update()
    {
        _unit.SetLookDirection(CalculateLookDirection());
        _unit.SetMovementDirection(CalculateMovementDirection());

        if (_cameraTransform != null)
            _unit.SetSurfaceInput(_input.GetMove(), _cameraTransform.right, _cameraTransform.up, _cameraTransform.forward);

        bool carried = _carry != null && _carry.HasBow;
        bool held = (_isPull || _pullPressed) && _unit.IsClimbing == false;
        _pullPressed = false;
        _unit.SetBowCarried(carried);
        _unit.SetPullHeld(carried && held);
        _unit.Tick();
        _cursor.SetShown(carried && _unit.IsAiming);
        _presentation.Present(_carry, _unit, _isPull);
        _cursor.Tick();
        FaceShot();
    }

    private void LateUpdate()
    {
        if (_presentation.CommitAim == false || _cameraMain == null || _carry == null || _carry.Bow == null)
            return;

        if (_carry.Bow.ShootPoint == null)
            return;

        Vector3 end = PlayerCrosshairAim.Target(
            _cameraMain,
            _cursor.ScreenPosition,
            _unit.Transform);
        AimLine line = new AimLine(_carry.Bow.ShootPoint.position, end);
        _presentation.Aim(_carry, _unit, line);

        Vector3 facing = _cameraMain.transform.forward;
        facing.y = 0f;
        _unit.SetAimFacing(facing);
    }

    private void FaceShot()
    {
        if (_unit.IsHanging == false || _unit.IsAiming == false)
            return;

        if (_cameraMain == null || _carry == null || _carry.Bow == null || _carry.Bow.ShootPoint == null)
            return;

        Vector3 end = PlayerCrosshairAim.Target(_cameraMain, _cursor.ScreenPosition, _unit.Transform);
        _unit.SetShotFacing(end - _carry.Bow.ShootPoint.position);
    }
}
