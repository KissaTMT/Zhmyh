using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Деталь на поверхности формы. Пока её не держит окно, поза каждый кадр следует виду цели.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtDetail.EXECUTION_ORDER)]
    public sealed class ArtDetail : MonoBehaviour
    {
        private const int EXECUTION_ORDER = 20;

        [SerializeField]
        [FormerlySerializedAs("target")]
        private ArtFormsRenderer _target;

        [SerializeField]
        [FormerlySerializedAs("asset")]
        private ArtDetailAsset _asset;

        [SerializeField]
        [FormerlySerializedAs("binding")]
        private ArtDetailBinding _binding;

        [SerializeField]
        [FormerlySerializedAs("mask")]
        private ArtDetailMaskSettings _mask;

        // не сериализуются, создаются лениво
        private ArtDetailPoseBlender _blender;
        private ArtDetailMaskBinder _maskBinder;
        private DirectionPoseSource _directionSource;
        private Renderer[] _renderers;
        private bool _paused;
        private bool _deferPartRebuild;
        private int _editedPartIndex = -1;
        private MirrorMesh[] _mirrors;
        private Vector3 _anchor;
        private bool _anchorValid;
        private bool _hasSample;
        private int _sampleGeneration = -1;
        private float _sampleYaw;
        private float _samplePitch;

        public ArtFormsRenderer Target
        {
            get => _target;
            set
            {
                _target = value;
                EnsureInitialized();
                Refresh();
            }
        }

        public ArtDetailAsset Asset
        {
            get => _asset;
            set
            {
                _asset = value;
                EnsureInitialized();
                Refresh();
            }
        }

        public ArtDetailBinding Binding
        {
            get
            {
                EnsureInitialized();
                return _binding;
            }
        }

        public ArtDetailMaskSettings Mask
        {
            get
            {
                EnsureInitialized();
                return _mask;
            }
        }

        /// <summary>Подменяет источник позы. null = по направлению цели. Не сериализуется.</summary>
        public IArtDetailPoseSource PoseSource { get; set; }

        /// <summary>false: компонент не пишет Transform (его двигает кто-то другой: аниматор, редактор). Привязка и маска работают.</summary>
        public bool Driving
        {
            get => _paused == false;
            set => _paused = value == false;
        }

        /// <summary>Индекс части, чью локальную позу сейчас пишет редактор. -1: позу пишет ассет.</summary>
        public int EditedPartIndex
        {
            get => _editedPartIndex;
            set => _editedPartIndex = value;
        }

        public bool HasAnchor => _anchorValid;
        public Vector3 Anchor => _anchor;
        public bool IsChildOfTarget => _target != null && transform.parent == _target.transform;

        public void RefreshRenderers()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>Пересчитывает части, привязку, позу и маску.</summary>
        public void Refresh()
        {
            EnsureInitialized();
            SyncParts();
            RefreshRenderers();
            FollowView();
        }

        /// <summary>Применяет позу (относительно точки привязки) к локальному Transform детали.</summary>
        public void ApplyPose(ArtDetailPose pose)
        {
            EnsureInitialized();
            Transform detailTransform = transform;
            detailTransform.localPosition = _anchor + pose.Position;
            detailTransform.localRotation = pose.Rotation;
            detailTransform.localScale = pose.Scale;
        }

        /// <summary>Текущая поза детали относительно точки привязки (обратная операция к ApplyPose).</summary>
        public ArtDetailPose ReadPose()
        {
            Transform detailTransform = transform;
            return new ArtDetailPose(detailTransform.localPosition - _anchor, detailTransform.localRotation, detailTransform.localScale);
        }

        /// <summary>Прямой ребёнок с мешем части. Порядок совпадает со списком parts.</summary>
        public Transform PartTransform(int index)
        {
            if (_asset == null || _asset.Parts == null || index < 0 || index >= _asset.Parts.Count)
                return null;

            int found = 0;

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                if (found == index)
                    return child;

                found++;
            }

            return null;
        }

        private void OnEnable()
        {
            EnsureInitialized();
            Refresh();
        }

        private void LateUpdate()
        {
            if (_paused)
                return;

            FollowView();
        }

        private void OnDisable()
        {
            ReleaseMirrors();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled == false)
                return;

            _deferPartRebuild = true;
            EnsureInitialized();
            Refresh();
            _deferPartRebuild = false;
        }

        private void EnsureInitialized()
        {
            if (_blender == null)
                _blender = new ArtDetailPoseBlender();

            if (_maskBinder == null)
                _maskBinder = new ArtDetailMaskBinder();

            if (_directionSource == null)
                _directionSource = new DirectionPoseSource();

            if (_binding == null)
                _binding = new ArtDetailBinding();

            if (_mask == null)
                _mask = new ArtDetailMaskSettings();

            if (_renderers == null)
                _renderers = GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>Поза и маска по текущему виду цели. Части не пересобирает.</summary>
        private void FollowView()
        {
            EnsureInitialized();

            if (_target == null)
            {
                _anchorValid = false;
                return;
            }

            bool sameSample = _hasSample
                && _sampleGeneration == _target.StateGeneration
                && _sampleYaw == _target.Yaw
                && _samplePitch == _target.Pitch;

            if (sameSample == false)
            {
                _anchorValid = ArtDetailAnchorResolver.TryResolve(_target.Asset, _target.State, _binding, _target, out _anchor);

                if (_anchorValid && _paused == false && _asset != null)
                {
                    IArtDetailPoseSource source = PoseSource ?? _directionSource;
                    ApplyPose(source.Resolve(_asset, _target, _blender));
                }

                _hasSample = true;
                _sampleGeneration = _target.StateGeneration;
                _sampleYaw = _target.Yaw;
                _samplePitch = _target.Pitch;
            }

            int count = SilhouetteCache.Get(_target, out Vector2[] points);
            _maskBinder.Apply(_renderers, points, count, _target.transform, _mask);
        }

        private void SyncParts()
        {
            if (_asset == null || _asset.Parts == null || _asset.Parts.Count == 0)
            {
                ReleaseMirrors();
                return;
            }

            int managedCount = CountManagedChildren();

            if (managedCount != _asset.Parts.Count)
            {
                if (_deferPartRebuild)
                    return;

                ClearManagedChildren();

                for (int i = 0; i < _asset.Parts.Count; i++)
                    CreatePartObject(_asset.Parts[i], i);

                return;
            }

            int partIndex = 0;

            for (int i = 0; i < transform.childCount && partIndex < _asset.Parts.Count; i++)
            {
                Transform child = transform.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                ApplyPart(child, _asset.Parts[partIndex], partIndex);
                partIndex++;
            }
        }

        private void CreatePartObject(ArtDetailPart part, int partIndex)
        {
            GameObject child = new GameObject(part.Name);
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>();
            child.AddComponent<MeshRenderer>();
            ApplyPart(child.transform, part, partIndex);
        }

        private void ApplyPart(Transform child, ArtDetailPart part, int partIndex)
        {
            child.name = part.Name;
            MeshFilter filter = child.GetComponent<MeshFilter>();
            MeshRenderer renderer = child.GetComponent<MeshRenderer>();

            if (filter == null)
                filter = child.gameObject.AddComponent<MeshFilter>();

            if (renderer == null)
                renderer = child.gameObject.AddComponent<MeshRenderer>();

            filter.sharedMesh = MeshFor(part, partIndex);
            renderer.sharedMaterial = part.Material;
            renderer.sortingOrder = part.SortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            if (partIndex >= 0 && partIndex == _editedPartIndex)
                return;

            child.localPosition = part.LocalPosition;
            child.localEulerAngles = part.LocalEuler;
            child.localScale = ArtDetailUvMirror.SceneScale(part.LocalScale);
        }

        private void ClearManagedChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                DestroyImmediate(child.gameObject);
            }
        }

        private int CountManagedChildren()
        {
            int count = 0;

            for (int i = 0; i < transform.childCount; i++)
            {
                if (IsManagedChild(transform.GetChild(i)))
                    count++;
            }

            return count;
        }

        private static bool IsManagedChild(Transform child)
        {
            if (child == null)
                return false;

            if ((child.gameObject.hideFlags & HideFlags.DontSave) != 0)
                return false;

            return child.GetComponent<MeshRenderer>() != null;
        }

        private Mesh MeshFor(ArtDetailPart part, int partIndex)
        {
            FitMirrors(_asset.Parts.Count);

            if (part.Mesh == null || partIndex < 0 || ArtDetailUvMirror.Flips(part.LocalScale) == false)
            {
                ReleaseMirror(partIndex);
                return part.Mesh;
            }

            bool flipX = part.LocalScale.x < 0f;
            bool flipY = part.LocalScale.y < 0f;
            Vector2[] uv = part.Mesh.uv;

            if (uv == null || uv.Length == 0)
            {
                ReleaseMirror(partIndex);
                return part.Mesh;
            }

            Vector2 uvStart = uv[0];
            Vector2 uvEnd = uv[uv.Length - 1];
            MirrorMesh slot = _mirrors[partIndex];

            if (slot != null && slot.Matches(part.Mesh, flipX, flipY, uvStart, uvEnd))
                return slot.Mesh;

            ReleaseMirror(partIndex);
            Mesh copy = ArtDetailUvMirror.Copy(part.Mesh, flipX, flipY);

            if (copy == null)
                return part.Mesh;

            _mirrors[partIndex] = new MirrorMesh(copy, part.Mesh.GetInstanceID(), part.Mesh.vertexCount, uvStart, uvEnd, flipX, flipY);
            return copy;
        }

        private void FitMirrors(int count)
        {
            if (_mirrors != null && _mirrors.Length == count)
                return;

            MirrorMesh[] next = new MirrorMesh[count];
            int keep = _mirrors == null ? 0 : Mathf.Min(_mirrors.Length, count);

            for (int i = 0; i < keep; i++)
                next[i] = _mirrors[i];

            if (_mirrors != null)
            {
                for (int i = count; i < _mirrors.Length; i++)
                    ReleaseMirror(i);
            }

            _mirrors = next;
        }

        private void ReleaseMirrors()
        {
            if (_mirrors == null)
                return;

            for (int i = 0; i < _mirrors.Length; i++)
                ReleaseMirror(i);

            _mirrors = null;
        }

        private void ReleaseMirror(int index)
        {
            if (_mirrors == null || index < 0 || index >= _mirrors.Length || _mirrors[index] == null)
                return;

            Mesh mesh = _mirrors[index].Mesh;
            _mirrors[index] = null;

            if (mesh == null)
                return;

            if (Application.isPlaying)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
        }

        private sealed class MirrorMesh
        {
            public Mesh Mesh;

            private readonly int _sourceId;
            private readonly int _vertexCount;
            private readonly Vector2 _uvStart;
            private readonly Vector2 _uvEnd;
            private readonly bool _flipX;
            private readonly bool _flipY;

            public MirrorMesh(Mesh mesh, int sourceId, int vertexCount, Vector2 uvStart, Vector2 uvEnd, bool flipX, bool flipY)
            {
                Mesh = mesh;
                _sourceId = sourceId;
                _vertexCount = vertexCount;
                _uvStart = uvStart;
                _uvEnd = uvEnd;
                _flipX = flipX;
                _flipY = flipY;
            }

            public bool Matches(Mesh source, bool mirrorX, bool mirrorY, Vector2 start, Vector2 end)
            {
                return source != null
                    && source.GetInstanceID() == _sourceId
                    && source.vertexCount == _vertexCount
                    && mirrorX == _flipX
                    && mirrorY == _flipY
                    && start == _uvStart
                    && end == _uvEnd;
            }
        }
    }
}
