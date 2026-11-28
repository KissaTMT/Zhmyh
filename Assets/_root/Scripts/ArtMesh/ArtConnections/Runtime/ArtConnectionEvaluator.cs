using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Runtime
{
    /// <summary>
    /// Собирает цепочку в осях персонажа.
    /// Каждая точка — корень для следующей: сдвиг и поворот копятся от первой до конца.
    /// </summary>
    public sealed class ArtConnectionEvaluator
    {
        private readonly ArtConnectionChain _chain = new ArtConnectionChain();

        public ArtConnectionChain Chain
        {
            get { return _chain; }
        }

        public bool TryEvaluate(ArtConnectionAsset asset, Transform character)
        {
            if (asset == null || character == null)
                return false;

            asset.EnsureData();

            if (asset.Points == null || asset.Points.Count < ArtConnectionAsset.MIN_POINTS)
                return false;

            int count = asset.Points.Count;
            _chain.Resize(count);
            asset.CopyWorldPose(_chain.Positions, _chain.Rotations);

            for (int i = 0; i < count; i++)
                _chain.Radii[i] = asset.Points[i].Radius;

            for (int i = 0; i < count - 1; i++)
            {
                if (asset.SingleColor)
                    _chain.SegmentPalette[i] = asset.PaletteUv;
                else
                    _chain.SegmentPalette[i] = asset.Segments[i].PaletteUv;
            }

            return true;
        }
    }
}
