using System;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using Unity.Profiling;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Точка входа сборки. Слоты читает один раз, в кадре идёт по индексам.
    /// Пока камера, кости и viewSpace те же и клип не меняет ракурс, формы не трогает.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    [AddComponentMenu("ArtMesh/View Driver")]
    public sealed class ArtMeshViewDriver : MonoBehaviour
    {
        public const int EXECUTION_ORDER = -5;

        private static readonly ProfilerMarker _billboardsMarker = new ProfilerMarker("ArtMesh.TickBillboards");
        private static readonly ProfilerMarker _formsMarker = new ProfilerMarker("ArtMesh.TickForms");
        private static readonly ProfilerMarker _detailsMarker = new ProfilerMarker("ArtMesh.TickDetails");
        private static readonly ProfilerMarker _chainsMarker = new ProfilerMarker("ArtMesh.TickChains");

        [SerializeField] private BoneSlot[] _bones = new BoneSlot[0];
        [SerializeField] private FormSlot[] _forms = new FormSlot[0];
        [SerializeField] private DetailSlot[] _details = new DetailSlot[0];
        [SerializeField] private ChainSlot[] _chains = new ChainSlot[0];
        [SerializeField] private BillboardSlot[] _billboards = new BillboardSlot[0];

        private LiveForm[] _liveForms = new LiveForm[0];
        private ArtDetailNode[] _detailNodes = new ArtDetailNode[0];
        private ArtConnection[] _connections = new ArtConnection[0];
        private readonly ViewTicker _ticker = new ViewTicker();
        private readonly ArtDirectionHold _directionHold = new ArtDirectionHold();
        private readonly ArtMeshMotion _motion = new ArtMeshMotion();
        private Camera _camera;
        private bool _bound;
        private Hold[] _holds = new Hold[0];
        private Vector3[] _holdLocalPositions = new Vector3[0];
        private Quaternion[] _holdLocalRotations = new Quaternion[0];

        public ArtMeshMotion Motion => _motion;

        public bool TryBone(string name, out int index)
        {
            return TryNamed(_bones, name, out index);
        }

        public bool TryChain(string name, out int index, out ArtConnectionAsset asset)
        {
            asset = null;
            index = -1;

            if (name == null)
                return false;

            for (int i = 0; i < _chains.Length; i++)
            {
                if (_chains[i].Name != name)
                    continue;

                index = i;
                asset = _chains[i].Asset;
                return asset != null;
            }

            return false;
        }

        public bool TryChainMount(string name, out Transform space, out ArtConnectionAsset asset)
        {
            space = null;
            asset = null;

            if (TryChain(name, out int index, out asset) == false)
                return false;

            space = Mount(index);

            return space != null;
        }

        public void HoldChain(string name, Vector3[] worldPositions, Quaternion[] worldRotations, int count)
        {
            if (TryChain(name, out int index, out ArtConnectionAsset asset) == false || count <= 0)
                return;

            if (worldPositions == null || worldRotations == null || worldPositions.Length < count || worldRotations.Length < count)
                return;

            if (asset.Points == null || asset.Points.Count != count)
                return;

            EnsureHolds();
            StoreHold(index, worldPositions, worldRotations, count);

            if (_bound)
                ApplyHold(index, true);
        }

        public void ReleaseChain(string name)
        {
            if (TryChain(name, out int index, out _) == false)
                return;

            EnsureHolds();
            Hold hold = _holds[index];

            if (hold.Active == false && hold.Applied == false)
                return;

            hold.Active = false;
            _holds[index] = hold;

            if (_bound == false)
                return;

            ClearHold(index);
        }

        public bool TryChainTip(string name, out Vector3 worldPosition, out Quaternion worldRotation)
        {
            worldPosition = Vector3.zero;
            worldRotation = Quaternion.identity;

            if (TryChain(name, out int index, out ArtConnectionAsset asset) == false)
                return false;

            if (asset == null || index < 0 || index >= _connections.Length || _connections[index] == null)
                return false;

            ArtConnectionChain chain = _connections[index].Chain;

            if (chain.Count <= 0)
                return false;

            Transform space = _chains[index].Space != null ? _chains[index].Space : _chains[index].Host;

            if (space == null)
                return false;

            int tip = chain.Count - 1;
            worldPosition = space.TransformPoint(chain.Positions[tip]);
            worldRotation = space.rotation * chain.Rotations[tip];
            return true;
        }

        public bool TryViewSpace(out Transform viewSpace)
        {
            for (int i = 0; i < _bones.Length; i++)
            {
                Transform space = _bones[i].ViewSpace;

                if (space == null)
                    continue;

                viewSpace = space;
                return true;
            }

            viewSpace = null;
            return false;
        }

        internal void Assign(BoneSlot[] bones, FormSlot[] forms, DetailSlot[] details, ChainSlot[] chains, BillboardSlot[] billboards)
        {
            _bones = bones ?? new BoneSlot[0];
            _forms = forms ?? new FormSlot[0];
            _details = details ?? new DetailSlot[0];
            _chains = chains ?? new ChainSlot[0];
            _billboards = billboards ?? new BillboardSlot[0];
        }

        private void OnEnable()
        {
            if (Application.isPlaying == false)
                return;

            Bind();
        }

        private void OnDisable()
        {
            _motion.Stop();
            Release();
        }

        private void LateUpdate()
        {
            if (_bound == false)
                return;

            Camera camera = ViewCamera();

            if (camera == null)
                return;

            _motion.ApplyPoseBones();
            _motion.ApplyTransforms();
            _ticker.BeginFrame();
            bool cameraMatches = _ticker.CameraMatches(camera);

            using (_billboardsMarker.Auto())
                TickBillboards(camera);

            if (_motion.FormsDue || cameraMatches == false || BonesMatch() == false || SpacesMatch() == false)
            {
                _ticker.RememberCamera(camera);

                using (_formsMarker.Auto())
                    TickForms(camera);
            }

            _motion.PushDetails();

            using (_detailsMarker.Auto())
                TickDetails();

            _motion.PushChains();
            ApplyHolds();

            using (_chainsMarker.Auto())
                TickChains();

            _motion.Commit();
        }

        private void Bind()
        {
            _motion.Stop();
            Release();
            _ticker.Reset();
            _liveForms = new LiveForm[_forms.Length];

            for (int i = 0; i < _forms.Length; i++)
            {
                FormSlot slot = _forms[i];
                ArtForm form = new ArtForm(slot.Form, slot.Filter, slot.Renderer);
                form.Configure(slot.Asset, slot.Material, null, slot.ViewSpace);
                form.Driven = true;
                form.Rebind();
                LiveForm live = new LiveForm
                {
                    Form = form,
                    ViewSpace = slot.ViewSpace,
                    Bone = BoneTransform(slot.BoneIndex)
                };
                _liveForms[i] = live;
            }

            _detailNodes = new ArtDetailNode[_details.Length];

            for (int i = 0; i < _details.Length; i++)
            {
                DetailSlot slot = _details[i];
                ArtDetailNode node = new ArtDetailNode(slot.Detail);
                node.Configure(FormAt(slot.FormIndex), slot.Asset, slot.Binding, slot.Mask);
                node.Refresh();
                _detailNodes[i] = node;
            }

            _connections = new ArtConnection[_chains.Length];

            for (int i = 0; i < _chains.Length; i++)
            {
                ChainSlot slot = _chains[i];
                int identity = slot.Host != null ? slot.Host.GetInstanceID() : i;
                ArtConnection connection = new ArtConnection(identity);
                Transform space = slot.Space != null ? slot.Space : slot.Host;
                connection.Configure(slot.Asset, space, slot.Material);
                _connections[i] = connection;
            }

            _motion.Bind(transform, _bones, _forms, _details, _detailNodes, _chains, _connections);
            _bound = true;
        }

        private void Release()
        {
            for (int i = 0; i < _liveForms.Length; i++)
            {
                ArtForm form = _liveForms[i].Form;

                if (form == null)
                    continue;

                SilhouetteCache.Release(form.Id);
                form.Dispose();
            }

            for (int i = 0; i < _detailNodes.Length; i++)
            {
                if (_detailNodes[i] != null)
                    _detailNodes[i].Dispose();
            }

            for (int i = 0; i < _connections.Length; i++)
            {
                if (_connections[i] != null)
                    _connections[i].Dispose();
            }

            _liveForms = new LiveForm[0];
            _detailNodes = new ArtDetailNode[0];
            _connections = new ArtConnection[0];
            _motion.Release();
            _directionHold.Reset();
            _bound = false;
        }

        private void TickBillboards(Camera camera)
        {
            Transform cameraTransform = camera.transform;

            for (int i = 0; i < _billboards.Length; i++)
            {
                Transform card = _billboards[i].Root;
                ArtBillboard.Apply(card, cameraTransform);
                ApplyCardRoll(card);
            }
        }

        private void ApplyCardRoll(Transform card)
        {
            if (card == null)
                return;

            float roll;

            if (_motion.TryPoseRoll(card.parent, out roll) == false)
                return;

            ArtMeshPoseMath.ApplyCardRoll(card, roll);
        }

        private void TickForms(Camera camera)
        {
            for (int i = 0; i < _liveForms.Length; i++)
            {
                ref LiveForm slot = ref _liveForms[i];
                float boneYaw;
                float bonePitch;
                _ticker.ReadBone(slot.Bone, slot.ViewSpace, out boneYaw, out bonePitch);
                _motion.AddView(slot.Bone, ref boneYaw, ref bonePitch);
                RememberSpace(ref slot);
                slot.BoneYaw = boneYaw;
                slot.BonePitch = bonePitch;
                slot.HasBoneSample = true;

                if (slot.Form == null || slot.Form.ViewSource != null)
                    continue;

                Transform fallback = slot.Form.Transform;
                Transform space = slot.ViewSpace;
                Vector3 cameraDirection = _ticker.DirectionFor(space, camera, fallback);
                int spaceId = space != null ? space.GetInstanceID() : 0;
                cameraDirection = _directionHold.Filter(spaceId, cameraDirection);
                Vector3 direction = ArtViewBone.Combine(cameraDirection, boneYaw, bonePitch);
                slot.Form.ApplyDirection(direction);
            }
        }

        private void TickDetails()
        {
            for (int i = 0; i < _detailNodes.Length; i++)
            {
                if (_detailNodes[i] != null)
                    _detailNodes[i].Follow();
            }
        }

        private void TickChains()
        {
            for (int i = 0; i < _connections.Length; i++)
            {
                if (_connections[i] != null)
                    _connections[i].Rebuild();
            }
        }

        private void EnsureHolds()
        {
            if (_holds.Length == _chains.Length)
                return;

            _holds = new Hold[_chains.Length];
        }

        private void StoreHold(int index, Vector3[] worldPositions, Quaternion[] worldRotations, int count)
        {
            Hold hold = _holds[index];

            if (hold.Positions == null || hold.Positions.Length < count)
            {
                hold.Positions = new Vector3[count];
                hold.Rotations = new Quaternion[count];
            }

            for (int i = 0; i < count; i++)
            {
                hold.Positions[i] = worldPositions[i];
                hold.Rotations[i] = worldRotations[i];
            }

            hold.Count = count;
            hold.Active = true;
            _holds[index] = hold;
        }

        private void ApplyHolds()
        {
            EnsureHolds();

            int count = _holds.Length;

            if (_connections.Length < count)
                count = _connections.Length;

            for (int i = 0; i < count; i++)
            {
                if (_holds[i].Active)
                {
                    ApplyHold(i, false);
                    continue;
                }

                if (_holds[i].Applied)
                    ClearHold(i);
            }
        }

        private void ApplyHold(int index, bool rebuild)
        {
            if (index < 0 || index >= _connections.Length || _connections[index] == null)
                return;

            Hold hold = _holds[index];
            Transform space = Mount(index);

            if (space == null || hold.Count <= 0)
                return;

            if (_holdLocalPositions.Length < hold.Count)
            {
                _holdLocalPositions = new Vector3[hold.Count];
                _holdLocalRotations = new Quaternion[hold.Count];
            }

            Quaternion inverse = Quaternion.Inverse(space.rotation);

            for (int i = 0; i < hold.Count; i++)
            {
                _holdLocalPositions[i] = space.InverseTransformPoint(hold.Positions[i]);
                _holdLocalRotations[i] = inverse * hold.Rotations[i];
            }

            _connections[index].SetSpacePose(_holdLocalPositions, _holdLocalRotations, hold.Count);
            hold.Applied = true;
            _holds[index] = hold;

            if (rebuild)
                _connections[index].Rebuild();
        }

        private void ClearHold(int index)
        {
            if (index >= 0 && index < _connections.Length && _connections[index] != null)
            {
                _connections[index].ClearSpacePose();
                _connections[index].Rebuild();
            }

            Hold hold = _holds[index];
            hold.Applied = false;
            _holds[index] = hold;
        }

        private Transform Mount(int index)
        {
            if (index < 0 || index >= _chains.Length)
                return null;

            if (_chains[index].Space != null)
                return _chains[index].Space;

            return _chains[index].Host;
        }

        private ArtForm FormAt(int index)
        {
            if (index < 0 || index >= _liveForms.Length)
                return null;

            return _liveForms[index].Form;
        }

        private Transform BoneTransform(int index)
        {
            if (index < 0 || index >= _bones.Length)
                return null;

            return _bones[index].Bone;
        }

        private Camera ViewCamera()
        {
            _camera = ViewCameras.Resolve(_camera);
            return _camera;
        }

        private bool BonesMatch()
        {
            for (int i = 0; i < _liveForms.Length; i++)
            {
                ref LiveForm slot = ref _liveForms[i];

                if (slot.HasBoneSample == false)
                    return false;

                float yaw;
                float pitch;
                _ticker.ReadBone(slot.Bone, slot.ViewSpace, out yaw, out pitch);

                if (AngleMath.Matches(yaw, slot.BoneYaw) == false || AngleMath.Matches(pitch, slot.BonePitch) == false)
                    return false;
            }

            return true;
        }

        private bool SpacesMatch()
        {
            for (int i = 0; i < _liveForms.Length; i++)
            {
                LiveForm slot = _liveForms[i];

                if (slot.HasSpaceSample == false)
                    return false;

                Transform space = slot.ViewSpace;

                if (space == null && slot.Form != null)
                    space = slot.Form.Transform;

                if (space == null)
                    continue;

                if (space.position != slot.SpacePosition || space.rotation != slot.SpaceRotation)
                    return false;
            }

            return true;
        }

        private static void RememberSpace(ref LiveForm slot)
        {
            Transform space = slot.ViewSpace;

            if (space == null && slot.Form != null)
                space = slot.Form.Transform;

            if (space == null)
            {
                slot.HasSpaceSample = false;
                return;
            }

            slot.SpacePosition = space.position;
            slot.SpaceRotation = space.rotation;
            slot.HasSpaceSample = true;
        }

        private static bool TryNamed(BoneSlot[] slots, string name, out int index)
        {
            index = -1;

            if (name == null || slots == null)
                return false;

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Name != name)
                    continue;

                index = i;
                return true;
            }

            return false;
        }

        [Serializable]
        public struct BoneSlot
        {
            public string Name;
            public Transform Pose;
            public Transform Bone;
            public Transform ViewSpace;
        }

        [Serializable]
        public struct FormSlot
        {
            public Transform Form;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public ArtFormsAsset Asset;
            public Material Material;
            public Transform ViewSpace;
            public int BoneIndex;
        }

        [Serializable]
        public struct DetailSlot
        {
            public Transform Detail;
            public int FormIndex;
            public ArtDetailAsset Asset;
            public ArtDetailBinding Binding;
            public ArtDetailMaskSettings Mask;
        }

        [Serializable]
        public struct ChainSlot
        {
            public string Name;
            public ArtConnectionAsset Asset;
            public Transform Space;
            public Material Material;
            public Transform Host;
        }

        [Serializable]
        public struct BillboardSlot
        {
            public Transform Root;
        }

        private struct Hold
        {
            public Vector3[] Positions;
            public Quaternion[] Rotations;
            public int Count;
            public bool Active;
            public bool Applied;
        }

        private struct LiveForm
        {
            public ArtForm Form;
            public Transform Bone;
            public Transform ViewSpace;
            public float BoneYaw;
            public float BonePitch;
            public bool HasBoneSample;
            public Vector3 SpacePosition;
            public Quaternion SpaceRotation;
            public bool HasSpaceSample;
        }
    }
}
