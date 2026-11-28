using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.Legacy
{
    /// <summary>
    /// Крутит визуал по yaw камеры. Направление персонажа остаётся на родителе.
    /// </summary>
    [ExecuteAlways]
    public class BillboardingMono : MonoBehaviour
    {
        public bool IsTesting;
        public Transform RefTransform;
        public Transform Root;

        private const float OPPOSITE_YAW = 180f;

        private void Awake()
        {
            Cache();
        }

        private void Update()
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
