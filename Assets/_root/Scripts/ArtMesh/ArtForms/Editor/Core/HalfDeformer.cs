using System;
using System.Collections.Generic;

using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour;

using ShapeContour = _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour.Contour;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Сажает перегородку и внешний край одной половины на контур спрайта.
    /// Перегородка идёт по дальней стороне контура, внешний край — по ближней к этой половине.
    /// Пишет только переданные индексы. Глубина задаётся отдельно, остальные вершины не трогает.
    /// </summary>
    public static class HalfDeformer
    {
        private const float LENGTH_EPSILON = 1e-6f;

        public static bool TryPlace(
            Mesh mesh,
            Sprite shape,
            int[] seam,
            int[] rim,
            bool mirror,
            float depth,
            float alphaThreshold,
            Vector3[] deltas,
            out string error)
        {
            error = null;

            if (mesh == null || deltas == null)
            {
                error = "The mesh is not built.";
                return false;
            }

            if (shape == null || seam == null || seam.Length < 2 || rim == null || rim.Length == 0)
            {
                error = "The half contour is missing.";
                return false;
            }

            ShapeContour contour;

            try
            {
                contour = ContourExtractor.Extract(shape, alphaThreshold);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }

            if (contour == null)
            {
                error = "Shape contour is empty.";
                return false;
            }

            if (mirror)
                contour = contour.Mirrored();

            Vector2[] left;
            Vector2[] right;
            SplitSides(contour, out left, out right);
            Vector2[] seamChain = mirror ? left : right;
            Vector2[] rimChain = mirror ? right : left;
            Vector3[] vertices = mesh.vertices;
            Write(vertices, deltas, seam, Place(seamChain, seam.Length, true), depth);
            Write(vertices, deltas, rim, Place(rimChain, rim.Length, false), depth);
            return true;
        }

        private static void SplitSides(ShapeContour contour, out Vector2[] left, out Vector2[] right)
        {
            Vector2[] points = contour.Pts;
            int top = 0;
            int bottom = 0;

            for (int i = 1; i < points.Length; i++)
            {
                if (points[i].y > points[top].y)
                    top = i;

                if (points[i].y < points[bottom].y)
                    bottom = i;
            }

            Vector2[] forward = Walk(points, top, bottom, 1);
            Vector2[] backward = Walk(points, top, bottom, -1);

            if (AverageX(forward) <= AverageX(backward))
            {
                left = forward;
                right = backward;
            }
            else
            {
                left = backward;
                right = forward;
            }
        }

        private static Vector2[] Walk(Vector2[] points, int start, int end, int step)
        {
            List<Vector2> chain = new List<Vector2>();
            int index = start;
            int guard = 0;

            while (guard <= points.Length)
            {
                chain.Add(points[index]);

                if (index == end)
                    break;

                index = (index + step + points.Length) % points.Length;
                guard++;
            }

            return chain.ToArray();
        }

        private static float AverageX(Vector2[] chain)
        {
            float sum = 0f;

            for (int i = 0; i < chain.Length; i++)
                sum += chain[i].x;

            return chain.Length == 0 ? 0f : sum / chain.Length;
        }

        private static Vector2[] Place(Vector2[] chain, int count, bool includeEnds)
        {
            Vector2[] placed = new Vector2[count];
            float[] cumulative = new float[chain.Length];

            for (int i = 1; i < chain.Length; i++)
                cumulative[i] = cumulative[i - 1] + Vector2.Distance(chain[i - 1], chain[i]);

            float length = cumulative[chain.Length - 1];

            for (int i = 0; i < count; i++)
            {
                float fraction;

                if (includeEnds)
                    fraction = count == 1 ? 0f : (float)i / (count - 1);
                else
                    fraction = (float)(i + 1) / (count + 1);

                placed[i] = Sample(chain, cumulative, length, fraction);
            }

            return placed;
        }

        private static Vector2 Sample(Vector2[] chain, float[] cumulative, float length, float fraction)
        {
            if (chain.Length == 0)
                return Vector2.zero;

            if (chain.Length == 1 || length <= LENGTH_EPSILON)
                return chain[0];

            float distance = Mathf.Clamp01(fraction) * length;
            int segment = 0;

            while (segment < chain.Length - 2 && cumulative[segment + 1] < distance)
                segment++;

            float span = cumulative[segment + 1] - cumulative[segment];
            float t = span > LENGTH_EPSILON ? (distance - cumulative[segment]) / span : 0f;
            return Vector2.Lerp(chain[segment], chain[segment + 1], t);
        }

        private static void Write(Vector3[] vertices, Vector3[] deltas, int[] indices, Vector2[] targets, float depth)
        {
            for (int i = 0; i < indices.Length; i++)
            {
                int index = indices[i];
                Vector3 vertex = vertices[index];
                Vector2 target = targets[i];
                deltas[index] = new Vector3(target.x - vertex.x, target.y - vertex.y, depth);
            }
        }
    }
}
