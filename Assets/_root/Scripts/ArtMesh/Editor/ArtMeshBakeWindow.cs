using System.IO;
using _root.Scripts.ArtMesh.Authoring;
using UnityEditor;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor
{
    /// <summary>
    /// Болванка, папка и имя runtime-префаба. Сборку делает ArtMeshRuntimePrefabBuilder.
    /// </summary>
    public sealed class ArtMeshBakeWindow : EditorWindow
    {
        private const int MENU_PRIORITY = 120;
        private const float MIN_WINDOW_WIDTH = 380f;
        private const float MIN_WINDOW_HEIGHT = 180f;
        private const float BROWSE_WIDTH = 28f;

        [SerializeField] private GameObject _dummy;
        [SerializeField] private string _folder = "";
        [SerializeField] private string _prefabName = "";

        private GameObject _appliedDummy;
        private string _message = "";

        [MenuItem("Tools/ArtMesh/Bake", false, MENU_PRIORITY)]
        public static void Open()
        {
            ArtMeshBakeWindow window = GetWindow<ArtMeshBakeWindow>("Bake");
            window.minSize = new Vector2(MIN_WINDOW_WIDTH, MIN_WINDOW_HEIGHT);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            _dummy = (GameObject)EditorGUILayout.ObjectField("Dummy", _dummy, typeof(GameObject), false);

            if (EditorGUI.EndChangeCheck())
                ApplyDummyDefaults();

            EditorGUILayout.BeginHorizontal();
            _folder = EditorGUILayout.TextField("Folder", _folder);

            if (GUILayout.Button("...", GUILayout.Width(BROWSE_WIDTH)))
                BrowseFolder();

            EditorGUILayout.EndHorizontal();
            _prefabName = EditorGUILayout.TextField("Name", _prefabName);

            if (GUILayout.Button("Bake"))
                Bake();

            if (string.IsNullOrEmpty(_message) == false)
                EditorGUILayout.HelpBox(_message, MessageType.Info);
        }

        private void ApplyDummyDefaults()
        {
            if (_dummy == null || _dummy == _appliedDummy)
                return;

            _appliedDummy = _dummy;
            string assetPath = AssetDatabase.GetAssetPath(_dummy);
            string name = Path.GetFileNameWithoutExtension(assetPath);

            if (string.IsNullOrEmpty(name))
                name = _dummy.name;

            _prefabName = name;
            _folder = ArtMeshAssetPaths.ModelFolder(name);
        }

        private void BrowseFolder()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string start = Directory.Exists(Path.Combine(project, _folder)) ? Path.Combine(project, _folder) : Application.dataPath;
            string absolute = EditorUtility.OpenFolderPanel("Bake folder", start, "");

            if (string.IsNullOrEmpty(absolute))
                return;

            string full = Path.GetFullPath(absolute);
            string root = project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (full.StartsWith(root) == false)
            {
                _message = "Folder must be inside the project.";
                return;
            }

            string relative = full.Substring(root.Length);
            _folder = relative.Replace('\\', '/');
            _message = "";
        }

        private void Bake()
        {
            _folder = _folder.Replace('\\', '/');
            string sourcePath = AssetDatabase.GetAssetPath(_dummy);

            if (string.IsNullOrEmpty(sourcePath) || sourcePath.EndsWith(".prefab") == false)
            {
                _message = "Drop a prefab dummy.";
                return;
            }

            if (_dummy.GetComponent<ArtMeshAuthoringDriver>() == null)
            {
                _message = "Dummy has no ArtMeshAuthoringDriver.";
                return;
            }

            if (FolderIsInsideAssets(_folder) == false)
            {
                _message = "Folder must be inside Assets.";
                return;
            }

            if (NameIsValid(_prefabName) == false)
            {
                _message = "Name is not a valid file name.";
                return;
            }

            string outputPath = _folder.TrimEnd('/') + "/" + _prefabName + ".prefab";

            if (outputPath == sourcePath)
            {
                _message = "Output path is the dummy itself.";
                return;
            }

            UnityEngine.Object existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(outputPath);

            if (existing != null && AssetDatabase.LoadAssetAtPath<GameObject>(outputPath) == null)
            {
                _message = "A non-prefab asset already uses this path.";
                return;
            }

            ArtMeshAssetPaths.EnsureFolder(_folder);
            bool saved = ArtMeshRuntimePrefabBuilder.Build(sourcePath, outputPath, _prefabName);
            _message = saved ? "Runtime prefab saved." : "Bake failed.";
        }

        private static bool FolderIsInsideAssets(string folder)
        {
            if (string.IsNullOrEmpty(folder))
                return false;

            string normalized = folder.Replace('\\', '/');

            if (normalized.StartsWith("Assets/") == false && normalized != "Assets")
                return false;

            if (normalized.Contains(".."))
                return false;

            return true;
        }

        private static bool NameIsValid(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName))
                return false;

            char[] invalid = Path.GetInvalidFileNameChars();

            for (int i = 0; i < invalid.Length; i++)
            {
                if (prefabName.IndexOf(invalid[i]) >= 0)
                    return false;
            }

            return true;
        }
    }
}
