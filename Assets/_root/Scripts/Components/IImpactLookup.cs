using UnityEngine;

namespace Components
{
    public interface IImpactLookup
    {
        bool TryLookup(Collider collider, out IImpactSink sink);
    }
}
