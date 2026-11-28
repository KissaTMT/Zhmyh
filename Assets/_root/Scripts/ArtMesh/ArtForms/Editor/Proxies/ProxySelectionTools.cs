using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>Выбор прокси-точек: все, инверсия, строки и столбцы сетки, кольца и лучи вершин.</summary>
    public static class ProxySelectionTools
    {
        public static List<int> SelectedIndices(ProxySession session)
        {
            HashSet<Transform> selected = new HashSet<Transform>(Selection.transforms);
            List<int> indices = new List<int>();

            if (session.Points != null)
            {
                for (int i = 0; i < session.Points.Length; i++)
                {
                    if (session.Points[i] != null && selected.Contains(session.Points[i]))
                        indices.Add(i);
                }
            }

            return indices;
        }

        public static void Select(ProxySession session, IEnumerable<int> indices)
        {
            List<UnityEngine.Object> list = new List<UnityEngine.Object>();

            foreach (int index in indices)
            {
                if (index >= 0 && index < session.Points.Length && session.Points[index] != null)
                    list.Add(session.Points[index].gameObject);
            }

            Selection.objects = list.ToArray();
        }

        public static void All(ProxySession session)
        {
            Select(session, Range(0, session.Points.Length));
        }

        public static void Invert(ProxySession session)
        {
            HashSet<int> selected = new HashSet<int>(SelectedIndices(session));
            List<int> inverted = new List<int>();

            for (int i = 0; i < session.Points.Length; i++)
            {
                if (selected.Contains(i) == false)
                    inverted.Add(i);
            }

            Select(session, inverted);
        }

        // ---- сетка
        public static void LatticeRow(ProxySession session, int row)
        {
            List<int> indices = new List<int>();

            for (int column = 0; column < session.Cols; column++)
                indices.Add(row * session.Cols + column);

            Select(session, indices);
        }

        public static void LatticeColumn(ProxySession session, int column)
        {
            List<int> indices = new List<int>();

            for (int row = 0; row < session.Rows; row++)
                indices.Add(row * session.Cols + column);

            Select(session, indices);
        }

        public static void LatticeBorder(ProxySession session)
        {
            List<int> indices = new List<int>();

            for (int row = 0; row < session.Rows; row++)
            {
                for (int column = 0; column < session.Cols; column++)
                {
                    if (column == 0 || row == 0 || column == session.Cols - 1 || row == session.Rows - 1)
                        indices.Add(row * session.Cols + column);
                }
            }

            Select(session, indices);
        }

        // ---- вершины радиального меша
        public static int Rays(ProxySession session)
        {
            return session.Asset.Topology.Rays;
        }

        /// <summary>Число колец или 0, если топология не радиальная.</summary>
        public static int Rings(ProxySession session)
        {
            int rayCount = Rays(session);
            return (rayCount > 0 && (session.Points.Length - 1) % rayCount == 0) ? (session.Points.Length - 1) / rayCount : 0;
        }

        public static void Center(ProxySession session)
        {
            Select(session, new[] { 0 });
        }

        public static void Ring(ProxySession session, int ring)
        {
            int rayCount = Rays(session);
            int first = 1 + (ring - 1) * rayCount;
            List<int> indices = new List<int>();

            for (int k = 0; k < rayCount; k++)
                indices.Add(first + k);

            Select(session, indices);
        }

        public static void Ray(ProxySession session, int ray)
        {
            int rayCount = Rays(session);
            int rings = Rings(session);
            List<int> indices = new List<int>();

            for (int ring = 1; ring <= rings; ring++)
                indices.Add(1 + (ring - 1) * rayCount + ray);

            Select(session, indices);
        }

        /// <summary>Дуга внешнего кольца от луча from до луча to включительно (по часовой, замкнуто).</summary>
        public static void RimArc(ProxySession session, int from, int to)
        {
            int rayCount = Rays(session);
            int rings = Rings(session);

            if (rings == 0)
                return;

            int first = 1 + (rings - 1) * rayCount;
            int ray = ((from % rayCount) + rayCount) % rayCount;
            int end = ((to % rayCount) + rayCount) % rayCount;
            List<int> indices = new List<int>();

            for (int guard = 0; guard < rayCount; guard++)
            {
                indices.Add(first + ray);

                if (ray == end)
                    break;

                ray = (ray + 1) % rayCount;
            }

            Select(session, indices);
        }

        public static void OuterRim(ProxySession session)
        {
            int rings = Rings(session);

            if (rings > 0)
                Ring(session, rings);
        }

        private static IEnumerable<int> Range(int start, int end)
        {
            for (int i = start; i < end; i++)
                yield return i;
        }
    }
}
