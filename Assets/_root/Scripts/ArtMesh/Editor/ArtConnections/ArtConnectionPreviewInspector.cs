using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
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
