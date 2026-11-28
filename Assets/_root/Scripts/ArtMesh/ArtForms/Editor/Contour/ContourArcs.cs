using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>Работа с параметрами длины дуги закреплённых точек на замкнутом контуре. Чистые функции.</summary>
    public static class ContourArcs
    {
        private const float UNWRAP_OVERFLOW = 1.5f;

        /// <summary>
        /// По параметрам s точек (в порядке обхода кольца) строит неубывающую последовательность u в пределах одного витка L.
        /// Шаг назад (когда следующая точка по проекции «позади» предыдущей) схлопывается в ноль, порядок не нарушается.
        /// </summary>
        public static float[] Unwrap(float[] samples, float length)
        {
            int count = samples.Length;
            float[] forward = new float[count];
            float sum = 0f;

            for (int j = 0; j < count; j++)
            {
                forward[j] = Mathf.Repeat(samples[(j + 1) % count] - samples[j], length);
                sum += forward[j];
            }

            if (count == 1)
            {
                forward[0] = length;
                sum = length;
            }

            // порядок нарушен (шаг назад превратился в ~L): схлопываем такой шаг в ноль
            int guard = count;

            while (sum > length * UNWRAP_OVERFLOW && guard-- > 0)
            {
                int largest = 0;

                for (int j = 1; j < count; j++)
                {
                    if (forward[j] > forward[largest])
                        largest = j;
                }

                sum -= forward[largest];
                forward[largest] = 0f;
            }

            float[] unwrapped = new float[count];
            unwrapped[0] = samples[0];

            for (int j = 1; j < count; j++)
                unwrapped[j] = unwrapped[j - 1] + forward[j - 1];

            return unwrapped;
        }
    }
}
