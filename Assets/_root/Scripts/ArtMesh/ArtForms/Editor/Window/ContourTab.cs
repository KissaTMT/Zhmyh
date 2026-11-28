using UnityEditor;
using UnityEngine;

using ArtContour = _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour.Contour;
using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour;
using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core;
using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Вкладка Contour: подгонка вершин по контуру спрайта-образца, блокировка участка кольца, прокрутка по контуру.</summary>
    public sealed class ContourTab : IArtFormsTab
    {
        private const float ARC_BUTTON_WIDTH = 100f;
        private const float OFF_CONTOUR_MIN = 0.001f;
        private const float OFF_CONTOUR_SIZE_FACTOR = 0.01f;

        private static readonly Color _applyTint = new Color(.6f, 1f, .6f);

        private int _arcFrom;
        private int _arcTo;

        public string Title => "Contour";

        public void OnGUI(ArtFormsEditorContext context)
        {
            if (context.IsEditing == false)
            {
                EditorGUILayout.HelpBox("Select a view on the Views tab and click Edit.", MessageType.Info);
                return;
            }

            ArtFormsAsset asset = context.Asset;
            ArtFormsAuthoring authoring = context.Authoring(true);

            if (authoring == null)
            {
                EditorGUILayout.HelpBox("The ArtFormsAsset must be in the project (an authoring file is stored next to it).", MessageType.Warning);
                return;
            }

            EditorGUILayout.HelpBox(
                "The sample sprite is only a contour source: the edge of its alpha mask is used (the cyan line in the Scene view, " +
                "visible in both lattice and vertex modes). The sprite pivot must match the pivot of the sprite the mesh was built from. " +
                "The comparison uses the shape after the view transform. Vertex depth Z is not changed.", MessageType.None);

            using (SerializedObject serializedObject = new SerializedObject(authoring))
            {
                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("ContourSprite"));

                if (serializedObject.ApplyModifiedProperties())
                {
                    EditorUtility.SetDirty(authoring);
                    context.Contours.Invalidate();
                    SceneView.RepaintAll();
                }
            }

            ContourFitOptions options = context.ContourOptions;
            EditorGUI.BeginChangeCheck();
            options.MirrorContour = EditorGUILayout.Toggle("Mirror Contour on X", options.MirrorContour);
            options.SnapPinned = EditorGUILayout.Toggle("Snap Selected", options.SnapPinned);
            options.Redistribute = EditorGUILayout.Toggle("Place Others on Free Contour", options.Redistribute);
            options.PropagateInterior = EditorGUILayout.Toggle("Interior Rings Follow Outer Ring", options.PropagateInterior);
            options.ShowContour = EditorGUILayout.Toggle("Show Contour", options.ShowContour);

            if (EditorGUI.EndChangeCheck())
                SceneView.RepaintAll();

            if (context.HasVertexSession == false || authoring.ContourSprite == null)
            {
                string message;

                if (authoring.ContourSprite == null)
                    message = "Assign a contour sample sprite.";
                else
                    message = "Create vertex proxies to fit the contour (Proxies tab).";

                EditorGUILayout.HelpBox(message, MessageType.Info);
                return;
            }

            ProxySession session = context.Session;
            bool spinning = context.Spin != null;

            using (new EditorGUI.DisabledScope(spinning))
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Fit", EditorStyles.boldLabel);

                if (GUILayout.Button("Fit Outer Ring to Contour"))
                    Run(context, contour => ContourFitService.FitRim(session, contour, options));

                if (GUILayout.Button("Snap Selected to Contour"))
                    Run(context, contour => ContourFitService.SnapSelected(session, contour));

                if (GUILayout.Button("Select Ring Vertices Off Contour"))
                    Run(context, contour => ContourFitService.SelectOffContour(session, contour, Mathf.Max(OFF_CONTOUR_MIN, asset.LatticeSize.y * OFF_CONTOUR_SIZE_FACTOR)));
            }

            LocksGUI(context, session);
            SpinGUI(context, spinning);
        }

        // ---- блокировка участка кольца
        private void LocksGUI(ArtFormsEditorContext context, ProxySession session)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Ring Segment Lock (Red Points)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Locked vertices stay in place during a spin. The other vertices are spread along the free part of the contour.",
                MessageType.None);

            int rays = ProxySelectionTools.Rays(session);

            using (new EditorGUILayout.HorizontalScope())
            {
                _arcFrom = EditorGUILayout.IntField("Arc: From Ray", Mathf.Clamp(_arcFrom, 0, rays - 1));
                _arcTo = EditorGUILayout.IntField("To", Mathf.Clamp(_arcTo, 0, rays - 1));

                if (GUILayout.Button("Select Arc", GUILayout.Width(ARC_BUTTON_WIDTH)))
                    ProxySelectionTools.RimArc(session, _arcFrom, _arcTo);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Lock Selected"))
                    context.Message = context.LockSelected(true);

                if (GUILayout.Button("Unlock Selected"))
                    context.Message = context.LockSelected(false);

                if (GUILayout.Button("Clear All"))
                    context.Message = context.ClearLocks();
            }

            string lockedText = session.LockedVertices.Count.ToString();
            EditorGUILayout.LabelField("Locked vertices: " + lockedText, EditorStyles.miniLabel);
        }

        // ---- прокрутка по контуру
        private void SpinGUI(ArtFormsEditorContext context, bool spinning)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Spin Vertices Along Contour", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "With no locks, the whole ring shifts along the contour and keeps its current spacing. With locks, locked vertices stay put, " +
                "and free vertices are spread evenly along the free contour and shift along it. Near a locked neighbor they press against it " +
                "and do not pass through. The slider is measured from a snapshot, so you can move it back and forth. Apply keeps the result. " +
                "Cancel restores the original.",
                MessageType.None);

            if (spinning == false)
            {
                if (GUILayout.Button("Start Spin"))
                    context.Message = context.BeginSpin();

                return;
            }

            int half = Mathf.Max(1, context.Spin.RimCount / 2);
            EditorGUI.BeginChangeCheck();
            float value = EditorGUILayout.Slider("Shift (Slots)", context.SpinValue, -half, half);

            if (EditorGUI.EndChangeCheck())
                context.ApplySpin(value);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("−1 Slot"))
                    context.ApplySpin(Mathf.Round(context.SpinValue) - 1f);

                if (GUILayout.Button("+1 Slot"))
                    context.ApplySpin(Mathf.Round(context.SpinValue) + 1f);

                if (GUILayout.Button("0"))
                    context.ApplySpin(0f);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = _applyTint;

                if (GUILayout.Button("Apply"))
                {
                    context.EndSpin(true);
                    context.Message = "Spin applied.";
                }

                GUI.backgroundColor = previous;

                if (GUILayout.Button("Cancel"))
                {
                    context.EndSpin(false);
                    context.Message = "Spin cancelled.";
                }
            }

            string lockedText = context.Spin.LockedCount.ToString();
            string rimText = context.Spin.RimCount.ToString();
            EditorGUILayout.LabelField("Locked vertices: " + lockedText + " of " + rimText + " on the ring", EditorStyles.miniLabel);
        }

        private static void Run(ArtFormsEditorContext context, System.Func<ArtContour, string> action)
        {
            ArtFormsAuthoring authoring = context.Authoring(true);

            if (authoring == null)
            {
                context.Message = "No authoring data.";
                return;
            }

            ArtContour contour = context.Contours.Get(authoring.ContourSprite, context.ContourOptions.MirrorContour, authoring.Build.AlphaThreshold, true, out string error);
            context.Message = contour == null ? error : action(contour);
            SceneView.RepaintAll();
        }
    }
}
