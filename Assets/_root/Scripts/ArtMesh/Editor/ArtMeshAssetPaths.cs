using System.IO;
using UnityEditor;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor
{
    /// <summary>
    /// Папки модели: данные в Runtime, авторские файлы в зеркале Editor.
    /// </summary>
    public static class ArtMeshAssetPaths
    {
        public const string RUNTIME_ROOT = "Assets/_root/ArtMesh/Runtime";
        public const string EDITOR_ROOT = "Assets/_root/ArtMesh/Editor";
        public const string MATERIALS = RUNTIME_ROOT + "/Materials";
        public const string MODELS = RUNTIME_ROOT + "/Models";
        public const string FORMS = "Forms";
        public const string DETAILS = "Details";
        public const string CONNECTIONS = "Connections";
        public const string FORM_MATERIAL = MATERIALS + "/ArtMeshDefault.mat";
        public const string DETAIL_MATERIAL = MATERIALS + "/ArtDetailDefault.mat";
        public const string CONNECTION_MATERIAL = MATERIALS + "/ArtConnectionDefault.mat";

        public static string ModelFolder(string modelName)
        {
            return MODELS + "/" + modelName;
        }

        public static string DataFolder(Object target, string kind)
        {
            string model = ModelName(target);

            if (model == null)
                return MODELS;

            return MODELS + "/" + model + "/" + kind;
        }

        public static string AuthoringPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return null;

            string runtimePrefix = RUNTIME_ROOT + "/";

            if (assetPath.StartsWith(runtimePrefix))
            {
                string mirror = EDITOR_ROOT + "/" + assetPath.Substring(runtimePrefix.Length);
                return Path.ChangeExtension(mirror, ".authoring.asset");
            }

            return Path.ChangeExtension(assetPath, ".authoring.asset");
        }

        public static void EnsureFolder(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder))
                return;

            assetFolder = assetFolder.Replace('\\', '/');
            string[] parts = assetFolder.Split('/');
            string current = parts[0];

            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];

                if (AssetDatabase.IsValidFolder(next) == false)
                    AssetDatabase.CreateFolder(current, parts[i]);

                current = next;
            }
        }

        private static string ModelName(Object target)
        {
            if (target == null)
                return null;

            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(target);

            if (string.IsNullOrEmpty(prefabPath))
                prefabPath = AssetDatabase.GetAssetPath(target);

            return ModelNameFromPath(prefabPath);
        }

        private static string ModelNameFromPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return null;

            string token = "/Models/";
            int index = assetPath.IndexOf(token);

            if (index < 0)
                return null;

            string rest = assetPath.Substring(index + token.Length);
            int slash = rest.IndexOf('/');

            if (slash <= 0)
                return null;

            return rest.Substring(0, slash);
        }
    }
}
