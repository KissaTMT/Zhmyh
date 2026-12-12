using UnityEngine;
using _root.Scripts.ArtMesh.Runtime;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>Игровой режим: направление берётся от камеры, виды смешиваются по нему.</summary>
    public sealed class CameraViewSource : IArtFormsViewSource
    {
        public Camera Camera; // null = Camera.main
        public Transform Space; // оси, в которых считается направление; null = сама деталь

        private const float MIN_DIRECTION_SQR_MAGNITUDE = 1e-12f;

        private Vector3 _last = Vector3.forward;

        public Vector3 Resolve(ArtFormsAsset asset, Transform part, ArtFormsViewBlender blender, ArtFormsState state)
        {
            Camera cam = Camera != null ? Camera : ViewCameras.Resolve(null);

            if (cam != null)
                _last = ArtFormsViewDirection.FromCamera(cam, part, Space);

            if (_last.sqrMagnitude > MIN_DIRECTION_SQR_MAGNITUDE)
                _last.Normalize();
            else
                _last = Vector3.forward;

            blender.Blend(asset, _last, state);
            return _last;
        }
    }
}
