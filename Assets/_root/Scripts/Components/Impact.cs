using UnityEngine;

namespace Components
{
    public class Impact : UnitComponent, ITickable
    {
        private const int HIT_CAPACITY = 8;
        private const float MIN_SEGMENT = 0.0001f;

        private readonly IFlightSegment _segment;
        private readonly IImpactLookup _lookup;
        private readonly Transform _ignored;
        private readonly float _radius;
        private readonly LayerMask _mask;
        private readonly RaycastHit[] _hits = new RaycastHit[HIT_CAPACITY];

        private IImpactSink _sink;
        private Vector3 _point;
        private Vector3 _impulse;
        private bool _latched;

        public Impact(IFlightSegment segment, IImpactLookup lookup, Transform ignored, float radius, LayerMask mask)
        {
            _segment = segment;
            _lookup = lookup;
            _ignored = ignored;
            _radius = radius;
            _mask = mask;
        }

        public bool IsLatched => _latched;

        public void Tick(float dt)
        {
            if (relativeTimeflow < 0)
            {
                Revert();
                return;
            }

            if (_latched)
                return;

            TryLatch();
        }

        private void Revert()
        {
            if (_latched == false)
                return;

            if (_sink != null)
                _sink.Revert(_point, _impulse);

            _sink = null;
            _latched = false;
        }

        private void TryLatch()
        {
            Vector3 previous = _segment.Previous;
            Vector3 delta = _segment.Position - previous;
            float distance = delta.magnitude;

            if (distance <= MIN_SEGMENT)
                return;

            Vector3 direction = delta / distance;
            int count = Physics.SphereCastNonAlloc(
                previous,
                _radius,
                direction,
                _hits,
                distance,
                _mask,
                QueryTriggerInteraction.Ignore);

            float nearest = distance;
            bool found = false;
            Vector3 point = Vector3.zero;
            Collider collider = null;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];

                if (hit.collider == null || IsIgnored(hit.collider))
                    continue;

                if (hit.distance > nearest)
                    continue;

                nearest = hit.distance;
                point = hit.point;
                collider = hit.collider;
                found = true;
            }

            if (found == false)
                return;

            _latched = true;
            _point = point;
            _impulse = direction;

            if (_lookup == null)
                return;

            if (_lookup.TryLookup(collider, out IImpactSink sink) == false)
                return;

            _sink = sink;
            _sink.Apply(_point, _impulse);
        }

        private bool IsIgnored(Collider collider)
        {
            if (_ignored == null)
                return false;

            return collider.transform.IsChildOf(_ignored);
        }
    }
}
