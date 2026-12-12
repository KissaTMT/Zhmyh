using System;
using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Editor.ArtForms.Proxies;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>Вкладка Views: список видов ассета, параметры вида, предпросмотр направления и операции над видами.</summary>
    public sealed class ViewsTab : IArtFormsTab
    {
        private const float YAW_MAX = 360f;
        private const float PITCH_MIN = -90f;
        private const float PITCH_MAX = 90f;
        private const float REMOVE_BUTTON_WIDTH = 26f;
        private const float COPY_LIST_MAX_HEIGHT = 160f;

        private static readonly Color _editingTint = new Color(1f, .9f, .3f);

        private static ArtFormsAsset _copyTarget;
        private static int _copySourceId;
        private static bool[] _copySelection;
        private static Vector2 _copyScroll;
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
        private static MirrorPivot _mirrorPivot = MirrorPivot.Origin;

        public string Title => "Views";

        public static MirrorPivot AxisPivot => _mirrorPivot;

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
                EditorGUILayout.HelpBox("Build the mesh first (Mesh tab → Build).", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                "A view is a camera direction (yaw 0–360, pitch), plus scale, offset (offset.z is depth), and lattice and vertex offsets. " +
                "Each view is set up by hand. On an arc the form blends only the two neighboring views, so a value set on both ends stays constant between them. " +
                "Copy makes an independent duplicate. Mirror uses the axes and parts chosen below. The axes cross at the part origin, the base-mesh center, or a proxy you place. Angles on X turn yaw 90° into 270° (and back). Copy first, then mirror the copy if you want the other side.",
                MessageType.None);

            PreviewGUI(context);
            MirrorGUI(context);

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
                        SerializedProperty disabled = element.FindPropertyRelative("_disabled");
                        bool enabled = EditorGUILayout.Toggle("Enabled", disabled.boolValue == false);

                        if (disabled.boolValue == enabled)
                            disabled.boolValue = enabled == false;

                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Name"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Yaw"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Pitch"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Scale"));
                        EditorGUILayout.PropertyField(element.FindPropertyRelative("Offset"));

                        if (EditorGUI.EndChangeCheck())
                        {
                            serializedObject.ApplyModifiedProperties();
                            asset.MarkDataChanged();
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

                if (serializedObject.ApplyModifiedProperties())
                    asset.MarkDataChanged();
            }

            if (GUILayout.Button("Rebuild Atlas"))
            {
                ArtFormsPayloadBaker.Write(asset);
                AssetDatabase.SaveAssets();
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

        private static void MirrorGUI(ArtFormsEditorContext context)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Mirror", EditorStyles.boldLabel);
                _mirrorPivot = (MirrorPivot)EditorGUILayout.EnumPopup("Cross at", _mirrorPivot);
                PivotGUI(context);
                MirrorOptionsGUI(ref _mirrorAxisX, ref _mirrorAxisY, ref _mirrorOffset, ref _mirrorVertices, ref _mirrorAngles);
            }
        }

        private static void PivotGUI(ArtFormsEditorContext context)
        {
            if (_mirrorPivot == MirrorPivot.Origin)
            {
                EditorGUILayout.LabelField("Vertices cross at the part origin. Offset still flips across that origin. A mesh that is not radial is mirrored by vertex position.", EditorStyles.miniLabel);
                return;
            }

            if (_mirrorPivot == MirrorPivot.MeshCenter)
            {
                EditorGUILayout.LabelField("Vertex axes cross at the base-mesh center. Cyan flips X, yellow flips Y. Offset still flips across the part origin.", EditorStyles.miniLabel);
                return;
            }

            Transform axis = MirrorAxisProxy.Find(context.Target);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(axis == null ? "Place Axis" : "Select Axis"))
                    PlaceMirrorAxis(context);

                using (new EditorGUI.DisabledScope(axis == null))
                {
                    if (GUILayout.Button("Remove Axis"))
                    {
                        MirrorAxisProxy.Destroy(context.Target);
                        context.Message = "Mirror axis removed.";
                    }
                }
            }

            EditorGUILayout.LabelField("Select Axis or the white cube, then W to move and E to turn. The axis stays in mesh space and rides the current view. Vertices mirror across it. Offset still flips across the part origin.", EditorStyles.miniLabel);
        }

        private static void PlaceMirrorAxis(ArtFormsEditorContext context)
        {
            Transform axis = MirrorAxisProxy.Place(context.Target, out string error);

            if (axis == null)
            {
                context.Message = error;
                return;
            }

            context.Message = "Mirror axis is at the base-mesh center. Move it with W, turn it with E.";
            SceneView.RepaintAll();
        }

        private static void MirrorView(ArtFormsEditorContext context, int index)
        {
            context.DestroyProxies();

            if (TryMirrorFrame(context, _mirrorVertices, out MirrorFrame frame, out string frameError) == false)
            {
                context.Message = frameError;
                return;
            }

            if (ViewMirrorService.Apply(context.Asset, index, _mirrorAxisX, _mirrorAxisY, _mirrorOffset, _mirrorVertices, _mirrorAngles, frame, out string error) == false)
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

            EditorGUILayout.LabelField("Angles on X: yaw 90° ↔ 270°. Angles on Y: pitch flips sign. Angles ignore the cross point.", EditorStyles.miniLabel);
        }

        private static bool TryMirrorFrame(ArtFormsEditorContext context, bool needsFrame, out MirrorFrame frame, out string error)
        {
            frame = MirrorFrame.PartOrigin;
            error = null;

            if (needsFrame == false)
                return true;

            Transform axis = _mirrorPivot == MirrorPivot.Proxy ? MirrorAxisProxy.Find(context.Target) : null;
            return MirrorFrames.TryResolve(_mirrorPivot, context.Asset, axis, out frame, out error);
        }

        private static void CopyGUI(ArtFormsEditorContext context, ArtFormsAsset asset)
        {
            EditorGUILayout.Space();

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Copy Views to Another Form", EditorStyles.boldLabel);
                _copyTarget = (ArtFormsAsset)EditorGUILayout.ObjectField("Destination", _copyTarget, typeof(ArtFormsAsset), false);
                EditorGUILayout.LabelField("Checked views replace a destination view with the same yaw and pitch.", EditorStyles.miniLabel);
                CopySelectionGUI(asset);
                EditorGUILayout.LabelField("Mirror while copying. The cross point is the one chosen in Mirror above.", EditorStyles.miniLabel);
                MirrorOptionsGUI(ref _copyMirrorX, ref _copyMirrorY, ref _copyMirrorOffset, ref _copyMirrorVertices, ref _copyMirrorAngles);

                List<int> indices = SelectedCopyIndices();

                using (new EditorGUI.DisabledScope(indices.Count == 0))
                {
                    if (GUILayout.Button("Copy Selected"))
                    {
                        Transform axis = _mirrorPivot == MirrorPivot.Proxy ? MirrorAxisProxy.Find(context.Target) : null;
                        string warning = ViewCopyService.Copy(asset, _copyTarget, indices, _copyMirrorX, _copyMirrorY, _copyMirrorOffset, _copyMirrorVertices, _copyMirrorAngles, _mirrorPivot, axis);
                        context.Message = string.IsNullOrEmpty(warning) ? CopiedMessage(asset, indices) : warning;
                    }
                }
            }
        }

        private static void CopySelectionGUI(ArtFormsAsset asset)
        {
            EnsureCopySelection(asset);

            if (_copySelection.Length == 0)
            {
                EditorGUILayout.LabelField("This form has no views.", EditorStyles.miniLabel);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("All", EditorStyles.miniButtonLeft))
                    SetCopySelection(true);

                if (GUILayout.Button("None", EditorStyles.miniButtonRight))
                    SetCopySelection(false);
            }

            float row = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            float listHeight = _copySelection.Length * row;
            float height = listHeight < COPY_LIST_MAX_HEIGHT ? listHeight : COPY_LIST_MAX_HEIGHT;
            _copyScroll = EditorGUILayout.BeginScrollView(_copyScroll, GUILayout.Height(height));

            for (int i = 0; i < asset.Views.Count; i++)
                _copySelection[i] = EditorGUILayout.ToggleLeft(CopyViewLabel(asset.Views[i], i), _copySelection[i]);

            EditorGUILayout.EndScrollView();
        }

        private static void EnsureCopySelection(ArtFormsAsset asset)
        {
            int id = asset.GetInstanceID();
            int count = asset.Views != null ? asset.Views.Count : 0;

            if (_copySourceId == id && _copySelection != null && _copySelection.Length == count)
                return;

            _copySourceId = id;
            _copySelection = new bool[count];

            for (int i = 0; i < count; i++)
                _copySelection[i] = true;
        }

        private static void SetCopySelection(bool selected)
        {
            if (_copySelection == null)
                return;

            for (int i = 0; i < _copySelection.Length; i++)
                _copySelection[i] = selected;
        }

        private static List<int> SelectedCopyIndices()
        {
            List<int> indices = new List<int>();

            if (_copySelection == null)
                return indices;

            for (int i = 0; i < _copySelection.Length; i++)
            {
                if (_copySelection[i])
                    indices.Add(i);
            }

            return indices;
        }

        private static string CopyViewLabel(ArtFormsView view, int index)
        {
            string name = view != null && string.IsNullOrEmpty(view.Name) == false ? view.Name : "view";
            string indexText = index.ToString();
            string yawText = view != null ? view.Yaw.ToString("0.#") : "0";
            string pitchText = view != null ? view.Pitch.ToString("0.#") : "0";
            return indexText + ". " + name + "   yaw " + yawText + "°   pitch " + pitchText + "°";
        }

        private static string CopiedMessage(ArtFormsAsset asset, List<int> indices)
        {
            if (indices.Count == 1)
            {
                ArtFormsView view = asset.Views[indices[0]];
                string viewName = view != null && string.IsNullOrEmpty(view.Name) == false ? view.Name : "view";
                return "Copied view \"" + viewName + "\".";
            }

            string countText = indices.Count.ToString();
            return "Copied " + countText + " views.";
        }
    }
}
