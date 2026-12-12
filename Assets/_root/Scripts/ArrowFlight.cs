using Components;
using UnityEngine;

public class ArrowFlight
{
    private readonly Ballistic _flight;
    private readonly Impact _hit;
    private readonly TickOrder _order;
    private readonly Arrow _arrow;
    private readonly int _spentStep;
    private readonly Timeflow _timeflow;

    public ArrowFlight(Ballistic flight, Impact hit, TickOrder order, Arrow arrow, int spentStep, Timeflow timeflow)
    {
        _flight = flight;
        _hit = hit;
        _order = order;
        _arrow = arrow;
        _spentStep = spentStep;
        _timeflow = timeflow;
    }

    public int SpentStep => _spentStep;

    public bool HasReturned => Forward == false && _flight.Step == 0;

    private bool Forward => _timeflow == null || _timeflow.Absolute > 0;

    public void Tick(float quantum)
    {
        if (Forward && _hit.IsLatched)
            return;

        int stepBefore = _flight.Step;
        _order.Tick(quantum);

        if (Forward && _hit.IsLatched)
            _flight.RestoreStep(stepBefore);

        if (_arrow == null)
            return;

        _arrow.Show(_flight.Position, _flight.Velocity);
    }

    public void Dismiss()
    {
        if (_arrow == null)
            return;

        Object.Destroy(_arrow.gameObject);
    }
}
