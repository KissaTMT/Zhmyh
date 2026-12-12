namespace Components
{
    public class TickOrder
    {
        private readonly Timeflow _timeflow;
        private readonly UnitComponent[] _forward;
        private readonly UnitComponent[] _backward;
        private UnitComponent[] _current;

        public TickOrder(Timeflow timeflow, params UnitComponent[] pieces)
        {
            _timeflow = timeflow;
            _forward = pieces;
            _backward = new UnitComponent[pieces.Length];

            for (int i = 0; i < pieces.Length; i++)
                _backward[i] = pieces[pieces.Length - 1 - i];

            _current = _forward;
        }

        public void Tick(float dt)
        {
            ApplyClock();

            for (int i = 0; i < _current.Length; i++)
            {
                UnitComponent piece = _current[i];

                if (piece.Enabled == false)
                    continue;

                ITickable tickable = piece as ITickable;

                if (tickable == null)
                    continue;

                tickable.Tick(dt);
            }
        }

        private void ApplyClock()
        {
            if (_timeflow == null)
                return;

            for (int i = 0; i < _forward.Length; i++)
                _forward[i].SetTimeflow(_timeflow.Absolute);

            if (_timeflow.Absolute < 0)
                _current = _backward;
            else
                _current = _forward;
        }
    }
}
