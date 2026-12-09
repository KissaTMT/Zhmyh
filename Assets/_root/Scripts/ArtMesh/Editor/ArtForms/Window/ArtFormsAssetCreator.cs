using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>Создание ассетов и объектов: ArtFormsAsset с видом Base, материал по умолчанию, GameObject с ArtFormsRenderer.</summary>
    public static class ArtFormsAssetCreator
    {
        private const int CREATE_PART_PRIORITY = 100;
        private const string SHADER_NAME = "ArtForms/FlatDeform";

        public static ArtFormsAsset CreateAndAssign(ArtFormsRenderer renderer)
        {
            string objectName = renderer.name;
            string defaultName = objectName + "_ArtForm";
            string directory = ArtMeshAssetPaths.DataFolder(renderer, ArtMeshAssetPaths.FORMS);
            ArtMeshAssetPaths.EnsureFolder(directory);
            string path = EditorUtility.SaveFilePanelInProject("Create ArtForms Asset", defaultName, "asset", "", directory);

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

        /// <summary>Материал на шейдере ArtForms/FlatDeform; создаётся один раз в Runtime/Materials.</summary>
        public static Material EnsureDefaultMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(ArtMeshAssetPaths.FORM_MATERIAL);

            if (material != null)
                return material;

            Shader shader = Shader.Find(SHADER_NAME);

            if (shader == null)
            {
                Debug.LogError("ArtForms: shader ArtForms/FlatDeform was not found.");
                return null;
            }

            ArtMeshAssetPaths.EnsureFolder(ArtMeshAssetPaths.MATERIALS);
            material = new Material(shader) { name = "ArtMeshDefault" };
            AssetDatabase.CreateAsset(material, ArtMeshAssetPaths.FORM_MATERIAL);
            AssetDatabase.SaveAssets();
            return material;
        }

        [MenuItem("GameObject/ArtMesh/ArtForms", false, CREATE_PART_PRIORITY)]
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
