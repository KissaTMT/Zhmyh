using _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Window;
using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Core
{
    /// <summary>Создание объектов и ассетов: деталь, материал по умолчанию, ArtDetailAsset.</summary>
    public static class DetailObjectCreator
    {
        private const string FOLDER = "Assets/ArtDetails";
        private const string MATERIAL_PATH = FOLDER + "/ArtDetailDefault.mat";
        private const string MASK_SHADER = "ArtDetails/MaskedUnlit";
        private const int CREATE_MENU_PRIORITY = 10;

        /// <summary>Материал на шейдере ArtDetails/MaskedUnlit; создаётся один раз в Assets/ArtDetails.</summary>
        public static Material EnsureDefaultMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);

            if (material != null)
                return material;

            Shader shader = Shader.Find(MASK_SHADER);

            if (shader == null)
            {
                string message = "ArtDetails: shader " + MASK_SHADER + " was not found.";
                Debug.LogError(message);
                return null;
            }

            if (AssetDatabase.IsValidFolder(FOLDER) == false)
                AssetDatabase.CreateFolder("Assets", "ArtDetails");

            material = new Material(shader) { name = "ArtDetailDefault", color = Color.black };
            AssetDatabase.CreateAsset(material, MATERIAL_PATH);
            AssetDatabase.SaveAssets();
            return material;
        }

        public static ArtDetailAsset CreateAndAssign(ArtDetail detail)
        {
            string fileName = detail.name + "_Detail";
            string path = EditorUtility.SaveFilePanelInProject("Create ArtDetail Asset", fileName, "asset", "");

            if (string.IsNullOrEmpty(path))
                return null;

            ArtDetailAsset asset = ScriptableObject.CreateInstance<ArtDetailAsset>();
            AssetDatabase.CreateAsset(asset, path);
            DetailViewOperations.AddIdentity(asset);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(detail, "Assign ArtDetail asset");
            detail.Asset = asset;
            EditorUtility.SetDirty(detail);
            return asset;
        }

        [MenuItem("GameObject/ArtDetails/Art Detail", false, CREATE_MENU_PRIORITY)]
        private static void CreateDetail(MenuCommand command)
        {
            GameObject contextObject = command.context as GameObject != null ? (GameObject)command.context : Selection.activeGameObject;
            ArtFormsRenderer target = contextObject != null ? contextObject.GetComponentInParent<ArtFormsRenderer>() : null;
            GameObject detailObject = new GameObject("Art Detail");
            Undo.RegisterCreatedObjectUndo(detailObject, "Create Art Detail");

            if (target != null)
                detailObject.transform.SetParent(target.transform, false);
            else
                GameObjectUtility.SetParentAndAlign(detailObject, contextObject);

            ArtDetail detail = detailObject.AddComponent<ArtDetail>();

            if (target != null)
                detail.Target = target;

            Selection.activeGameObject = detailObject;
            ArtDetailEditorWindow.OpenFor(detail);
        }
    }
}
