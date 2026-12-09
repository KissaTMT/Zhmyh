using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Editor.ArtForms.Proxies;
using _root.Scripts.ArtMesh.Editor.ArtForms.Scene;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>
    /// Главное окно ArtForms. Единственная ответственность: хостить вкладки, следить за выбором цели
    /// и каждый кадр отдавать контексту тик синхронизации. Логика живёт в функциональных классах и контексте.
    /// </summary>
    public sealed class ArtFormsEditorWindow : EditorWindow
    {
        private const int MENU_PRIORITY = 100;
        private const float MIN_WINDOW_WIDTH = 380f;
        private const float MIN_WINDOW_HEIGHT = 420f;
        private const float LOCK_BUTTON_WIDTH = 44f;

        [SerializeField]
        [FormerlySerializedAs("targetRenderer")]
        private ArtFormsRenderer _targetRenderer;

        [SerializeField]
        [FormerlySerializedAs("tabIndex")]
        private int _tabIndex;

        [SerializeField]
        [FormerlySerializedAs("lockTarget")]
        private bool _lockTarget;

        private ArtFormsEditorContext _context;
        private IArtFormsTab[] _tabs;
        private string[] _titles;
        private Vector2 _scroll;

        [MenuItem("Tools/ArtMesh/ArtForms", false, MENU_PRIORITY)]
        public static void Open()
        {
            ArtFormsEditorWindow window = GetWindow<ArtFormsEditorWindow>("ArtForms");
            window.minSize = new Vector2(MIN_WINDOW_WIDTH, MIN_WINDOW_HEIGHT);
            window.Show();
        }

        public static void OpenFor(ArtFormsRenderer renderer)
        {
            Open();
            ArtFormsEditorWindow window = GetWindow<ArtFormsEditorWindow>();
            window.ChangeTarget(renderer);
        }

        private void OnEnable()
        {
            _context = new ArtFormsEditorContext();
            _tabs = new IArtFormsTab[] { new MeshTab(), new ViewsTab(), new ProxiesTab(), new ContourTab() };
            _titles = new string[_tabs.Length];

            for (int i = 0; i < _tabs.Length; i++)
                _titles[i] = _tabs[i].Title;

            if (_targetRenderer == null)
                _targetRenderer = SelectedRenderer();

            _context.SetTarget(_targetRenderer);

            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.update += OnUpdate;
            Undo.undoRedoPerformed += OnUndoRedo;
            Selection.selectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.update -= OnUpdate;
            Undo.undoRedoPerformed -= OnUndoRedo;
            Selection.selectionChanged -= OnSelectionChanged;

            if (_context != null)
                _context.EndEdit();
        }

        private static ArtFormsRenderer SelectedRenderer()
        {
            GameObject selected = Selection.activeGameObject;
            return selected != null ? selected.GetComponent<ArtFormsRenderer>() : null;
        }

        private void ChangeTarget(ArtFormsRenderer renderer)
        {
            _targetRenderer = renderer;
            _context.SetTarget(renderer);
            Repaint();
        }

        private void OnSelectionChanged()
        {
            if (_lockTarget)
                return;

            ArtFormsRenderer renderer = SelectedRenderer();

            if (renderer != null && renderer != _context.Target)
                ChangeTarget(renderer);
        }

        private void OnUpdate()
        {
            if (_context == null)
                return;

            if (_context.Target != null)
                MirrorAxisProxy.FollowView(_context.Target);

            if (_context.Tick())
                Repaint();
        }

        private void OnUndoRedo()
        {
            if (_context == null)
                return;

            _context.OnUndoRedo();
            Repaint();
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (_context == null || _context.Target == null)
                return;

            MirrorAxisProxy.FollowView(_context.Target);

            if (ViewsTab.AxisPivot == MirrorPivot.MeshCenter)
                MirrorAxisProxy.DrawMeshCenter(_context.Target);

            if (_context.IsEditing)
            {
                // контур виден при редактировании вида в любом режиме: и сетка, и вершины, и без прокси
                ProxyOverlay.DrawContour(_context.Target, _context.EditedView, _context.OverlayContour());
                ProxyOverlay.DrawLattice(_context.Session);
                TrackLatticePointer();
            }
            else
            {
                AnchorHandleTool.Draw(_context.Target, _context.Authoring(false));
            }
        }

        private static void TrackLatticePointer()
        {
            Event current = Event.current;

            if (current == null)
                return;

            EventType type = current.type;

            if (type != EventType.MouseDown && type != EventType.MouseDrag && type != EventType.MouseUp)
                return;

            if (current.button != 0)
                return;

            LatticeGesture.NotifyPointer(type != EventType.MouseUp);
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                ArtFormsRenderer picked = (ArtFormsRenderer)EditorGUILayout.ObjectField(_targetRenderer, typeof(ArtFormsRenderer), true);
                _lockTarget = GUILayout.Toggle(_lockTarget, "Lock", EditorStyles.miniButton, GUILayout.Width(LOCK_BUTTON_WIDTH));

                if (picked != _targetRenderer)
                    ChangeTarget(picked);
            }

            if (_context.Target == null)
            {
                EditorGUILayout.HelpBox(
                    "Select an object with an ArtFormsRenderer, or create one via GameObject → ArtMesh → ArtForms.", MessageType.Info);
                return;
            }

            _tabIndex = GUILayout.Toolbar(Mathf.Clamp(_tabIndex, 0, _tabs.Length - 1), _titles);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            _tabs[_tabIndex].OnGUI(_context);
            EditorGUILayout.EndScrollView();

            if (string.IsNullOrEmpty(_context.Message) == false)
                EditorGUILayout.HelpBox(_context.Message, MessageType.Info);
        }
    }
}
