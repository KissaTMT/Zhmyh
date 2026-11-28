using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>
    /// «Прокрутка» вершин внешнего кольца по контуру. Чистая функция: результат целиком зависит от входных позиций
    /// и величины spin (в слотах, можно дробную), поэтому её можно вызывать повторно от одного и того же снимка.
    ///
    /// Без блокировок: всё кольцо циклически сдвигается вдоль контура, сохраняя текущее неравномерное распределение
    /// (вершина k занимает место вершины k + spin, между слотами интерполяция).
    ///
    /// С блокировками: заблокированные вершины стоят на месте. Свободные вершины каждого участка между двумя заблокированными
    /// равномерно распределяются по свободному куску контура и сдвигаются по нему на spin слотов. Порядок вершин не
    /// нарушается: вершина, дошедшая до края участка, прижимается к заблокированной соседке (мягкое сжатие), но не проходит
    /// сквозь неё. Иначе треугольники кольца провернулись бы через заблокированный участок.
    /// </summary>
    public static class RimSpinner
    {
        public static Vector2[] Spin(Vector2[] rim, bool[] locked, Contour contour, float spin)
        {
            int rayCount = rim.Length;
            List<int> lockedIndices = new List<int>();

            for (int k = 0; k < rayCount; k++)
            {
                if (locked[k])
                    lockedIndices.Add(k);
            }

            if (lockedIndices.Count == 0)
                return SpinFree(rim, contour, spin);

            if (lockedIndices.Count == rayCount)
                return (Vector2[])rim.Clone();

            return SpinWithLocks(rim, lockedIndices, contour, spin, rayCount);
        }

        /// <summary>
        /// Монотонное отображение прямой в (0, q+1): тождество на [1, q], за краями плавно сжимается к 0 и q+1
        /// (производная непрерывна). Нужно, чтобы вершины прижимались к заблокированным соседям, не проходя сквозь них.
        /// </summary>
        public static float SoftSlide(float x, int freeCount)
        {
            if (x < 1f)
                return Mathf.Exp(x - 1f);

            if (x > freeCount)
                return freeCount + 1f - Mathf.Exp(-(x - freeCount));

            return x;
        }

        // ---- кольцо без блокировок: циклический сдвиг текущего распределения
        private static Vector2[] SpinFree(Vector2[] rim, Contour contour, float spin)
        {
            int rayCount = rim.Length;
            float length = contour.Length;
            float[] samples = new float[rayCount];

            for (int k = 0; k < rayCount; k++)
                samples[k] = contour.Project(rim[k], out _, out _);

            float[] unwrapped = ContourArcs.Unwrap(samples, length);

            float ArcAt(int index)
            {
                int lap = Mathf.FloorToInt(index / (float)rayCount);
                return unwrapped[index - lap * rayCount] + lap * length;
            }

            Vector2[] result = new Vector2[rayCount];

            for (int k = 0; k < rayCount; k++)
            {
                float x = k + spin;
                int i0 = Mathf.FloorToInt(x);
                float t = x - i0;
                result[k] = contour.Sample(Mathf.Lerp(ArcAt(i0), ArcAt(i0 + 1), t));
            }

            return result;
        }

        // ---- есть блокировки: свободные участки между заблокированными
        private static Vector2[] SpinWithLocks(Vector2[] rim, List<int> lockedIndices, Contour contour, float spin, int rayCount)
        {
            int lockedCount = lockedIndices.Count;
            float length = contour.Length;
            Vector2[] result = (Vector2[])rim.Clone();
            float[] samples = new float[lockedCount];

            for (int j = 0; j < lockedCount; j++)
                samples[j] = contour.Project(rim[lockedIndices[j]], out _, out _);

            float[] unwrapped = ContourArcs.Unwrap(samples, length);

            for (int j = 0; j < lockedCount; j++)
            {
                int start = lockedIndices[j];
                int end = lockedIndices[(j + 1) % lockedCount];
                float startArc = unwrapped[j];
                float endArc = (j < lockedCount - 1) ? unwrapped[j + 1] : unwrapped[0] + length;

                if (endArc < startArc)
                    endArc = startArc;

                int freeCount = ((end - start - 1) % rayCount + rayCount) % rayCount;       // свободных вершин на участке

                for (int step = 1; step <= freeCount; step++)
                {
                    float slide = SoftSlide(step + spin, freeCount);       // (0, q+1)
                    result[(start + step) % rayCount] = contour.Sample(startArc + (endArc - startArc) * slide / (freeCount + 1f));
                }
            }

            return result;
        }
    }
}
