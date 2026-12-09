using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>Минимальный инспектор компонента: стандартные поля и кнопка открытия окна. Вся работа в ArtForms Editor.</summary>
    [CustomEditor(typeof(ArtFormsRenderer))]
    public sealed class ArtFormsRendererInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            ArtFormsRenderer renderer = (ArtFormsRenderer)target;
            EditorGUILayout.Space();
            string yawText = renderer.Yaw.ToString("0.#");
            string pitchText = renderer.Pitch.ToString("0.#");
            EditorGUILayout.LabelField("Yaw " + yawText + "°   Pitch " + pitchText + "°", EditorStyles.miniLabel);

            if (GUILayout.Button("Open ArtForms Editor"))
                ArtFormsEditorWindow.OpenFor(renderer);
        }
    }
}
