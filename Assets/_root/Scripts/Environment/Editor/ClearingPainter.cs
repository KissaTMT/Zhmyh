using UnityEngine;

namespace _root.Scripts.Environment.Editor
{
    public static class ClearingPainter
    {
        private const int StoneColumns = 6;
        private const int StoneRows = 8;
        private const float BlockShadeMin = 0.86f;
        private const float BlockShadeSpan = 0.16f;
        private const float MoonPuddleU = 0.5f;
        private const float MoonPuddleV = 0.36f;
        private const float MoonPuddleRadiusU = 0.07f;
        private const float MoonPuddleRadiusV = 0.11f;
        private const float WetRimScale = 1.28f;
        private const float CanopyBase = 0.42f;
        private const float CanopyInset = 0.08f;

        public static Texture2D BuildStone()
        {
            int size = ClearingPalette.PaintSize;
            Color[] pixels = new Color[size * size];
            float[] columnEdges = BuildEdges(StoneColumns, 17);
            float[] rowEdges = BuildEdges(StoneRows, 29);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    pixels[y * size + x] = StonePixel(columnEdges, rowEdges, u, v);
                }
            }

            return Create(size, size, pixels, true);
        }

        public static Texture2D BuildGround()
        {
            int size = ClearingPalette.PaintSize;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    pixels[y * size + x] = GroundPixel(u, v);
                }
            }

            return Create(size, size, pixels, true);
        }

        public static Texture2D BuildBark()
        {
            int size = ClearingPalette.PaintSize;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float band = Mathf.Floor(u * 5f);
                    float shade = 0.82f + ClearingPalette.Hash((int)band, 4) * 0.2f;
                    Color color = new Color(shade, shade, shade, 1f);

                    if (Mathf.Repeat(u * 5f, 1f) > 0.92f)
                    {
                        color = ClearingPalette.SeamBrush;
                    }

                    pixels[y * size + x] = color;
                }
            }

            return Create(size, size, pixels, true);
        }

        public static Texture2D BuildForest()
        {
            int size = ClearingPalette.PaintSize;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    pixels[y * size + x] = ForestPixel(u, v);
                }
            }

            DrawPen(pixels, size);
            return Create(size, size, pixels, true);
        }

        public static Texture2D BuildLut()
        {
            int size = ClearingPalette.LutSize;
            int width = size * size;
            Color[] pixels = new Color[width * size];

            for (int blue = 0; blue < size; blue++)
            {
                for (int green = 0; green < size; green++)
                {
                    for (int red = 0; red < size; red++)
                    {
                        float r = red / (float)(size - 1);
                        float g = green / (float)(size - 1);
                        float b = blue / (float)(size - 1);
                        int x = red + blue * size;
                        pixels[green * width + x] = GradeNight(r, g, b);
                    }
                }
            }

            return Create(width, size, pixels, true);
        }

        private static Color StonePixel(float[] columnEdges, float[] rowEdges, float u, float v)
        {
            int column = Cell(columnEdges, u);
            int row = Cell(rowEdges, v);
            float left = columnEdges[column];
            float right = columnEdges[column + 1];
            float bottom = rowEdges[row];
            float top = rowEdges[row + 1];
            float shade = BlockShadeMin + ClearingPalette.Hash(column, row) * BlockShadeSpan;
            Color color = new Color(shade, shade, shade, 1f);
            bool onSeam = u - left < ClearingPalette.SeamWidth || right - u < ClearingPalette.SeamWidth || v - bottom < ClearingPalette.SeamWidth || top - v < ClearingPalette.SeamWidth;

            if (onSeam)
            {
                return ClearingPalette.SeamBrush;
            }

            if (right - u < ClearingPalette.SeamWidth + ClearingPalette.DryEdge)
            {
                return ClearingPalette.DryBrush;
            }

            return color;
        }

        private static Color GroundPixel(float u, float v)
        {
            Color color = ClearingPalette.GroundBrush;

            if (InsideEllipse(u, v, 0.32f, 0.62f, 0.1f, 0.07f) || InsideEllipse(u, v, 0.7f, 0.28f, 0.12f, 0.05f))
            {
                color = ClearingPalette.GroundPatch;
            }

            bool puddle = InsideEllipse(u, v, MoonPuddleU, MoonPuddleV, MoonPuddleRadiusU, MoonPuddleRadiusV);
            bool wetRim = InsideEllipse(u, v, MoonPuddleU, MoonPuddleV - 0.02f, MoonPuddleRadiusU * WetRimScale, MoonPuddleRadiusV * WetRimScale);

            if (puddle)
            {
                return ClearingPalette.MoonPuddle;
            }

            if (wetRim)
            {
                return ClearingPalette.WetEdge;
            }

            return color;
        }

        private static Color ForestPixel(float u, float v)
        {
            bool insideBase = v < CanopyBase && u > CanopyInset && u < 1f - CanopyInset;
            bool canopy = InsideEllipse(u, v, 0.28f, 0.48f, 0.24f, 0.28f) || InsideEllipse(u, v, 0.55f, 0.55f, 0.3f, 0.32f) || InsideEllipse(u, v, 0.78f, 0.42f, 0.2f, 0.24f);

            if (insideBase == false && canopy == false)
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            if (canopy && v > CanopyBase)
            {
                return new Color(ClearingPalette.FoliageLight.r, ClearingPalette.FoliageLight.g, ClearingPalette.FoliageLight.b, 1f);
            }

            return new Color(ClearingPalette.FoliageShadow.r, ClearingPalette.FoliageShadow.g, ClearingPalette.FoliageShadow.b, 1f);
        }

        private static void DrawPen(Color[] pixels, int size)
        {
            DrawLine(pixels, size, 0.3f, 0.2f, 0.34f, 0.7f);
            DrawLine(pixels, size, 0.52f, 0.15f, 0.48f, 0.62f);
            DrawLine(pixels, size, 0.48f, 0.62f, 0.7f, 0.58f);
            DrawLine(pixels, size, 0.72f, 0.18f, 0.68f, 0.5f);
        }

        private static void DrawLine(Color[] pixels, int size, float u0, float v0, float u1, float v1)
        {
            int x0 = Mathf.RoundToInt(u0 * (size - 1));
            int y0 = Mathf.RoundToInt(v0 * (size - 1));
            int x1 = Mathf.RoundToInt(u1 * (size - 1));
            int y1 = Mathf.RoundToInt(v1 * (size - 1));
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int error = dx - dy;

            while (true)
            {
                StampPen(pixels, size, x0, y0);

                if (x0 == x1 && y0 == y1)
                {
                    break;
                }

                int doubleError = error * 2;

                if (doubleError > -dy)
                {
                    error -= dy;
                    x0 += sx;
                }

                if (doubleError < dx)
                {
                    error += dx;
                    y0 += sy;
                }
            }
        }

        private static void StampPen(Color[] pixels, int size, int x, int y)
        {
            int index = y * size + x;

            if (x < 0 || y < 0 || x >= size || y >= size)
            {
                return;
            }

            if (pixels[index].a < 0.5f)
            {
                return;
            }

            pixels[index] = new Color(ClearingPalette.FoliagePen.r, ClearingPalette.FoliagePen.g, ClearingPalette.FoliagePen.b, 1f);
        }

        private static bool InsideEllipse(float u, float v, float centerU, float centerV, float radiusU, float radiusV)
        {
            float du = (u - centerU) / radiusU;
            float dv = (v - centerV) / radiusV;
            return du * du + dv * dv <= 1f;
        }

        private static Color GradeNight(float red, float green, float blue)
        {
            float liftedRed = red * (1f - ClearingPalette.BlackLift) + ClearingPalette.BlackLift;
            float liftedGreen = green * (1f - ClearingPalette.BlackLift) + ClearingPalette.BlackLift;
            float liftedBlue = blue * (1f - ClearingPalette.BlackLift) + ClearingPalette.BlackLift;
            float shadow = 1f - (liftedRed + liftedGreen + liftedBlue) / 3f;
            float gradedRed = liftedRed * Mathf.Lerp(1f, ClearingPalette.ShadowRedScale, shadow);
            float gradedGreen = liftedGreen * Mathf.Lerp(1f, ClearingPalette.ShadowGreenScale, shadow);
            float gradedBlue = Mathf.Clamp01(liftedBlue * Mathf.Lerp(1f, ClearingPalette.ShadowBlueScale, shadow) + shadow * ClearingPalette.ShadowBlueAdd);
            return new Color(gradedRed, gradedGreen, gradedBlue, 1f);
        }

        private static float[] BuildEdges(int count, int seed)
        {
            float[] widths = new float[count];
            float sum = 0f;

            for (int i = 0; i < count; i++)
            {
                widths[i] = 0.65f + ClearingPalette.Hash(i, seed) * 0.7f;
                sum += widths[i];
            }

            float[] edges = new float[count + 1];
            float cursor = 0f;
            edges[0] = 0f;

            for (int i = 0; i < count; i++)
            {
                cursor += widths[i] / sum;
                edges[i + 1] = cursor;
            }

            edges[count] = 1f;
            return edges;
        }

        private static int Cell(float[] edges, float value)
        {
            int last = edges.Length - 2;

            for (int i = 0; i < last; i++)
            {
                if (value < edges[i + 1])
                {
                    return i;
                }
            }

            return last;
        }

        private static Texture2D Create(int width, int height, Color[] pixels, bool linear)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
