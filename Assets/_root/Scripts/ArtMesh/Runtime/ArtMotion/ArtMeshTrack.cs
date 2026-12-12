using System;
using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>Одна часть клипа. Время ключей — доля цикла, 0…1.</summary>
    [Serializable]
    public sealed class ArtMeshTrack
    {
        public string Path;
        public ArtMeshTrackKind Kind;
        public List<ArtMeshKey> Keys = new List<ArtMeshKey>();
    }

    /// <summary>Один снимок добавки.</summary>
    [Serializable]
    public struct ArtMeshKey
    {
        public float Time;
        public ArtMeshPose Pose;
    }
}
