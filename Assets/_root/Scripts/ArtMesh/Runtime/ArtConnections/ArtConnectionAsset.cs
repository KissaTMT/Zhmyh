using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtConnections
{
    /// <summary>
    /// Данные соединения: точки со сдвигом от предыдущей, радиусы и цвет кусков.
    /// </summary>
    [CreateAssetMenu(menuName = "ArtConnections/Connection Asset", fileName = "NewConnection")]
    public sealed class ArtConnectionAsset : ScriptableObject
    {
        public const int MIN_POINTS = 2;
        public const int DEFAULT_SIDES = 8;
        public const int MIN_SIDES = 3;
        public const int MAX_SIDES = 16;
        public const float DEFAULT_RADIUS = 0.05f;
        public const float DEFAULT_STEP = 0.2f;
        public const float PALETTE_CENTER = 0.5f;

        public static readonly Vector3 DefaultSecondOffset = new Vector3(DEFAULT_STEP, 0f, 0f);
        public static readonly Vector3 DefaultStep = new Vector3(0f, 0f, DEFAULT_STEP);
        public static readonly Vector2 DefaultPaletteUv = new Vector2(PALETTE_CENTER, PALETTE_CENTER);

        [FormerlySerializedAs("sides")] [Range(MIN_SIDES, MAX_SIDES)] public int Sides = DEFAULT_SIDES;
        [FormerlySerializedAs("points")] public List<ArtConnectionPoint> Points = new List<ArtConnectionPoint>();
        [FormerlySerializedAs("segments")] public List<ArtConnectionSegment> Segments = new List<ArtConnectionSegment>();
        [FormerlySerializedAs("singleColor")] public bool SingleColor;
        [FormerlySerializedAs("paletteUv")] public Vector2 PaletteUv = DefaultPaletteUv;

        [SerializeField, HideInInspector, FormerlySerializedAs("root")]
        private ArtConnectionPin _legacyRoot;

        [SerializeField, HideInInspector]
        private bool _legacyRootMoved;

        public void EnsureData()
        {
            if (Points == null)
                Points = new List<ArtConnectionPoint>();

            while (Points.Count < MIN_POINTS)
            {
                ArtConnectionPoint point = new ArtConnectionPoint();

                if (Points.Count == 1)
                    point.Position = DefaultStep;

                Points.Add(point);
            }

            MigrateLegacyRoot();

            for (int i = 0; i < Points.Count; i++)
                Points[i].Rotation = ArtConnectionPoint.NormalizeRotation(Points[i].Rotation);

            int clampedSides = Mathf.Clamp(Sides, MIN_SIDES, MAX_SIDES);

            if (Sides != clampedSides)
                Sides = clampedSides;

            if (Segments == null)
                Segments = new List<ArtConnectionSegment>();

            int segmentCount = Points.Count - 1;

            while (Segments.Count < segmentCount)
            {
                ArtConnectionSegment segment = new ArtConnectionSegment();

                if (SingleColor)
                    segment.PaletteUv = PaletteUv;

                Segments.Add(segment);
            }

            while (Segments.Count > segmentCount)
                Segments.RemoveAt(Segments.Count - 1);
        }

        public void CopyWorldPose(Vector3[] positions, Quaternion[] rotations)
        {
            CopyWorldPose(null, positions, rotations);
        }

        /// <summary>
        /// Собирает цепочку в заданных осях.
        /// localRotations подменяет поворот точек; null оставляет поворот из ассета.
        /// </summary>
        public void CopyWorldPose(Quaternion[] localRotations, Vector3[] positions, Quaternion[] rotations)
        {
            if (Points == null || Points.Count == 0)
                return;

            int count = Points.Count;

            if (positions == null || rotations == null || positions.Length < count || rotations.Length < count)
                return;

            Vector3 parentPosition = Vector3.zero;
            Quaternion parentRotation = Quaternion.identity;

            for (int i = 0; i < count; i++)
            {
                Quaternion localRotation = Points[i].Rotation;

                if (localRotations != null && i < localRotations.Length)
                    localRotation = ArtConnectionPoint.NormalizeRotation(localRotations[i]);

                Vector3 worldPosition = parentPosition + parentRotation * Points[i].Position;
                Quaternion worldRotation = parentRotation * localRotation;
                positions[i] = worldPosition;
                rotations[i] = worldRotation;
                parentPosition = worldPosition;
                parentRotation = worldRotation;
            }
        }

        public void CopyWorldPoseAdditive(Vector3[] positionDeltas, Quaternion[] rotationDeltas, Vector3[] positions, Quaternion[] rotations)
        {
            if (Points == null || Points.Count == 0)
                return;

            int count = Points.Count;

            if (positions == null || rotations == null || positions.Length < count || rotations.Length < count)
                return;

            Vector3 parentPosition = Vector3.zero;
            Quaternion parentRotation = Quaternion.identity;

            for (int i = 0; i < count; i++)
            {
                Vector3 localPosition = Points[i].Position;
                Quaternion localRotation = Points[i].Rotation;

                if (positionDeltas != null && i < positionDeltas.Length)
                    localPosition += positionDeltas[i];

                if (rotationDeltas != null && i < rotationDeltas.Length)
                    localRotation = localRotation * ArtConnectionPoint.NormalizeRotation(rotationDeltas[i]);

                Vector3 worldPosition = parentPosition + parentRotation * localPosition;
                Quaternion worldRotation = parentRotation * localRotation;
                positions[i] = worldPosition;
                rotations[i] = worldRotation;
                parentPosition = worldPosition;
                parentRotation = worldRotation;
            }
        }

        public void LocalsFromChain(Vector3[] positions, Quaternion[] rotations, Vector3[] localPositions, Quaternion[] localRotations)
        {
            if (Points == null || positions == null || rotations == null || localPositions == null || localRotations == null)
                return;

            int count = Points.Count;

            if (positions.Length < count || rotations.Length < count || localPositions.Length < count || localRotations.Length < count)
                return;

            Vector3 parentPosition = Vector3.zero;
            Quaternion parentRotation = Quaternion.identity;

            for (int i = 0; i < count; i++)
            {
                Quaternion inverse = Quaternion.Inverse(parentRotation);
                localPositions[i] = inverse * (positions[i] - parentPosition);
                localRotations[i] = ArtConnectionPoint.NormalizeRotation(inverse * rotations[i]);
                parentPosition = positions[i];
                parentRotation = rotations[i];
            }
        }

        internal void ApplyWorldPose(Vector3[] positions, Quaternion[] rotations)
        {
            EnsureData();
            Vector3 parentPosition = Vector3.zero;
            Quaternion parentRotation = Quaternion.identity;

            for (int i = 0; i < Points.Count; i++)
            {
                Quaternion inverse = Quaternion.Inverse(parentRotation);
                Points[i].Position = inverse * (positions[i] - parentPosition);
                Points[i].Rotation = ArtConnectionPoint.NormalizeRotation(inverse * rotations[i]);
                parentPosition = positions[i];
                parentRotation = rotations[i];
            }
        }

        internal void ApplyStep(Vector3 step)
        {
            EnsureData();

            for (int i = 1; i < Points.Count; i++)
                Points[i].Position = step;
        }

        internal void ApplyRadiusSpan(int from, int to, float startRadius, float endRadius)
        {
            EnsureData();
            int last = Points.Count - 1;
            from = Mathf.Clamp(from, 0, last);
            to = Mathf.Clamp(to, 0, last);
            int span = to - from;
            int low = Mathf.Min(from, to);
            int high = Mathf.Max(from, to);
            float start = Mathf.Max(0f, startRadius);
            float end = Mathf.Max(0f, endRadius);

            for (int i = low; i <= high; i++)
            {
                float blend = span == 0 ? 0f : (i - from) / (float)span;
                Points[i].Radius = Mathf.Lerp(start, end, blend);
            }
        }

        internal void AddPoint()
        {
            EnsureData();
            ArtConnectionPoint point = new ArtConnectionPoint();
            point.Position = DefaultStep;
            point.Rotation = Quaternion.identity;
            Points.Add(point);
            ArtConnectionSegment segment = new ArtConnectionSegment();

            if (SingleColor)
                segment.PaletteUv = PaletteUv;

            Segments.Add(segment);
        }

        internal void RemovePointAt(int index)
        {
            EnsureData();

            if (Points.Count <= MIN_POINTS || index < 0 || index >= Points.Count)
                return;

            int count = Points.Count;
            Vector3[] worldPositions = new Vector3[count - 1];
            Quaternion[] worldRotations = new Quaternion[count - 1];
            Vector3 parentPosition = Vector3.zero;
            Quaternion parentRotation = Quaternion.identity;
            int write = 0;

            for (int i = 0; i < count; i++)
            {
                Vector3 worldPosition = parentPosition + parentRotation * Points[i].Position;
                Quaternion worldRotation = parentRotation * Points[i].Rotation;

                if (i != index)
                {
                    worldPositions[write] = worldPosition;
                    worldRotations[write] = worldRotation;
                    write++;
                }

                parentPosition = worldPosition;
                parentRotation = worldRotation;
            }

            Points.RemoveAt(index);

            if (index < Segments.Count)
                Segments.RemoveAt(index);
            else if (Segments.Count > 0)
                Segments.RemoveAt(Segments.Count - 1);

            ApplyWorldPose(worldPositions, worldRotations);
        }

        internal void ApplyPointOrder(ArtConnectionPoint[] previousOrder, Vector3[] worldPositions, Quaternion[] worldRotations)
        {
            int count = Points.Count;

            if (previousOrder == null || previousOrder.Length != count)
                return;

            if (worldPositions == null || worldPositions.Length < count || worldRotations == null || worldRotations.Length < count)
                return;

            Vector3[] orderedPositions = new Vector3[count];
            Quaternion[] orderedRotations = new Quaternion[count];

            for (int i = 0; i < count; i++)
            {
                int previous = PreviousIndex(previousOrder, Points[i]);

                if (previous < 0)
                    return;

                orderedPositions[i] = worldPositions[previous];
                orderedRotations[i] = worldRotations[previous];
            }

            ApplyWorldPose(orderedPositions, orderedRotations);
        }

        private static int PreviousIndex(ArtConnectionPoint[] order, ArtConnectionPoint point)
        {
            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == point)
                    return i;
            }

            return -1;
        }

        private void MigrateLegacyRoot()
        {
            if (_legacyRootMoved || _legacyRoot == null || Points.Count == 0)
                return;

            int count = Points.Count;
            Vector3[] worldPositions = new Vector3[count];
            Quaternion[] worldRotations = new Quaternion[count];
            Vector3 rootPosition = _legacyRoot.Position;
            Quaternion rootRotation = ArtConnectionPoint.NormalizeRotation(_legacyRoot.Rotation);
            worldPositions[0] = rootPosition;
            worldRotations[0] = rootRotation;

            for (int i = 1; i < count; i++)
            {
                worldPositions[i] = rootPosition + rootRotation * Points[i].Position;
                worldRotations[i] = rootRotation;
            }

            _legacyRootMoved = true;
            ApplyWorldPose(worldPositions, worldRotations);
        }

        private void OnValidate()
        {
            EnsureData();
        }
    }
}
