using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>Проверки целостности прокси. Только чтение и выделение.</summary>
    public static class ProxyDiagnostics
    {
        /// <summary>
        /// Находит точки, стоящие в одном месте (ближе eps), и выделяет их. Совпавшие вершины визуально выглядят
        /// как «один объект управляет одной вершиной», хотя это разные вершины в одной позиции.
        /// Причины: подгонка по контуру с нарушенным порядком, прокрутка с прижатием, схлопнутые лучи у якоря.
        /// </summary>
        public static string SelectCoincident(ProxySession session, float epsilon)
        {
            if (session == null || session.IsAlive == false)
                return "No proxies.";

            int count = session.Points.Length;
            Vector3[] positions = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                if (session.Points[i] == null)
                    return "Proxies are damaged (an object was deleted).";

                positions[i] = session.Points[i].localPosition;
            }

            float epsilonSquared = epsilon * epsilon;
            HashSet<int> coincident = new HashSet<int>();
            int pairs = 0;

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if ((positions[i] - positions[j]).sqrMagnitude < epsilonSquared)
                    {
                        coincident.Add(i);
                        coincident.Add(j);
                        pairs++;
                    }
                }
            }

            if (coincident.Count == 0)
                return "No coincident vertices: each object controls its own vertex.";

            ProxySelectionTools.Select(session, coincident);
            string countText = coincident.Count.ToString();
            string pairText = pairs.ToString();
            return "Vertices in the same position: " + countText + " (pairs: " + pairText + "). They are selected.";
        }
    }
}
