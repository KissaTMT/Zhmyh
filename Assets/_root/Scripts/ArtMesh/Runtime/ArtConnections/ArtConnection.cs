using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>
    /// Трубка в заданных осях. Меш статичный: на кадр уходят позиции, кадры и радиусы.
    /// </summary>
    public sealed class ArtConnection
    {
        private const string MESH_NAME = "ConnectionMesh";
        private const string TOO_MANY_POINTS = "ArtConnection has more points than the tube shader allows.";

        private static readonly int _idCenters = Shader.PropertyToID("_PointCenterRadius");
        private static readonly int _idNormals = Shader.PropertyToID("_PointNormal");
        private static readonly int _idBinormals = Shader.PropertyToID("_PointBinormal");
        private static readonly int _idTangents = Shader.PropertyToID("_PointTangent");
        private static readonly int _idSegments = Shader.PropertyToID("_SegmentData");

        private readonly int _identity;
        private readonly ArtConnectionEvaluator _evaluator = new ArtConnectionEvaluator();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Vector4[] _centers = new Vector4[ArtMeshLimits.MAX_CHAIN_POINTS];
        private readonly Vector4[] _normals = new Vector4[ArtMeshLimits.MAX_CHAIN_POINTS];
        private readonly Vector4[] _binormals = new Vector4[ArtMeshLimits.MAX_CHAIN_POINTS];
        private readonly Vector4[] _tangents = new Vector4[ArtMeshLimits.MAX_CHAIN_POINTS];
        private readonly Vector4[] _segments = new Vector4[ArtMeshLimits.MAX_CHAIN_POINTS - 1];
        private readonly ArtConnectionTubeLayout.Frame[] _frames = new ArtConnectionTubeLayout.Frame[ArtMeshLimits.MAX_CHAIN_POINTS];
        private readonly List<Vector3> _templateVertices = new List<Vector3>(ArtConnectionTubeLayout.MAX_TEMPLATE_VERTICES);
        private readonly List<Vector2> _templateRadial = new List<Vector2>(ArtConnectionTubeLayout.MAX_TEMPLATE_VERTICES);
        private readonly List<Vector2> _templateSegmentEnd = new List<Vector2>(ArtConnectionTubeLayout.MAX_TEMPLATE_VERTICES);
        private readonly List<Vector2> _templateKind = new List<Vector2>(ArtConnectionTubeLayout.MAX_TEMPLATE_VERTICES);
        private readonly List<int> _templateTriangles = new List<int>(ArtConnectionTubeLayout.MAX_TEMPLATE_INDICES);

        private ArtConnectionAsset _asset;
        private Transform _space;
        private Material _material;
        private bool _objectsReady;
        private Transform _meshTransform;
        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private bool _snapshotReady;
        private int _snapshotCount;
        private int _snapshotSides = -1;
        private int _templatePoints = -1;
        private int _templateSides = -1;
        private Vector3[] _snapshotPositions = new Vector3[0];
        private Quaternion[] _snapshotRotations = new Quaternion[0];
        private float[] _snapshotRadii = new float[0];
        private Vector2[] _snapshotPalette = new Vector2[0];
        private Vector3[] _spacePositions = new Vector3[0];
        private Quaternion[] _spaceRotations = new Quaternion[0];
        private int _spacePoseCount;
        private bool _hasSpacePose;

        public ArtConnection(int identity)
        {
            _identity = identity;
        }

        public ArtConnectionChain Chain => _evaluator.Chain;

        public void Configure(ArtConnectionAsset asset, Transform space, Material material)
        {
            bool assetChanged = ReferenceEquals(_asset, asset) == false;
            bool spaceChanged = _space != space;
            _asset = asset;
            _space = space;
            _material = material;

            if (assetChanged && _asset != null)
                _asset.EnsureData();

            if (_objectsReady == false || spaceChanged)
                EnsureObjects();
        }

        public void Rebuild()
        {
            if (_space == null || _space.gameObject.scene.IsValid() == false)
                return;

            if (_renderer == null)
                EnsureObjects();

            if (_filter == null || _renderer == null || _mesh == null)
                return;

            bool solved = _evaluator.TryEvaluate(_asset, _space);

            if (solved == false)
            {
                if (_snapshotReady)
                {
                    _snapshotReady = false;
                    _snapshotCount = 0;
                }

                _renderer.enabled = false;
                return;
            }

            int sides = _asset != null ? _asset.Sides : ArtConnectionAsset.DEFAULT_SIDES;
            ArtConnectionChain chain = _evaluator.Chain;
            ApplySpacePose(chain);

            if (chain.Count > ArtMeshLimits.MAX_CHAIN_POINTS)
            {
                Debug.LogError(TOO_MANY_POINTS, _space);
                _renderer.enabled = false;
                return;
            }

            if (SamePose(sides))
            {
                if (_material != null)
                    _renderer.sharedMaterial = _material;

                _renderer.enabled = ArtConnectionTubeLayout.AnyAlive(chain) && _material != null;
                return;
            }

            EnsureTemplate(chain.Count, sides);
            ArtConnectionTubeLayout.Fill(chain, sides, _frames, _centers, _normals, _binormals, _tangents, _segments);
            _block.SetVectorArray(_idCenters, _centers);
            _block.SetVectorArray(_idNormals, _normals);
            _block.SetVectorArray(_idBinormals, _binormals);
            _block.SetVectorArray(_idTangents, _tangents);
            _block.SetVectorArray(_idSegments, _segments);
            _renderer.SetPropertyBlock(_block);
            _mesh.bounds = ArtConnectionTubeLayout.BoundsOf(chain);
            RememberPose(sides);
            _renderer.enabled = ArtConnectionTubeLayout.AnyAlive(chain) && _material != null;

            if (_material != null)
                _renderer.sharedMaterial = _material;
        }

        public void SetPointDeltas(Vector3[] positions, Quaternion[] rotations, int count)
        {
            _evaluator.SetDeltas(positions, rotations, count);
        }

        public void ClearPointDeltas()
        {
            _evaluator.ClearDeltas();
        }

        public void SetSpacePose(Vector3[] positions, Quaternion[] rotations, int count)
        {
            if (positions == null || rotations == null || count <= 0)
            {
                ClearSpacePose();
                return;
            }

            int copy = count;

            if (positions.Length < copy)
                copy = positions.Length;

            if (rotations.Length < copy)
                copy = rotations.Length;

            if (_spacePositions.Length < copy)
                _spacePositions = new Vector3[copy];

            if (_spaceRotations.Length < copy)
                _spaceRotations = new Quaternion[copy];

            for (int i = 0; i < copy; i++)
            {
                _spacePositions[i] = positions[i];
                _spaceRotations[i] = rotations[i];
            }

            _spacePoseCount = copy;
            _hasSpacePose = true;
        }

        public void ClearSpacePose()
        {
            _hasSpacePose = false;
            _spacePoseCount = 0;
        }

        public void Hide()
        {
            if (_renderer != null)
                _renderer.enabled = false;
        }

        public void Dispose()
        {
            if (_renderer != null)
                _renderer.SetPropertyBlock(null);

            if (_mesh != null)
                DestroyObject(_mesh);

            if (_meshTransform != null)
                DestroyObject(_meshTransform.gameObject);

            _mesh = null;
            _meshTransform = null;
            _filter = null;
            _renderer = null;
            _snapshotReady = false;
            _templatePoints = -1;
            _templateSides = -1;
            _objectsReady = false;
        }

        private string MeshName()
        {
            return MESH_NAME + _identity;
        }

        private void EnsureObjects()
        {
            Transform parent = _space != null ? _space : null;

            if (parent == null)
                return;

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
            _objectsReady = true;
        }

        private void EnsureTemplate(int points, int sides)
        {
            if (_templatePoints == points && _templateSides == sides && _mesh.vertexCount > 0)
                return;

            ArtConnectionTubeLayout.WriteTemplate(
                _mesh,
                points,
                sides,
                _templateVertices,
                _templateRadial,
                _templateSegmentEnd,
                _templateKind,
                _templateTriangles);
            _templatePoints = points;
            _templateSides = sides;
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

        private void ApplySpacePose(ArtConnectionChain chain)
        {
            if (_hasSpacePose == false || chain == null || _spacePoseCount != chain.Count)
                return;

            for (int i = 0; i < chain.Count; i++)
            {
                chain.Positions[i] = _spacePositions[i];
                chain.Rotations[i] = _spaceRotations[i];
            }
        }

        private static void DestroyObject(Object target)
        {
            if (target == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
