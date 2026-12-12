using UnityEngine;

namespace _root.Scripts
{
    public sealed class BowPresentation
    {
        private bool _commitAim;

        public bool CommitAim => _commitAim;

        public void Present(BackCarry carry, Zhmyh unit, bool pulling)
        {
            bool carried = carry != null && carry.HasBow;

            if (carried == false)
            {
                _commitAim = false;
                return;
            }

            if (unit.IsGripping)
            {
                carry.Hold();

                if (unit.IsAiming)
                {
                    _commitAim = true;
                    carry.Bow.Pull(true);
                    return;
                }

                if (_commitAim == false)
                    carry.SetAim(Vector3.zero, false);

                if (pulling)
                    carry.Bow.StopPull();
                else
                    carry.Bow.Pull(false);

                return;
            }

            _commitAim = false;
            carry.Stow();
            carry.Bow.Pull(false);
        }

        public void Aim(BackCarry carry, Zhmyh unit, AimLine line)
        {
            carry.Bow.SetAim(line);
            carry.SetAim(line.End, unit.IsAiming);

            if (unit.IsAiming == false)
                _commitAim = false;
        }
    }
}
