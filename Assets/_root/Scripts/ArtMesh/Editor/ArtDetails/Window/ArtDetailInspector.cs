using _root.Scripts.ArtMesh.Editor.ArtDetails.Core;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Window
{
    /// <summary>Минимальный инспектор компонента: стандартные поля и кнопка открытия окна. Вся работа в ArtDetails Editor.</summary>
    [CustomEditor(typeof(ArtDetail))]
    public sealed class ArtDetailInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            ArtDetail detail = (ArtDetail)target;
            EditorGUILayout.Space();

            foreach (DetailIssue issue in DetailValidator.Validate(detail))
                EditorGUILayout.HelpBox(issue.Text, issue.IsError ? MessageType.Error : MessageType.Warning);

            if (GUILayout.Button("Open ArtDetails Editor"))
                ArtDetailEditorWindow.OpenFor(detail);
        }
    }
}
