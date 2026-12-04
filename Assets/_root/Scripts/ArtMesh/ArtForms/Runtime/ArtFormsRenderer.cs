using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Хранит ассет и каждый кадр отдаёт вид в ArtFormsRenderBinder.
    /// Направление берёт ViewSource, иначе камеру в осях viewSpace: общий root болванки можно крутить целиком.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(0)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ArtFormsRenderer : MonoBehaviour
    {
        [FormerlySerializedAs("asset")] [SerializeField] private ArtFormsAsset _asset;
        [FormerlySerializedAs("material")] [SerializeField] private Material _material; // ArtForms/FlatDeform

        [Header("View direction (default source)")]
        [FormerlySerializedAs("viewCamera")] [SerializeField] private Camera _viewCamera; // по умолчанию Camera.main
        [FormerlySerializedAs("viewSpace")] [SerializeField] private Transform _viewSpace; // оси, в которых считается направление; по умолчанию сама деталь

        // не сериализуются, создаются лениво
        private ArtFormsState _state;
        private ArtFormsViewBlender _blender;
        private ArtFormsRenderBinder _binder;
        private CameraViewSource _cameraSource;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Vector3[] _editorLattice;

        public ArtFormsAsset Asset
        {
            get => _asset;
            set
            {
                _asset = value;
                EnsureInitialized();
                Rebind();
                Refresh();
            }
        }

        public Material Material => _material;

        public ArtFormsState State
        {
            get
            {
                EnsureInitialized();
                return _state;
            }
        }

        /// <summary>Направление камеры в углах: yaw 0…360, pitch −90…90.</summary>
        public float Yaw { get; private set; }

        public float Pitch { get; private set; }

        /// <summary>Подменяет источник вида. null = камера по умолчанию. Не сериализуется.</summary>
        public IArtFormsViewSource ViewSource { get; set; }

        /// <summary>Живой массив решётки, пока открыты её прокси. Картинку редактора рисует сохранённая решётка вида.</summary>
        public Vector3[] LatticePreview { get; set; }

        /// <summary>Переназначает меш и материалы (после смены ассета, материала или перепекания меша).</summary>
        public void Rebind()
        {
            EnsureInitialized();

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

        /// <summary>Пересчитывает состояние и отправляет его в шейдер.</summary>
        public void Refresh()
        {
            EnsureInitialized();

            if (_asset == null || _asset.Mesh == null || _material == null)
                return;

            if (_meshFilter == null || _meshRenderer == null)
                return;

            if (_meshFilter.sharedMesh != _asset.Mesh)
                Rebind();

            _state.Resize(_asset.VertexCount);

            IArtFormsViewSource source = ViewSource;

            if (source == null)
            {
                _cameraSource.Camera = _viewCamera;
                _cameraSource.Space = _viewSpace;
                source = _cameraSource;
            }

            Vector3 direction = source.Resolve(_asset, transform, _blender, _state);
            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(direction, out yaw, out pitch);
            Yaw = yaw;
            Pitch = pitch;

            Vector3[] lattice = null;

            if (_blender.WriteEditorLattice(_asset, EnsureEditorLattice()))
                lattice = _editorLattice;

            _binder.Apply(_meshRenderer, _asset, _state, _asset.Mesh, lattice);
        }

        /// <summary>Смещение решётки текущего кадра. Шейдер прибавляет его к правкам вершин, CPU-пути делают то же.</summary>
        public Vector3 EditorLatticeOffset(int index)
        {
            if (_editorLattice == null || index < 0 || index >= _editorLattice.Length)
                return Vector3.zero;

            return _editorLattice[index];
        }

        private void OnEnable()
        {
            EnsureInitialized();
            Rebind();
            Refresh();
        }

        private void OnDisable()
        {
            if (_binder != null)
                _binder.Dispose();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled)
            {
                EnsureInitialized();
                Rebind();
                Refresh();
            }
        }

        private void LateUpdate()
        {
            Refresh();
        }

        /// <summary>Создаёт всё, что компонент использует. Безопасно вызывать сколько угодно раз и из любого состояния.</summary>
        private void EnsureInitialized()
        {
            if (_state == null)
                _state = new ArtFormsState();

            if (_blender == null)
                _blender = new ArtFormsViewBlender();

            if (_binder == null)
                _binder = new ArtFormsRenderBinder();

            if (_cameraSource == null)
                _cameraSource = new CameraViewSource();

            if (_meshFilter == null)
                _meshFilter = GetComponent<MeshFilter>();

            if (_meshRenderer == null)
                _meshRenderer = GetComponent<MeshRenderer>();
        }

        private Vector3[] EnsureEditorLattice()
        {
            int count = _asset.VertexCount;

            if (_editorLattice == null || _editorLattice.Length != count)
                _editorLattice = new Vector3[count];

            return _editorLattice;
        }
    }
}
