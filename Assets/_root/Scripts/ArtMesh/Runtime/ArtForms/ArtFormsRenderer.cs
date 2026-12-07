using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Хранит ассет и отдаёт вид в ArtFormsRenderBinder.
    /// Под драйвером камеру не ищет: направление приходит снаружи.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtFormsRenderer.EXECUTION_ORDER)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ArtFormsRenderer : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 0;

        private const float ANGLE_MATCH_DEGREES = 0.25f;

        [FormerlySerializedAs("asset")] [SerializeField] private ArtFormsAsset _asset;
        [FormerlySerializedAs("material")] [SerializeField] private Material _material;

        [Header("View direction (default source)")]
        [FormerlySerializedAs("viewCamera")] [SerializeField] private Camera _viewCamera;
        [FormerlySerializedAs("viewSpace")] [SerializeField] private Transform _viewSpace;

        private ArtFormsState _state;
        private ArtFormsViewBlender _blender;
        private ArtFormsRenderBinder _binder;
        private CameraViewSource _cameraSource;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Vector3[] _editorLattice;
        private bool _driven;
        private bool _hasDirection;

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

        public Transform ViewSpace => _viewSpace;

        /// <summary>Направление камеры в углах: yaw 0…360, pitch −90…90.</summary>
        public float Yaw { get; private set; }

        public float Pitch { get; private set; }

        /// <summary>Растёт, когда в шейдер ушла новая смесь. Пока не выросло, силуэт не пересчитывается.</summary>
        public int StateGeneration { get; private set; }

        /// <summary>Подменяет источник вида. null = камера по умолчанию. Не сериализуется.</summary>
        public IArtFormsViewSource ViewSource { get; set; }

        /// <summary>Живой массив решётки, пока открыты её прокси. Картинку редактора рисует сохранённая решётка вида.</summary>
        public Vector3[] LatticePreview { get; set; }

        public void UseDriver(bool driven)
        {
            _driven = driven;

            if (driven == false)
                _hasDirection = false;
        }

        /// <summary>Направление уже посчитано драйвером. Камеру компонент не ищет.</summary>
        public void ApplyDirection(Vector3 direction)
        {
            _driven = true;
            EnsureInitialized();

            if (CanDraw() == false)
                return;

            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(direction, out yaw, out pitch);

            if (Application.isPlaying && _hasDirection && AngleMatches(yaw, Yaw) && AngleMatches(pitch, Pitch))
                return;

            _state.Resize(_asset.VertexCount);
            _blender.Blend(_asset, direction, _state);
            _hasDirection = true;
            Yaw = yaw;
            Pitch = pitch;
            Publish();
        }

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

        /// <summary>Пересчитывает состояние и отправляет его в шейдер. Для формы без драйвера.</summary>
        public void Refresh()
        {
            EnsureInitialized();

            if (CanDraw() == false)
                return;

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
            _hasDirection = true;
            Yaw = yaw;
            Pitch = pitch;
            Publish();
        }

        /// <summary>Смещение решётки текущего кадра. Шейдер прибавляет его к правкам вершин, CPU-пути делают то же.</summary>
        public Vector3 EditorLatticeOffset(int index)
        {
            if (Application.isPlaying)
                return Vector3.zero;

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
            if (_driven && ViewSource == null)
                return;

            Refresh();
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

        private static bool AngleMatches(float current, float previous)
        {
            return Mathf.Abs(Mathf.DeltaAngle(current, previous)) <= ANGLE_MATCH_DEGREES;
        }
    }
}
