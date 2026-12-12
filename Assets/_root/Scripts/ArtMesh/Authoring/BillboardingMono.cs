using _root.Scripts.ArtMesh.Runtime;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Authoring
{
    /// <summary>
    /// Оболочка билборда на болванке. Крутит свой Transform.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    public class BillboardingMono : MonoBehaviour
    {
        public const int EXECUTION_ORDER = -10;

        private bool _driven;

        public bool Driven
        {
            get => _driven;
            set => _driven = value;
        }

        private void LateUpdate()
        {
            if (_driven)
                return;

            Camera camera = ViewCameras.Resolve(null);

            if (camera == null)
                return;

            ArtBillboard.Apply(transform, camera.transform);
        }
    }
}
