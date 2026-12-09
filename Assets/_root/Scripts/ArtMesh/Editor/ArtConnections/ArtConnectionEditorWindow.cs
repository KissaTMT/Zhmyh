using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>
    /// Окно соединения. Хостит вкладки, следит за выбором цели и синхронизирует прокси.
    /// </summary>
    public sealed class ArtConnectionEditorWindow : EditorWindow
    {
        private const int MENU_PRIORITY = 102;
        private const float HANDLE_SCALE = 0.08f;
        private const float MIN_WINDOW_WIDTH = 380f;
        private const float MIN_WINDOW_HEIGHT = 420f;
        private const float LOCK_BUTTON_WIDTH = 48f;

        private static readonly Color _lineColor = new Color(0.2f, 0.75f, 1f);
        private static readonly Color _selectedPointColor = new Color(1f, 0.45f, 0.2f);
        private static readonly Color _pointColor = new Color(0.3f, 0.9f, 0.4f);

        [SerializeField] private ArtConnectionEditorContext _context = new ArtConnectionEditorContext();
        [SerializeField] private int _tabIndex;
        [SerializeField] private bool _lockTarget;

        private IArtConnectionTab[] _tabs;
        private string[] _titles;
        private Vector2 _scroll;

        [MenuItem("Tools/ArtMesh/ArtConnection", false, MENU_PRIORITY)]
        public static void Open()
        {
            ArtConnectionEditorWindow window = GetWindow<ArtConnectionEditorWindow>("ArtConnections");
            window.minSize = new Vector2(MIN_WINDOW_WIDTH, MIN_WINDOW_HEIGHT);
            window.Show();
        }

        public static void OpenFor(ArtConnectionPreview preview)
        {
            Open();
            GetWindow<ArtConnectionEditorWindow>().ChangeTarget(preview);
        }

        private void OnEnable()
        {
            if (_context == null)
                _context = new ArtConnectionEditorContext();

            _tabs = new IArtConnectionTab[] { new ArtConnectionSetupTab(), new ArtConnectionPointsTab() };
            _titles = new string[_tabs.Length];

            for (int i = 0; i < _tabs.Length; i++)
                _titles[i] = _tabs[i].Title;

            if (_context.Preview == null)
                _context.SetPreview(SelectedPreview());

            ArtConnectionProxy.Cleanup(_context.Preview != null ? _context.Preview.Character : null);
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.update += OnEditorUpdate;
            Undo.undoRedoPerformed += OnUndoRedo;
            Selection.selectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.update -= OnEditorUpdate;
            Undo.undoRedoPerformed -= OnUndoRedo;
            Selection.selectionChanged -= OnSelectionChanged;
            ArtConnectionProxy.Destroy();
        }

        private void ChangeTarget(ArtConnectionPreview preview)
        {
            ArtConnectionProxy.Destroy();
            _context.SetPreview(preview);
            Repaint();
        }

        private void OnSelectionChanged()
        {
            if (_context == null)
                return;

            Transform selected = Selection.activeTransform;
            int pointIndex;

            if (selected != null && ArtConnectionProxy.TryGet(selected, out pointIndex))
            {
                _context.Point = pointIndex;
                Repaint();
                return;
            }

            if (_lockTarget)
                return;

            ArtConnectionPreview preview = SelectedPreview();

            if (preview != null && preview != _context.Preview)
                ChangeTarget(preview);
        }

        private void OnUndoRedo()
        {
            if (_context.Preview != null)
                _context.Preview.Rebuild();

            ArtConnectionProxy.Reposition();
            Repaint();
        }

        private void OnEditorUpdate()
        {
            if (_context == null || _context.Preview == null)
                return;

            ArtConnectionProxy.Tick(_context.Preview, _context.Mode);

            if (ArtConnectionProxy.IsActive)
                Repaint();
        }

        private void OnGUI()
        {
            if (_context == null)
                _context = new ArtConnectionEditorContext();

            if (_tabs == null)
                return;

            EditorGUILayout.BeginHorizontal();
            _lockTarget = GUILayout.Toggle(_lockTarget, "Lock", EditorStyles.miniButton, GUILayout.Width(LOCK_BUTTON_WIDTH));
            EditorGUI.BeginChangeCheck();
            ArtConnectionPreview preview = (ArtConnectionPreview)EditorGUILayout.ObjectField("Preview", _context.Preview, typeof(ArtConnectionPreview), true);

            if (EditorGUI.EndChangeCheck())
                ChangeTarget(preview);

            EditorGUILayout.EndHorizontal();

            if (_context.Preview == null)
            {
                EditorGUILayout.HelpBox("Select an object with ArtConnectionPreview, or add the component.", MessageType.Info);

                if (GUILayout.Button("Add Preview To Selection") == false)
                    return;

                GameObject selected = Selection.activeGameObject;

                if (selected == null)
                    return;

                ArtConnectionPreview created = Undo.AddComponent<ArtConnectionPreview>(selected);
                ChangeTarget(created);
                return;
            }

            _tabIndex = GUILayout.Toolbar(Mathf.Clamp(_tabIndex, 0, _tabs.Length - 1), _titles);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            _tabs[_tabIndex].OnGUI(_context);
            EditorGUILayout.EndScrollView();
        }

        private void OnSceneGUI(SceneView view)
        {
            if (_context == null || _context.Preview == null || _context.Preview.Asset == null || _context.Preview.Character == null)
                return;

            _context.Preview.Rebuild();
            ArtConnectionChain chain = _context.Preview.Chain;

            if (chain == null || chain.Count < ArtConnectionAsset.MIN_POINTS)
                return;

            Transform character = _context.Preview.Character;
            Handles.color = _lineColor;

            for (int i = 0; i < chain.Count - 1; i++)
            {
                Vector3 from = character.TransformPoint(chain.Positions[i]);
                Vector3 to = character.TransformPoint(chain.Positions[i + 1]);
                Handles.DrawLine(from, to);
            }

            for (int i = 0; i < chain.Count; i++)
            {
                Vector3 world = character.TransformPoint(chain.Positions[i]);
                float size = HandleUtility.GetHandleSize(world) * HANDLE_SCALE;
                Handles.color = i == _context.Point ? _selectedPointColor : _pointColor;
                Handles.DrawWireDisc(world, Vector3.up, size);
                Handles.DrawWireDisc(world, Vector3.right, size);
            }
        }

        private static ArtConnectionPreview SelectedPreview()
        {
            GameObject selected = Selection.activeGameObject;

            if (selected == null)
                return null;

            return selected.GetComponentInParent<ArtConnectionPreview>();
        }
    }
}
