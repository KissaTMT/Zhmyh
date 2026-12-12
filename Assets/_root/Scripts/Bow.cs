using _root.Scripts;
using Components;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(150)]
public class Bow : MonoBehaviour
{
    private const float DRAW_RATE = 2f;
    private const float BEND_DEGREES = 32f;
    private const float RELEASE_TENSION = 0.25f;
    private const float LAUNCH_SPEED = 128f;
    private const float CAST_RADIUS = 0.05f;
    private const float AIM_EPSILON_SQR = 0.0001f;
    private const float MAX_FLIGHT_TIME = 4f;
    private const float KICK_DEGREES = 8f;
    private const float KICK_RESPONSE = 16f;
    private const float KICK_EPSILON = 0.15f;

    private static readonly Vector3 DEFAULT_GRAVITY = new Vector3(0f, -9.81f, 0f);

    [SerializeField] private Arrow _arrow;
    [SerializeField] private Transform _shootPoint;
    [SerializeField] private Transform[] _topParts;
    [SerializeField] private Transform[] _bottomParts;
    [SerializeField] private Vector3 _gravity = DEFAULT_GRAVITY;
    [SerializeField] private float _speed = LAUNCH_SPEED;
    [SerializeField] private float _castRadius = CAST_RADIUS;
    [SerializeField] private LayerMask _layerMask;
    [SerializeField] private Shader _shotShader;

    private readonly List<ArrowFlight> _flights = new List<ArrowFlight>();

    private Tension _tension;
    private BowShotFlash _flash;
    private Vector3[] _topRest;
    private Vector3[] _bottomRest;
    private AimLine _aimLine;
    private IImpactLookup _impacts;
    private Transform _ignored;
    private float _bank;
    private float _kick;
    private Timeflow _timeflow;
    private bool _pulling;
    private bool _release;
    private bool _hasAim;

    public Transform ShootPoint => _shootPoint;

    public float Draw => _tension == null ? 0f : _tension.Current;

    public bool IsReturning => Forward == false && _flights.Count > 0;

    private bool Forward => _timeflow == null || _timeflow.Absolute > 0;

    public void Bind(Timeflow timeflow)
    {
        _timeflow = timeflow;
    }

    public void Pull(bool pulling)
    {
        if (Forward && _pulling && pulling == false)
            _release = true;

        if (pulling)
            _kick = 0f;

        _pulling = pulling;
    }

    public void StopPull()
    {
        _pulling = false;
        _release = false;
        _kick = 0f;
    }

    public void SetAim(AimLine line)
    {
        _aimLine = line;
        _hasAim = true;
    }

    public void SetImpacts(IImpactLookup lookup)
    {
        _impacts = lookup;
    }

    public void SetIgnored(Transform root)
    {
        _ignored = root;
    }

    public void Return(float draw)
    {
        if (Forward || _tension == null || _tension.Step > 0 || _flights.Count > 0)
            return;

        if (draw <= RELEASE_TENSION || _hasAim == false || _arrow == null)
            return;

        Vector3 toAim = _aimLine.End - _aimLine.Start;

        if (toAim.sqrMagnitude <= AIM_EPSILON_SQR)
            return;

        float clamped = Mathf.Clamp01(draw);
        int spentStep = StepFor(clamped);
        Vector3 velocity = toAim.normalized * (_speed * clamped);
        int endStep = SolveReturnStep(_aimLine.Start, velocity);

        if (endStep <= 0)
            return;

        Ballistic flight = new Ballistic();
        flight.Launch(_aimLine.Start, velocity, _gravity);
        flight.RestoreStep(endStep);

        Impact hit = new Impact(flight, _impacts, _ignored, _castRadius, _layerMask);
        TickOrder order = new TickOrder(_timeflow, flight, hit);
        Arrow arrow = Instantiate(_arrow, flight.Position, Quaternion.identity);
        arrow.Show(flight.Position, flight.Velocity);

        ArrowFlight shot = new ArrowFlight(flight, hit, order, arrow, spentStep, _timeflow);
        _flights.Add(shot);
    }

    public void Tick(float frameTime)
    {
        if (_tension == null)
            return;

        if (Forward == false)
        {
            _release = false;
            _kick = 0f;

            if (_flash != null)
                _flash.Stop();
        }

        if (frameTime < 0f)
            frameTime = -frameTime;

        _bank += frameTime;

        while (_bank >= FixedStep.QUANTUM)
        {
            _bank -= FixedStep.QUANTUM;
            Step();
        }

        ApplyLimbs();
        DecayKick(frameTime);

        if (_flash != null && Forward)
            _flash.Tick(frameTime);
    }

    private void Awake()
    {
        if (_layerMask.value == 0)
            _layerMask = LayerMask.GetMask("Default", "Hitbox", "Ground", "Climb");

        CaptureRest();
        _tension = new Tension(DRAW_RATE);
        _flash = GetComponent<BowShotFlash>();

        if (_flash == null)
            _flash = gameObject.AddComponent<BowShotFlash>();

        _flash.Init(_shotShader);
        ApplyLimbs();
    }

    private void LateUpdate()
    {
        Tick(Time.deltaTime);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _flights.Count; i++)
            _flights[i].Dismiss();

        _flights.Clear();
    }

    private void Step()
    {
        if (_timeflow != null)
            _tension.SetTimeflow(_timeflow.Absolute);

        if (Forward)
        {
            if (_release)
            {
                _release = false;
                TryLaunch();
            }
            else if (_pulling)
            {
                _tension.Tick(FixedStep.QUANTUM);
            }

            TickFlights();
        }
        else
        {
            TickFlights();

            if (_pulling)
                _tension.Tick(FixedStep.QUANTUM);
        }
    }

    private void TryLaunch()
    {
        if (_tension.Current <= RELEASE_TENSION)
        {
            _tension.SetStep(0);
            return;
        }

        if (_hasAim == false || _arrow == null)
            return;

        Vector3 toAim = _aimLine.End - _aimLine.Start;

        if (toAim.sqrMagnitude <= AIM_EPSILON_SQR)
            return;

        int spentStep = _tension.Step;
        float draw = _tension.Current;
        Vector3 direction = toAim.normalized;
        Vector3 velocity = direction * (_speed * draw);
        _tension.SetStep(0);
        _kick = KICK_DEGREES * draw;

        Ballistic flight = new Ballistic();
        flight.Launch(_aimLine.Start, velocity, _gravity);

        Impact hit = new Impact(flight, _impacts, _ignored, _castRadius, _layerMask);
        TickOrder order = new TickOrder(_timeflow, flight, hit);
        Arrow arrow = Instantiate(_arrow, _aimLine.Start, Quaternion.identity);
        arrow.Show(_aimLine.Start, velocity);

        _flights.Add(new ArrowFlight(flight, hit, order, arrow, spentStep, _timeflow));

        if (_flash != null)
            _flash.Play(_aimLine.Start, direction, draw);
    }

    private int SolveReturnStep(Vector3 origin, Vector3 velocity)
    {
        Ballistic scratch = new Ballistic();
        scratch.SetTimeflow(1);
        scratch.Launch(origin, velocity, _gravity);

        Impact scratchHit = new Impact(scratch, null, _ignored, _castRadius, _layerMask);
        scratchHit.SetTimeflow(1);

        int cap = Mathf.CeilToInt(MAX_FLIGHT_TIME / FixedStep.QUANTUM);

        if (cap < 1)
            cap = 1;

        int guard = 0;

        while (scratch.Step < cap && guard < cap)
        {
            guard++;
            int stepBefore = scratch.Step;
            scratch.Tick(FixedStep.QUANTUM);
            scratchHit.Tick(FixedStep.QUANTUM);

            if (scratchHit.IsLatched == false)
                continue;

            scratch.RestoreStep(stepBefore);
            break;
        }

        return scratch.Step;
    }

    private int StepFor(float draw)
    {
        float span = DRAW_RATE * FixedStep.QUANTUM;

        if (span <= 0f)
            return 0;

        int step = Mathf.CeilToInt(draw / span);

        if (step < 0)
            return 0;

        return step;
    }

    private void TickFlights()
    {
        for (int i = _flights.Count - 1; i >= 0; i--)
        {
            ArrowFlight flight = _flights[i];
            flight.Tick(FixedStep.QUANTUM);

            if (flight.HasReturned == false)
                continue;

            _tension.SetStep(flight.SpentStep);
            flight.Dismiss();
            _flights.RemoveAt(i);
        }
    }

    private void CaptureRest()
    {
        _topRest = RestOf(_topParts);
        _bottomRest = RestOf(_bottomParts);
    }

    private void ApplyLimbs()
    {
        if (_topParts == null || _bottomParts == null || _topRest == null || _bottomRest == null)
            return;

        int count = _topParts.Length;

        if (_bottomParts.Length < count)
            count = _bottomParts.Length;

        float tension = _tension.Current;
        float kick = _kick;

        for (int i = 0; i < count; i++)
        {
            Bend(_topParts[i], _topRest[i], _topRest[i].z + BEND_DEGREES * tension - kick);
            Bend(_bottomParts[i], _bottomRest[i], _bottomRest[i].z - BEND_DEGREES * tension + kick);
        }
    }

    private void DecayKick(float frameTime)
    {
        if (_kick == 0f)
            return;

        _kick *= Mathf.Exp(-KICK_RESPONSE * frameTime);

        if (_kick > KICK_EPSILON)
            return;

        _kick = 0f;
    }

    private static Vector3[] RestOf(Transform[] parts)
    {
        if (parts == null)
            return new Vector3[0];

        Vector3[] rest = new Vector3[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null)
                continue;

            rest[i] = parts[i].localEulerAngles;
        }

        return rest;
    }

    private static void Bend(Transform part, Vector3 rest, float eulerZ)
    {
        if (part == null)
            return;

        part.localRotation = Quaternion.Euler(rest.x, rest.y, eulerZ);
    }
}
