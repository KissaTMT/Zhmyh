using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core;
using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Вкладка Mesh: ассет, материал, палитра, построение, правка формы и запекание.</summary>
    public sealed class MeshTab : IArtFormsTab
    {
        private const float LIST_HEIGHT = 180f;
        private const float POSITION_EPSILON = 1e-5f;
        private const float REMOVE_BUTTON_WIDTH = 26f;
        private const float OUTLINE_TOGGLE_WIDTH = 78f;

        private Vector2 _vertexScroll;
        private Vector2 _triangleScroll;
        private int _triangleA;
        private int _triangleB;
        private int _triangleC;

        public string Title => "Mesh";

        public void OnGUI(ArtFormsEditorContext context)
        {
            ArtFormsRenderer renderer = context.Target;

            using (SerializedObject rendererObject = new SerializedObject(renderer))
            {
                rendererObject.Update();
                EditorGUILayout.PropertyField(rendererObject.FindProperty("_asset"));
                EditorGUILayout.PropertyField(rendererObject.FindProperty("_material"));

                if (rendererObject.ApplyModifiedProperties())
                {
                    renderer.Rebind();
                    renderer.Refresh();
                }
            }

            if (renderer.Material == null)
                EditorGUILayout.HelpBox("Assign a material that uses the ArtForms/FlatDeform shader.", MessageType.Warning);
            else
                ArtFormsPaletteField.Draw(renderer);

            if (renderer.Asset != null && renderer.Asset.Mesh != null && renderer.Asset.Mesh.subMeshCount > 1)
                EditorGUILayout.HelpBox("The mesh has two submeshes. Click Build so the outline draws in one pass.", MessageType.Warning);

            ArtFormsAsset asset = renderer.Asset;

            if (asset == null)
            {
                EditorGUILayout.HelpBox("This part has no ArtFormsAsset.", MessageType.Info);

                if (GUILayout.Button("Create ArtFormsAsset…"))
                    ArtFormsAssetCreator.CreateAndAssign(renderer);

                return;
            }

            ArtFormsAuthoring authoring = context.Authoring(true);

            if (authoring == null)
            {
                EditorGUILayout.HelpBox("The ArtFormsAsset must be in the project (an authoring file is stored next to it).", MessageType.Warning);
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mesh Build (authoring data, not included in builds)", EditorStyles.boldLabel);
            string fileName = System.IO.Path.GetFileName(ArtFormsAuthoringRepository.PathFor(asset));
            string buildHelp =
                "The sprite is only used to build the mesh (alpha mask). Enable Read/Write, use Full Rect, and do not pack it in a Sprite Atlas. " +
                "Move the anchor in the Scene view, then click Build. Edit vertices after that: adding or removing one recalculates the outline UV. " +
                "Bake commits that UV and does not rebuild the mesh. Data is stored in the file \"" + fileName + "\".";
            EditorGUILayout.HelpBox(buildHelp, MessageType.None);

            using (SerializedObject authoringObject = new SerializedObject(authoring))
            {
                authoringObject.Update();
                EditorGUILayout.PropertyField(authoringObject.FindProperty("SourceSprite"));
                EditorGUILayout.PropertyField(authoringObject.FindProperty("AutoAnchor"));

                using (new EditorGUI.DisabledScope(authoring.AutoAnchor))
                    EditorGUILayout.PropertyField(authoringObject.FindProperty("Anchor"));

                EditorGUILayout.PropertyField(authoringObject.FindProperty("Build"), true);

                if (authoringObject.ApplyModifiedProperties())
                    EditorUtility.SetDirty(authoring);
            }

            EditorGUILayout.LabelField("Lattice", EditorStyles.boldLabel);

            using (SerializedObject assetObject = new SerializedObject(asset))
            {
                assetObject.Update();
                EditorGUILayout.PropertyField(assetObject.FindProperty("LatticeCols"));
                EditorGUILayout.PropertyField(assetObject.FindProperty("LatticeRows"));

                if (assetObject.ApplyModifiedProperties())
                {
                    asset.EnsureViewData();
                    EditorUtility.SetDirty(asset);
                    context.RepositionProxies();
                    renderer.Refresh();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(authoring.SourceSprite == null))
                {
                    if (GUILayout.Button("Build Mesh"))
                    {
                        context.DestroyProxies();

                        if (ArtFormsBaker.Build(asset, authoring, out string error))
                        {
                            renderer.Rebind();
                            renderer.Refresh();
                            string vertexCount = asset.VertexCount.ToString();
                            context.Message = "Mesh built: " + vertexCount + " vertices.";
                        }
                        else
                        {
                            context.Message = error;
                        }
                    }
                }

                using (new EditorGUI.DisabledScope(asset.Mesh == null))
                {
                    if (GUILayout.Button("Bake"))
                    {
                        if (ArtFormsBaker.Bake(asset, out string error))
                        {
                            renderer.Rebind();
                            renderer.Refresh();
                            string vertexCount = asset.VertexCount.ToString();
                            context.Message = "Outline baked: " + vertexCount + " vertices.";
                        }
                        else
                        {
                            context.Message = error;
                        }
                    }
                }
            }

            string status;

            if (asset.Mesh != null)
            {
                string vertexCount = asset.VertexCount.ToString();
                string rayCount = asset.Topology.Rays.ToString();
                string ringCount = asset.Topology.Rings.ToString();
                status = "Mesh: " + vertexCount + " vertices, " + rayCount + " rays × " + ringCount + " rings";

                if (asset.Topology.IsRadialFor(asset.VertexCount) == false && asset.Topology.Rays > 0)
                    status += ", with edited vertices";
            }
            else
            {
                status = "Mesh is not built.";
            }

            EditorGUILayout.LabelField(status, EditorStyles.miniLabel);
            DrawForms(context, renderer, authoring);
            DrawShape(context, renderer, asset);
        }

        private static void DrawForms(ArtFormsEditorContext context, ArtFormsRenderer renderer, ArtFormsAuthoring authoring)
        {
            if (authoring.ArcForm == null && authoring.ProfileForm == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Independent forms", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Tune the arc (yaw -67.5..67.5) and the profile (yaw 90) as two separate assets, each on its own object. " +
                "This mesh is only assembled from them and is not the place to edit either shape.",
                MessageType.None);

            using (SerializedObject authoringObject = new SerializedObject(authoring))
            {
                authoringObject.Update();
                EditorGUILayout.PropertyField(authoringObject.FindProperty("ArcForm"));
                EditorGUILayout.PropertyField(authoringObject.FindProperty("ProfileForm"));
                authoringObject.ApplyModifiedProperties();
            }

            if (GUILayout.Button("Rebuild composed mesh") == false)
                return;

            string error = FaceFreeAssetBuilder.Compose(authoring);
            context.Message = error ?? "Composed mesh rebuilt from the two forms.";

            if (error != null || renderer == null)
                return;

            renderer.Rebind();
            renderer.Refresh();
        }

        private void DrawShape(ArtFormsEditorContext context, ArtFormsRenderer renderer, ArtFormsAsset asset)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shape", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Shape proxies are one object per base vertex. Select them in the Hierarchy and move them with W. " +
                "The lists below edit the same vertices and triangles without proxies, including Z. " +
                "Adding or removing a vertex recalculates the outline. " +
                "Turn Outline off on the vertices of a side that should stay open: an edge is drawn only when both ends are on. " +
                "The mesh can stay flat, so Mirror still works.",
                MessageType.None);

            if (asset.Mesh == null)
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Shape Proxies"))
                    context.CreateShapeProxies();

                if (GUILayout.Button("Add Vertex"))
                {
                    MeshShape.Add(asset, Vector3.zero);
                    context.RefreshShapeProxies();

                    if (renderer != null)
                        renderer.Refresh();
                }

                if (GUILayout.Button("Delete Selected"))
                    DeleteSelected(context, renderer, asset);

                if (GUILayout.Button("Outline On"))
                    SetSelectedOutline(context, renderer, asset, true);

                if (GUILayout.Button("Outline Off"))
                    SetSelectedOutline(context, renderer, asset, false);
            }

            Vector3[] vertices = asset.Mesh.vertices;
            int[] triangles = asset.Mesh.triangles;
            EditorGUILayout.LabelField("Vertices", EditorStyles.boldLabel);
            _vertexScroll = EditorGUILayout.BeginScrollView(_vertexScroll, GUILayout.Height(LIST_HEIGHT));

            for (int i = 0; i < vertices.Length; i++)
            {
                int index = i;

                using (new EditorGUILayout.HorizontalScope())
                {
                    string label = index.ToString();
                    bool outlined = MeshShape.IsOutlined(asset, index);
                    bool nextOutlined = EditorGUILayout.ToggleLeft("Outline", outlined, GUILayout.Width(OUTLINE_TOGGLE_WIDTH));

                    if (nextOutlined != outlined)
                    {
                        List<int> indices = new List<int> { index };
                        MeshShape.SetOutlined(asset, indices, nextOutlined);

                        if (renderer != null)
                            renderer.Refresh();
                    }

                    Vector3 value = EditorGUILayout.Vector3Field(label, vertices[index]);

                    if (Mathf.Abs(value.x - vertices[index].x) > POSITION_EPSILON
                        || Mathf.Abs(value.y - vertices[index].y) > POSITION_EPSILON
                        || Mathf.Abs(value.z - vertices[index].z) > POSITION_EPSILON)
                    {
                        MeshShape.Move(asset, index, value);

                        if (renderer != null)
                            renderer.Refresh();

                        context.RepositionProxies();
                    }

                    if (GUILayout.Button("X", GUILayout.Width(REMOVE_BUTTON_WIDTH)))
                    {
                        if (MeshShape.TryRemove(asset, index, out string error))
                        {
                            context.RefreshShapeProxies();

                            if (renderer != null)
                                renderer.Refresh();
                        }
                        else
                        {
                            context.Message = error;
                        }

                        break;
                    }
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField("Triangles", EditorStyles.boldLabel);
            _triangleScroll = EditorGUILayout.BeginScrollView(_triangleScroll, GUILayout.Height(LIST_HEIGHT));

            for (int triangle = 0; triangle < triangles.Length / 3; triangle++)
            {
                int index = triangle;
                int start = index * 3;

                using (new EditorGUILayout.HorizontalScope())
                {
                    string label = index.ToString();
                    int a = EditorGUILayout.IntField(label, triangles[start]);
                    int b = EditorGUILayout.IntField(triangles[start + 1]);
                    int c = EditorGUILayout.IntField(triangles[start + 2]);

                    if (a != triangles[start] || b != triangles[start + 1] || c != triangles[start + 2])
                    {
                        if (MeshShape.TrySetTriangle(asset, index, a, b, c, out string error) == false)
                            context.Message = error;
                        else if (renderer != null)
                            renderer.Refresh();
                    }

                    if (GUILayout.Button("X", GUILayout.Width(REMOVE_BUTTON_WIDTH)))
                    {
                        if (MeshShape.TryRemoveTriangle(asset, index, out string error))
                        {
                            if (renderer != null)
                                renderer.Refresh();
                        }
                        else
                        {
                            context.Message = error;
                        }

                        break;
                    }
                }
            }

            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                _triangleA = EditorGUILayout.IntField(_triangleA);
                _triangleB = EditorGUILayout.IntField(_triangleB);
                _triangleC = EditorGUILayout.IntField(_triangleC);

                if (GUILayout.Button("Add Triangle"))
                {
                    if (MeshShape.TryAddTriangle(asset, _triangleA, _triangleB, _triangleC, out string error))
                    {
                        if (renderer != null)
                            renderer.Refresh();
                    }
                    else
                    {
                        context.Message = error;
                    }
                }
            }
        }

        private static void SetSelectedOutline(ArtFormsEditorContext context, ArtFormsRenderer renderer, ArtFormsAsset asset, bool outlined)
        {
            List<int> selected = SelectedShapeIndices(context, "Shape proxies are required to change outline on a selection.");

            if (selected == null)
            {
                return;
            }

            MeshShape.SetOutlined(asset, selected, outlined);

            if (renderer != null)
                renderer.Refresh();

            string message = "Outline off for the selection.";

            if (outlined)
            {
                message = "Outline on for the selection.";
            }

            context.Message = message;
        }

        private static void DeleteSelected(ArtFormsEditorContext context, ArtFormsRenderer renderer, ArtFormsAsset asset)
        {
            List<int> selected = SelectedShapeIndices(context, "Shape proxies are required to delete a selection.");

            if (selected == null)
            {
                return;
            }

            selected.Sort();

            for (int i = selected.Count - 1; i >= 0; i--)
            {
                if (MeshShape.TryRemove(asset, selected[i], out string error) == false)
                {
                    context.Message = error;
                    break;
                }
            }

            context.RefreshShapeProxies();

            if (renderer != null)
                renderer.Refresh();
        }

        private static List<int> SelectedShapeIndices(ArtFormsEditorContext context, string missingProxies)
        {
            ProxySession session = context.Session;

            if (session == null || session.Kind != ProxyKind.Shape)
            {
                context.Message = missingProxies;
                return null;
            }

            List<int> selected = new List<int>();

            for (int i = 0; i < session.Points.Length; i++)
            {
                Transform point = session.Points[i];

                if (point != null && Selection.Contains(point.gameObject))
                    selected.Add(i);
            }

            if (selected.Count == 0)
            {
                context.Message = "Select shape proxies in the Hierarchy.";
                return null;
            }

            return selected;
        }
    }
}
