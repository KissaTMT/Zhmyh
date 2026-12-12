using Components;
using UnityEngine;

namespace _root.Scripts.Combat
{
    public sealed class SolidImpactSink : IImpactSink
    {
        private readonly SolidImpactBurst _burst;

        public SolidImpactSink(SolidImpactBurst burst)
        {
            _burst = burst;
        }

        public void Apply(Vector3 point, Vector3 impulse)
        {
            if (_burst == null)
                return;

            _burst.Emit(point, impulse);
        }

        public void Revert(Vector3 point, Vector3 impulse)
        {
        }
    }
}
