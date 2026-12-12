using UnityEngine;

namespace Components
{
    public class Ballistic : UnitComponent, ITickable, IFlightSegment
    {
        private Vector3 _origin;
        private Vector3 _launchVelocity;
        private Vector3 _gravity;
        private Vector3 _previous;
        private Vector3 _position;
        private int _step;

        public int Step => _step;
        public Vector3 Previous => _previous;
        public Vector3 Position => _position;
        public Vector3 Velocity => _launchVelocity + _gravity * (_step * FixedStep.QUANTUM);

        public void Launch(Vector3 origin, Vector3 velocity, Vector3 gravity)
        {
            _origin = origin;
            _launchVelocity = velocity;
            _gravity = gravity;
            _step = 0;
            _previous = origin;
            _position = origin;
        }

        public void RestoreStep(int step)
        {
            _step = step < 0 ? 0 : step;
            _position = Evaluate(_step);
            _previous = _position;
        }

        public void Tick(float dt)
        {
            _previous = _position;
            _step += relativeTimeflow;

            if (_step < 0)
                _step = 0;

            _position = Evaluate(_step);
        }

        private Vector3 Evaluate(int step)
        {
            if (step == 0)
                return _origin;

            float time = step * FixedStep.QUANTUM;
            return _origin + _launchVelocity * time + _gravity * (0.5f * time * time);
        }
    }
}
