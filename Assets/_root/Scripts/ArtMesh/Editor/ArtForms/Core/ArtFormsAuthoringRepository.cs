using System.IO;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>Находит и создаёт ArtFormsAuthoring: зеркало Editor для ассета в Runtime, иначе файл рядом.</summary>
    public static class ArtFormsAuthoringRepository
    {
        public static string PathFor(ArtFormsAsset asset)
        {
            string assetPath = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            return ArtMeshAssetPaths.AuthoringPath(assetPath);
        }

        public static ArtFormsAuthoring Find(ArtFormsAsset asset)
        {
            string path = PathFor(asset);

            if (path == null)
                return null;

            ArtFormsAuthoring authoring = AssetDatabase.LoadAssetAtPath<ArtFormsAuthoring>(path);

            if (authoring != null && authoring.Target != asset)
            {
                authoring.Target = asset;
                EditorUtility.SetDirty(authoring);
            }

            return authoring;
        }

        public static ArtFormsAuthoring GetOrCreate(ArtFormsAsset asset)
        {
            ArtFormsAuthoring authoring = Find(asset);

            if (authoring != null)
                return authoring;

            string path = PathFor(asset);

            if (path == null)
                return null;

            string folder = Path.GetDirectoryName(path);

            if (folder != null)
                ArtMeshAssetPaths.EnsureFolder(folder);

            authoring = ScriptableObject.CreateInstance<ArtFormsAuthoring>();
            authoring.Target = asset;
            AssetDatabase.CreateAsset(authoring, path);
            AssetDatabase.SaveAssets();
            return authoring;
        }
    }
}
