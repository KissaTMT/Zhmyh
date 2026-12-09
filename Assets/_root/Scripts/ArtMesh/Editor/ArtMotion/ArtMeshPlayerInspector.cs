using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEditor;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor.ArtMotion
{
    [CustomEditor(typeof(ArtMeshPlayer))]
    public sealed class ArtMeshPlayerInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Play mode on the baked character. With debug keys, 1 plays idle and 2 plays run. Blinks and ear flicks play on their own.", MessageType.None);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Idle"))
                SetSlot(ArtMeshSlot.Idle);

            if (GUILayout.Button("Run"))
                SetSlot(ArtMeshSlot.Run);

            if (GUILayout.Button("Jump"))
                SetSlot(ArtMeshSlot.Jump);

            if (GUILayout.Button("Dash"))
                SetSlot(ArtMeshSlot.Dash);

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
