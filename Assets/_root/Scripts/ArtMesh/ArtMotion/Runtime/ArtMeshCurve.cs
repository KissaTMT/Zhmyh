using System;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtMotion.Runtime
{
    /// <summary>Одна кривая клипа. Время ключей — доля цикла.</summary>
    [Serializable]
    public sealed class ArtMeshCurve
    {
        public ArtMeshChannel Channel;
        public AnimationCurve Curve = new AnimationCurve();
    }
}
