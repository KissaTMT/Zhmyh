using System.IO;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>Находит и создаёт ArtFormsAuthoring для ассета: файл «Имя.authoring.asset» в той же папке.</summary>
    public static class ArtFormsAuthoringRepository
    {
        public static string PathFor(ArtFormsAsset asset)
        {
            string assetPath = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            return string.IsNullOrEmpty(assetPath) ? null : Path.ChangeExtension(assetPath, ".authoring.asset");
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

            authoring = ScriptableObject.CreateInstance<ArtFormsAuthoring>();
            authoring.Target = asset;
            AssetDatabase.CreateAsset(authoring, path);
            AssetDatabase.SaveAssets();
            return authoring;
        }
    }
}
