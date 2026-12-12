using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>Текстура дельт для предпросмотра вне Play. В плеерный кадр не ставится.</summary>
    public sealed class ArtFormsVertexEdit : IFormVertexEdit
    {
        private const int HASH_PRIME = 31;

        private static readonly int _idVertTex = Shader.PropertyToID("_VertTex");
        private static readonly int _idVertW = Shader.PropertyToID("_VertTexW");

        private Vector4[] _vertBuf;
        private Texture2D _vertexTex;

        public int Stamp(ArtFormsState state, Vector3[] lattice, bool hasLattice)
        {
            int vertexCount = state.VertexDelta.Length;

            if (_vertexTex == null || _vertexTex.width != vertexCount)
            {
                Destroy();
                _vertexTex = new Texture2D(vertexCount, 1, TextureFormat.RGBAFloat, false, true)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _vertBuf = new Vector4[vertexCount];
            }

            for (int i = 0; i < vertexCount; i++)
            {
                Vector3 value = state.VertexDelta[i];

                if (hasLattice)
                    value += lattice[i];

                _vertBuf[i] = new Vector4(value.x, value.y, value.z, 0f);
            }

            return Hash(_vertBuf, vertexCount);
        }

        public void Apply(MaterialPropertyBlock block, int vertexCount)
        {
            if (_vertexTex == null || block == null)
                return;

            _vertexTex.SetPixelData(_vertBuf, 0);
            _vertexTex.Apply(false);
            block.SetTexture(_idVertTex, _vertexTex);
            block.SetFloat(_idVertW, vertexCount);
        }

        public void Dispose()
        {
            Destroy();
        }

        private void Destroy()
        {
            if (_vertexTex == null)
                return;

            Object.DestroyImmediate(_vertexTex);
            _vertexTex = null;
        }

        private static int Hash(Vector4[] values, int count)
        {
            unchecked
            {
                int hash = count;

                for (int i = 0; i < count; i++)
                {
                    hash = hash * HASH_PRIME + values[i].x.GetHashCode();
                    hash = hash * HASH_PRIME + values[i].y.GetHashCode();
                    hash = hash * HASH_PRIME + values[i].z.GetHashCode();
                }

                return hash;
            }
        }
    }

    public sealed class ArtFormsVertexEditFactory : IFormVertexEditFactory
    {
        public IFormVertexEdit Create()
        {
            return new ArtFormsVertexEdit();
        }
    }

    [InitializeOnLoad]
    public static class ArtFormsVertexEditInstaller
    {
        static ArtFormsVertexEditInstaller()
        {
            FormVertexEdits.Factory = new ArtFormsVertexEditFactory();
        }
    }
}
