using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Отрицательный масштаб по X или Y зеркалит вершины меша. UV остаются на своих вершинах,
    /// поэтому картинка едет вместе с контуром. Обход треугольников возвращается, грань та же.
    /// На объекте остаётся положительный размер.
    /// </summary>
    public static class ArtDetailUvMirror
    {
        public static bool Flips(Vector3 storedScale)
        {
            return storedScale.x < 0f || storedScale.y < 0f;
        }

        public static Vector3 SceneScale(Vector3 storedScale)
        {
            return new Vector3(Mathf.Abs(storedScale.x), Mathf.Abs(storedScale.y), storedScale.z);
        }

        /// <summary>Знак зеркала берётся из сохранённого масштаба. Отрицательная ось на объекте тоже включает зеркало.</summary>
        public static Vector3 WithStoredSign(Vector3 sceneScale, Vector3 storedScale)
        {
            return new Vector3(
                Axis(sceneScale.x, storedScale.x),
                Axis(sceneScale.y, storedScale.y),
                sceneScale.z);
        }

        public static Mesh Copy(Mesh source, bool flipX, bool flipY)
        {
            if (source == null || (flipX == false && flipY == false))
                return null;

            Vector3[] vertices = source.vertices;
            Vector2[] uv = source.uv;
            int[] triangles = source.triangles;

            if (vertices == null || vertices.Length == 0 || uv == null || uv.Length == 0)
                return null;

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];

                if (flipX)
                    vertex.x = -vertex.x;

                if (flipY)
                    vertex.y = -vertex.y;

                vertices[i] = vertex;
            }

            if (flipX != flipY)
                ReverseWinding(triangles);

            string meshName = source.name + " Mirror";
            Mesh copy = new Mesh
            {
                name = meshName,
                hideFlags = HideFlags.DontSave,
                indexFormat = source.indexFormat
            };
            copy.vertices = vertices;
            copy.normals = source.normals;
            copy.uv = uv;
            copy.triangles = triangles;
            copy.RecalculateBounds();
            return copy;
        }

        public static void Flip(Vector2[] uv, bool flipX, bool flipY)
        {
            float minX = uv[0].x;
            float maxX = uv[0].x;
            float minY = uv[0].y;
            float maxY = uv[0].y;

            for (int i = 1; i < uv.Length; i++)
            {
                Vector2 texel = uv[i];

                if (texel.x < minX)
                    minX = texel.x;

                if (texel.x > maxX)
                    maxX = texel.x;

                if (texel.y < minY)
                    minY = texel.y;

                if (texel.y > maxY)
                    maxY = texel.y;
            }

            for (int i = 0; i < uv.Length; i++)
            {
                Vector2 texel = uv[i];

                if (flipX)
                    texel.x = minX + maxX - texel.x;

                if (flipY)
                    texel.y = minY + maxY - texel.y;

                uv[i] = texel;
            }
        }

        private static void ReverseWinding(int[] triangles)
        {
            if (triangles == null)
                return;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int swap = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = swap;
            }
        }

        private static float Axis(float scene, float stored)
        {
            float magnitude = Mathf.Abs(scene);

            if (scene < 0f || stored < 0f)
                return -magnitude;

            return magnitude;
        }
    }
}
