using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Передаёт смесь ключей, scale и offset в материал. Дельты вершин в текстуру пишет только живая решётка редактора.
    /// </summary>
    public sealed class ArtFormsRenderBinder : IDisposable
    {
        private const int HASH_PRIME = 31;
        private const float FLAG_ON = 1f;
        private const float FLAG_OFF = 0f;

        private static readonly int _idPalette = Shader.PropertyToID("_PaletteUv");
        private static readonly int _idScale = Shader.PropertyToID("_Scale");
        private static readonly int _idOffset = Shader.PropertyToID("_Offset");
        private static readonly int _idVertW = Shader.PropertyToID("_VertTexW");
        private static readonly int _idUseVert = Shader.PropertyToID("_UseVertEdit");
        private static readonly int _idKeyTex = Shader.PropertyToID("_KeyTex");
        private static readonly int _idKeyH = Shader.PropertyToID("_KeyTexH");
        private static readonly int _idKeyIndex = Shader.PropertyToID("_KeyIndex");
        private static readonly int _idKeyWeight = Shader.PropertyToID("_KeyWeight");
        private static readonly int _idUseKeys = Shader.PropertyToID("_UseKeys");

        private const string VERT_EDIT_KEYWORD = "_USE_VERT_EDIT";

        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private IFormVertexEdit _vertexEdit;
        private Texture2D _keyTex;
        private Vector3 _scale;
        private Vector3 _offset;
        private Vector2 _palette;
        private int _keyStamp;
        private int _vertexStamp = int.MinValue;
        private bool _useKeys;
        private bool _ready;

        public void UseVertexEdit(IFormVertexEdit vertexEdit)
        {
            if (_vertexEdit != null)
                _vertexEdit.Dispose();

            _vertexEdit = vertexEdit;
            _ready = false;
        }

        public void BindMaterials(MeshRenderer renderer, Mesh mesh, Material fill)
        {
            if (renderer == null || mesh == null || fill == null)
                return;

            renderer.sharedMaterials = new Material[] { fill };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _ready = false;
        }

        public bool Apply(MeshRenderer renderer, ArtFormsAsset asset, ArtFormsState state, Mesh mesh, Vector3[] editorLattice)
        {
            if (renderer == null || asset == null || state == null)
                return false;

            bool useKeys = state.UsesPackedKeys && state.KeyCount > 0;
            Texture2D keyTexture = useKeys ? ArtFormsKeyAtlas.Get(asset) : null;

            if (keyTexture == null)
                useKeys = false;

            int vertexCount = asset.VertexCount;
            bool deltasReady = state.VertexDelta != null && state.VertexDelta.Length == vertexCount;
            bool hasEditorLattice = editorLattice != null && editorLattice.Length == vertexCount;
            bool editorDeltas = useKeys == false && _vertexEdit != null && deltasReady && (state.HasVertexDelta || hasEditorLattice) && vertexCount > 0;
            int vertexStamp = editorDeltas ? _vertexEdit.Stamp(state, editorLattice, hasEditorLattice) : 0;
            int keyStamp = HashKeys(state);

            if (Matches(asset, state, keyTexture, keyStamp, vertexStamp, useKeys))
                return false;

            if (editorDeltas)
                EnableVertEdit(renderer.sharedMaterial);

            renderer.GetPropertyBlock(_block);
            _block.SetVector(_idPalette, new Vector4(asset.PaletteUv.x, asset.PaletteUv.y, 0f, 0f));
            _block.SetVector(_idScale, state.Scale);
            _block.SetVector(_idOffset, state.Offset);
            _block.SetFloat(_idUseKeys, useKeys ? FLAG_ON : FLAG_OFF);
            _block.SetFloat(_idUseVert, editorDeltas ? FLAG_ON : FLAG_OFF);

            if (useKeys)
            {
                Vector4 indices = Vector4.zero;
                Vector4 weights = Vector4.zero;
                int count = state.KeyCount;

                if (count > ArtFormsState.MAX_KEYS)
                    count = ArtFormsState.MAX_KEYS;

                for (int i = 0; i < count; i++)
                {
                    indices[i] = state.KeyIndex[i];
                    weights[i] = state.KeyWeight[i];
                }

                _block.SetTexture(_idKeyTex, keyTexture);
                _block.SetFloat(_idVertW, keyTexture.width);
                _block.SetFloat(_idKeyH, keyTexture.height);
                _block.SetVector(_idKeyIndex, indices);
                _block.SetVector(_idKeyWeight, weights);
            }
            else if (editorDeltas)
                _vertexEdit.Apply(_block, vertexCount);

            ArtFormsGeometry geometry = asset.Geometry;

            if (geometry != null)
                ArtFormsOutlineCache.Bind(asset, mesh, geometry.BasePos, geometry.Triangles, asset.VertexOutlined, _block);
            else
                ArtFormsOutlineCache.Bind(asset, mesh, null, null, null, _block);

            renderer.SetPropertyBlock(_block);
            _scale = state.Scale;
            _offset = state.Offset;
            _palette = asset.PaletteUv;
            _keyStamp = keyStamp;
            _vertexStamp = vertexStamp;
            _keyTex = keyTexture;
            _useKeys = useKeys;
            _ready = true;
            return true;
        }

        public void Dispose()
        {
            if (_vertexEdit != null)
                _vertexEdit.Dispose();

            _vertexEdit = null;
            _ready = false;
        }

        private static void EnableVertEdit(Material material)
        {
            if (Application.isPlaying || material == null || material.IsKeywordEnabled(VERT_EDIT_KEYWORD))
                return;

            material.EnableKeyword(VERT_EDIT_KEYWORD);
        }

        private bool Matches(ArtFormsAsset asset, ArtFormsState state, Texture2D keyTexture, int keyStamp, int vertexStamp, bool useKeys)
        {
            if (_ready == false || _useKeys != useKeys)
                return false;

            if (_scale != state.Scale || _offset != state.Offset || _palette != asset.PaletteUv)
                return false;

            if (useKeys)
                return _keyTex == keyTexture && _keyStamp == keyStamp;

            return _vertexStamp == vertexStamp;
        }

        private static int HashKeys(ArtFormsState state)
        {
            unchecked
            {
                int hash = state.KeyCount;
                int count = state.KeyCount;

                if (count > ArtFormsState.MAX_KEYS)
                    count = ArtFormsState.MAX_KEYS;

                for (int i = 0; i < count; i++)
                {
                    hash = hash * HASH_PRIME + state.KeyIndex[i];
                    hash = hash * HASH_PRIME + state.KeyWeight[i].GetHashCode();
                }

                return hash;
            }
        }

    }
}
