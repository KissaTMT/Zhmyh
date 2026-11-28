using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>
    /// Мягкое влияние: невыбранные точки в радиусе повторяют смещение ближайшей сдвинутой точки с затуханием.
    /// Расстояние топологическое (шаги по сетке или по кольцам и лучам меша), а не евклидово: во внутренних кольцах
    /// вершины стоят очень плотно, и мировой радиус утягивал бы целые кластеры.
    /// </summary>
    public static class SoftFalloff
    {
        public static float RadiusFor(ProxySession session)
        {
            return session.Kind == ProxyKind.Vertices ? session.Options.VertexBrush : session.Options.LatticeBrush;
        }

        /// <summary>Расстояние между точками a и b в шагах топологии.</summary>
        public static float Distance(ProxySession session, int a, int b)
        {
            if (a == b)
                return 0f;

            if (session.Kind == ProxyKind.Lattice)
            {
                float dx = (a % session.Cols) - (b % session.Cols);
                float dy = (a / session.Cols) - (b / session.Cols);
                return Mathf.Sqrt(dx * dx + dy * dy);
            }

            int rayCount = session.Asset.Topology.Rays;

            if (rayCount <= 0)
                return float.MaxValue;

            int ringA = a == 0 ? 0 : (a - 1) / rayCount + 1;
            int ringB = b == 0 ? 0 : (b - 1) / rayCount + 1;

            if (a == 0 || b == 0)
                return Mathf.Abs(ringA - ringB);          // центр: расстояние = номер кольца другой вершины

            int rayDelta = Mathf.Abs((a - 1) % rayCount - (b - 1) % rayCount);
            rayDelta = Mathf.Min(rayDelta, rayCount - rayDelta);                               // по лучам кольцо замкнуто
            int ringDelta = Mathf.Abs(ringA - ringB);
            return Mathf.Sqrt(ringDelta * ringDelta + rayDelta * rayDelta);
        }

        /// <param name="moved">индексы сдвинутых точек</param>
        /// <param name="disp">их смещения</param>
        /// <param name="deltas">массив смещений вида; изменяется</param>
        /// <param name="touched">сюда добавляются затронутые соседи</param>
        public static void Apply(ProxySession session, List<int> moved, List<Vector3> disp, Vector3[] deltas,
                                 HashSet<int> touched, float radius)
        {
            int count = deltas.Length;

            for (int j = 0; j < count; j++)
            {
                if (touched.Contains(j))
                    continue;

                float nearest = float.MaxValue;
                int best = -1;

                for (int m = 0; m < moved.Count; m++)
                {
                    float distance = Distance(session, j, moved[m]);

                    if (distance < nearest)
                    {
                        nearest = distance;
                        best = m;
                    }
                }

                if (best < 0 || nearest >= radius)
                    continue;

                deltas[j] += disp[best] * Mathf.SmoothStep(1f, 0f, nearest / radius);
                touched.Add(j);
            }
        }
    }
}
