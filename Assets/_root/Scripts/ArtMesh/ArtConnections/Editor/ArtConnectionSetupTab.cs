using _Project._root.Scripts.ArtMesh.ArtConnections.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Editor
{
    /// <summary>Вкладка соединения: персонаж, материал, ассет, углы кольца и цвет.</summary>
    public sealed class ArtConnectionSetupTab : IArtConnectionTab
    {
        private const string MATERIAL_PATH = "Assets/_root/Scripts/ArtMesh/ArtConnections/Runtime/Shaders/ArtConnectionDefault.mat";

        public string Title
        {
            get { return "Connection"; }
        }

        public void OnGUI(ArtConnectionEditorContext context)
        {
            ArtConnectionPreview preview = context.Preview;

            if (preview == null)
                return;

            DrawSetup(preview);
            DrawAsset(context, preview);
        }

        private void DrawSetup(ArtConnectionPreview preview)
        {
            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.Update();
            EditorGUILayout.PropertyField(previewObject.FindProperty("_character"), new GUIContent("Character"));
            EditorGUILayout.PropertyField(previewObject.FindProperty("_material"), new GUIContent("Material"));
            previewObject.ApplyModifiedProperties();
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("This Object As Character"))
                AssignCharacter(preview, preview.transform);

            if (GUILayout.Button("Default Material"))
                AssignDefaultMaterial(preview);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawAsset(ArtConnectionEditorContext context, ArtConnectionPreview preview)
        {
            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.Update();
            EditorGUILayout.PropertyField(previewObject.FindProperty("_asset"), new GUIContent("Asset"));
            previewObject.ApplyModifiedProperties();
            ArtConnectionAsset asset = preview.Asset;

            if (asset == null)
            {
                if (GUILayout.Button("Create Connection Asset"))
                    CreateAsset(preview);

                return;
            }

            asset.EnsureData();
            EditorGUI.BeginChangeCheck();
            int sides = EditorGUILayout.IntSlider("Ring Sides", asset.Sides, ArtConnectionAsset.MIN_SIDES, ArtConnectionAsset.MAX_SIDES);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(asset, "Edit connection");
                asset.Sides = sides;
                EditorUtility.SetDirty(asset);
            }

            DrawSegments(context, preview, asset);

            if (GUI.changed)
                preview.Rebuild();
        }

        private void DrawSegments(ArtConnectionEditorContext context, ArtConnectionPreview preview, ArtConnectionAsset asset)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Color", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            bool singleColor = EditorGUILayout.Toggle("Single Color", asset.SingleColor);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(asset, "Connection color");

                if (singleColor && asset.SingleColor == false && context.Segment >= 0 && context.Segment < asset.Segments.Count)
                    asset.PaletteUv = asset.Segments[context.Segment].PaletteUv;

                asset.SingleColor = singleColor;
                EditorUtility.SetDirty(asset);
            }

            if (asset.SingleColor == false)
            {
                context.Segment = Mathf.Clamp(context.Segment, 0, asset.Segments.Count - 1);

                for (int i = 0; i < asset.Segments.Count; i++)
                {
                    bool selected = GUILayout.Toggle(context.Segment == i, "Segment " + i, EditorStyles.miniButton);

                    if (selected)
                        context.Segment = i;
                }
            }

            ArtConnectionPaletteField.Draw(asset, context.Segment, preview.Material, asset.SingleColor);
        }

        private static void CreateAsset(ArtConnectionPreview preview)
        {
            string path = EditorUtility.SaveFilePanelInProject("Connection", "NewConnection", "asset", "Save the connection asset.");

            if (string.IsNullOrEmpty(path))
                return;

            ArtConnectionAsset asset = ScriptableObject.CreateInstance<ArtConnectionAsset>();
            asset.EnsureData();
            AssetDatabase.CreateAsset(asset, path);
            AssignAsset(preview, asset);
        }

        private static void AssignAsset(ArtConnectionPreview preview, ArtConnectionAsset asset)
        {
            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.FindProperty("_asset").objectReferenceValue = asset;
            previewObject.ApplyModifiedProperties();
        }

        private static void AssignCharacter(ArtConnectionPreview preview, Transform character)
        {
            if (character == null)
                return;

            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.FindProperty("_character").objectReferenceValue = character;
            previewObject.ApplyModifiedProperties();
        }

        private static void AssignDefaultMaterial(ArtConnectionPreview preview)
        {
            Material material = EnsureDefaultMaterial();

            if (material == null || preview == null)
                return;

            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.FindProperty("_material").objectReferenceValue = material;
            previewObject.ApplyModifiedProperties();
        }

        private static Material EnsureDefaultMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);

            if (material != null)
                return material;

            Shader shader = Shader.Find("ArtConnections/Unlit");

            if (shader == null)
                return null;

            material = new Material(shader);
            material.name = "ArtConnectionDefault";
            AssetDatabase.CreateAsset(material, MATERIAL_PATH);
            return material;
        }
    }
}
