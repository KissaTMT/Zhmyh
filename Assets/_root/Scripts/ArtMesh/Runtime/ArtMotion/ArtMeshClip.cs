using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Цикл позы. Длительность в секундах, кривые размечены на 0…1.
    /// ArmHang опускает руки из боковой позы вниз вдоль тела, в градусах.
    /// </summary>
    [CreateAssetMenu(menuName = "ArtMesh/Clip", fileName = "Clip")]
    public sealed class ArtMeshClip : ScriptableObject
    {
        public float Duration = 1f;
        public float PlaybackSpeed = 1f;
        public bool Loop = true;
        public float ArmHang;
        public List<ArtMeshCurve> Curves = new List<ArtMeshCurve>();

        public float Evaluate(ArtMeshChannel channel, float time)
        {
            if (Curves == null)
                return 0f;

            for (int i = 0; i < Curves.Count; i++)
            {
                ArtMeshCurve curve = Curves[i];

                if (curve == null || curve.Channel != channel || curve.Curve == null)
                    continue;

                return curve.Curve.Evaluate(time);
            }

            return 0f;
        }
    }
}
