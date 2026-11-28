using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>Направление задано углами (отладка, тесты, кат-сцены): виды смешиваются по нему.</summary>
    public sealed class ManualViewSource : IArtFormsViewSource
    {
        public float Yaw;
        public float Pitch;

        public ManualViewSource(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        public Vector3 Resolve(ArtFormsAsset asset, Transform part, ArtFormsViewBlender blender, ArtFormsState state)
        {
            Vector3 direction = ArtFormsViewDirection.FromAngles(Yaw, Pitch);
            blender.Blend(asset, direction, state);
            return direction;
        }
    }
}
