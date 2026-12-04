using System;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Передаёт смешанные дельты вершин и UV палитры в один материал. Второй проход обводки не создаёт.
    /// </summary>
    public sealed class ArtFormsRenderBinder : IDisposable
    {
        private static readonly int _idPalette = Shader.PropertyToID("_PaletteUv");
        private static readonly int _idScale = Shader.PropertyToID("_Scale");
        private static readonly int _idOffset = Shader.PropertyToID("_Offset");
        private static readonly int _idVertTex = Shader.PropertyToID("_VertTex");
        private static readonly int _idVertW = Shader.PropertyToID("_VertTexW");
        private static readonly int _idUseVert = Shader.PropertyToID("_UseVertEdit");

        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private readonly ArtFormsOutline _outline = new ArtFormsOutline();
        private Vector4[] _vertBuf;
        private Texture2D _vertexTex;

        public void BindMaterials(MeshRenderer renderer, Mesh mesh, Material fill)
        {
            if (renderer == null || mesh == null || fill == null)
                return;

            renderer.sharedMaterials = new Material[] { fill };
        }

        public void Apply(MeshRenderer renderer, ArtFormsAsset asset, ArtFormsState state, Mesh mesh, Vector3[] editorLattice)
        {
            renderer.GetPropertyBlock(_mpb);
            _mpb.SetVector(_idPalette, new Vector4(asset.PaletteUv.x, asset.PaletteUv.y, 0f, 0f));
            _mpb.SetVector(_idScale, state.Scale);
            _mpb.SetVector(_idOffset, state.Offset);

            int vertexCount = state.VertexDelta.Length;
            bool hasEditorLattice = editorLattice != null && editorLattice.Length == vertexCount;
            bool useVertices = (state.HasVertexDelta || hasEditorLattice) && vertexCount > 0;

            if (useVertices)
            {
                if (_vertexTex == null || _vertexTex.width != vertexCount)
                {
                    DestroySafe(_vertexTex);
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

                    if (hasEditorLattice)
                        value += editorLattice[i];

                    _vertBuf[i] = new Vector4(value.x, value.y, value.z, 0f);
                }

                _vertexTex.SetPixelData(_vertBuf, 0);
                _vertexTex.Apply(false);
                _mpb.SetTexture(_idVertTex, _vertexTex);
                _mpb.SetFloat(_idVertW, vertexCount);
            }

            _mpb.SetFloat(_idUseVert, useVertices ? 1f : 0f);
            _outline.Upload(mesh, _mpb, asset.VertexOutlined);
            renderer.SetPropertyBlock(_mpb);
        }

        public void Dispose()
        {
            DestroySafe(_vertexTex);
            _vertexTex = null;
            _outline.Dispose();
        }

        private static void DestroySafe(UnityEngine.Object target)
        {
            if (target == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(target);
            else
                UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
