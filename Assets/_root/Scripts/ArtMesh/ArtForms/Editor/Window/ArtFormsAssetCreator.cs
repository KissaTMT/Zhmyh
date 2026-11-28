using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Создание ассетов и объектов: ArtFormsAsset с видом Base, материал по умолчанию, GameObject с ArtFormsRenderer.</summary>
    public static class ArtFormsAssetCreator
    {
        private const int CREATE_PART_PRIORITY = 10;
        private const string MATERIAL_FOLDER = "Assets/ArtMesh";
        private const string MATERIAL_PATH = MATERIAL_FOLDER + "/ArtMeshDefault.mat";
        private const string SHADER_NAME = "ArtForms/FlatDeform";

        public static ArtFormsAsset CreateAndAssign(ArtFormsRenderer renderer)
        {
            string objectName = renderer.name;
            string defaultName = objectName + "_ArtForm";
            string path = EditorUtility.SaveFilePanelInProject("Create ArtForms Asset", defaultName, "asset", "");

            if (string.IsNullOrEmpty(path))
                return null;

            ArtFormsAsset asset = ScriptableObject.CreateInstance<ArtFormsAsset>();
            AssetDatabase.CreateAsset(asset, path);
            ViewOperations.AddBase(asset);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(renderer, "Assign ArtForms asset");
            renderer.Asset = asset;
            EditorUtility.SetDirty(renderer);
            return asset;
        }

        /// <summary>Материал на шейдере ArtForms/FlatDeform; создаётся один раз в Assets/ArtMesh.</summary>
        public static Material EnsureDefaultMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);

            if (material != null)
                return material;

            Shader shader = Shader.Find(SHADER_NAME);

            if (shader == null)
            {
                Debug.LogError("ArtForms: shader ArtForms/FlatDeform was not found.");
                return null;
            }

            if (AssetDatabase.IsValidFolder(MATERIAL_FOLDER) == false)
                AssetDatabase.CreateFolder("Assets", "ArtMesh");

            material = new Material(shader) { name = "ArtMeshDefault" };
            AssetDatabase.CreateAsset(material, MATERIAL_PATH);
            AssetDatabase.SaveAssets();
            return material;
        }

        [MenuItem("GameObject/ArtForms/Form Part", false, CREATE_PART_PRIORITY)]
        private static void CreatePart(MenuCommand command)
        {
            GameObject part = new GameObject("ArtForms Part");
            GameObjectUtility.SetParentAndAlign(part, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(part, "Create ArtForms Part");

            ArtFormsRenderer renderer = part.AddComponent<ArtFormsRenderer>();
            Material material = EnsureDefaultMaterial();

            if (material != null)
            {
                using (SerializedObject serializedObject = new SerializedObject(renderer))
                {
                    serializedObject.FindProperty("_material").objectReferenceValue = material;
                    serializedObject.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Selection.activeGameObject = part;
            ArtFormsEditorWindow.OpenFor(renderer);
        }
    }
}
