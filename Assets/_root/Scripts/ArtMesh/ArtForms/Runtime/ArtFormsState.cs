using System;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>Текущее вычисленное состояние формы (результат смешивания видов). Только данные.</summary>
    public sealed class ArtFormsState
    {
        public Vector3 Scale = Vector3.one;
        public Vector3 Offset = Vector3.zero;
        public Vector3[] VertexDelta = new Vector3[0];
        public bool HasVertexDelta;

        public void Resize(int vertexCount)
        {
            if (VertexDelta.Length != vertexCount)
                VertexDelta = new Vector3[vertexCount];
        }

        public void Clear()
        {
            Scale = Vector3.one;
            Offset = Vector3.zero;
            HasVertexDelta = false;
            Array.Clear(VertexDelta, 0, VertexDelta.Length);
        }
    }
}
