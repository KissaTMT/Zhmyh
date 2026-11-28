using _Project._root.Scripts.ArtMesh.ArtMotion.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtMotion.Editor
{
    [CustomEditor(typeof(ArtMeshPlayer))]
    public sealed class ArtMeshPlayerInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Play mode on the baked character. 1 plays idle, 2 plays walk. Blinks and ear flicks play on their own.", MessageType.None);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Idle"))
                SetSlot(ArtMeshSlot.Idle);

            if (GUILayout.Button("Walk"))
                SetSlot(ArtMeshSlot.Walk);

            EditorGUILayout.EndHorizontal();
        }

        private void SetSlot(ArtMeshSlot slot)
        {
            serializedObject.Update();
            serializedObject.FindProperty("_slot").intValue = (int)slot;
            serializedObject.ApplyModifiedProperties();
        }
    }
}
