using _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Core;
using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Window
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
