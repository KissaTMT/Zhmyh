using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>Вкладка соединения: оси, размер, материал, ассет и цвет.</summary>
    public sealed class ArtConnectionSetupTab : IArtConnectionTab
    {
        private const float MIN_SIZE = 0.0001f;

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
            EditorGUILayout.PropertyField(previewObject.FindProperty("_space"), new GUIContent("Space"));
            EditorGUILayout.PropertyField(previewObject.FindProperty("_material"), new GUIContent("Material"));
            previewObject.ApplyModifiedProperties();
            DrawSize(preview);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("This Object As Space"))
                AssignSpace(preview, preview.transform);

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
            string directory = ArtMeshAssetPaths.DataFolder(preview, ArtMeshAssetPaths.CONNECTIONS);
            ArtMeshAssetPaths.EnsureFolder(directory);
            string path = EditorUtility.SaveFilePanelInProject("Connection", "NewConnection", "asset", "Save the connection asset.", directory);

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

        private static void DrawSize(ArtConnectionPreview preview)
        {
            Transform space = preview.Space != null ? preview.Space : preview.transform;
            EditorGUILayout.HelpBox("Size is the scale of Space. Offsets and thickness scale together.", MessageType.None);
            EditorGUI.BeginChangeCheck();
            float size = EditorGUILayout.FloatField("Size", space.localScale.x);

            if (EditorGUI.EndChangeCheck() == false)
                return;

            Undo.RecordObject(space, "Connection size");
            float next = Mathf.Max(MIN_SIZE, size);
            space.localScale = new Vector3(next, next, next);
            EditorUtility.SetDirty(space);
            preview.Rebuild();
        }

        private static void AssignSpace(ArtConnectionPreview preview, Transform space)
        {
            if (space == null)
                return;

            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.FindProperty("_space").objectReferenceValue = space;
            previewObject.ApplyModifiedProperties();
        }

        private static void AssignDefaultMaterial(ArtConnectionPreview preview)
        {
            Material material = DefaultMaterial();

            if (material == null || preview == null)
                return;

            SerializedObject previewObject = new SerializedObject(preview);
            previewObject.FindProperty("_material").objectReferenceValue = material;
            previewObject.ApplyModifiedProperties();
        }

        public static Material DefaultMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(ArtMeshAssetPaths.CONNECTION_MATERIAL);

            if (material != null)
                return material;

            Shader shader = Shader.Find("ArtConnectionsLit");

            if (shader == null)
                return null;

            ArtMeshAssetPaths.EnsureFolder(ArtMeshAssetPaths.MATERIALS);
            material = new Material(shader);
            material.name = "ArtConnectionDefault";
            AssetDatabase.CreateAsset(material, ArtMeshAssetPaths.CONNECTION_MATERIAL);
            return material;
        }
    }
}
