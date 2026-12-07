using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Источник позы детали. Окно вызывает Refresh. Если источник не задан, берётся направление цели.
    /// </summary>
    public interface IArtDetailPoseSource
    {
        public ArtDetailPose Resolve(ArtDetailAsset asset, ArtFormsRenderer target, ArtDetailPoseBlender blender);
    }
}
