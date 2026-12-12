using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>
    /// Собирает цепочку в заданных осях.
    /// Каждая точка — корень для следующей: сдвиг и поворот копятся от первой до конца.
    /// </summary>
    public sealed class ArtConnectionEvaluator
    {
        private readonly ArtConnectionChain _chain = new ArtConnectionChain();
        private Vector3[] _positionDeltas = new Vector3[0];
        private Quaternion[] _rotationDeltas = new Quaternion[0];
        private bool _hasDeltas;

        public ArtConnectionChain Chain
        {
            get { return _chain; }
        }

        public bool TryEvaluate(ArtConnectionAsset asset, Transform space)
        {
            if (asset == null || space == null)
                return false;

            if (asset.Points == null || asset.Points.Count < ArtConnectionAsset.MIN_POINTS)
                return false;

            int count = asset.Points.Count;
            _chain.Resize(count);

            if (_hasDeltas)
                asset.CopyWorldPoseAdditive(_positionDeltas, _rotationDeltas, _chain.Positions, _chain.Rotations);
            else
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

        public void SetDeltas(Vector3[] positions, Quaternion[] rotations, int count)
        {
            if (positions == null || rotations == null || count <= 0)
            {
                ClearDeltas();
                return;
            }

            FitDeltas(count);

            for (int i = 0; i < _positionDeltas.Length; i++)
            {
                _positionDeltas[i] = Vector3.zero;
                _rotationDeltas[i] = Quaternion.identity;
            }

            int copy = count;

            if (positions.Length < copy)
                copy = positions.Length;

            if (rotations.Length < copy)
                copy = rotations.Length;

            for (int i = 0; i < copy; i++)
            {
                _positionDeltas[i] = positions[i];
                _rotationDeltas[i] = rotations[i];
            }

            _hasDeltas = true;
        }

        public void ClearDeltas()
        {
            _hasDeltas = false;
        }

        private void FitDeltas(int count)
        {
            int size = count;

            if (_positionDeltas.Length > size)
                size = _positionDeltas.Length;

            if (_rotationDeltas.Length > size)
                size = _rotationDeltas.Length;

            if (_positionDeltas.Length != size)
                _positionDeltas = new Vector3[size];

            if (_rotationDeltas.Length != size)
                _rotationDeltas = new Quaternion[size];
        }
    }
}
