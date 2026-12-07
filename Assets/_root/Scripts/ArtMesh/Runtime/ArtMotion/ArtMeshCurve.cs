using System;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>Одна кривая клипа. Время ключей — доля цикла.</summary>
    [Serializable]
    public sealed class ArtMeshCurve
    {
        public ArtMeshChannel Channel;
        public AnimationCurve Curve = new AnimationCurve();
    }
}
