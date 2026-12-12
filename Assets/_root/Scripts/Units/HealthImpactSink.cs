using Components;
using UnityEngine;

public sealed class HealthImpactSink : IImpactSink
{
    private readonly Health _health;
    private bool _applied;

    public HealthImpactSink(Health health)
    {
        _health = health;
    }

    public void Apply(Vector3 point, Vector3 impulse)
    {
        float before = _health.Current.Value;
        _health.Decrement();
        _applied = _health.Current.Value < before;
    }

    public void Revert(Vector3 point, Vector3 impulse)
    {
        if (_applied == false)
            return;

        _health.Increment();
        _applied = false;
    }
}
