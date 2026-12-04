using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Вид арт-меша: направление камеры, трансформ вида и дельты вершин.
    /// Направление — полная сфера: yaw 0…360 (0 = камера на +Z детали, 90 = на +X, 180 = сзади, 270 = на −X).
    /// Каждый вид настраивается вручную: левой и правой стороны как отдельных понятий нет.
    /// Смещения трёхмерные: Z = глубина (+Z смотрит в сторону «переда» детали).
    /// </summary>
    [Serializable]
    public sealed class ArtFormsView
    {
        [FormerlySerializedAs("name")] public string Name = "view";
        [FormerlySerializedAs("yaw")] [Range(0, MAX_YAW_DEGREES)] public float Yaw;
        [FormerlySerializedAs("pitch")] [Range(MIN_PITCH_DEGREES, MAX_PITCH_DEGREES)] public float Pitch; // > 0: камера выше
        [FormerlySerializedAs("scale")] public Vector3 Scale = Vector3.one; // как Scale в GameObject
        [FormerlySerializedAs("offset")] public Vector3 Offset = Vector3.zero; // как Position; offset.z = глубина вида
        [HideInInspector] [FormerlySerializedAs("latticeDelta")] public Vector3[] LatticeDelta; // решётка вида; смешивается и добавляется к правкам вершин
        [HideInInspector] [FormerlySerializedAs("vertexDelta")] public Vector3[] VertexDelta; // смещение вершины относительно базы, null = нет

        [SerializeField] private bool _disabled; // нет в старых ассетах: false = вид включён

        private const int MAX_YAW_DEGREES = 360;
        private const int MIN_PITCH_DEGREES = -90;
        private const int MAX_PITCH_DEGREES = 90;

        public bool IsEnabled
        {
            get => _disabled == false;
            set => _disabled = value == false;
        }

        public Vector3 Direction() => ArtFormsViewDirection.FromAngles(Yaw, Pitch);

        public ArtFormsView Clone()
        {
            ArtFormsView clone = (ArtFormsView)MemberwiseClone();
            clone.LatticeDelta = LatticeDelta != null ? (Vector3[])LatticeDelta.Clone() : null;
            clone.VertexDelta = VertexDelta != null ? (Vector3[])VertexDelta.Clone() : null;
            return clone;
        }
    }
}
