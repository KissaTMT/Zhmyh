using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>
    /// Показывает трубку на персонаже. Меш в осях персонажа и не крутится вместе с картинкой.
    /// В сборщик персонажа не входит.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtConnectionPreview.EXECUTION_ORDER)]
    [AddComponentMenu("ArtConnections/Connection Preview")]
    public sealed class ArtConnectionPreview : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 50;

        private const string MESH_NAME = "ConnectionMesh";
        private const string SHADER_NAME = "ArtConnections/Unlit";

        [SerializeField] private ArtConnectionAsset _asset;
        [SerializeField] private Transform _character;
        [SerializeField] private Material _material;

        private readonly ArtConnectionEvaluator _evaluator = new ArtConnectionEvaluator();
        private readonly ArtConnectionMeshBuilder _builder = new ArtConnectionMeshBuilder();
        private Transform _meshTransform;
        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private Material _runtimeMaterial;
        private Vector3[] _posePositions = new Vector3[0];
        private Quaternion[] _poseRotations = new Quaternion[0];
        private int _poseCount;
        private bool _hasPose;
        private bool _snapshotReady;
        private int _snapshotCount;
        private int _snapshotSides = -1;
        private Vector3[] _snapshotPositions = new Vector3[0];
        private Quaternion[] _snapshotRotations = new Quaternion[0];
        private float[] _snapshotRadii = new float[0];
        private Vector2[] _snapshotPalette = new Vector2[0];

        public ArtConnectionAsset Asset
        {
            get { return _asset; }
        }

        public Transform Character
        {
            get { return _character; }
        }

        public Material Material
        {
            get { return _material != null ? _material : _runtimeMaterial; }
        }

        public ArtConnectionChain Chain
        {
            get { return _evaluator.Chain; }
        }

        public void Rebuild()
        {
            if (gameObject.scene.IsValid() == false)
                return;

            EnsureObjects();

            if (_filter == null || _renderer == null || _mesh == null)
                return;

            bool solved = _evaluator.TryEvaluate(_asset, _character);

            if (solved == false)
            {
                if (_snapshotReady)
                {
                    _mesh.Clear();
                    _snapshotReady = false;
                    _snapshotCount = 0;
                }

                _renderer.enabled = false;
                return;
            }

            ApplyPoseOverride();
            int sides = _asset != null ? _asset.Sides : ArtConnectionAsset.DEFAULT_SIDES;

            if (SamePose(sides))
                return;

            _builder.Build(_evaluator.Chain, sides, _mesh);
            RememberPose(sides);
            Material material = Material;
            _renderer.enabled = _mesh.vertexCount > 0 && material != null;

            if (material != null)
                _renderer.sharedMaterial = material;
        }

        /// <summary>Подменяет позиции и повороты цепочки на этот кадр. Радиусы и цвет остаются из ассета.</summary>
        public void SetPose(Vector3[] positions, Quaternion[] rotations, int count)
        {
            if (positions == null || rotations == null || count < ArtConnectionAsset.MIN_POINTS)
            {
                ClearPose();
                return;
            }

            if (_posePositions.Length < count)
                _posePositions = new Vector3[count];

            if (_poseRotations.Length < count)
                _poseRotations = new Quaternion[count];

            int copy = count;

            if (positions.Length < copy)
                copy = positions.Length;

            if (rotations.Length < copy)
                copy = rotations.Length;

            for (int i = 0; i < copy; i++)
            {
                _posePositions[i] = positions[i];
                _poseRotations[i] = rotations[i];
            }

            _poseCount = copy;
            _hasPose = true;
        }

        public void ClearPose()
        {
            _hasPose = false;
            _poseCount = 0;
        }

        private void OnEnable()
        {
            Rebuild();
        }

        private void LateUpdate()
        {
            Rebuild();
        }

        private void OnDisable()
        {
            if (_renderer != null)
                _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_mesh != null)
                DestroyObject(_mesh);

            if (_meshTransform != null)
                DestroyObject(_meshTransform.gameObject);

            if (_runtimeMaterial != null)
                DestroyObject(_runtimeMaterial);
        }

        private string MeshName()
        {
            return MESH_NAME + GetInstanceID();
        }

        private void EnsureObjects()
        {
            Transform parent = _character != null ? _character : transform;

            if (_meshTransform == null)
                _meshTransform = parent.Find(MeshName());

            if (_meshTransform == null)
            {
                GameObject meshObject = new GameObject(MeshName());
                meshObject.hideFlags = HideFlags.HideAndDontSave;
                meshObject.transform.SetParent(parent, false);
                _meshTransform = meshObject.transform;
            }

            if (_meshTransform.parent != parent)
                _meshTransform.SetParent(parent, false);

            if (_meshTransform.localPosition != Vector3.zero)
                _meshTransform.localPosition = Vector3.zero;

            if (_meshTransform.localRotation != Quaternion.identity)
                _meshTransform.localRotation = Quaternion.identity;

            if (_meshTransform.localScale != Vector3.one)
                _meshTransform.localScale = Vector3.one;

            _filter = _meshTransform.GetComponent<MeshFilter>();

            if (_filter == null)
                _filter = _meshTransform.gameObject.AddComponent<MeshFilter>();

            _renderer = _meshTransform.GetComponent<MeshRenderer>();

            if (_renderer == null)
                _renderer = _meshTransform.gameObject.AddComponent<MeshRenderer>();

            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            if (_mesh == null)
            {
                _mesh = new Mesh();
                _mesh.name = MESH_NAME;
                _mesh.hideFlags = HideFlags.DontSave;
            }

            _filter.sharedMesh = _mesh;
            EnsureMaterial();
        }

        private bool SamePose(int sides)
        {
            ArtConnectionChain chain = _evaluator.Chain;

            if (_snapshotReady == false || _snapshotSides != sides || _snapshotCount != chain.Count)
                return false;

            for (int i = 0; i < chain.Count; i++)
            {
                if (chain.Positions[i] != _snapshotPositions[i])
                    return false;

                if (chain.Rotations[i] != _snapshotRotations[i])
                    return false;

                if (chain.Radii[i] != _snapshotRadii[i])
                    return false;
            }

            int segments = chain.Count - 1;

            for (int i = 0; i < segments; i++)
            {
                if (chain.SegmentPalette[i] != _snapshotPalette[i])
                    return false;
            }

            return true;
        }

        private void RememberPose(int sides)
        {
            ArtConnectionChain chain = _evaluator.Chain;
            int count = chain.Count;
            int segments = count > 0 ? count - 1 : 0;

            if (_snapshotPositions.Length < count)
                _snapshotPositions = new Vector3[count];

            if (_snapshotRotations.Length < count)
                _snapshotRotations = new Quaternion[count];

            if (_snapshotRadii.Length < count)
                _snapshotRadii = new float[count];

            if (_snapshotPalette.Length < segments)
                _snapshotPalette = new Vector2[Mathf.Max(segments, 1)];

            for (int i = 0; i < count; i++)
            {
                _snapshotPositions[i] = chain.Positions[i];
                _snapshotRotations[i] = chain.Rotations[i];
                _snapshotRadii[i] = chain.Radii[i];
            }

            for (int i = 0; i < segments; i++)
                _snapshotPalette[i] = chain.SegmentPalette[i];

            _snapshotCount = count;
            _snapshotSides = sides;
            _snapshotReady = true;
        }

        private void ApplyPoseOverride()
        {
            if (_hasPose == false)
                return;

            ArtConnectionChain chain = _evaluator.Chain;

            if (_poseCount != chain.Count)
                return;

            for (int i = 0; i < chain.Count; i++)
            {
                chain.Positions[i] = _posePositions[i];
                chain.Rotations[i] = _poseRotations[i];
            }
        }

        private void EnsureMaterial()
        {
            if (_material != null || _runtimeMaterial != null)
                return;

            Shader shader = Shader.Find(SHADER_NAME);

            if (shader == null)
                return;

            _runtimeMaterial = new Material(shader);
            _runtimeMaterial.name = SHADER_NAME;
            _runtimeMaterial.hideFlags = HideFlags.DontSave;
        }

        private static void DestroyObject(Object target)
        {
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
