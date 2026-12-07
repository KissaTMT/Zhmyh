using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Точка входа сборки. Считает направление камеры один раз на каждый viewSpace,
    /// прибавляет yaw и pitch кости прямого ребёнка и отдаёт сумму только его формам.
    /// Пока камера и кости те же, формы не трогает.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    [AddComponentMenu("ArtMesh/View Driver")]
    public sealed class ArtMeshViewDriver : MonoBehaviour
    {
        public const int EXECUTION_ORDER = -5;

        private const float FULL_TURN = 360f;
        private const float MIN_PITCH = -90f;
        private const float MAX_PITCH = 90f;
        private const float ANGLE_MATCH_DEGREES = 0.25f;

        private Slot[] _slots = new Slot[0];
        private int[] _spaceIds = new int[0];
        private Vector3[] _spaceDirections = new Vector3[0];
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
            if (NeedsBind())
                Bind();

            if (_slots.Length == 0)
                return;

            Camera camera = ViewCamera();

            if (camera == null)
                return;

            bool cameraMatches = CameraMatches(camera);
            bool bonesMatch = BonesMatch();
            bool spacesMatch = SpacesMatch();

            if (Application.isPlaying && cameraMatches && bonesMatch && spacesMatch)
                return;

            RememberCamera(camera);
            _spaceCount = 0;

            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                float boneYaw;
                float bonePitch;
                ReadBone(slot, out boneYaw, out bonePitch);
                RememberSpace(ref slot);
                slot.BoneYaw = boneYaw;
                slot.BonePitch = bonePitch;
                slot.HasBoneSample = true;

                if (slot.Renderer == null || slot.Renderer.ViewSource != null)
                {
                    _slots[i] = slot;
                    continue;
                }

                Vector3 cameraDirection = DirectionFor(slot.ViewSpace, camera, slot.Renderer.transform);
                Vector3 direction = AddBone(cameraDirection, boneYaw, bonePitch);
                slot.Renderer.ApplyDirection(direction);
                _slots[i] = slot;
            }
        }

        private void Bind()
        {
            Release();
            ArtFormsRenderer[] renderers = GetComponentsInChildren<ArtFormsRenderer>(true);
            _slots = new Slot[renderers.Length];
            _spaceIds = new int[Mathf.Max(renderers.Length, 1)];
            _spaceDirections = new Vector3[Mathf.Max(renderers.Length, 1)];

            for (int i = 0; i < renderers.Length; i++)
            {
                ArtFormsRenderer renderer = renderers[i];
                Slot slot = new Slot();
                slot.Renderer = renderer;
                slot.Bone = BoneOf(renderer);
                slot.ViewSpace = renderer.ViewSpace;
                renderer.UseDriver(true);
                _slots[i] = slot;
            }

            _childCount = transform.childCount;
            _hasCamera = false;
        }

        private void Release()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Renderer != null)
                    _slots[i].Renderer.UseDriver(false);
            }

            _slots = new Slot[0];
            _childCount = -1;
        }

        private bool NeedsBind()
        {
            if (_childCount != transform.childCount)
                return true;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Renderer == null)
                    return true;
            }

            return false;
        }

        private ArtMeshViewBone BoneOf(ArtFormsRenderer renderer)
        {
            Transform cursor = renderer.transform;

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
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];

                if (slot.HasBoneSample == false)
                    return false;

                float yaw;
                float pitch;
                ReadBone(slot, out yaw, out pitch);

                if (AngleMatches(yaw, slot.BoneYaw) == false || AngleMatches(pitch, slot.BonePitch) == false)
                    return false;
            }

            return true;
        }

        private bool SpacesMatch()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];

                if (slot.HasSpaceSample == false)
                    return false;

                Transform space = Frame(slot);

                if (space == null)
                    continue;

                if (space.position != slot.SpacePosition || space.rotation != slot.SpaceRotation)
                    return false;
            }

            return true;
        }

        private static void RememberSpace(ref Slot slot)
        {
            Transform space = Frame(slot);

            if (space == null)
            {
                slot.HasSpaceSample = false;
                return;
            }

            slot.SpacePosition = space.position;
            slot.SpaceRotation = space.rotation;
            slot.HasSpaceSample = true;
        }

        private static Transform Frame(Slot slot)
        {
            if (slot.ViewSpace != null)
                return slot.ViewSpace;

            if (slot.Renderer == null)
                return null;

            return slot.Renderer.transform;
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
            _spaceIds[_spaceCount] = id;
            _spaceDirections[_spaceCount] = direction;
            _spaceCount += 1;
            return direction;
        }

        private static void ReadBone(Slot slot, out float yaw, out float pitch)
        {
            if (slot.Bone == null)
            {
                yaw = 0f;
                pitch = 0f;
                return;
            }

            slot.Bone.Read(slot.ViewSpace, out yaw, out pitch);
        }

        private static Vector3 AddBone(Vector3 cameraDirection, float boneYaw, float bonePitch)
        {
            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(cameraDirection, out yaw, out pitch);
            yaw = Mathf.Repeat(yaw + boneYaw, FULL_TURN);
            pitch = Mathf.Clamp(pitch + bonePitch, MIN_PITCH, MAX_PITCH);
            return ArtFormsViewDirection.FromAngles(yaw, pitch);
        }

        private static bool AngleMatches(float current, float previous)
        {
            return Mathf.Abs(Mathf.DeltaAngle(current, previous)) <= ANGLE_MATCH_DEGREES;
        }

        private struct Slot
        {
            public ArtFormsRenderer Renderer;
            public ArtMeshViewBone Bone;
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
