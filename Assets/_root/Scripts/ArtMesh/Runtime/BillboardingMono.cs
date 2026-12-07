using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Крутит свой Transform по yaw камеры. На выбор вида не влияет.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(BillboardingMono.EXECUTION_ORDER)]
    public class BillboardingMono : MonoBehaviour
    {
        public const int EXECUTION_ORDER = -10;

        private const float OPPOSITE_YAW = 180f;

        public bool IsTesting;
        public Transform RefTransform;
        public Transform Root;

        private void Awake()
        {
            Cache();
        }

        private void LateUpdate()
        {
            Cache();

            if (RefTransform == null || Root == null)
                return;

            float yaw = IsTesting ? OPPOSITE_YAW - RefTransform.eulerAngles.y : RefTransform.eulerAngles.y;
            Vector3 local = Root.localEulerAngles;
            float parentYaw = Root.parent != null ? Root.parent.eulerAngles.y : 0f;
            local.y = yaw - parentYaw;
            Root.localEulerAngles = local;
        }

        private void Cache()
        {
            if (RefTransform == null && Camera.main != null)
                RefTransform = Camera.main.transform;

            if (Root == null)
                Root = transform;
        }
    }
}
