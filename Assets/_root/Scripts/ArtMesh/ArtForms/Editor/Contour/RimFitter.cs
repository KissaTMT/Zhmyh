using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>
    /// Подгонка внешнего кольца (вершины по кругу, по часовой) под контур. Чистая функция.
    /// Закреплённые вершины притягиваются к ближайшей точке контура (если snapPinned), остальные (если redistribute)
    /// равномерно по длине дуги расставляются на свободных участках между соседними закреплёнными с сохранением порядка.
    /// </summary>
    public static class RimFitter
    {
        public static Vector2[] Fit(Vector2[] rim, bool[] pinned, Contour contour, bool snapPinned, bool redistribute)
        {
            int rayCount = rim.Length;
            Vector2[] result = (Vector2[])rim.Clone();

            List<int> pinnedIndices = new List<int>();

            for (int k = 0; k < rayCount; k++)
            {
                if (pinned[k])
                    pinnedIndices.Add(k);
            }

            int pinnedCount = pinnedIndices.Count;

            if (pinnedCount == 0)
                return result;

            float length = contour.Length;
            float[] samples = new float[pinnedCount];

            for (int j = 0; j < pinnedCount; j++)
                samples[j] = contour.Project(rim[pinnedIndices[j]], out _, out _);

            float[] unwrapped = ContourArcs.Unwrap(samples, length);

            for (int j = 0; j < pinnedCount; j++)
            {
                int start = pinnedIndices[j];

                if (snapPinned)
                    result[start] = contour.Sample(unwrapped[j]);

                if (redistribute == false)
                    continue;

                int end = pinnedIndices[(j + 1) % pinnedCount];
                float startArc = unwrapped[j];
                float endArc = (j < pinnedCount - 1) ? unwrapped[j + 1] : unwrapped[0] + length;

                if (endArc < startArc)
                    endArc = startArc;

                int freeCount = ((end - start - 1) % rayCount + rayCount) % rayCount;     // число свободных вершин между двумя закреплёнными

                for (int step = 1; step <= freeCount; step++)
                    result[(start + step) % rayCount] = contour.Sample(startArc + (endArc - startArc) * step / (freeCount + 1f));
            }

            return result;
        }
    }
}
