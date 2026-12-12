using System;
using UnityEngine;
using _root.Scripts.ArtMesh.Runtime;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>Текущее вычисленное состояние формы (результат смешивания видов). Только данные.</summary>
    public sealed class ArtFormsState
    {
        public const int MAX_KEYS = ArtMeshLimits.MAX_KEYS;

        public Vector3 Scale = Vector3.one;
        public Vector3 Offset = Vector3.zero;
        public Vector3[] VertexDelta = new Vector3[0];
        public bool HasVertexDelta;
        public bool UsesPackedKeys;
        public int KeyCount;
        public readonly int[] KeyIndex = new int[MAX_KEYS];
        public readonly float[] KeyWeight = new float[MAX_KEYS];

        public void Resize(int vertexCount)
        {
            Resize(vertexCount, true);
        }

        public void Resize(int vertexCount, bool writeVertices)
        {
            if (writeVertices == false)
            {
                if (VertexDelta.Length != 0)
                    VertexDelta = new Vector3[0];

                return;
            }

            if (VertexDelta.Length != vertexCount)
                VertexDelta = new Vector3[vertexCount];
        }

        public void Clear()
        {
            Scale = Vector3.one;
            Offset = Vector3.zero;
            HasVertexDelta = false;
            UsesPackedKeys = false;
            KeyCount = 0;

            if (VertexDelta.Length > 0)
                Array.Clear(VertexDelta, 0, VertexDelta.Length);

            Array.Clear(KeyIndex, 0, KeyIndex.Length);
            Array.Clear(KeyWeight, 0, KeyWeight.Length);
        }
    }
}
