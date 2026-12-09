using _root.Scripts.ArtMesh.Runtime;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Authoring
{
    /// <summary>
    /// Кость вида на болванке. Углы читает и пишет ArtViewBone.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ArtMesh/View Bone")]
    public sealed class ArtMeshViewBone : MonoBehaviour
    {
        [SerializeField] private Transform _bone;

        public Transform Bone => _bone;

        public void Read(Transform viewSpace, out float yaw, out float pitch)
        {
            ArtViewBone.Read(_bone, viewSpace, out yaw, out pitch);
        }

        public void SetAngles(Transform viewSpace, float yaw, float pitch)
        {
            ArtViewBone.SetAngles(_bone, viewSpace, yaw, pitch);
        }
    }
}
