using Components;
using UnityEngine;

namespace _root.Scripts.Combat
{
    public sealed class DamageBloodLookup : IImpactLookup
    {
        private readonly UnitImpactLookup _units = new UnitImpactLookup();
        private readonly BloodSpray _spray;
        private readonly SolidImpactBurst _solid;

        public DamageBloodLookup(BloodSpray spray, SolidImpactBurst solid)
        {
            _spray = spray;
            _solid = solid;
        }

        public bool TryLookup(Collider collider, out IImpactSink sink)
        {
            sink = null;

            if (collider == null)
                return false;

            if (_units.TryLookup(collider, out IImpactSink health))
            {
                sink = new Pair(health, new BloodImpactSink(_spray, collider));
                return true;
            }

            sink = new SolidImpactSink(_solid);
            return true;
        }

        private sealed class Pair : IImpactSink
        {
            private readonly IImpactSink _health;
            private readonly IImpactSink _blood;

            public Pair(IImpactSink health, IImpactSink blood)
            {
                _health = health;
                _blood = blood;
            }

            public void Apply(Vector3 point, Vector3 impulse)
            {
                _health.Apply(point, impulse);
                _blood.Apply(point, impulse);
            }

            public void Revert(Vector3 point, Vector3 impulse)
            {
                _blood.Revert(point, impulse);
                _health.Revert(point, impulse);
            }
        }
    }
}
