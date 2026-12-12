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
            EditorGUILayout.HelpBox("Play mode. 1 crossfades idle and 2 crossfades run. Blinks and ears are additive clips.", MessageType.None);

            if (Application.isPlaying == false)
                return;

            ArtMeshPlayer player = (ArtMeshPlayer)target;
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Idle"))
                player.PlayIdle();

            if (GUILayout.Button("Run"))
                player.PlayRun();

            if (GUILayout.Button("Jump"))
                player.PlayJump();

            if (GUILayout.Button("Dash"))
                player.PlayDash();

            EditorGUILayout.EndHorizontal();
        }
    }
}
