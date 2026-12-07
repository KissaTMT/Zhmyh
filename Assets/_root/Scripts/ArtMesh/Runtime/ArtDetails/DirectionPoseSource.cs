using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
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
