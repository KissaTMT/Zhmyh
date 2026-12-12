using UnityEngine;

namespace Components
{
    public class Tension : UnitComponent, ITickable
    {
        private readonly float _rate;

        private int _step;
        private float _current;

        public Tension(float rate)
        {
            _rate = rate;
        }

        public int Step => _step;
        public float Current => _current;

        public void SetStep(int step)
        {
            _step = step < 0 ? 0 : step;
            _current = Evaluate(_step);
        }

        public void Tick(float dt)
        {
            _step += relativeTimeflow;

            if (_step < 0)
                _step = 0;

            _current = Evaluate(_step);
        }

        private float Evaluate(int step)
        {
            float time = step * FixedStep.QUANTUM;
            return Mathf.Clamp01(_rate * time);
        }
    }
}
