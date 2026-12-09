using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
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

        private const float ANGLE_MATCH_DEGREES = 0.25f;
        private const int SPACE_GROWTH = 2;

        private Card[] _cards = new Card[0];
        private ArtFormsRenderer[] _forms = new ArtFormsRenderer[0];
        private ArtDetail[] _details = new ArtDetail[0];
        private ArtConnectionPreview[] _connections = new ArtConnectionPreview[0];
        private BillboardingMono[] _billboards = new BillboardingMono[0];
        private int[] _spaceIds = new int[1];
        private Vector3[] _spaceDirections = new Vector3[1];
        private int _spaceCount;
        private int _childCount = -1;
        private Camera _camera;
        private Vector3 _cameraPosition;
        private Quaternion _cameraRotation;
        private bool _hasCamera;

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

            bool cameraMatches = Application.isPlaying && CameraMatches(camera);
            TickBillboards(camera);

            if (cameraMatches == false || BonesMatch() == false || SpacesMatch() == false)
            {
                RememberCamera(camera);
                TickForms(camera);
            }

            TickDetails();
            TickConnections();
        }

        private void Bind()
        {
            Release();
            _forms = GetComponentsInChildren<ArtFormsRenderer>(true);
            _details = GetComponentsInChildren<ArtDetail>(true);
            _connections = GetComponentsInChildren<ArtConnectionPreview>(true);
            _billboards = GetComponentsInChildren<BillboardingMono>(true);
            _cards = new Card[_forms.Length];
            _spaceIds = new int[Mathf.Max(_forms.Length, 1)];
            _spaceDirections = new Vector3[Mathf.Max(_forms.Length, 1)];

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
            _hasCamera = false;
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

                ArtBillboard.Apply(billboard.transform, cameraTransform);
            }
        }

        private void TickForms(Camera camera)
        {
            _spaceCount = 0;

            for (int i = 0; i < _cards.Length; i++)
            {
                Card card = _cards[i];

                if (card.Form == null)
                    continue;

                ArtForm form = card.Form.Form;
                Transform viewSpace = card.Form.ViewSpace;
                float boneYaw;
                float bonePitch;
                ReadBone(card, viewSpace, out boneYaw, out bonePitch);
                RememberSpace(ref card, viewSpace, form.Transform);
                card.BoneYaw = boneYaw;
                card.BonePitch = bonePitch;
                card.HasBoneSample = true;
                _cards[i] = card;

                if (form.ViewSource != null)
                    continue;


                Vector3 cameraDirection = DirectionFor(viewSpace, camera, form.Transform);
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
            for (int i = 0; i < _cards.Length; i++)
            {
                Card card = _cards[i];

                if (card.Form == null || card.HasBoneSample == false)
                    return false;

                float yaw;
                float pitch;
                ReadBone(card, card.Form.ViewSpace, out yaw, out pitch);

                if (AngleMatches(yaw, card.BoneYaw) == false || AngleMatches(pitch, card.BonePitch) == false)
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

        private static void ReadBone(Card card, Transform viewSpace, out float yaw, out float pitch)
        {
            if (card.Bone == null)
            {
                yaw = 0f;
                pitch = 0f;
                return;
            }

            card.Bone.Read(viewSpace, out yaw, out pitch);
        }

        private static void RememberSpace(ref Card card, Transform viewSpace, Transform fallback)
        {
            Transform space = viewSpace != null ? viewSpace : fallback;
            card.SpacePosition = space.position;
            card.SpaceRotation = space.rotation;
            card.HasSpaceSample = true;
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

        private static bool AngleMatches(float current, float previous)
        {
            return Mathf.Abs(Mathf.DeltaAngle(current, previous)) <= ANGLE_MATCH_DEGREES;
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
