using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Камера, кости и пространства кадра. Без компонентов: оба драйвера спрашивают, какие формы пересчитать.
    /// Углы одной кости за кадр читаются один раз.
    /// </summary>
    public sealed class ViewTicker
    {
        private const int SPACE_GROWTH = 2;
        private const int BONE_GROWTH = 2;

        private BoneSample[] _boneSamples = new BoneSample[0];
        private int _boneSampleCount;
        private int[] _spaceIds = new int[1];
        private Vector3[] _spaceDirections = new Vector3[1];
        private int _spaceCount;
        private Vector3 _cameraPosition;
        private Quaternion _cameraRotation;
        private bool _hasCamera;

        public void BeginFrame()
        {
            _boneSampleCount = 0;
            _spaceCount = 0;
        }

        public void Reset()
        {
            BeginFrame();
            _hasCamera = false;
        }

        public bool CameraMatches(Camera camera)
        {
            if (_hasCamera == false || camera == null)
                return false;

            Transform cameraTransform = camera.transform;
            return cameraTransform.position == _cameraPosition && cameraTransform.rotation == _cameraRotation;
        }

        public void RememberCamera(Camera camera)
        {
            if (camera == null)
                return;

            Transform cameraTransform = camera.transform;
            _cameraPosition = cameraTransform.position;
            _cameraRotation = cameraTransform.rotation;
            _hasCamera = true;
        }

        public void ReadBone(Transform bone, Transform viewSpace, out float yaw, out float pitch)
        {
            int boneId = bone != null ? bone.GetInstanceID() : 0;
            int spaceId = viewSpace != null ? viewSpace.GetInstanceID() : 0;

            for (int i = 0; i < _boneSampleCount; i++)
            {
                if (_boneSamples[i].BoneId != boneId || _boneSamples[i].SpaceId != spaceId)
                    continue;

                yaw = _boneSamples[i].Yaw;
                pitch = _boneSamples[i].Pitch;
                return;
            }

            ArtViewBone.Read(bone, viewSpace, out yaw, out pitch);

            if (_boneSampleCount == _boneSamples.Length)
            {
                int next = _boneSamples.Length == 0 ? BONE_GROWTH : _boneSamples.Length * BONE_GROWTH;
                BoneSample[] grown = new BoneSample[next];

                for (int i = 0; i < _boneSampleCount; i++)
                    grown[i] = _boneSamples[i];

                _boneSamples = grown;
            }

            BoneSample sample = new BoneSample();
            sample.BoneId = boneId;
            sample.SpaceId = spaceId;
            sample.Yaw = yaw;
            sample.Pitch = pitch;
            _boneSamples[_boneSampleCount] = sample;
            _boneSampleCount += 1;
        }

        public Vector3 DirectionFor(Transform viewSpace, Camera camera, Transform fallback)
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

        private struct BoneSample
        {
            public int BoneId;
            public int SpaceId;
            public float Yaw;
            public float Pitch;
        }
    }
}
