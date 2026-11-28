using System;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Описание раскладки вершин радиального меша (записывается при построении). Нужно инструментам, чтобы понимать,
    /// где центр, кольца и лучи: вершина 0 = центр, дальше rings колец по rays вершин.
    /// </summary>
    [Serializable]
    public sealed class ArtFormsTopology
    {
        [FormerlySerializedAs("rays")] public int Rays;
        [FormerlySerializedAs("rings")] public int Rings;
        [FormerlySerializedAs("ringBias")] public float RingBias = 1f; // кольца лежат на радиусах (r / rings)^ringBias

        public bool IsRadialFor(int vertexCount) => Rays > 0 && Rings > 0 && vertexCount == 1 + Rays * Rings;
    }
}
