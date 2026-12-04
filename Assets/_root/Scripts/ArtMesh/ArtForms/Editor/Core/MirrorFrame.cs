using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>Где пересекаются оси зеркала. Part origin — прежнее поведение через (0, 0).</summary>
    public enum MirrorPivot
    {
        [InspectorName("Part Origin")]
        Origin = 0,

        [InspectorName("Mesh Center")]
        MeshCenter = 1,

        [InspectorName("Proxy Object")]
        Proxy = 2
    }

    /// <summary>
    /// Оси отражения в пространстве формы (до scale и offset вида).
    /// Угол — поворот осей вокруг Z: Axis X меняет знак локального X этой системы.
    /// </summary>
    public readonly struct MirrorFrame
    {
        private const float PIVOT_EPSILON = 1e-4f;
        private const float ANGLE_EPSILON = 0.05f;

        public static MirrorFrame PartOrigin => new MirrorFrame(Vector2.zero, 0f);

        public readonly Vector2 Pivot;
        public readonly float AngleDegrees;

        public MirrorFrame(Vector2 pivot, float angleDegrees)
        {
            Pivot = pivot;
            AngleDegrees = angleDegrees;
        }

        public bool IsPartOrigin =>
            Pivot.sqrMagnitude <= PIVOT_EPSILON * PIVOT_EPSILON
            && Mathf.Abs(Mathf.DeltaAngle(AngleDegrees, 0f)) <= ANGLE_EPSILON;

        public Vector2 Reflect(Vector2 position, bool mirrorX, bool mirrorY)
        {
            if (IsPartOrigin || (mirrorX == false && mirrorY == false))
            {
                float x = mirrorX ? -position.x : position.x;
                float y = mirrorY ? -position.y : position.y;
                return new Vector2(x, y);
            }

            float radians = AngleDegrees * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(radians);
            float sine = Mathf.Sin(radians);
            Vector2 local = position - Pivot;
            float frameX = cosine * local.x + sine * local.y;
            float frameY = -sine * local.x + cosine * local.y;

            if (mirrorX)
                frameX = -frameX;

            if (mirrorY)
                frameY = -frameY;

            return new Vector2(cosine * frameX - sine * frameY, sine * frameX + cosine * frameY) + Pivot;
        }

        public Vector3 ReflectPoint(Vector3 position, bool mirrorX, bool mirrorY)
        {
            Vector2 reflected = Reflect(new Vector2(position.x, position.y), mirrorX, mirrorY);
            return new Vector3(reflected.x, reflected.y, position.z);
        }

        /// <summary>Линейная часть отражения: смещение, без переноса в точку пересечения.</summary>
        public Vector3 ReflectVector(Vector3 value, bool mirrorX, bool mirrorY)
        {
            Vector2 end = Reflect(Pivot + new Vector2(value.x, value.y), mirrorX, mirrorY);
            Vector2 start = Reflect(Pivot, mirrorX, mirrorY);
            Vector2 delta = end - start;
            return new Vector3(delta.x, delta.y, value.z);
        }
    }

    /// <summary>Собирает оси из режима окна: начало детали, центр базового меша или прокси.</summary>
    public static class MirrorFrames
    {
        public static bool TryResolve(MirrorPivot pivot, ArtFormsAsset asset, Transform axisProxy, out MirrorFrame frame, out string error)
        {
            frame = MirrorFrame.PartOrigin;
            error = null;

            if (pivot == MirrorPivot.Origin)
                return true;

            ArtFormsGeometry geometry = asset != null ? asset.Geometry : null;

            if (pivot == MirrorPivot.MeshCenter)
            {
                if (geometry == null || TryBounds(geometry.BasePos, out Vector2 center, out _) == false)
                {
                    error = "The mesh is not built.";
                    return false;
                }

                frame = new MirrorFrame(center, 0f);
                return true;
            }

            if (axisProxy == null)
            {
                error = "Place a mirror axis on the form first.";
                return false;
            }

            Vector3 right = axisProxy.localRotation * Vector3.right;
            Vector3 local = axisProxy.localPosition;
            float angle = Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg;
            frame = new MirrorFrame(new Vector2(local.x, local.y), angle);
            return true;
        }

        public static bool TryBounds(Vector3[] positions, out Vector2 center, out Vector2 size)
        {
            center = Vector2.zero;
            size = Vector2.zero;

            if (positions == null || positions.Length == 0)
                return false;

            float minX = positions[0].x;
            float minY = positions[0].y;
            float maxX = minX;
            float maxY = minY;

            for (int i = 1; i < positions.Length; i++)
            {
                float x = positions[i].x;
                float y = positions[i].y;

                if (x < minX)
                    minX = x;

                if (y < minY)
                    minY = y;

                if (x > maxX)
                    maxX = x;

                if (y > maxY)
                    maxY = y;
            }

            center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            size = new Vector2(maxX - minX, maxY - minY);
            return true;
        }

        public static Vector3 VisiblePoint(Vector2 shapePoint, Vector3 scale, Vector3 offset)
        {
            return new Vector3(shapePoint.x * scale.x + offset.x, shapePoint.y * scale.y + offset.y, 0f);
        }
    }
}
