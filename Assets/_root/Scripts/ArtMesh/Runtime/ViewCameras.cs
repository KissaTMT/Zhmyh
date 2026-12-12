using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Единственное место, где вид берёт Camera.main.
    /// Свой провайдер подставляют сплит-экран и кат-сцена.
    /// </summary>
    public interface IViewCameraProvider
    {
        Camera Camera { get; }
    }

    public static class ViewCameras
    {
        public static IViewCameraProvider Provider { get; set; }

        public static Camera Resolve(Camera current)
        {
            if (current != null && current.isActiveAndEnabled)
                return current;

            if (Provider != null)
            {
                Camera provided = Provider.Camera;

                if (provided != null && provided.isActiveAndEnabled)
                    return provided;
            }

            return Camera.main;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Provider = null;
        }
    }
}
