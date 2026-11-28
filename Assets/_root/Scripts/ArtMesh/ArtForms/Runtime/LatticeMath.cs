using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>Бикубическая (Catmull-Rom) сетка сессии редактора. В шейдер узлы не передаются.</summary>
    public static class LatticeMath
    {
        public const int MAX_DIM = 8;

        private const float MIN_AXIS_SIZE = 1e-5f;
        private const float CELL_EDGE_EPSILON = 1e-3f;
        private const int CATMULL_ROM_SAMPLE_COUNT = 4;

        /// <summary>Смещение (xyz) в точке p плоскости XY. Сетка фиксирована: min..min+size.</summary>
        public static Vector3 Eval(Vector3[] d, int cols, int rows, Vector2 min, Vector2 size, Vector2 p)
        {
            if (d == null || d.Length < cols * rows || size.x < MIN_AXIS_SIZE || size.y < MIN_AXIS_SIZE)
                return Vector3.zero;

            float gx = Mathf.Clamp((p.x - min.x) / size.x * (cols - 1), 0f, cols - 1 - CELL_EDGE_EPSILON);
            float gy = Mathf.Clamp((p.y - min.y) / size.y * (rows - 1), 0f, rows - 1 - CELL_EDGE_EPSILON);
            int cx = (int)gx;
            int cy = (int)gy;
            Vector4 wx = CR(gx - cx);
            Vector4 wy = CR(gy - cy);
            Vector3 r = Vector3.zero;

            for (int j = 0; j < CATMULL_ROM_SAMPLE_COUNT; j++)
            {
                int jj = Mathf.Clamp(cy - 1 + j, 0, rows - 1);
                Vector3 row = Vector3.zero;

                for (int i = 0; i < CATMULL_ROM_SAMPLE_COUNT; i++)
                {
                    int ii = Mathf.Clamp(cx - 1 + i, 0, cols - 1);
                    row += wx[i] * d[jj * cols + ii];
                }

                r += wy[j] * row;
            }

            return r;
        }

        private static Vector4 CR(float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return new Vector4(
                -0.5f * t3 + t2 - 0.5f * t,
                1.5f * t3 - 2.5f * t2 + 1f,
                -1.5f * t3 + 2f * t2 + 0.5f * t,
                0.5f * t3 - 0.5f * t2);
        }
    }
}
