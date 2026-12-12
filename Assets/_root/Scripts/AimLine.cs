using UnityEngine;

namespace _root.Scripts
{
    public readonly struct AimLine
    {
        public AimLine(Vector3 start, Vector3 end)
        {
            Start = start;
            End = end;
        }

        public Vector3 Start { get; }

        public Vector3 End { get; }
    }
}
