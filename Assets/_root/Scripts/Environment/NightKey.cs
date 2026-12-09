using UnityEngine;

namespace _root.Scripts.Environment
{
    [ExecuteAlways]
    public sealed class NightKey : MonoBehaviour
    {
        private static readonly int MoonDirectionId = Shader.PropertyToID("_PaintedMoonDirection");

        private void OnEnable()
        {
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            Vector3 towardMoon = -transform.forward;
            Shader.SetGlobalVector(MoonDirectionId, new Vector4(towardMoon.x, towardMoon.y, towardMoon.z, 0f));
        }
    }
}
