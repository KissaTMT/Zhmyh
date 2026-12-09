using _root.Scripts.ArtMesh.Editor.ArtDetails.Window;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    /// <summary>Создание объектов и ассетов: деталь, материал по умолчанию, ArtDetailAsset.</summary>
    public static class DetailObjectCreator
    {
        private const string MASK_SHADER = "ArtDetails/MaskedUnlit";
        private const int CREATE_MENU_PRIORITY = 101;

        /// <summary>Материал на шейдере ArtDetails/MaskedUnlit; создаётся один раз в Runtime/Materials.</summary>
        public static Material EnsureDefaultMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(ArtMeshAssetPaths.DETAIL_MATERIAL);

            if (material != null)
                return material;

            Shader shader = Shader.Find(MASK_SHADER);

            if (shader == null)
            {
                string message = "ArtDetails: shader " + MASK_SHADER + " was not found.";
                Debug.LogError(message);
                return null;
            }

            ArtMeshAssetPaths.EnsureFolder(ArtMeshAssetPaths.MATERIALS);
            material = new Material(shader) { name = "ArtDetailDefault", color = Color.black };
            AssetDatabase.CreateAsset(material, ArtMeshAssetPaths.DETAIL_MATERIAL);
            AssetDatabase.SaveAssets();
            return material;
        }

        public static ArtDetailAsset CreateAndAssign(ArtDetail detail)
        {
            string fileName = detail.name + "_Detail";
            string directory = ArtMeshAssetPaths.DataFolder(detail, ArtMeshAssetPaths.DETAILS);
            ArtMeshAssetPaths.EnsureFolder(directory);
            string path = EditorUtility.SaveFilePanelInProject("Create ArtDetail Asset", fileName, "asset", "", directory);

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

        [MenuItem("GameObject/ArtMesh/ArtDetails", false, CREATE_MENU_PRIORITY)]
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
