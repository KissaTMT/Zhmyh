using System;
using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>Результат построения радиального меша (чистые данные, без Unity-объектов).</summary>
    public sealed class RadialMeshData
    {
        public Vector3[] Vertices;   // базовая форма (z = 0), локальные единицы
        public Vector2[] Normals;    // внешняя нормаль вершины (только внешнее кольцо, иначе 0): для обводки
        public int[] Triangles;
        public Bounds Bounds;
    }

    /// <summary>
    /// Строит радиальный меш по альфа-маске спрайта: якорь + R колец по N лучей. Единственная ответственность:
    /// спрайт → данные меша. Требования: у текстуры Read/Write, спрайт Full Rect, без упаковки в SpriteAtlas.
    /// </summary>
    public static class RadialMeshBuilder
    {
        private const float ANCHOR_CENTER = 0.5f;
        private const float QUARTER_TURN = 0.5f;
        private const float FULL_TURN = 2f;
        private const float RAY_STEP = 0.5f;
        private const float SMOOTH_CENTER = 2f;
        private const float SMOOTH_SCALE = 0.25f;
        private const float NORMAL_EPSILON = 1e-12f;
        private const float BOUNDS_DEPTH = 0.1f;

        public static int[] BuildTriangles(int rayCount, int ringCount)
        {
            List<int> triangles = new List<int>();

            for (int k = 0; k < rayCount; k++)
            {
                triangles.Add(0);
                triangles.Add(1 + k);
                triangles.Add(1 + (k + 1) % rayCount);
            }

            for (int ring = 1; ring < ringCount; ring++)
            {
                for (int k = 0; k < rayCount; k++)
                {
                    int a = 1 + (ring - 1) * rayCount + k;
                    int b = 1 + (ring - 1) * rayCount + (k + 1) % rayCount;
                    int c = 1 + ring * rayCount + k;
                    int d = 1 + ring * rayCount + (k + 1) % rayCount;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(b);
                    triangles.Add(d);
                    triangles.Add(c);
                }
            }

            return triangles.ToArray();
        }

        public static RadialMeshData Build(Sprite sprite, ArtFormsBuildSettings settings, ref Vector2 anchor, bool autoAnchor)
        {
            Vector2[] pixels = PixelLayout(sprite, settings, ref anchor, autoAnchor);
            int count = pixels.Length;

            Vector2[] local = new Vector2[count];
            RadialMeshData data = new RadialMeshData
            {
                Vertices = new Vector3[count],
                Triangles = BuildTriangles(settings.Rays, settings.Rings)
            };

            float halfWidth = 0f;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                local[i] = (pixels[i] - sprite.pivot) / sprite.pixelsPerUnit;   // пивот спрайта = начало координат
                data.Vertices[i] = new Vector3(local[i].x, local[i].y, 0f);
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(local[i].x));
                minY = Mathf.Min(minY, local[i].y);
                maxY = Mathf.Max(maxY, local[i].y);
            }

            data.Normals = OuterNormals(local, settings.Rays, settings.Rings);

            Bounds bounds = new Bounds();
            bounds.SetMinMax(new Vector3(-halfWidth, minY, -BOUNDS_DEPTH), new Vector3(halfWidth, maxY, BOUNDS_DEPTH));
            bounds.Expand(bounds.size.magnitude);   // запас под scale/offset/глубину видов и обводку
            data.Bounds = bounds;
            return data;
        }

        // Позиции вершин в пикселях внутри прямоугольника спрайта (начало — левый нижний угол).
        private static Vector2[] PixelLayout(Sprite sprite, ArtFormsBuildSettings settings, ref Vector2 anchor, bool auto)
        {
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

            float threshold = settings.AlphaThreshold;

            bool Opaque(float x, float y)
            {
                int ix = (int)x;
                int iy = (int)y;
                return ix >= 0 && iy >= 0 && ix < width && iy < height && pixels[iy * width + ix].a > threshold;
            }

            if (auto)
            {
                double sumX = 0;
                double sumY = 0;
                int count = 0;

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[y * width + x].a > threshold)
                        {
                            sumX += x;
                            sumY += y;
                            count++;
                        }
                    }
                }

                anchor = count > 0 ? new Vector2((float)(sumX / count) / width, (float)(sumY / count) / height) : new Vector2(ANCHOR_CENTER, ANCHOR_CENTER);
            }

            int rayCount = settings.Rays;
            int ringCount = settings.Rings;
            Vector2 center = new Vector2(anchor.x * width, anchor.y * height);
            float maxRadius = Mathf.Sqrt(width * width + height * height);
            Vector2[] direction = new Vector2[rayCount];
            float[] rim = new float[rayCount];

            for (int k = 0; k < rayCount; k++)
            {
                float angle = Mathf.PI * QUARTER_TURN - k * FULL_TURN * Mathf.PI / rayCount;   // старт сверху, по часовой
                direction[k] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float radius = 0;

                for (float distance = 0; distance < maxRadius; distance += RAY_STEP)
                {
                    if (Opaque(center.x + direction[k].x * distance, center.y + direction[k].y * distance))
                        radius = distance;
                }

                rim[k] = Mathf.Max(radius, 1f);
            }

            for (int pass = 0; pass < settings.RimSmooth; pass++)
            {
                float[] smoothed = new float[rayCount];

                for (int k = 0; k < rayCount; k++)
                    smoothed[k] = (rim[(k + rayCount - 1) % rayCount] + SMOOTH_CENTER * rim[k] + rim[(k + 1) % rayCount]) * SMOOTH_SCALE;

                rim = smoothed;
            }

            Vector2[] layout = new Vector2[1 + rayCount * ringCount];
            layout[0] = center;

            for (int ring = 1; ring <= ringCount; ring++)
            {
                float factor = Mathf.Pow((float)ring / ringCount, settings.RingBias);

                for (int k = 0; k < rayCount; k++)
                {
                    Vector2 point = center + direction[k] * (rim[k] * factor);
                    point.x = Mathf.Clamp(point.x, 0, width);
                    point.y = Mathf.Clamp(point.y, 0, height);
                    layout[1 + (ring - 1) * rayCount + k] = point;
                }
            }

            return layout;
        }

        // Внешние нормали внешнего кольца. Обход по часовой, значит наружу = (−t.y, t.x).
        private static Vector2[] OuterNormals(Vector2[] local, int rayCount, int ringCount)
        {
            Vector2[] normals = new Vector2[local.Length];
            int first = 1 + (ringCount - 1) * rayCount;

            for (int k = 0; k < rayCount; k++)
            {
                Vector2 tangent = local[first + (k + 1) % rayCount] - local[first + (k + rayCount - 1) % rayCount];
                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                normals[first + k] = normal.sqrMagnitude > NORMAL_EPSILON ? normal.normalized : Vector2.zero;
            }

            return normals;
        }
    }
}
