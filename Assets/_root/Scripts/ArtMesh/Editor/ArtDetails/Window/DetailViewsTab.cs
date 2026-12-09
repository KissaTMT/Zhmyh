using System;
using _root.Scripts.ArtMesh.Editor.ArtDetails.Core;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Window
{
    /// <summary>Вкладка Views: виды детали (только Transform), предпросмотр направления и редактирование вида.</summary>
    public sealed class DetailViewsTab : IDetailTab
    {
        private const float REMOVE_BUTTON_WIDTH = 26f;

        private static readonly Color _editingColor = new Color(1f, 0.9f, 0.3f);

        private static ArtDetailAsset _copyTarget;
        private static bool _copyMirror;
        private static int _latticePart;

        public string Title => "Views";

        public void OnGUI(ArtDetailEditorContext context)
        {
            ArtDetail detail = context.Detail;
            ArtDetailAsset asset = context.Asset;

            if (asset == null)
            {
                EditorGUILayout.HelpBox("Create an ArtDetailAsset on the Setup tab first.", MessageType.Info);
                return;
            }

            if (context.Target == null)
            {
                EditorGUILayout.HelpBox("No target is set (Setup tab).", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                "A detail view stores only the Transform (position, euler, scale) for a yaw 0–360 / pitch direction. "
                + "Position is relative to the binding point, so the detail moves with the mesh deformation. "
                + "Edit makes the target show the view direction, and the detail can be moved with the usual Unity tools. "
                + "Changes are written to the view immediately.",
                MessageType.None);
            PreviewGUI(context);
            Action pending = null;   // операции над списком выполняем после отрисовки

            using (SerializedObject serializedObject = new SerializedObject(asset))
            {
                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("BlendMode"));

                if (asset.BlendMode == ArtDetailBlendMode.Shepard)
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("WeightPower"));

                SerializedProperty list = serializedObject.FindProperty("Views");

                for (int i = 0; i < list.arraySize; i++)
                {
                    int index = i;
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    bool editing = context.IsEditing && context.ViewIndex == i;

                    using (new EditorGUILayout.VerticalScope("box"))
                    {
                        EditorGUI.BeginChangeCheck();
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Name"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Yaw"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Pitch"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Position"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Euler"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Scale"));

                        if (EditorGUI.EndChangeCheck())
                        {
                            serializedObject.ApplyModifiedProperties();

                            if (editing)
                                context.Session.ApplyViewToTransform();

                            detail.Refresh();
                            SceneView.RepaintAll();
                        }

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
                                        context.EndEdit();
                                    else
                                        context.BeginEdit(index);
                                };
                            }

                            GUI.backgroundColor = previousColor;

                            if (GUILayout.Button("Take Direction"))
                                pending = () => DetailViewOperations.SetDirection(asset, index, context.Target.Yaw, context.Target.Pitch);

                            using (new EditorGUI.DisabledScope(detail.HasAnchor == false || context.IsEditing))
                            {
                                if (GUILayout.Button("Write Transform"))
                                    pending = () => DetailViewOperations.Capture(asset, index, detail);
                            }

                            if (GUILayout.Button("Reset"))
                            {
                                pending = () =>
                                {
                                    context.EndEdit();
                                    DetailViewOperations.Reset(asset, index);
                                    detail.Refresh();
                                };
                            }

                            if (GUILayout.Button("X", GUILayout.Width(REMOVE_BUTTON_WIDTH)))
                            {
                                pending = () =>
                                {
                                    context.EndEdit();
                                    DetailViewOperations.Remove(asset, index);
                                    detail.Refresh();
                                };
                            }
                        }
                    }
                }

                serializedObject.ApplyModifiedProperties();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Base"))
                {
                    pending = () =>
                    {
                        DetailViewOperations.AddIdentity(asset);
                        detail.Refresh();
                    };
                }

                using (new EditorGUI.DisabledScope(detail.HasAnchor == false || context.IsEditing))
                {
                    if (GUILayout.Button("+ View From Current"))
                    {
                        pending = () =>
                        {
                            ArtFormsRenderer target = context.Target;
                            DetailViewOperations.AddFromCurrent(asset, detail, target.Yaw, target.Pitch);
                            context.BeginEdit(asset.Views.Count - 1);
                        };
                    }
                }
            }

            if (detail.HasAnchor == false)
                EditorGUILayout.LabelField("There is no binding point. Bind the detail on the Setup tab.", EditorStyles.miniLabel);

            if (pending != null)
            {
                pending();
                GUIUtility.ExitGUI();
            }

            CopyGUI(context, asset);
        }

        private static int GridPartCount(ArtDetailAsset asset)
        {
            int count = 0;

            if (asset.Parts == null)
                return 0;

            for (int i = 0; i < asset.Parts.Count; i++)
            {
                if (asset.Parts[i].Mode == ArtDetailMeshMode.Grid)
                    count++;
            }

            return count;
        }

        private static int GridPartIndex(ArtDetailAsset asset, int gridOrdinal)
        {
            int seen = 0;

            for (int i = 0; i < asset.Parts.Count; i++)
            {
                if (asset.Parts[i].Mode != ArtDetailMeshMode.Grid)
                    continue;

                if (seen == gridOrdinal)
                    return i;

                seen++;
            }

            return -1;
        }

        private static string[] GridPartNames(ArtDetailAsset asset)
        {
            string[] names = new string[GridPartCount(asset)];
            int cursor = 0;

            for (int i = 0; i < asset.Parts.Count; i++)
            {
                if (asset.Parts[i].Mode != ArtDetailMeshMode.Grid)
                    continue;

                names[cursor] = asset.Parts[i].Name;
                cursor++;
            }

            return names;
        }

        private static void CopyGUI(ArtDetailEditorContext context, ArtDetailAsset asset)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Copy Views To Another Detail", EditorStyles.boldLabel);
            _copyTarget = (ArtDetailAsset)EditorGUILayout.ObjectField("Destination", _copyTarget, typeof(ArtDetailAsset), false);
            _copyMirror = EditorGUILayout.Toggle("Mirror On X", _copyMirror);

            if (GUILayout.Button("Copy Views"))
            {
                string warning = DetailViewCopyService.Copy(asset, _copyTarget, _copyMirror);
                string message = "Views copied.";

                if (string.IsNullOrEmpty(warning) == false)
                    message = warning;

                context.Message = message;
            }

            int gridCount = GridPartCount(asset);

            if (gridCount == 0)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Lattice", EditorStyles.boldLabel);
            _latticePart = Mathf.Clamp(_latticePart, 0, gridCount - 1);
            _latticePart = EditorGUILayout.Popup("Part", _latticePart, GridPartNames(asset));

            using (new EditorGUI.DisabledScope(context.IsEditing == false))
            {
                int partIndex = GridPartIndex(asset, _latticePart);

                if (GUILayout.Button("Grid Proxies"))
                    DetailGridProxy.Create(context.Detail, context.ViewIndex, partIndex);

                if (GUILayout.Button("Write Proxies To View"))
                    DetailGridProxy.WriteBack();

                if (GUILayout.Button("Delete Proxies"))
                    DetailGridProxy.Destroy();
            }

            EditorGUILayout.LabelField("The grid stays on the view until Write Proxies To View. Play mode does not use it.", EditorStyles.miniLabel);
        }

        // Предпросмотр направления без камеры: источник вида цели подменяется через слой IArtFormsViewSource.
        private static void PreviewGUI(ArtDetailEditorContext context)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUI.DisabledScope(context.IsEditing))
                {
                    EditorGUI.BeginChangeCheck();
                    bool on = EditorGUILayout.ToggleLeft("Preview Direction Without Camera", context.ManualPreview);

                    using (new EditorGUI.DisabledScope(on == false))
                    {
                        float yaw = EditorGUILayout.Slider("Yaw (0–360)", context.PreviewYaw, 0f, ArtDetailView.YAW_MAX);
                        float pitch = EditorGUILayout.Slider("Pitch (−90…90)", context.PreviewPitch, ArtDetailView.PITCH_MIN, ArtDetailView.PITCH_MAX);

                        if (EditorGUI.EndChangeCheck())
                            context.SetPreview(on, yaw, pitch);
                    }
                }

                if (context.IsEditing)
                    EditorGUILayout.LabelField("While a view is being edited, that view sets the direction.", EditorStyles.miniLabel);
            }
        }
    }
}
