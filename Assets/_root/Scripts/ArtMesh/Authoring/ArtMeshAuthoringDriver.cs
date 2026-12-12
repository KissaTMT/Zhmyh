using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Authoring
{
    /// <summary>
    /// Предпросмотр болванки. Список частей собирает один раз и дальше идёт по индексам.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtMeshAuthoringDriver.EXECUTION_ORDER)]
    [AddComponentMenu("ArtMesh/Authoring Driver")]
    public sealed class ArtMeshAuthoringDriver : MonoBehaviour
    {
        public const int EXECUTION_ORDER = -5;

        private Card[] _cards = new Card[0];
        private ArtFormsRenderer[] _forms = new ArtFormsRenderer[0];
        private ArtDetail[] _details = new ArtDetail[0];
        private ArtConnectionPreview[] _connections = new ArtConnectionPreview[0];
        private BillboardingMono[] _billboards = new BillboardingMono[0];
        private readonly ViewTicker _ticker = new ViewTicker();
        private int _childCount = -1;
        private Camera _camera;

        private void OnEnable()
        {
            Bind();
        }

        private void OnDisable()
        {
            Release();
        }

        private void LateUpdate()
        {
            if (ChildCountChanged())
                Bind();

            if (_forms.Length == 0)
                return;

            Camera camera = ViewCamera();

            if (camera == null)
                return;

            _ticker.BeginFrame();
            bool cameraMatches = Application.isPlaying && _ticker.CameraMatches(camera);
            bool preview = ArtMeshMotionPreview.IsActive;

            if (preview)
            {
                ArtMeshMotionPreview.ApplyPoseBones(transform);
                ArtMeshMotionPreview.ApplyForms(transform, _forms);
            }

            TickBillboards(camera);

            if (preview || cameraMatches == false || BonesMatch() == false || SpacesMatch() == false)
            {
                _ticker.RememberCamera(camera);
                TickForms(camera);
            }

            if (preview)
                ArtMeshMotionPreview.PushDetails(transform, _details);

            TickDetails();

            if (preview)
            {
                ArtMeshMotionPreview.ApplyParts(transform, _details);
                ArtMeshMotionPreview.PushChains(_connections);
            }

            TickConnections();
        }

        private void Bind()
        {
            Release();
            _ticker.Reset();
            _forms = GetComponentsInChildren<ArtFormsRenderer>(true);
            _details = GetComponentsInChildren<ArtDetail>(true);
            _connections = GetComponentsInChildren<ArtConnectionPreview>(true);
            _billboards = GetComponentsInChildren<BillboardingMono>(true);
            _cards = new Card[_forms.Length];

            for (int i = 0; i < _forms.Length; i++)
            {
                ArtFormsRenderer form = _forms[i];
                form.Form.Driven = true;
                Card card = new Card();
                card.Form = form;
                card.Bone = BoneOf(form);
                _cards[i] = card;
            }

            for (int i = 0; i < _billboards.Length; i++)
                _billboards[i].Driven = true;

            for (int i = 0; i < _connections.Length; i++)
                _connections[i].Driven = true;

            _childCount = transform.childCount;
        }

        private void Release()
        {
            for (int i = 0; i < _forms.Length; i++)
            {
                if (_forms[i] != null && _forms[i].Form != null)
                    _forms[i].Form.Driven = false;
            }

            for (int i = 0; i < _billboards.Length; i++)
            {
                if (_billboards[i] != null)
                    _billboards[i].Driven = false;
            }

            for (int i = 0; i < _connections.Length; i++)
            {
                if (_connections[i] != null)
                    _connections[i].Driven = false;
            }

            _forms = new ArtFormsRenderer[0];
            _details = new ArtDetail[0];
            _connections = new ArtConnectionPreview[0];
            _billboards = new BillboardingMono[0];
            _cards = new Card[0];
            _childCount = -1;
        }

        private bool ChildCountChanged()
        {
            return _childCount != transform.childCount;
        }

        private void TickBillboards(Camera camera)
        {
            Transform cameraTransform = camera.transform;

            for (int i = 0; i < _billboards.Length; i++)
            {
                BillboardingMono billboard = _billboards[i];

                if (billboard == null)
                    continue;

                Transform card = billboard.transform;
                ArtBillboard.Apply(card, cameraTransform);
                ApplyCardRoll(card);
            }
        }

        private void ApplyCardRoll(Transform card)
        {
            float roll;

            if (ArtMeshMotionPreview.TryPoseRoll(transform, card.parent, out roll) == false)
                return;

            ArtMeshPoseMath.ApplyCardRoll(card, roll);
        }

        private void TickForms(Camera camera)
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                ref Card card = ref _cards[i];

                if (card.Form == null)
                    continue;

                ArtForm form = card.Form.Form;
                Transform viewSpace = card.Form.ViewSpace;
                float boneYaw;
                float bonePitch;
                Transform bone = card.Bone != null ? card.Bone.Bone : null;
                _ticker.ReadBone(bone, viewSpace, out boneYaw, out bonePitch);
                ArtMeshMotionPreview.AddView(transform, bone, ref boneYaw, ref bonePitch);
                RememberSpace(ref card, viewSpace, form.Transform);
                card.BoneYaw = boneYaw;
                card.BonePitch = bonePitch;
                card.HasBoneSample = true;

                if (form.ViewSource != null)
                    continue;

                Vector3 cameraDirection = _ticker.DirectionFor(viewSpace, camera, form.Transform);
                form.ApplyDirection(ArtViewBone.Combine(cameraDirection, boneYaw, bonePitch));
            }
        }

        private void TickDetails()
        {
            for (int i = 0; i < _details.Length; i++)
            {
                if (_details[i] != null)
                    _details[i].Node.Follow();
            }
        }

        private void TickConnections()
        {
            for (int i = 0; i < _connections.Length; i++)
            {
                if (_connections[i] != null)
                    _connections[i].Rebuild();
            }
        }

        private ArtMeshViewBone BoneOf(ArtFormsRenderer form)
        {
            Transform cursor = form.transform;

            if (cursor == transform)
                return GetComponent<ArtMeshViewBone>();

            while (cursor != null && cursor.parent != transform)
                cursor = cursor.parent;

            if (cursor == null || cursor.parent != transform)
                return null;

            return cursor.GetComponent<ArtMeshViewBone>();
        }

        private Camera ViewCamera()
        {
            _camera = ViewCameras.Resolve(_camera);
            return _camera;
        }

        private bool BonesMatch()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                ref Card card = ref _cards[i];

                if (card.Form == null || card.HasBoneSample == false)
                    return false;

                float yaw;
                float pitch;
                Transform bone = card.Bone != null ? card.Bone.Bone : null;
                _ticker.ReadBone(bone, card.Form.ViewSpace, out yaw, out pitch);

                if (AngleMath.Matches(yaw, card.BoneYaw) == false || AngleMath.Matches(pitch, card.BonePitch) == false)
                    return false;
            }

            return true;
        }

        private bool SpacesMatch()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                Card card = _cards[i];

                if (card.Form == null || card.HasSpaceSample == false)
                    return false;

                Transform space = card.Form.ViewSpace != null ? card.Form.ViewSpace : card.Form.transform;

                if (space.position != card.SpacePosition || space.rotation != card.SpaceRotation)
                    return false;
            }

            return true;
        }

        private static void RememberSpace(ref Card card, Transform viewSpace, Transform fallback)
        {
            Transform space = viewSpace != null ? viewSpace : fallback;
            card.SpacePosition = space.position;
            card.SpaceRotation = space.rotation;
            card.HasSpaceSample = true;
        }

        private struct Card
        {
            public ArtFormsRenderer Form;
            public ArtMeshViewBone Bone;
            public float BoneYaw;
            public float BonePitch;
            public bool HasBoneSample;
            public Vector3 SpacePosition;
            public Quaternion SpaceRotation;
            public bool HasSpaceSample;
        }
    }
}
