using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Держит принятое направление камеры на каждое view space.
    /// Сдвиг меньше порога не меняет вектор, который уходит в смесь видов.
    /// </summary>
    public sealed class ArtDirectionHold
    {
        public const float HOLD_DEGREES = 1.5f;

        private const int SAMPLE_GROWTH = 2;
        private const float MIN_DIRECTION_SQR = 1e-12f;

        private static readonly float _thresholdSqr = 2f - 2f * Mathf.Cos(HOLD_DEGREES * Mathf.Deg2Rad);

        private Sample[] _samples = new Sample[0];
        private int _count;

        public void Reset()
        {
            _count = 0;
        }

        public Vector3 Filter(int spaceId, Vector3 direction)
        {
            Vector3 unit = Unit(direction);

            for (int i = 0; i < _count; i++)
            {
                if (_samples[i].SpaceId != spaceId)
                    continue;

                Sample sample = _samples[i];

                if ((sample.Direction - unit).sqrMagnitude < _thresholdSqr)
                    return sample.Direction;

                sample.Direction = unit;
                _samples[i] = sample;
                return unit;
            }

            Add(spaceId, unit);
            return unit;
        }

        private void Add(int spaceId, Vector3 direction)
        {
            if (_count == _samples.Length)
            {
                int next = _samples.Length == 0 ? SAMPLE_GROWTH : _samples.Length * SAMPLE_GROWTH;
                Sample[] grown = new Sample[next];

                for (int i = 0; i < _count; i++)
                    grown[i] = _samples[i];

                _samples = grown;
            }

            Sample sample = new Sample();
            sample.SpaceId = spaceId;
            sample.Direction = direction;
            _samples[_count] = sample;
            _count += 1;
        }

        private static Vector3 Unit(Vector3 direction)
        {
            if (direction.sqrMagnitude <= MIN_DIRECTION_SQR)
                return Vector3.forward;

            return direction.normalized;
        }

        private struct Sample
        {
            public int SpaceId;
            public Vector3 Direction;
        }
    }
}
