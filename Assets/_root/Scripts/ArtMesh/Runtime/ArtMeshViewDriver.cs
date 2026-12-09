using System;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Точка входа сборки. Слоты читает один раз, в кадре идёт по индексам.
    /// Пока камера, кости и viewSpace те же, формы не трогает.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    [AddComponentMenu("ArtMesh/View Driver")]
    public sealed class ArtMeshViewDriver : MonoBehaviour
    {
        public event Action DetailsApplied;

        public const int EXECUTION_ORDER = -5;

        private const float ANGLE_MATCH_DEGREES = 0.25f;
        private const int SPACE_GROWTH = 2;

        [SerializeField] private BoneSlot[] _bones = new BoneSlot[0];
        [SerializeField] private FormSlot[] _forms = new FormSlot[0];
        [SerializeField] private DetailSlot[] _details = new DetailSlot[0];
        [SerializeField] private ChainSlot[] _chains = new ChainSlot[0];
        [SerializeField] private BillboardSlot[] _billboards = new BillboardSlot[0];

        private LiveForm[] _liveForms = new LiveForm[0];
        private ArtDetailNode[] _detailNodes = new ArtDetailNode[0];
        private ArtConnection[] _connections = new ArtConnection[0];
        private int[] _spaceIds = new int[1];
        private Vector3[] _spaceDirections = new Vector3[1];
        private int _spaceCount;
        private Camera _camera;
        private Vector3 _cameraPosition;
        private Quaternion _cameraRotation;
        private bool _hasCamera;
        private bool _bound;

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

        public void SetViewAngles(int index, float yaw, float pitch)
        {
            if (index < 0 || index >= _bones.Length)
                return;

            ArtViewBone.SetAngles(_bones[index].Bone, _bones[index].ViewSpace, yaw, pitch);
        }

        public void SetChainPose(int index, Vector3[] positions, Quaternion[] rotations, int count)
        {
            if (index < 0 || index >= _connections.Length)
                return;

            _connections[index].SetPose(positions, rotations, count);
        }

        public void ClearChainPose(int index)
        {
            if (index < 0 || index >= _connections.Length)
                return;

            _connections[index].ClearPose();
        }

#if UNITY_EDITOR
        public void Assign(BoneSlot[] bones, FormSlot[] forms, DetailSlot[] details, ChainSlot[] chains, BillboardSlot[] billboards)
        {
            _bones = bones ?? new BoneSlot[0];
            _forms = forms ?? new FormSlot[0];
            _details = details ?? new DetailSlot[0];
            _chains = chains ?? new ChainSlot[0];
            _billboards = billboards ?? new BillboardSlot[0];
        }
#endif

        private void OnEnable()
        {
            if (Application.isPlaying == false)
                return;

            Bind();
        }

        private void OnDisable()
        {
            Release();
        }

        private void LateUpdate()
        {
            if (_bound == false)
                return;

            Camera camera = ViewCamera();

            if (camera == null)
                return;

            bool cameraMatches = CameraMatches(camera);
            TickBillboards(camera);

            if (cameraMatches == false || BonesMatch() == false || SpacesMatch() == false)
            {
                RememberCamera(camera);
                TickForms(camera);
            }

            TickDetails();

            if (DetailsApplied != null)
                DetailsApplied();

            TickChains();
        }

        private void Bind()
        {
            Release();
            _liveForms = new LiveForm[_forms.Length];
            _spaceIds = new int[Mathf.Max(_forms.Length, 1)];
            _spaceDirections = new Vector3[Mathf.Max(_forms.Length, 1)];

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

            _bound = true;
            _hasCamera = false;
        }

        private void Release()
        {
            for (int i = 0; i < _liveForms.Length; i++)
            {
                if (_liveForms[i].Form != null)
                    _liveForms[i].Form.Dispose();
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
            _bound = false;
        }

        private void TickBillboards(Camera camera)
        {
            Transform cameraTransform = camera.transform;

            for (int i = 0; i < _billboards.Length; i++)
            {
                BillboardSlot slot = _billboards[i];
                ArtBillboard.Apply(slot.Root, cameraTransform);
            }
        }

        private void TickForms(Camera camera)
        {
            _spaceCount = 0;

            for (int i = 0; i < _liveForms.Length; i++)
            {
                LiveForm slot = _liveForms[i];
                float boneYaw;
                float bonePitch;
                ArtViewBone.Read(slot.Bone, slot.ViewSpace, out boneYaw, out bonePitch);
                RememberSpace(ref slot);
                slot.BoneYaw = boneYaw;
                slot.BonePitch = bonePitch;
                slot.HasBoneSample = true;

                if (slot.Form == null || slot.Form.ViewSource != null)
                {
                    _liveForms[i] = slot;
                    continue;
                }

                Transform fallback = slot.Form.Transform;
                Vector3 cameraDirection = DirectionFor(slot.ViewSpace, camera, fallback);
                Vector3 direction = ArtViewBone.Combine(cameraDirection, boneYaw, bonePitch);
                slot.Form.ApplyDirection(direction);
                _liveForms[i] = slot;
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
            if (_camera == null || _camera.isActiveAndEnabled == false)
                _camera = Camera.main;

            return _camera;
        }

        private bool CameraMatches(Camera camera)
        {
            if (_hasCamera == false)
                return false;

            Transform cameraTransform = camera.transform;
            return cameraTransform.position == _cameraPosition && cameraTransform.rotation == _cameraRotation;
        }

        private void RememberCamera(Camera camera)
        {
            Transform cameraTransform = camera.transform;
            _cameraPosition = cameraTransform.position;
            _cameraRotation = cameraTransform.rotation;
            _hasCamera = true;
        }

        private bool BonesMatch()
        {
            for (int i = 0; i < _liveForms.Length; i++)
            {
                LiveForm slot = _liveForms[i];

                if (slot.HasBoneSample == false)
                    return false;

                float yaw;
                float pitch;
                ArtViewBone.Read(slot.Bone, slot.ViewSpace, out yaw, out pitch);

                if (AngleMatches(yaw, slot.BoneYaw) == false || AngleMatches(pitch, slot.BonePitch) == false)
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

        private Vector3 DirectionFor(Transform viewSpace, Camera camera, Transform fallback)
        {
            int id = viewSpace != null ? viewSpace.GetInstanceID() : 0;

            for (int i = 0; i < _spaceCount; i++)
            {
                if (_spaceIds[i] == id)
                    return _spaceDirections[i];
            }

            Transform frame = viewSpace != null ? viewSpace : fallback;
            Vector3 direction = ArtFormsViewDirection.FromCamera(camera, frame, frame);

            if (_spaceCount == _spaceIds.Length)
            {
                int next = _spaceIds.Length * SPACE_GROWTH;
                int[] ids = new int[next];
                Vector3[] directions = new Vector3[next];

                for (int i = 0; i < _spaceCount; i++)
                {
                    ids[i] = _spaceIds[i];
                    directions[i] = _spaceDirections[i];
                }

                _spaceIds = ids;
                _spaceDirections = directions;
            }

            _spaceIds[_spaceCount] = id;
            _spaceDirections[_spaceCount] = direction;
            _spaceCount += 1;
            return direction;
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

        private static bool AngleMatches(float current, float previous)
        {
            return Mathf.Abs(Mathf.DeltaAngle(current, previous)) <= ANGLE_MATCH_DEGREES;
        }

        [Serializable]
        public struct BoneSlot
        {
            public string Name;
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
