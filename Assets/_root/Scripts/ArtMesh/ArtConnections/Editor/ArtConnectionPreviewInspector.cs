using _Project._root.Scripts.ArtMesh.ArtConnections.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Editor
{
    [CustomEditor(typeof(ArtConnectionPreview))]
    public sealed class ArtConnectionPreviewInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            ArtConnectionPreview preview = (ArtConnectionPreview)target;

            if (GUILayout.Button("Open ArtConnections Editor"))
                ArtConnectionEditorWindow.OpenFor(preview);
        }
    }
}
