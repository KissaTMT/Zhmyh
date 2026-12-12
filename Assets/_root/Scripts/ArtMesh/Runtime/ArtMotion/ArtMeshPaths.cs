using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>Путь части от корня сборки. Корень в путь не входит.</summary>
    public static class ArtMeshPaths
    {
        public const char SEPARATOR = '/';

        public static string Of(Transform root, Transform target)
        {
            if (root == null || target == null || target == root)
                return "";

            string path = target.name;
            Transform cursor = target.parent;

            while (cursor != null && cursor != root)
            {
                path = cursor.name + SEPARATOR + path;
                cursor = cursor.parent;
            }

            if (cursor != root)
                return "";

            return path;
        }

        public static string Point(string chain, int index)
        {
            return chain + SEPARATOR + index.ToString();
        }
    }
}
