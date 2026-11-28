using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Core
{
    /// <summary>Поиск треугольника, в котором лежит точка, и её барицентрических координат. Чистая функция.</summary>
    public static class TriangleLocator
    {
        private const float CONTAINING_TRIANGLE_EPSILON = -1e-6f;
        private const float DEGENERATE_DENOMINATOR_EPSILON = 1e-12f;
        private const float BARYCENTRIC_SUM_EPSILON = 1e-9f;

        /// <summary>
        /// Ищет треугольник, содержащий p. Если точка вне меша, берётся ближайший (с зажатыми и перенормированными
        /// координатами). Возвращает false, только если вырожденная геометрия.
        /// </summary>
        public static bool Locate(Vector2[] positions, int[] triangles, Vector2 point, out int triangle, out Vector3 barycentric)
        {
            triangle = -1;
            barycentric = Vector3.zero;
            float best = float.NegativeInfinity;

            for (int index = 0; index + 2 < triangles.Length; index += 3)
            {
                Vector3 bary;

                if (Barycentric(positions[triangles[index]], positions[triangles[index + 1]], positions[triangles[index + 2]], point, out bary) == false)
                    continue;

                float minimum = Mathf.Min(bary.x, Mathf.Min(bary.y, bary.z));          // ≥ 0 = внутри

                if (minimum > best)
                {
                    best = minimum;
                    triangle = index / 3;
                    barycentric = bary;

                    if (minimum >= CONTAINING_TRIANGLE_EPSILON)
                        break;                              // нашли содержащий треугольник
                }
            }

            if (triangle < 0)
                return false;

            barycentric = new Vector3(Mathf.Max(barycentric.x, 0f), Mathf.Max(barycentric.y, 0f), Mathf.Max(barycentric.z, 0f));
            float sum = barycentric.x + barycentric.y + barycentric.z;
            barycentric = sum > BARYCENTRIC_SUM_EPSILON ? barycentric / sum : new Vector3(1f, 0f, 0f);
            return true;
        }

        public static bool Barycentric(Vector2 a, Vector2 b, Vector2 c, Vector2 point, out Vector3 barycentric)
        {
            Vector2 edgeB = b - a;
            Vector2 edgeC = c - a;
            Vector2 edgeP = point - a;
            float d00 = Vector2.Dot(edgeB, edgeB);
            float d01 = Vector2.Dot(edgeB, edgeC);
            float d11 = Vector2.Dot(edgeC, edgeC);
            float d20 = Vector2.Dot(edgeP, edgeB);
            float d21 = Vector2.Dot(edgeP, edgeC);
            float denominator = d00 * d11 - d01 * d01;

            if (Mathf.Abs(denominator) < DEGENERATE_DENOMINATOR_EPSILON)
            {
                barycentric = Vector3.zero;
                return false;
            }

            float v = (d11 * d20 - d01 * d21) / denominator;
            float w = (d00 * d21 - d01 * d20) / denominator;
            barycentric = new Vector3(1f - v - w, v, w);
            return true;
        }
    }
}
