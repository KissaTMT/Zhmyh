using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Window
{
    /// <summary>
    /// Главное окно ArtDetails. Единственная ответственность: хостить вкладки, следить за выбором детали и каждый
    /// кадр отдавать контексту тик синхронизации. Логика живёт в функциональных классах и контексте.
    /// </summary>
    public sealed class ArtDetailEditorWindow : EditorWindow
    {
        private const float MIN_WINDOW_WIDTH = 380f;
        private const float MIN_WINDOW_HEIGHT = 420f;
        private const float LOCK_BUTTON_WIDTH = 44f;

        [SerializeField]
        [FormerlySerializedAs("targetDetail")]
        private ArtDetail _targetDetail;

        [SerializeField]
        [FormerlySerializedAs("tabIndex")]
        private int _tabIndex;

        [SerializeField]
        [FormerlySerializedAs("lockTarget")]
        private bool _lockTarget;

        private ArtDetailEditorContext _context;
        private IDetailTab[] _tabs;
        private string[] _titles;
        private Vector2 _scroll;

        [MenuItem("Tools/ArtDetails/Editor")]
        public static void Open()
        {
            ArtDetailEditorWindow window = GetWindow<ArtDetailEditorWindow>("ArtDetails");
            window.minSize = new Vector2(MIN_WINDOW_WIDTH, MIN_WINDOW_HEIGHT);
            window.Show();
        }

        public static void OpenFor(ArtDetail detail)
        {
            Open();
            GetWindow<ArtDetailEditorWindow>().ChangeTarget(detail);
        }

        private void OnEnable()
        {
            _context = new ArtDetailEditorContext();
            _tabs = new IDetailTab[] { new DetailSetupTab(), new DetailViewsTab() };
            _titles = new string[_tabs.Length];

            for (int i = 0; i < _tabs.Length; i++)
                _titles[i] = _tabs[i].Title;

            if (_targetDetail == null)
                _targetDetail = SelectedDetail();

            _context.SetDetail(_targetDetail);
            EditorApplication.update += OnUpdate;
            Undo.undoRedoPerformed += OnUndoRedo;
            Selection.selectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnUpdate;
            Undo.undoRedoPerformed -= OnUndoRedo;
            Selection.selectionChanged -= OnSelectionChanged;

            if (_context != null)
                _context.Release();
        }

        private void ChangeTarget(ArtDetail detail)
        {
            _targetDetail = detail;
            _context.SetDetail(detail);
            Repaint();
        }

        private void OnSelectionChanged()
        {
            if (_lockTarget)
                return;

            ArtDetail selected = SelectedDetail();

            if (selected != null && selected != _context.Detail)
                ChangeTarget(selected);
        }

        private void OnUpdate()
        {
            if (_context != null && _context.Tick())
                Repaint();
        }

        private void OnUndoRedo()
        {
            if (_context == null)
                return;

            _context.OnUndoRedo();
            Repaint();
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                ArtDetail selected = (ArtDetail)EditorGUILayout.ObjectField(_targetDetail, typeof(ArtDetail), true);
                _lockTarget = GUILayout.Toggle(_lockTarget, "Lock", EditorStyles.miniButton, GUILayout.Width(LOCK_BUTTON_WIDTH));

                if (selected != _targetDetail)
                    ChangeTarget(selected);
            }

            if (_context.Detail == null)
            {
                EditorGUILayout.HelpBox(
                    "Select an object with ArtDetail, or create one: GameObject → ArtDetails → Art Detail (with an ArtForms object selected).",
                    MessageType.Info);
                return;
            }

            _tabIndex = GUILayout.Toolbar(Mathf.Clamp(_tabIndex, 0, _tabs.Length - 1), _titles);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            _tabs[_tabIndex].OnGUI(_context);
            EditorGUILayout.EndScrollView();

            if (string.IsNullOrEmpty(_context.Message) == false)
                EditorGUILayout.HelpBox(_context.Message, MessageType.Info);
        }

        private static ArtDetail SelectedDetail()
        {
            GameObject selectedObject = Selection.activeGameObject;
            return selectedObject != null ? selectedObject.GetComponentInParent<ArtDetail>() : null;
        }
    }
}
