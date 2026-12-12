using UnityEngine;
using _root.Scripts.ArtMesh.Runtime;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Вид одной формы. Под драйвером камеру не ищет: направление приходит снаружи.
    /// Сам пишет меш и блок свойств, владелец в них не лезет.
    /// </summary>
    public sealed class ArtForm
    {

        private readonly Transform _transform;
        private readonly MeshFilter _meshFilter;
        private readonly MeshRenderer _meshRenderer;

        private ArtFormsAsset _asset;
        private Material _material;
        private Camera _viewCamera;
        private Transform _viewSpace;
        private ArtFormsState _state;
        private ArtFormsViewBlender _blender;
        private ArtFormsRenderBinder _binder;
        private CameraViewSource _cameraSource;
        private Vector3[] _editorLattice;
        private bool _hasDirection;
        private int _outlineAssetId;

        public ArtForm(Transform transform, MeshFilter meshFilter, MeshRenderer meshRenderer)
        {
            _transform = transform;
            _meshFilter = meshFilter;
            _meshRenderer = meshRenderer;
            _state = new ArtFormsState();
            _blender = new ArtFormsViewBlender();
            _binder = new ArtFormsRenderBinder();

            if (Application.isPlaying == false && FormVertexEdits.Factory != null)
                _binder.UseVertexEdit(FormVertexEdits.Factory.Create());
            _cameraSource = new CameraViewSource();
        }

        public Transform Transform => _transform;

        public ArtFormsAsset Asset => _asset;

        public ArtFormsState State => _state;

        public Transform ViewSpace => _viewSpace;

        public float Yaw { get; private set; }

        public float Pitch { get; private set; }

        public int StateGeneration { get; private set; }

        public int Id => _transform != null ? _transform.GetInstanceID() : 0;

        public bool Driven { get; set; }

        public IArtFormsViewSource ViewSource { get; set; }

        public void Configure(ArtFormsAsset asset, Material material, Camera viewCamera, Transform viewSpace)
        {
            HoldOutline(asset);
            _asset = asset;
            _material = material;
            _viewCamera = viewCamera;
            _viewSpace = viewSpace;
        }

        public void ApplyDirection(Vector3 direction)
        {
            Driven = true;

            if (CanDraw() == false)
                return;

            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(direction, out yaw, out pitch);

            if (Application.isPlaying && _hasDirection && AngleMatches(yaw, Yaw) && AngleMatches(pitch, Pitch))
                return;

            _state.Resize(_asset.VertexCount, Application.isPlaying == false);
            _blender.Blend(_asset, direction, _state);
            _hasDirection = true;
            Yaw = yaw;
            Pitch = pitch;
            Publish();
        }

        public void Rebind()
        {
            if (_meshFilter == null || _meshRenderer == null)
                return;

            if (_asset == null)
            {
                _meshFilter.sharedMesh = null;
                return;
            }

            _asset.EnsureViewData();
            _meshFilter.sharedMesh = _asset.Mesh;
            _binder.BindMaterials(_meshRenderer, _asset.Mesh, _material);
        }

        public void Refresh()
        {
            if (CanDraw() == false)
                return;

            _state.Resize(_asset.VertexCount, Application.isPlaying == false);
            IArtFormsViewSource source = ViewSource;

            if (source == null)
            {
                _cameraSource.Camera = _viewCamera;
                _cameraSource.Space = _viewSpace;
                source = _cameraSource;
            }

            Vector3 direction = source.Resolve(_asset, _transform, _blender, _state);
            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(direction, out yaw, out pitch);
            _hasDirection = true;
            Yaw = yaw;
            Pitch = pitch;
            Publish();
        }

        public Vector3 EditorLatticeOffset(int index)
        {
            if (Application.isPlaying)
                return Vector3.zero;

            if (_editorLattice == null || index < 0 || index >= _editorLattice.Length)
                return Vector3.zero;

            return _editorLattice[index];
        }

        public void Dispose()
        {
            if (_meshRenderer != null)
                _meshRenderer.SetPropertyBlock(null);

            HoldOutline(null);

            if (_binder != null)
                _binder.Dispose();
        }

        private void Publish()
        {
            Vector3[] lattice = null;

            if (Application.isPlaying == false && _blender.WriteEditorLattice(_asset, EnsureEditorLattice()))
                lattice = _editorLattice;

            if (_binder.Apply(_meshRenderer, _asset, _state, _asset.Mesh, lattice))
                StateGeneration += 1;
        }

        private bool CanDraw()
        {
            if (_asset == null || _asset.Mesh == null || _material == null)
                return false;

            if (_meshFilter == null || _meshRenderer == null)
                return false;

            if (_meshFilter.sharedMesh != _asset.Mesh)
                Rebind();

            return _meshFilter.sharedMesh == _asset.Mesh;
        }

        private Vector3[] EnsureEditorLattice()
        {
            int count = _asset.VertexCount;

            if (_editorLattice == null || _editorLattice.Length != count)
                _editorLattice = new Vector3[count];

            return _editorLattice;
        }

        private void HoldOutline(ArtFormsAsset asset)
        {
            int next = asset != null ? asset.GetInstanceID() : 0;

            if (_outlineAssetId == next)
                return;

            if (_outlineAssetId != 0)
                ArtFormsOutlineCache.Release(_outlineAssetId);

            _outlineAssetId = next;

            if (next != 0)
                ArtFormsOutlineCache.Acquire(next);
        }

        private static bool AngleMatches(float current, float previous)
        {
            return AngleMath.Matches(current, previous);
        }
    }
}
