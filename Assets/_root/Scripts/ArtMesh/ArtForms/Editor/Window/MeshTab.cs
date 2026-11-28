using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Вкладка Mesh: ассет, материал, палитра, параметры построения и Bake.</summary>
    public sealed class MeshTab : IArtFormsTab
    {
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
                EditorGUILayout.HelpBox("The mesh has two submeshes. Click Bake so the outline draws in one pass.", MessageType.Warning);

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
                "You can move the anchor in the Scene view, then click Bake. Data is stored in the file \"" + fileName + "\".";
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

            using (new EditorGUI.DisabledScope(authoring.SourceSprite == null))
            {
                if (GUILayout.Button("Bake Mesh"))
                {
                    context.DestroyProxies();

                    if (ArtFormsBaker.Bake(asset, authoring, out string error))
                    {
                        renderer.Rebind();
                        renderer.Refresh();
                        string vertexCount = asset.VertexCount.ToString();
                        context.Message = "Mesh baked: " + vertexCount + " vertices.";
                    }
                    else
                    {
                        context.Message = error;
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
            }
            else
            {
                status = "Mesh is not baked.";
            }

            EditorGUILayout.LabelField(status, EditorStyles.miniLabel);
        }
    }
}
