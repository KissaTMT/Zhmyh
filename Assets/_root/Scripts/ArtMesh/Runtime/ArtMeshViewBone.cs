using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Кость вида прямого ребёнка сборки. Yaw и pitch читаются относительно viewSpace.
    /// Нулевые углы означают направление камеры как есть. Отдельной кости pitch нет.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ArtMesh/View Bone")]
    public sealed class ArtMeshViewBone : MonoBehaviour
    {
        private const float MIN_DIRECTION_SQR = 1e-8f;
        private const float PARALLEL_DOT = 0.999f;

        [SerializeField] private Transform _bone;

        public Transform Bone => _bone;

        public void Read(Transform viewSpace, out float yaw, out float pitch)
        {
            if (_bone == null || viewSpace == null)
            {
                yaw = 0f;
                pitch = 0f;
                return;
            }

            Vector3 forward = viewSpace.InverseTransformDirection(_bone.forward);
            ArtFormsViewDirection.ToAngles(forward, out yaw, out pitch);
        }

        public void SetAngles(Transform viewSpace, float yaw, float pitch)
        {
            if (_bone == null || viewSpace == null)
                return;

            Vector3 forward = viewSpace.TransformDirection(ArtFormsViewDirection.FromAngles(yaw, pitch));

            if (forward.sqrMagnitude <= MIN_DIRECTION_SQR)
                return;

            Vector3 up = viewSpace.up;

            if (Mathf.Abs(Vector3.Dot(forward.normalized, up)) >= PARALLEL_DOT)
                up = viewSpace.right;

            _bone.rotation = Quaternion.LookRotation(forward, up);
        }
    }
}
