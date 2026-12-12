using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Поза и маска детали. Части и рендереры пишет сам, владелец в них не лезет.
    /// </summary>
    public sealed class ArtDetailNode
    {
        private const float POSE_EPSILON = 0.0001f;
        private const float ROTATION_DOT = 0.999999f;

        private readonly Transform _root;

        private ArtForm _target;
        private ArtDetailAsset _asset;
        private ArtDetailBinding _binding;
        private ArtDetailMaskSettings _mask;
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
        private ArtDetailPose _viewPose;
        private ArtDetailPose _additive;
        private bool _additiveDirty;

        public ArtDetailNode(Transform root)
        {
            _root = root;
            _blender = new ArtDetailPoseBlender();
            _maskBinder = new ArtDetailMaskBinder();
            _directionSource = new DirectionPoseSource();
            _additive = ArtDetailPose.Identity;
        }

        public bool Driving
        {
            get => _paused == false;
            set => _paused = value == false;
        }

        public int EditedPartIndex
        {
            get => _editedPartIndex;
            set => _editedPartIndex = value;
        }

        public IArtDetailPoseSource PoseSource { get; set; }

        public bool HasAnchor => _anchorValid;

        public Vector3 Anchor => _anchor;

        public void Configure(ArtForm target, ArtDetailAsset asset, ArtDetailBinding binding, ArtDetailMaskSettings mask)
        {
            _target = target;
            _asset = asset;
            _binding = binding;
            _mask = mask;
        }

        public void RefreshRenderers()
        {
            if (_root == null)
            {
                _renderers = new Renderer[0];
                return;
            }

            _renderers = _root.GetComponentsInChildren<Renderer>(true);
        }

        public void Refresh()
        {
            SyncParts();
            RefreshRenderers();
            Follow();
        }

        public void ApplyPose(ArtDetailPose pose)
        {
            if (_root == null)
                return;

            _root.localPosition = _anchor + pose.Position;
            _root.localRotation = pose.Rotation;
            _root.localScale = pose.Scale;
        }

        public ArtDetailPose ReadPose()
        {
            if (_root == null)
                return ArtDetailPose.Identity;

            return new ArtDetailPose(_root.localPosition - _anchor, _root.localRotation, _root.localScale);
        }

        public Transform PartTransform(int index)
        {
            if (_asset == null || _asset.Parts == null || index < 0 || index >= _asset.Parts.Count || _root == null)
                return null;

            int found = 0;

            for (int i = 0; i < _root.childCount; i++)
            {
                Transform child = _root.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                if (found == index)
                    return child;

                found++;
            }

            return null;
        }

        public void SetAdditive(ArtDetailPose pose)
        {
            if (SamePose(_additive, pose))
                return;

            _additive = pose;
            _additiveDirty = true;
        }

        public bool TryViewPose(out ArtDetailPose pose)
        {
            pose = _viewPose;
            return _hasSample && _anchorValid && _asset != null;
        }

        public void Follow()
        {
            if (_binding == null)
                _binding = new ArtDetailBinding();

            if (_mask == null)
                _mask = new ArtDetailMaskSettings();

            if (_renderers == null)
                RefreshRenderers();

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
                    _viewPose = source.Resolve(_asset, _target, _blender);
                    ApplyPose(Compose(_viewPose, _additive));
                    _additiveDirty = false;
                }

                _hasSample = true;
                _sampleGeneration = _target.StateGeneration;
                _sampleYaw = _target.Yaw;
                _samplePitch = _target.Pitch;
            }
            else if (_additiveDirty && _anchorValid && _paused == false && _asset != null)
            {
                ApplyPose(Compose(_viewPose, _additive));
                _additiveDirty = false;
            }

            int count = SilhouetteCache.Get(_target, out Vector2[] points);
            _maskBinder.Apply(_renderers, points, count, _target.Transform, _mask, _target.StateGeneration);
        }

        public void DeferPartRebuild(bool defer)
        {
            _deferPartRebuild = defer;
        }

        public void Dispose()
        {
            ReleaseMirrors();
        }

        private static ArtDetailPose Compose(ArtDetailPose view, ArtDetailPose extra)
        {
            return new ArtDetailPose(
                view.Position + extra.Position,
                view.Rotation * extra.Rotation,
                Vector3.Scale(view.Scale, extra.Scale));
        }

        private static bool SamePose(ArtDetailPose a, ArtDetailPose b)
        {
            if ((a.Position - b.Position).sqrMagnitude > POSE_EPSILON * POSE_EPSILON)
                return false;

            if (Quaternion.Dot(a.Rotation, b.Rotation) < ROTATION_DOT)
                return false;

            return (a.Scale - b.Scale).sqrMagnitude <= POSE_EPSILON * POSE_EPSILON;
        }

        private void SyncParts()
        {
            if (_root == null)
                return;

            if (Application.isPlaying)
            {
                MatchExisting();
                return;
            }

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

            for (int i = 0; i < _root.childCount && partIndex < _asset.Parts.Count; i++)
            {
                Transform child = _root.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                ApplyPart(child, _asset.Parts[partIndex], partIndex);
                partIndex++;
            }
        }

        private void MatchExisting()
        {
            if (_asset == null || _asset.Parts == null)
                return;

            int partIndex = 0;

            for (int i = 0; i < _root.childCount && partIndex < _asset.Parts.Count; i++)
            {
                Transform child = _root.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                ApplyPart(child, _asset.Parts[partIndex], partIndex);
                partIndex++;
            }
        }

        private void CreatePartObject(ArtDetailPart part, int partIndex)
        {
            GameObject child = new GameObject(part.Name);
            child.transform.SetParent(_root, false);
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
            for (int i = _root.childCount - 1; i >= 0; i--)
            {
                Transform child = _root.GetChild(i);

                if (IsManagedChild(child) == false)
                    continue;

                Object.DestroyImmediate(child.gameObject);
            }
        }

        private int CountManagedChildren()
        {
            int count = 0;

            for (int i = 0; i < _root.childCount; i++)
            {
                if (IsManagedChild(_root.GetChild(i)))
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
            Mesh copy = ArtDetailMirrorCache.Acquire(part.Mesh, flipX, flipY);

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

            ArtDetailMirrorCache.Release(mesh);
        }

        private sealed class MirrorMesh
        {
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

            public Mesh Mesh { get; }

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
