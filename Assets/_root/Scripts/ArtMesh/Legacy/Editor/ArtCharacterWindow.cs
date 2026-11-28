using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.Legacy.Editor
{
    /// <summary>
    /// Legacy character builder. The source is read once and is not part of the result.
    /// </summary>
    public sealed class ArtCharacterWindow : EditorWindow
    {
        private const float MIN_WIDTH = 360f;
        private const float MIN_HEIGHT = 160f;
        private const string PREFAB_FOLDER = "Assets/_root/ArtMeshAsstets";

        [SerializeField] private Transform _source;
        [SerializeField] private Camera _viewCamera;

        [MenuItem("Tools/ArtMesh/Legacy Character")]
        public static void Open()
        {
            ArtCharacterWindow window = GetWindow<ArtCharacterWindow>("Legacy Character");
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
            window.Show();
        }

        private void OnEnable()
        {
            if (_source == null && Selection.activeTransform != null)
                _source = Selection.activeTransform;
        }

        private void OnGUI()
        {
            _source = (Transform)EditorGUILayout.ObjectField("Source", _source, typeof(Transform), true);
            _viewCamera = (Camera)EditorGUILayout.ObjectField("Camera", _viewCamera, typeof(Camera), true);
            EditorGUILayout.HelpBox(
                "Saves a character from meshes and assets. Each form, detail part, and connection point keeps a bone. The view is the angle between the character forward and the camera forward.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(_source == null))
            {
                if (GUILayout.Button("Create Character"))
                    Create();
            }
        }

        private void Create()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Save Character",
                _source.name,
                "prefab",
                "Character meshes are rebuilt from the assets.",
                PREFAB_FOLDER);

            if (string.IsNullOrEmpty(path))
                return;

            string error;
            GameObject character = ArtCharacterBuilder.Create(_source, ResolveCamera(), path, out error);

            if (character == null)
            {
                EditorUtility.DisplayDialog("Legacy Character", error, "OK");
                return;
            }

            Selection.activeGameObject = character;
        }

        private Camera ResolveCamera()
        {
            if (_viewCamera != null)
                return _viewCamera;

            if (Camera.main != null)
                return Camera.main;

            SceneView view = SceneView.lastActiveSceneView;

            if (view != null)
                return view.camera;

            return null;
        }
    }
}
