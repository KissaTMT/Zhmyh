using System;
using System.Collections.Generic;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>Смещения одной части в одном виде. Пустые массивы — без правок. Решётку читает только редактор.</summary>
    [Serializable]
    public sealed class ArtDetailPartDelta
    {
        [FormerlySerializedAs("vertices")]
        public Vector3[] Vertices;

        [HideInInspector]
        public Vector3[] Lattice;
    }

    /// <summary>
    /// Вид детали: направление, поза и правки вершин сетки по частям.
    /// Позиция хранится относительно точки привязки.
    /// </summary>
    [Serializable]
    public sealed class ArtDetailView
    {
        public const float YAW_MAX = 360f;
        public const float PITCH_MIN = -90f;
        public const float PITCH_MAX = 90f;

        [FormerlySerializedAs("name")]
        public string Name = "view";

        [Range(0, YAW_MAX)]
        [FormerlySerializedAs("yaw")]
        public float Yaw;

        [Range(PITCH_MIN, PITCH_MAX)]
        [FormerlySerializedAs("pitch")]
        public float Pitch;

        [FormerlySerializedAs("position")]
        public Vector3 Position = Vector3.zero;

        [FormerlySerializedAs("euler")]
        public Vector3 Euler = Vector3.zero;

        [FormerlySerializedAs("scale")]
        public Vector3 Scale = Vector3.one;

        [HideInInspector]
        [FormerlySerializedAs("partDeltas")]
        public List<ArtDetailPartDelta> PartDeltas = new List<ArtDetailPartDelta>();

        [HideInInspector]
        [FormerlySerializedAs("latticeDelta")]
        public Vector3[] LatticeDelta;

        [HideInInspector]
        [FormerlySerializedAs("vertexDelta")]
        public Vector3[] VertexDelta;

        public Vector3 Direction()
        {
            return ArtFormsViewDirection.FromAngles(Yaw, Pitch);
        }

        public ArtDetailPose ToPose()
        {
            return new ArtDetailPose(Position, Quaternion.Euler(Euler), Scale);
        }

        public void Set(Vector3 position, Vector3 euler, Vector3 scale)
        {
            Position = position;
            Euler = euler;
            Scale = scale;
        }
    }
}
