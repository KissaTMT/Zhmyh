using Components;
using UnityEngine;

namespace _root.Scripts.Combat
{
    public sealed class BloodImpactSink : IImpactSink
    {
        private const int STAIN_CAPACITY = 36;

        private readonly BloodSpray _spray;
        private readonly Collider _collider;
        private readonly int[] _stains = new int[STAIN_CAPACITY];
        private int _count;

        public BloodImpactSink(BloodSpray spray, Collider collider)
        {
            _spray = spray;
            _collider = collider;
        }

        public void Apply(Vector3 point, Vector3 impulse)
        {
            if (_spray == null)
                return;

            _count = _spray.Spray(point, impulse, _collider, _stains);
        }

        public void Revert(Vector3 point, Vector3 impulse)
        {
            if (_spray == null)
                return;

            for (int i = 0; i < _count; i++)
                _spray.Release(_stains[i]);

            _count = 0;
        }
    }
}
