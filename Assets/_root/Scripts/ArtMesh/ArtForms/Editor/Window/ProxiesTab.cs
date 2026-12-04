using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies;
using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Scene;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Вкладка Proxies: создание GameObject-прокси для выбранного вида, помощники выбора точек, диагностика.</summary>
    public sealed class ProxiesTab : IArtFormsTab
    {
        private const float BRUSH_MAX = 4f;
        private const float SELECT_BUTTON_WIDTH = 70f;
        private const float COINCIDENT_MIN_EPSILON = 1e-5f;
        private const float COINCIDENT_SIZE_FACTOR = 0.0005f;

        private int _ring = 1;
        private int _ray;
        private int _row;
        private int _column;

        public string Title => "Proxies";

        public void OnGUI(ArtFormsEditorContext context)
        {
            if (context.IsEditing == false)
            {
                EditorGUILayout.HelpBox("Select a view on the Views tab and click Edit.", MessageType.Info);
                return;
            }

            ArtFormsView view = context.EditedView;
            string viewName = view.Name;
            EditorGUILayout.LabelField("Editing view: " + viewName, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Proxies are one GameObject per lattice node or vertex. Select them in the Scene view or Hierarchy and move them " +
                "with the usual W/E/R tools and snapping. Ctrl+Z undoes the last drag after the mouse is released. " +
                "On a lattice, that includes neighbors pulled by soft influence. A point's Z is its depth. The proxy root is the view transform: " +
                "Position is the offset (Z is the view depth), and Scale is the scale. Rotation is not supported. " +
                "Delete Proxies leaves the lattice on the view. The editor keeps drawing it; play mode does not.", MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Lattice Proxies"))
                    context.CreateProxies(ProxyKind.Lattice);

                if (GUILayout.Button("Vertex Proxies"))
                    context.CreateProxies(ProxyKind.Vertices);
            }

            ProxySession session = context.Session;

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(session == null))
                {
                    if (GUILayout.Button("Select Root"))
                        Selection.activeGameObject = session.Root;

                    if (GUILayout.Button("Delete Proxies"))
                        context.DestroyProxies();
                }
            }

            if (GUILayout.Button("Align Scene View to Part"))
                SceneViewAligner.AlignToFront(context.Target.transform);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Soft Influence on Nearby Points", EditorStyles.boldLabel);
            context.ProxyOptions.LatticeBrush = EditorGUILayout.Slider("Lattice Nodes (Cells)", context.ProxyOptions.LatticeBrush, 0f, BRUSH_MAX);
            context.ProxyOptions.VertexBrush = EditorGUILayout.Slider("Vertices (Ring/Ray Steps)", context.ProxyOptions.VertexBrush, 0f, BRUSH_MAX);

            if (context.ProxyOptions.LatticeBrush > 0f || context.ProxyOptions.VertexBrush > 0f)
            {
                EditorGUILayout.HelpBox(
                    "While the radius is above 0, dragging a point also moves its neighbors. They fall off with distance in topology steps. " +
                    "Set the radius to 0 for a single-point edit.", MessageType.Warning);
            }

            if (session == null || session.IsAlive == false)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Point Selection", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("All"))
                    ProxySelectionTools.All(session);

                if (GUILayout.Button("Invert"))
                    ProxySelectionTools.Invert(session);
            }

            if (session.Kind == ProxyKind.Lattice)
                LatticeSelectors(session);
            else
                VertexSelectors(session);

            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh Proxy Positions"))
                    ProxySynchronizer.Reposition(session);

                if (GUILayout.Button("Check Coincident Points"))
                    context.Message = ProxyDiagnostics.SelectCoincident(session, Mathf.Max(COINCIDENT_MIN_EPSILON, context.Asset.LatticeSize.y * COINCIDENT_SIZE_FACTOR));
            }
        }

        private void LatticeSelectors(ProxySession session)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _row = EditorGUILayout.IntSlider("Row", Mathf.Clamp(_row, 0, session.Rows - 1), 0, session.Rows - 1);

                if (GUILayout.Button("Select", GUILayout.Width(SELECT_BUTTON_WIDTH)))
                    ProxySelectionTools.LatticeRow(session, _row);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _column = EditorGUILayout.IntSlider("Column", Mathf.Clamp(_column, 0, session.Cols - 1), 0, session.Cols - 1);

                if (GUILayout.Button("Select", GUILayout.Width(SELECT_BUTTON_WIDTH)))
                    ProxySelectionTools.LatticeColumn(session, _column);
            }

            if (GUILayout.Button("Lattice Contour Only"))
                ProxySelectionTools.LatticeBorder(session);
        }

        private void VertexSelectors(ProxySession session)
        {
            int rays = ProxySelectionTools.Rays(session);
            int rings = ProxySelectionTools.Rings(session);

            if (rings == 0)
            {
                EditorGUILayout.HelpBox("The mesh topology is not radial.", MessageType.Warning);
                return;
            }

            if (GUILayout.Button("Center Vertex"))
                ProxySelectionTools.Center(session);

            using (new EditorGUILayout.HorizontalScope())
            {
                _ring = EditorGUILayout.IntSlider("Ring", Mathf.Clamp(_ring, 1, rings), 1, rings);

                if (GUILayout.Button("Select", GUILayout.Width(SELECT_BUTTON_WIDTH)))
                    ProxySelectionTools.Ring(session, _ring);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _ray = EditorGUILayout.IntSlider("Ray", Mathf.Clamp(_ray, 0, rays - 1), 0, rays - 1);

                if (GUILayout.Button("Select", GUILayout.Width(SELECT_BUTTON_WIDTH)))
                    ProxySelectionTools.Ray(session, _ray);
            }

            if (GUILayout.Button("Outer Ring (Contour)"))
                ProxySelectionTools.OuterRim(session);
        }
    }
}
