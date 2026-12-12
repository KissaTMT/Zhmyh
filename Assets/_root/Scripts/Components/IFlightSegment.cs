using UnityEngine;

namespace Components
{
    public interface IFlightSegment
    {
        Vector3 Previous { get; }
        Vector3 Position { get; }
    }
}
