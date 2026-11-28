using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>Игровой режим: поза по направлению цели (yaw/pitch ArtFormsRenderer), виды смешиваются.</summary>
    public sealed class DirectionPoseSource : IArtDetailPoseSource
    {
        public ArtDetailPose Resolve(ArtDetailAsset asset, ArtFormsRenderer target, ArtDetailPoseBlender blender)
        {
            return blender.Blend(asset, target.Yaw, target.Pitch);
        }
    }
}
