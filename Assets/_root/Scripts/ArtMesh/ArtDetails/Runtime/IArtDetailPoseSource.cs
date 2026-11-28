using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Источник позы детали. Окно вызывает Refresh. Если источник не задан, берётся направление цели.
    /// </summary>
    public interface IArtDetailPoseSource
    {
        public ArtDetailPose Resolve(ArtDetailAsset asset, ArtFormsRenderer target, ArtDetailPoseBlender blender);
    }
}
