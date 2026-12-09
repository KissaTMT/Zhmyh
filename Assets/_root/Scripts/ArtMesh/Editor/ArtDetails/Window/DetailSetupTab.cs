using System;
using System.Collections.Generic;
using _root.Scripts.ArtMesh.Editor.ArtDetails.Core;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Window
{
    /// <summary>Вкладка Setup: цель, ассет, маска, привязка к месту на меше и проверки.</summary>
    public sealed class DetailSetupTab : IDetailTab
    {
        private const float REMOVE_BUTTON_WIDTH = 26f;

        private static readonly Color _editingColor = new Color(1f, 0.9f, 0.3f);

        public string Title => "Setup";

        public void OnGUI(ArtDetailEditorContext context)
        {
            ArtDetail detail = context.Detail;

            using (SerializedObject serializedObject = new SerializedObject(detail))
            {
                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_target"), new GUIContent("Target (ArtFormsRenderer)"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_asset"), new GUIContent("View Asset"));

                if (serializedObject.ApplyModifiedProperties())
                    detail.RefreshRenderers();
            }

            if (detail.Asset == null)
            {
                if (GUILayout.Button("Create ArtDetail Asset…"))
                    DetailObjectCreator.CreateAndAssign(detail);
            }

            ListIssues(detail);

            if (detail.Target != null && detail.IsChildOfTarget == false)
            {
                if (GUILayout.Button("Parent To Target"))
                {
                    Undo.SetTransformParent(detail.transform, detail.Target.transform, "Parent detail to target");
                    detail.Refresh();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Binding On The Mesh", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Place the detail where it should sit (in the Scene View, at the desired direction) and click Bind At Detail Position. "
                + "The binding point lies on the mesh surface and moves with the deformation. "
                + "The red sphere is the binding point, and the orange triangle is the bound triangle.",
                MessageType.None);
            EditorGUILayout.LabelField(BindingLabel(detail.Binding), EditorStyles.miniLabel);

            using (new EditorGUI.DisabledScope(detail.Target == null || context.IsEditing))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Bind At Detail Position"))
                    {
                        string error;
                        bool bound = DetailBinder.BindAtDetailPosition(detail, out error);
                        context.Message = bound ? "Bound." : error;
                    }

                    if (GUILayout.Button("Rebind (After Bake)"))
                    {
                        string error;
                        bool rebound = DetailBinder.Rebind(detail, out error);
                        context.Message = rebound ? "Rebind complete." : error;
                    }

                    if (GUILayout.Button("Reset"))
                    {
                        DetailBinder.Unbind(detail);
                        context.Message = "Binding reset.";
                    }
                }
            }

            if (context.IsEditing)
                EditorGUILayout.LabelField("Binding is unavailable while a view is being edited.", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Silhouette Mask", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "The detail is not drawn outside the silhouette of the target mesh (the outer ring, recalculated every frame). "
                + "This works with materials that use the ArtDetails/MaskedUnlit shader. Inset moves the boundary inward.",
                MessageType.None);

            using (SerializedObject serializedObject = new SerializedObject(detail))
            {
                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_mask"), true);

                if (serializedObject.ApplyModifiedProperties())
                    detail.Refresh();
            }

            if (GUILayout.Button("Refresh Detail Renderers"))
                detail.RefreshRenderers();

            if (detail.Asset == null)
                return;

            DrawParts(context, detail);
        }

        private static void ListIssues(ArtDetail detail)
        {
            List<DetailIssue> issues = DetailValidator.Validate(detail);

            foreach (DetailIssue issue in issues)
                EditorGUILayout.HelpBox(issue.Text, issue.IsError ? MessageType.Error : MessageType.Warning);
        }

        private static string BindingLabel(ArtDetailBinding binding)
        {
            if (binding.IsBound == false)
                return "Not bound";

            int triangleIndex = binding.Triangle;
            string barycentricX = binding.Barycentric.x.ToString("0.00");
            string barycentricY = binding.Barycentric.y.ToString("0.00");
            string barycentricZ = binding.Barycentric.z.ToString("0.00");
            return "Bound: triangle " + triangleIndex + ", barycentric (" + barycentricX + ", " + barycentricY + ", " + barycentricZ + ")";
        }

        private static void DrawParts(ArtDetailEditorContext context, ArtDetail detail)
        {
            ArtDetailAsset asset = detail.Asset;
            ArtDetailAuthoring authoring = ArtDetailAuthoringRepository.GetOrCreate(asset);

            if (authoring == null)
                return;

            if (authoring.MatchAsset(asset))
                EditorUtility.SetDirty(authoring);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Visual Parts", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "A part is drawn as a quad, a regular grid, or a sprite mesh. Sprites of one detail come from one texture, "
                + "and the UV is written onto the mesh. The material keeps that sheet at scale 1 and offset 0.",
                MessageType.None);

            Action pending = null;

            using (SerializedObject assetObject = new SerializedObject(asset))
            using (SerializedObject authoringObject = new SerializedObject(authoring))
            {
                assetObject.Update();
                authoringObject.Update();
                SerializedProperty parts = assetObject.FindProperty("Parts");
                SerializedProperty authored = authoringObject.FindProperty("Parts");
                int count = Mathf.Min(parts.arraySize, authored.arraySize);

                for (int i = 0; i < count; i++)
                {
                    int index = i;
                    SerializedProperty part = parts.GetArrayElementAtIndex(i);
                    SerializedProperty source = authored.GetArrayElementAtIndex(i);
                    bool editing = context.IsEditingPart && context.PartIndex == index;

                    using (new EditorGUILayout.VerticalScope("box"))
                    {
                        EditorGUILayout.PropertyField(part.FindPropertyRelative("Name"), new GUIContent("Name"));
                        EditorGUILayout.PropertyField(source.FindPropertyRelative("Sprite"), new GUIContent("Sprite"));
                        EditorGUILayout.PropertyField(source.FindPropertyRelative("Mode"), new GUIContent("Mode"));
                        ArtDetailMeshMode mode = (ArtDetailMeshMode)source.FindPropertyRelative("Mode").enumValueIndex;

                        if (mode == ArtDetailMeshMode.Grid)
                        {
                            EditorGUILayout.PropertyField(source.FindPropertyRelative("Columns"), new GUIContent("Columns"));
                            EditorGUILayout.PropertyField(source.FindPropertyRelative("Rows"), new GUIContent("Rows"));
                            EditorGUILayout.PropertyField(source.FindPropertyRelative("LatticeColumns"), new GUIContent("Lattice Columns"));
                            EditorGUILayout.PropertyField(source.FindPropertyRelative("LatticeRows"), new GUIContent("Lattice Rows"));
                        }

                        EditorGUILayout.PropertyField(part.FindPropertyRelative("Material"), new GUIContent("Material"));
                        EditorGUILayout.PropertyField(part.FindPropertyRelative("LocalPosition"), new GUIContent("Position"));
                        EditorGUILayout.PropertyField(part.FindPropertyRelative("LocalEuler"), new GUIContent("Rotation"));
                        EditorGUILayout.PropertyField(part.FindPropertyRelative("LocalScale"), new GUIContent("Scale"));
                        EditorGUILayout.PropertyField(part.FindPropertyRelative("SortingOrder"), new GUIContent("Sorting Order"));

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            Color previousColor = GUI.backgroundColor;

                            if (editing)
                                GUI.backgroundColor = _editingColor;

                            if (GUILayout.Button(editing ? "Stop" : "Edit"))
                            {
                                pending = () =>
                                {
                                    if (editing)
                                        context.EndPartEdit();
                                    else
                                        context.BeginPartEdit(index);
                                };
                            }

                            GUI.backgroundColor = previousColor;

                            if (GUILayout.Button("Bake"))
                                pending = () => Bake(context, detail, authoring, index);

                            if (GUILayout.Button("X", GUILayout.Width(REMOVE_BUTTON_WIDTH)))
                                pending = () => RemovePart(context, detail, asset, authoring, index);
                        }
                    }
                }

                if (assetObject.ApplyModifiedProperties() || authoringObject.ApplyModifiedProperties())
                {
                    authoring.ApplyToAsset();
                    detail.Refresh();
                    SceneView.RepaintAll();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Part"))
                    pending = () => AddPart(detail, asset, authoring);

                if (GUILayout.Button("Bake All"))
                    pending = () => BakeAll(context, detail, authoring);
            }

            if (pending == null)
                return;

            pending();
            GUIUtility.ExitGUI();
        }

        private static void AddPart(ArtDetail detail, ArtDetailAsset asset, ArtDetailAuthoring authoring)
        {
            Undo.RecordObject(asset, "Add detail part");
            Undo.RecordObject(authoring, "Add detail part");
            int partNumber = asset.Parts.Count;
            string partName = "Part " + partNumber;
            asset.Parts.Add(new ArtDetailPart
            {
                Name = partName,
                Material = DetailObjectCreator.EnsureDefaultMaterial(),
                LocalScale = Vector3.one
            });
            authoring.MatchAsset(asset);
            authoring.ApplyToAsset();
            EditorUtility.SetDirty(authoring);
            detail.Refresh();
        }

        private static void RemovePart(ArtDetailEditorContext context, ArtDetail detail, ArtDetailAsset asset, ArtDetailAuthoring authoring, int index)
        {
            if (index < 0 || index >= asset.Parts.Count)
                return;

            context.EndPartEdit();
            Mesh mesh = asset.Parts[index].Mesh;
            Undo.RecordObject(asset, "Remove detail part");
            Undo.RecordObject(authoring, "Remove detail part");
            asset.Parts.RemoveAt(index);

            if (authoring.Parts != null && index < authoring.Parts.Count)
                authoring.Parts.RemoveAt(index);

            asset.EnsureData();

            if (mesh != null && AssetDatabase.IsSubAsset(mesh) && AssetDatabase.GetAssetPath(mesh) == AssetDatabase.GetAssetPath(asset))
                Undo.DestroyObjectImmediate(mesh);

            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(authoring);
            detail.Refresh();
        }

        private static void Bake(ArtDetailEditorContext context, ArtDetail detail, ArtDetailAuthoring authoring, int index)
        {
            authoring.ApplyToAsset();
            string error;
            bool baked = ArtDetailBaker.Bake(detail.Asset, authoring, index, out error);
            context.Message = baked ? "Part baked." : error;
            detail.Refresh();
        }

        private static void BakeAll(ArtDetailEditorContext context, ArtDetail detail, ArtDetailAuthoring authoring)
        {
            authoring.ApplyToAsset();
            string error;
            bool baked = ArtDetailBaker.BakeAll(detail.Asset, authoring, out error);
            context.Message = baked ? "Parts baked." : error;
            detail.Refresh();
        }
    }
}
