using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>
    /// Замкнутый контур: точки равномерно по длине дуги, по часовой стрелке (y вверх),
    /// в локальных единицах меша (относительно пивота спрайта). Только геометрия.
    /// </summary>
    public sealed class Contour
    {
        public readonly Vector2[] Pts;

        private const float SAMPLE_EPSILON = 1e-9f;
        private const float PROJECT_EPSILON = 1e-12f;

        private readonly float[] _cum;                 // cum[i] = длина дуги до pts[i], cum[M] = полная длина

        public Contour(Vector2[] points)
        {
            Pts = points;
            _cum = new float[points.Length + 1];

            for (int i = 0; i < points.Length; i++)
                _cum[i + 1] = _cum[i] + Vector2.Distance(points[i], points[(i + 1) % points.Length]);
        }

        public float Length => _cum[Pts.Length];

        /// <summary>Точка контура по параметру длины дуги (циклический).</summary>
        public Vector2 Sample(float distance)
        {
            float length = Length;
            distance = Mathf.Repeat(distance, length);
            int index = System.Array.BinarySearch(_cum, distance);

            if (index < 0)
                index = ~index - 1;

            index = Mathf.Clamp(index, 0, Pts.Length - 1);
            float segment = _cum[index + 1] - _cum[index];
            float t = segment > SAMPLE_EPSILON ? (distance - _cum[index]) / segment : 0f;
            return Vector2.Lerp(Pts[index], Pts[(index + 1) % Pts.Length], t);
        }

        /// <summary>Ближайшая точка контура. Возвращает параметр длины дуги.</summary>
        public float Project(Vector2 point, out Vector2 closest, out float dist)
        {
            float bestDistance = float.MaxValue;
            float bestArc = 0f;
            Vector2 bestPoint = Pts[0];

            for (int i = 0; i < Pts.Length; i++)
            {
                Vector2 a = Pts[i];
                Vector2 b = Pts[(i + 1) % Pts.Length];
                Vector2 ab = b - a;
                float lengthSquared = ab.sqrMagnitude;
                float t = lengthSquared > PROJECT_EPSILON ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSquared) : 0f;
                Vector2 projected = a + ab * t;
                float distance = (point - projected).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestPoint = projected;
                    bestArc = _cum[i] + t * (_cum[i + 1] - _cum[i]);
                }
            }

            closest = bestPoint;
            dist = Mathf.Sqrt(bestDistance);
            return bestArc;
        }

        /// <summary>Отражение по X. Порядок точек разворачивается, чтобы контур остался по часовой.</summary>
        public Contour Mirrored()
        {
            Vector2[] mirrored = new Vector2[Pts.Length];

            for (int i = 0; i < Pts.Length; i++)
            {
                Vector2 point = Pts[Pts.Length - 1 - i];
                mirrored[i] = new Vector2(-point.x, point.y);
            }

            return new Contour(mirrored);
        }
    }
}
