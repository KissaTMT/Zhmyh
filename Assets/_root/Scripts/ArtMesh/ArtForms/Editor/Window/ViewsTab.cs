using System;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Вкладка Views: список видов ассета, параметры вида, предпросмотр направления и операции над видами.</summary>
    public sealed class ViewsTab : IArtFormsTab
    {
        private const float YAW_MAX = 360f;
        private const float PITCH_MIN = -90f;
        private const float PITCH_MAX = 90f;
        private const float REMOVE_BUTTON_WIDTH = 26f;

        private static readonly Color _editingTint = new Color(1f, .9f, .3f);

        private static ArtFormsAsset _copyTarget;
        private static bool _copyMirrorX;
        private static bool _copyMirrorY;
        private static bool _copyMirrorOffset = true;
        private static bool _copyMirrorVertices = true;
        private static bool _copyMirrorAngles = true;
        private static bool _mirrorAxisX = true;
        private static bool _mirrorAxisY;
        private static bool _mirrorOffset = true;
        private static bool _mirrorVertices = true;
        private static bool _mirrorAngles = true;

        public string Title => "Views";

        public void OnGUI(ArtFormsEditorContext context)
        {
            ArtFormsAsset asset = context.Asset;

            if (asset == null)
            {
                EditorGUILayout.HelpBox("Create an ArtFormsAsset on the Mesh tab first.", MessageType.Info);
                return;
            }

            if (asset.Mesh == null)
            {
                EditorGUILayout.HelpBox("Bake the mesh first (Mesh tab → Bake).", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                "A view is a camera direction (yaw 0–360, pitch), plus scale, offset (offset.z is depth), and lattice and vertex offsets. " +
                "Each view is set up by hand. On an arc the form blends only the two neighboring views, so a value set on both ends stays constant between them. " +
                "Copy makes an independent duplicate. Mirror uses the axes and parts chosen below. Angles on X turn yaw 90° into 270° (and back). Copy first, then mirror the copy if you want the other side.",
                MessageType.None);

            PreviewGUI(context);
            MirrorGUI();

            Action pending = null;   // операции над списком выполняем после отрисовки, чтобы не менять список в цикле

            using (SerializedObject serializedObject = new SerializedObject(asset))
            {
                serializedObject.Update();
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
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Scale"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Offset"));

                        if (EditorGUI.EndChangeCheck())
                        {
                            serializedObject.ApplyModifiedProperties();
                            context.Target.Refresh();
                            context.RepositionProxies();
                            SceneView.RepaintAll();
                        }

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            Color previous = GUI.backgroundColor;

                            if (editing)
                                GUI.backgroundColor = _editingTint;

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

                            GUI.backgroundColor = previous;

                            if (GUILayout.Button("Capture Direction"))
                                pending = () => ViewOperations.SetDirection(asset, index, context.Target.Yaw, context.Target.Pitch);

                            if (GUILayout.Button("Copy"))
                                pending = () => CopyView(context, index);

                            if (GUILayout.Button("Mirror"))
                                pending = () => MirrorView(context, index);

                            if (GUILayout.Button("Reset"))
                            {
                                pending = () =>
                                {
                                    context.DestroyProxies();
                                    ViewOperations.Reset(asset, index);
                                    context.Target.Refresh();
                                };
                            }

                            if (GUILayout.Button("X", GUILayout.Width(REMOVE_BUTTON_WIDTH)))
                            {
                                pending = () =>
                                {
                                    context.EndEdit();
                                    ViewOperations.Remove(asset, index);
                                    context.Target.Refresh();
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
                    pending = () => { ViewOperations.AddBase(asset); context.Target.Refresh(); };

                if (GUILayout.Button("+ View From Current"))
                {
                    pending = () =>
                    {
                        context.EndEdit();
                        ArtFormsRenderer renderer = context.Target;
                        ViewOperations.AddFromState(asset, renderer.State, renderer.Yaw, renderer.Pitch);
                        context.BeginEdit(asset.Views.Count - 1);
                    };
                }
            }

            CopyGUI(context, asset);

            if (pending != null)
            {
                pending();
                GUIUtility.ExitGUI();
            }
        }

        // Предпросмотр направления без камеры: источник вида подменяется через слой IArtFormsViewSource.
        private static void PreviewGUI(ArtFormsEditorContext context)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUI.BeginChangeCheck();
                bool on = EditorGUILayout.ToggleLeft("Preview Direction Without Camera", context.ManualPreview);

                using (new EditorGUI.DisabledScope(on == false))
                {
                    float yaw = EditorGUILayout.Slider("Yaw (0–360)", context.ManualYaw, 0f, YAW_MAX);
                    float pitch = EditorGUILayout.Slider("Pitch (−90…90)", context.ManualPitch, PITCH_MIN, PITCH_MAX);

                    if (EditorGUI.EndChangeCheck())
                        context.SetManualPreview(on, yaw, pitch);
                }

                if (on && context.IsEditing)
                    EditorGUILayout.LabelField("While a view is being edited, that view is shown.", EditorStyles.miniLabel);
            }
        }

        private static void CopyView(ArtFormsEditorContext context, int index)
        {
            context.EndEdit();
            ArtFormsView copy = ViewOperations.Duplicate(context.Asset, index);

            if (copy == null)
                return;

            string viewName = copy.Name;
            context.Message = "Copied view \"" + viewName + "\".";
            context.BeginEdit(context.Asset.Views.Count - 1);
        }

        private static void MirrorGUI()
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Mirror", EditorStyles.boldLabel);

                MirrorOptionsGUI(ref _mirrorAxisX, ref _mirrorAxisY, ref _mirrorOffset, ref _mirrorVertices, ref _mirrorAngles);
            }
        }

        private static void MirrorView(ArtFormsEditorContext context, int index)
        {
            context.DestroyProxies();

            if (ViewMirrorService.Apply(context.Asset, index, _mirrorAxisX, _mirrorAxisY, _mirrorOffset, _mirrorVertices, _mirrorAngles, out string error) == false)
            {
                context.Message = error;
                return;
            }

            context.Target.Refresh();
            ArtFormsView view = context.Asset.Views[index];
            string viewName = view.Name;
            string yawText = view.Yaw.ToString("0.#");
            context.Message = "Mirrored view \"" + viewName + "\" (yaw " + yawText + "°).";
        }

        private static void MirrorOptionsGUI(ref bool axisX, ref bool axisY, ref bool offset, ref bool vertices, ref bool angles)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                axisX = EditorGUILayout.ToggleLeft("Axis X", axisX, GUILayout.Width(70f));
                axisY = EditorGUILayout.ToggleLeft("Axis Y", axisY, GUILayout.Width(70f));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                offset = EditorGUILayout.ToggleLeft("Offset", offset, GUILayout.Width(70f));
                vertices = EditorGUILayout.ToggleLeft("Vertices", vertices, GUILayout.Width(80f));
                angles = EditorGUILayout.ToggleLeft("Angles", angles, GUILayout.Width(70f));
            }

            EditorGUILayout.LabelField("Angles on X: yaw 90° ↔ 270°. Angles on Y: pitch flips sign.", EditorStyles.miniLabel);
        }

        private static void CopyGUI(ArtFormsEditorContext context, ArtFormsAsset asset)
        {
            EditorGUILayout.Space();

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Copy Views to Another Form", EditorStyles.boldLabel);
                _copyTarget = (ArtFormsAsset)EditorGUILayout.ObjectField("Destination", _copyTarget, typeof(ArtFormsAsset), false);
                EditorGUILayout.LabelField("Mirror while copying", EditorStyles.miniLabel);
                MirrorOptionsGUI(ref _copyMirrorX, ref _copyMirrorY, ref _copyMirrorOffset, ref _copyMirrorVertices, ref _copyMirrorAngles);

                if (GUILayout.Button("Copy Views"))
                {
                    string warning = ViewCopyService.Copy(asset, _copyTarget, _copyMirrorX, _copyMirrorY, _copyMirrorOffset, _copyMirrorVertices, _copyMirrorAngles);
                    context.Message = string.IsNullOrEmpty(warning) ? "Views copied." : warning;
                }
            }
        }
    }
}
