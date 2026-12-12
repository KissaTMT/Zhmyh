using UnityEngine;

namespace Components
{
    public interface IImpactSink
    {
        void Apply(Vector3 point, Vector3 impulse);
        void Revert(Vector3 point, Vector3 impulse);
    }
}
