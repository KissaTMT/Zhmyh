using Components;
using UnityEngine;

public sealed class UnitImpactLookup : IImpactLookup
{
    public bool TryLookup(Collider collider, out IImpactSink sink)
    {
        sink = null;

        if (collider == null)
            return false;

        Unit unit = collider.GetComponentInParent<Unit>();

        if (unit == null || unit.Health == null)
            return false;

        sink = new HealthImpactSink(unit.Health);
        return true;
    }
}
