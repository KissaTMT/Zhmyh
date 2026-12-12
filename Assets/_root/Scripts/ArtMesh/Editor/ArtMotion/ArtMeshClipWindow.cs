using System.Collections.Generic;
using _root.Scripts.ArtMesh.Authoring;
using _root.Scripts.ArtMesh.Editor.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEditor;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor.ArtMotion
{
    /// <summary>
    /// Клип на болванке: время, ручка кадра и ключ. В Play ручек нет.
    /// </summary>
    public sealed class ArtMeshClipWindow : EditorWindow
    {
        private const int MENU_PRIORITY = 121;
        private const float MIN_WINDOW_WIDTH = 380f;
        private const float MIN_WINDOW_HEIGHT = 420f;
        private const float MIN_TIMING = 0.0001f;
        private const float BUTTON_WIDTH = 64f;

        [SerializeField] private ArtMeshClip _clip;
        [SerializeField] private Transform _root;
        [SerializeField] private float _normalized;
        [SerializeField] private int _playDirection = 1;
        [SerializeField] private string _targetPath = "";
        [SerializeField] private ArtConnectionPointMode _mode = ArtConnectionPointMode.Isolated;

        private readonly List<ArtMeshClipTarget> _targets = new List<ArtMeshClipTarget>();
        private ArtMeshClipHandles _handles;
        private Transform _capturedRoot;
        private float _seconds;
        private float _playStamp;
        private bool _playing;
        private Vector2 _scroll;

        [MenuItem("Tools/ArtMesh/Clip", false, MENU_PRIORITY)]
        public static void Open()
        {
            ArtMeshClipWindow window = GetWindow<ArtMeshClipWindow>("Clip");
            window.minSize = new Vector2(MIN_WINDOW_WIDTH, MIN_WINDOW_HEIGHT);
            window.Show();
        }

        private void OnEnable()
        {
            _handles = new ArtMeshClipHandles();
            _handles.Mode = _mode;
            _seconds = SecondsOf(_normalized);
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            _playing = false;

            if (_handles != null)
                _handles.Clear();

            ArtMeshMotionPreview.Hide();
            _capturedRoot = null;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void OnGUI()
        {
            _clip = (ArtMeshClip)EditorGUILayout.ObjectField("Clip", _clip, typeof(ArtMeshClip), false);
            _root = (Transform)EditorGUILayout.ObjectField("Dummy", _root, typeof(Transform), true);

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Clip editing runs on the dummy, outside Play.", MessageType.Info);
                return;
            }

            if (_clip == null || _root == null)
            {
                EditorGUILayout.HelpBox("Choose a clip and the Zhmyh dummy in the scene.", MessageType.Info);
                return;
            }

            if (_root.gameObject.scene.IsValid() == false)
            {
                EditorGUILayout.HelpBox("Open the dummy in the scene or prefab stage.", MessageType.Info);
                return;
            }

            if (_root.GetComponent<ArtMeshAuthoringDriver>() == null)
            {
                EditorGUILayout.HelpBox("Dummy has no ArtMeshAuthoringDriver.", MessageType.Warning);
                return;
            }

            DrawTiming();
            DrawTransport();
            DrawTarget();
            DrawKeys();
        }

        private void DrawTiming()
        {
            EditorGUI.BeginChangeCheck();
            float duration = EditorGUILayout.FloatField("Duration", _clip.Duration);
            bool loop = EditorGUILayout.Toggle("Loop", _clip.Loop);
            float speed = EditorGUILayout.FloatField("Speed", _clip.PlaybackSpeed);

            if (EditorGUI.EndChangeCheck() == false)
                return;

            Undo.RecordObject(_clip, "ArtMesh Clip Timing");
            _clip.SetTiming(duration, loop, speed);
            EditorUtility.SetDirty(_clip);
            _seconds = SecondsOf(_normalized);
        }

        private void DrawTransport()
        {
            EditorGUI.BeginChangeCheck();
            float time = EditorGUILayout.Slider("Time", _normalized, 0f, 1f);

            if (EditorGUI.EndChangeCheck())
            {
                _normalized = time;
                _seconds = SecondsOf(_normalized);
                _playing = false;
                ArtMeshMotionPreview.ClearDrafts();
            }

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(PlayingForward() ? "Stop" : "Play"))
                TogglePlay(1);

            if (GUILayout.Button(PlayingBackward() ? "Stop" : "Back"))
                TogglePlay(-1);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawTarget()
        {
            ArtMeshClipCatalog.Collect(_root, _targets);
            string[] labels = new string[_targets.Count];
            int selected = 0;

            for (int i = 0; i < _targets.Count; i++)
            {
                labels[i] = _targets[i].Label;

                if (_targets[i].Path == _targetPath)
                    selected = i;
            }

            if (_targets.Count == 0)
            {
                EditorGUILayout.HelpBox("This dummy has no pose bones, forms, details or chain points.", MessageType.Warning);
                return;
            }

            int next = EditorGUILayout.Popup("Part", selected, labels);

            if (next != selected || string.IsNullOrEmpty(_targetPath))
                _targetPath = _targets[next].Path;

            ArtMeshClipTarget target = _targets[next];

            if (target.Kind != ArtMeshTrackKind.ChainPoint)
                return;

            int mode = GUILayout.Toolbar((int)_mode, new[] { "Point", "Chain" });
            ArtConnectionPointMode nextMode = (ArtConnectionPointMode)mode;

            if (nextMode == _mode)
                return;

            _mode = nextMode;

            if (_handles != null)
                _handles.Mode = _mode;
        }

        private void DrawKeys()
        {
            ArtMeshClipTarget target = Selected();

            if (target == null)
                return;

            if (GUILayout.Button("Add Key"))
                AddKey(target);

            if (_clip.TryTrack(target.Path, out ArtMeshTrack track) == false || track.Keys == null || track.Keys.Count == 0)
                return;

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            for (int i = 0; i < track.Keys.Count; i++)
            {
                ArtMeshKey key = track.Keys[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                float time = EditorGUILayout.FloatField(key.Time);

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(_clip, "ArtMesh Key Time");
                    _clip.MoveKey(target.Path, key.Time, Mathf.Clamp01(time));
                    EditorUtility.SetDirty(_clip);
                }

                if (GUILayout.Button("Go", GUILayout.Width(BUTTON_WIDTH)))
                {
                    _normalized = Mathf.Clamp01(key.Time);
                    _seconds = SecondsOf(_normalized);
                    _playing = false;
                    ArtMeshMotionPreview.ClearDrafts();
                }

                if (GUILayout.Button("Delete", GUILayout.Width(BUTTON_WIDTH)))
                {
                    Undo.RecordObject(_clip, "ArtMesh Key");
                    _clip.RemoveKey(target.Path, key.Time);
                    EditorUtility.SetDirty(_clip);
                    EditorGUILayout.EndHorizontal();
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
        }

        private void AddKey(ArtMeshClipTarget target)
        {
            Undo.RecordObject(_clip, "ArtMesh Key");

            if (target.Kind == ArtMeshTrackKind.ChainPoint && target.Connection != null && target.Connection.Asset != null && target.Connection.Asset.Points != null)
            {
                int count = target.Connection.Asset.Points.Count;

                for (int i = 0; i < count; i++)
                {
                    string path = ArtMeshPaths.Point(target.Connection.gameObject.name, i);
                    _clip.SetKey(path, ArtMeshTrackKind.ChainPoint, _normalized, ArtMeshMotionPreview.PoseOf(path));
                    ArtMeshMotionPreview.ClearDraft(path);
                }
            }
            else
            {
                _clip.SetKey(target.Path, target.Kind, _normalized, ArtMeshMotionPreview.PoseOf(target.Path));
                ArtMeshMotionPreview.ClearDraft(target.Path);
            }

            EditorUtility.SetDirty(_clip);
        }

        private bool PlayingForward()
        {
            return _playing && _playDirection > 0;
        }

        private bool PlayingBackward()
        {
            return _playing && _playDirection < 0;
        }

        private void TogglePlay(int direction)
        {
            bool sameDirection = _playing && _playDirection == direction;
            _playing = sameDirection == false;
            _playDirection = direction;
            _playStamp = (float)EditorApplication.timeSinceStartup;

            if (_playing)
                ArtMeshMotionPreview.ClearDrafts();
        }

        private void OnEditorUpdate()
        {
            if (_handles == null)
                return;

            if (Application.isPlaying || _clip == null || _root == null || _root.gameObject.scene.IsValid() == false || _root.GetComponent<ArtMeshAuthoringDriver>() == null)
            {
                ArtMeshMotionPreview.Hide();
                _handles.Clear();
                _capturedRoot = null;
                return;
            }

            if (_capturedRoot != _root)
            {
                ArtMeshMotionPreview.Hide();
                ArtMeshClipCatalog.Collect(_root, _targets);
                ArtMeshClipCatalog.RememberRests(_targets);
                _capturedRoot = _root;
                _handles.Mode = _mode;
            }

            if (_playing)
                Advance();

            ArtMeshMotionPreview.Show(_clip, _normalized);
            _handles.SetTarget(_root, Selected());
            _handles.Sync(_playing);
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();

            if (_playing)
                Repaint();
        }

        private void Advance()
        {
            float now = (float)EditorApplication.timeSinceStartup;
            float delta = now - _playStamp;

            if (delta < 0f)
                delta = 0f;

            _playStamp = now;
            _seconds += delta * _playDirection;
            float speed = _clip.PlaybackSpeed;

            if (speed < MIN_TIMING)
                speed = MIN_TIMING;

            float span = _clip.Duration / speed;

            if (span < MIN_TIMING)
                span = MIN_TIMING;

            if (_clip.Loop)
                _seconds = Mathf.Repeat(_seconds, span);
            else if (_playDirection < 0 && _seconds <= 0f)
            {
                _seconds = 0f;
                _playing = false;
            }
            else if (_seconds >= span)
            {
                _seconds = span;
                _playing = false;
            }
            else if (_seconds < 0f)
            {
                _seconds = 0f;
            }

            _normalized = ArtMeshSampler.Normalized(_clip, _seconds);
        }

        private float SecondsOf(float normalized)
        {
            if (_clip == null)
                return 0f;

            float speed = _clip.PlaybackSpeed;

            if (speed < MIN_TIMING)
                speed = MIN_TIMING;

            return normalized * _clip.Duration / speed;
        }

        private ArtMeshClipTarget Selected()
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                if (_targets[i].Path == _targetPath)
                    return _targets[i];
            }

            if (_targets.Count == 0)
                return null;

            _targetPath = _targets[0].Path;
            return _targets[0];
        }
    }
}
