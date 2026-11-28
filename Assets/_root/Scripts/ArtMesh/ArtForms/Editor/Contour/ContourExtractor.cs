using System;
using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>
    /// Достаёт внешний контур самой большой связной области альфа-маски спрайта (Moore-трассировка границы).
    /// Дырки игнорируются. Требует Read/Write у текстуры.
    /// </summary>
    public static class ContourExtractor
    {
        private const float DEFAULT_ALPHA = 0.2f;
        private const int DEFAULT_SAMPLES = 512;
        private const int DEFAULT_SMOOTH_PASSES = 2;
        private const int MIN_TRACE_POINTS = 3;
        private const float PIXEL_CENTER = 0.5f;
        private const float SMOOTH_DIVISOR = 5f;
        private const float MIN_LENGTH = 1e-6f;
        private const float SEGMENT_EPSILON = 1e-9f;

        // W, NW, N, NE, E, SE, S, SW — по часовой стрелке при y вверх (как в текстуре)
        private static readonly int[] _dx = { -1, -1, 0, 1, 1, 1, 0, -1 };
        private static readonly int[] _dy = { 0, 1, 1, 1, 0, -1, -1, -1 };

        public static Contour Extract(Sprite sprite, float alphaThreshold = DEFAULT_ALPHA, int samples = DEFAULT_SAMPLES, int smoothPasses = DEFAULT_SMOOTH_PASSES)
        {
            if (sprite == null)
                return null;

            Rect rect = sprite.textureRect;
            int width = (int)rect.width;
            int height = (int)rect.height;
            Color[] pixels;

            try
            {
                pixels = sprite.texture.GetPixels((int)rect.x, (int)rect.y, width, height);
            }
            catch (UnityException exception)
            {
                string spriteName = sprite.name;
                string detail = exception.Message;
                throw new InvalidOperationException(
                    "Sprite texture '" + spriteName + "' is not readable. Enable Read/Write in the Import Settings. " + detail);
            }

            // 1) связные компоненты (8-связность), берём самую большую
            int[] labels = new int[width * height];
            int best = 0;
            int bestSize = 0;
            int current = 0;
            Stack<int> stack = new Stack<int>();

            for (int i = 0; i < width * height; i++)
            {
                if (pixels[i].a <= alphaThreshold || labels[i] != 0)
                    continue;

                current++;
                int size = 0;
                labels[i] = current;
                stack.Push(i);

                while (stack.Count > 0)
                {
                    int cell = stack.Pop();
                    size++;
                    int cellX = cell % width;
                    int cellY = cell / width;

                    for (int direction = 0; direction < _dx.Length; direction++)
                    {
                        int nextX = cellX + _dx[direction];
                        int nextY = cellY + _dy[direction];

                        if (nextX < 0 || nextY < 0 || nextX >= width || nextY >= height)
                            continue;

                        int nextIndex = nextY * width + nextX;

                        if (labels[nextIndex] != 0 || pixels[nextIndex].a <= alphaThreshold)
                            continue;

                        labels[nextIndex] = current;
                        stack.Push(nextIndex);
                    }
                }

                if (size > bestSize)
                {
                    bestSize = size;
                    best = current;
                }
            }

            if (best == 0)
                return null;

            bool Foreground(int x, int y)
            {
                return x >= 0 && y >= 0 && x < width && y < height && labels[y * width + x] == best;
            }

            // 2) стартовый пиксель: самый нижний, затем самый левый
            int startX = -1;
            int startY = -1;

            for (int y = 0; y < height && startX < 0; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (labels[y * width + x] == best)
                    {
                        startX = x;
                        startY = y;
                        break;
                    }
                }
            }

            // 3) Moore-трассировка границы
            List<Vector2Int> trace = new List<Vector2Int> { new Vector2Int(startX, startY) };
            int cursorX = startX;
            int cursorY = startY;
            int back = 0;           // back: направление на пиксель-«вход» (запад: слева пусто)
            int guard = width * height * _dx.Length;

            while (guard-- > 0)
            {
                int found = -1;

                for (int step = 1; step <= _dx.Length; step++)
                {
                    int direction = (back + step) % _dx.Length;

                    if (Foreground(cursorX + _dx[direction], cursorY + _dy[direction]))
                    {
                        found = direction;
                        break;
                    }
                }

                if (found < 0)
                    break;                    // одиночный пиксель

                int previous = (found + _dx.Length - 1) % _dx.Length;                // фоновый сосед перед найденным
                int backgroundX = cursorX + _dx[previous];
                int backgroundY = cursorY + _dy[previous];
                int nextX = cursorX + _dx[found];
                int nextY = cursorY + _dy[found];
                back = DirIndex(backgroundX - nextX, backgroundY - nextY);
                cursorX = nextX;
                cursorY = nextY;

                if (cursorX == startX && cursorY == startY)
                    break;

                trace.Add(new Vector2Int(cursorX, cursorY));
            }

            int traceCount = trace.Count;

            if (traceCount < MIN_TRACE_POINTS)
                return null;

            Vector2[] points = new Vector2[traceCount];

            for (int i = 0; i < traceCount; i++)
                points[i] = new Vector2(trace[i].x + PIXEL_CENTER, trace[i].y + PIXEL_CENTER);

            // 4) сглаживание ступенек пикселей
            for (int pass = 0; pass < smoothPasses; pass++)
            {
                Vector2[] smoothed = new Vector2[traceCount];

                for (int i = 0; i < traceCount; i++)
                    smoothed[i] = (points[(i + traceCount - 2) % traceCount] + points[(i + traceCount - 1) % traceCount] + points[i] + points[(i + 1) % traceCount] + points[(i + 2) % traceCount]) / SMOOTH_DIVISOR;

                points = smoothed;
            }

            // 5) равномерная передискретизация по длине дуги
            float[] cumulative = new float[traceCount + 1];

            for (int i = 0; i < traceCount; i++)
                cumulative[i + 1] = cumulative[i] + Vector2.Distance(points[i], points[(i + 1) % traceCount]);

            float length = cumulative[traceCount];

            if (length < MIN_LENGTH)
                return null;

            Vector2[] resampled = new Vector2[samples];
            int segment = 0;

            for (int j = 0; j < samples; j++)
            {
                float distance = j * length / samples;

                while (segment < traceCount - 1 && cumulative[segment + 1] < distance)
                    segment++;

                float segmentLength = cumulative[segment + 1] - cumulative[segment];
                float t = segmentLength > SEGMENT_EPSILON ? (distance - cumulative[segment]) / segmentLength : 0f;
                resampled[j] = Vector2.Lerp(points[segment], points[(segment + 1) % traceCount], t);
            }

            // 6) ориентация: по часовой (в y-вверх это отрицательная площадь)
            float area = 0f;

            for (int i = 0; i < samples; i++)
            {
                Vector2 a = resampled[i];
                Vector2 b = resampled[(i + 1) % samples];
                area += a.x * b.y - b.x * a.y;
            }

            if (area > 0f)
                Array.Reverse(resampled);

            // 7) в локальные единицы меша (относительно пивота)
            for (int i = 0; i < samples; i++)
                resampled[i] = (resampled[i] - sprite.pivot) / sprite.pixelsPerUnit;

            return new Contour(resampled);
        }

        private static int DirIndex(int dx, int dy)
        {
            for (int direction = 0; direction < _dx.Length; direction++)
            {
                if (_dx[direction] == dx && _dy[direction] == dy)
                    return direction;
            }

            return 0;
        }
    }
}
