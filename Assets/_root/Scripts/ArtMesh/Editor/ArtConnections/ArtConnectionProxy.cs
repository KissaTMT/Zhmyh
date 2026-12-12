using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    public enum ArtConnectionPointMode
    {
        Isolated,
        Chain
    }

    /// <summary>
    /// Объекты сцены на каждую точку. Изолированно двигается одна точка.
    /// В цепочке точка является корнем для всех, кто после неё.
    /// </summary>
    public static class ArtConnectionProxy
    {
        public const string ROOT_NAME = "ArtConnection Proxies";

        private const HideFlags FLAGS = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        private const float POSITION_EPSILON = 0.000001f;
        private const float ROTATION_DOT = 0.999999f;

        private static readonly Session _session = new Session();

        private static Dictionary<int, int> _indexById => _session.IndexById;

        private static Transform _folder
        {
            get => _session.Folder;
            set => _session.Folder = value;
        }

        private static Transform[] _points
        {
            get => _session.Points;
            set => _session.Points = value;
        }

        private static Vector3[] _worldPositions
        {
            get => _session.WorldPositions;
            set => _session.WorldPositions = value;
        }

        private static Quaternion[] _worldRotations
        {
            get => _session.WorldRotations;
            set => _session.WorldRotations = value;
        }

        private static ArtConnectionPreview _preview
        {
            get => _session.Preview;
            set => _session.Preview = value;
        }

        private static ArtConnectionPointMode _mode
        {
            get => _session.Mode;
            set => _session.Mode = value;
        }

        private static Vector3[] _syncedPositions
        {
            get => _session.SyncedPositions;
            set => _session.SyncedPositions = value;
        }

        private static Quaternion[] _syncedRotations
        {
            get => _session.SyncedRotations;
            set => _session.SyncedRotations = value;
        }

        private sealed class Session
        {
            public readonly Dictionary<int, int> IndexById = new Dictionary<int, int>();
            public Transform Folder;
            public Transform[] Points = new Transform[0];
            public Vector3[] WorldPositions = new Vector3[0];
            public Quaternion[] WorldRotations = new Quaternion[0];
            public ArtConnectionPreview Preview;
            public ArtConnectionPointMode Mode = ArtConnectionPointMode.Chain;
            public Vector3[] SyncedPositions = new Vector3[0];
            public Quaternion[] SyncedRotations = new Quaternion[0];
        }

        public static bool IsActive
        {
            get { return _folder != null; }
        }

        public static ArtConnectionPointMode Mode
        {
            get { return _mode; }
        }

        public static bool TryGet(Transform transform, out int index)
        {
            index = -1;

            if (transform == null || _indexById.Count == 0)
                return false;

            return _indexById.TryGetValue(transform.GetInstanceID(), out index);
        }

        public static void Create(ArtConnectionPreview preview, ArtConnectionPointMode mode)
        {
            Destroy();

            if (preview == null || preview.Asset == null || preview.Space == null)
                return;

            ArtConnectionAsset asset = preview.Asset;
            asset.EnsureData();
            Cleanup(preview.Space);
            _preview = preview;
            _mode = mode;
            GameObject folderObject = new GameObject(ROOT_NAME) { hideFlags = FLAGS };
            _folder = folderObject.transform;
            _folder.SetParent(preview.Space, false);
            MatchPoints(asset);
            Place(asset);
            Selection.activeGameObject = _points.Length > 0 ? _points[0].gameObject : folderObject;
            SceneView.RepaintAll();
        }

        public static void Destroy()
        {
            if (_folder != null)
                Object.DestroyImmediate(_folder.gameObject);

            _folder = null;
            _points = new Transform[0];
            _preview = null;
            _syncedPositions = new Vector3[0];
            _syncedRotations = new Quaternion[0];
            _indexById.Clear();
        }

        public static void Cleanup(Transform space)
        {
            if (space == null)
                return;

            for (int i = space.childCount - 1; i >= 0; i--)
            {
                Transform child = space.GetChild(i);

                if (child.name == ROOT_NAME)
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        public static void SetMode(ArtConnectionPointMode mode)
        {
            if (_mode == mode)
                return;

            _mode = mode;

            if (_folder == null || _preview == null || _preview.Asset == null)
                return;

            MatchPoints(_preview.Asset);
            Place(_preview.Asset);
        }

        public static void Reposition()
        {
            if (_folder == null || _preview == null || _preview.Asset == null)
                return;

            _preview.Asset.EnsureData();
            MatchPoints(_preview.Asset);
            Place(_preview.Asset);
        }

        public static void Adopt(ArtConnectionPoint[] previousOrder, ArtConnectionAsset asset)
        {
            if (_folder == null || asset == null || previousOrder == null)
                return;

            if (_points.Length != asset.Points.Count || previousOrder.Length != asset.Points.Count || TryAdopt(previousOrder, asset) == false)
            {
                MatchPoints(asset);
                Place(asset);
                return;
            }

            ParentPoints();
            Place(asset);
            Register();
        }

        public static void Select(int index)
        {
            if (_folder == null || _points == null || index < 0 || index >= _points.Length)
                return;

            Transform point = _points[index];

            if (point == null || Selection.activeTransform == point)
                return;

            Selection.activeTransform = point;
        }

        public static void Tick(ArtConnectionPreview preview, ArtConnectionPointMode mode)
        {
            if (_folder == null)
                return;

            if (preview == null || preview.Asset == null || preview.Space == null || _folder.parent != preview.Space)
            {
                Destroy();
                return;
            }

            _preview = preview;
            SetMode(mode);
            ArtConnectionAsset asset = preview.Asset;
            asset.EnsureData();

            if (StructureMatches(asset) == false)
            {
                MatchPoints(asset);
                Place(asset);
                return;
            }

            Sync(asset, preview);
        }

        private static void Sync(ArtConnectionAsset asset, ArtConnectionPreview preview)
        {
            HoldFolder();

            for (int i = 0; i < _points.Length; i++)
                ResetScale(_points[i]);

            bool known = _syncedPositions.Length == _points.Length && _syncedRotations.Length == _points.Length;
            bool proxiesMoved = known && ProxiesMoved();
            bool dataMatches = DataMatches(asset);

            if (proxiesMoved == false && dataMatches == false)
            {
                ParentPoints();
                Place(asset);
                preview.Rebuild();
                SceneView.RepaintAll();
                return;
            }

            if (proxiesMoved == false)
            {
                if (known == false)
                    Remember();

                return;
            }

            if (_mode == ArtConnectionPointMode.Chain)
                SyncChain(asset, preview);
            else
                SyncIsolated(asset, preview);

            Remember();
        }

        private static void SyncChain(ArtConnectionAsset asset, ArtConnectionPreview preview)
        {
            bool dirty = false;

            for (int i = 0; i < _points.Length; i++)
            {
                Transform point = _points[i];
                ResetScale(point);
                ArtConnectionPoint data = asset.Points[i];

                if (Moved(data.Position, point.localPosition) == false && Rotated(data.Rotation, point.localRotation) == false)
                    continue;

                if (dirty == false)
                    Undo.RecordObject(asset, "Move connection point");

                data.Position = point.localPosition;
                data.Rotation = ArtConnectionPoint.NormalizeRotation(point.localRotation);
                dirty = true;
            }

            if (dirty == false)
                return;

            EditorUtility.SetDirty(asset);
            preview.Rebuild();
        }

        private static void SyncIsolated(ArtConnectionAsset asset, ArtConnectionPreview preview)
        {
            EnsureWorld(asset.Points.Count);
            asset.CopyWorldPose(_worldPositions, _worldRotations);
            bool dirty = false;

            for (int i = 0; i < _points.Length; i++)
            {
                Transform point = _points[i];

                if (Moved(_worldPositions[i], point.localPosition) == false && Rotated(_worldRotations[i], point.localRotation) == false)
                    continue;

                dirty = true;
                break;
            }

            if (dirty == false)
                return;

            Undo.RecordObject(asset, "Move connection point");

            for (int i = 0; i < _points.Length; i++)
            {
                _worldPositions[i] = _points[i].localPosition;
                _worldRotations[i] = _points[i].localRotation;
            }

            ArtConnectionEdits.ApplyWorldPose(asset, _worldPositions, _worldRotations);
            EditorUtility.SetDirty(asset);
            preview.Rebuild();
        }

        private static void Place(ArtConnectionAsset asset)
        {
            HoldFolder();

            if (_mode == ArtConnectionPointMode.Chain)
            {
                for (int i = 0; i < _points.Length; i++)
                {
                    ArtConnectionPoint point = asset.Points[i];
                    _points[i].localPosition = point.Position;
                    _points[i].localRotation = point.Rotation;
                    _points[i].localScale = Vector3.one;
                    _points[i].name = PointName(i);
                }
            }
            else
            {
                EnsureWorld(asset.Points.Count);
                asset.CopyWorldPose(_worldPositions, _worldRotations);

                for (int i = 0; i < _points.Length; i++)
                {
                    _points[i].localPosition = _worldPositions[i];
                    _points[i].localRotation = _worldRotations[i];
                    _points[i].localScale = Vector3.one;
                    _points[i].name = PointName(i);
                }
            }

            Remember();
        }

        private static bool TryAdopt(ArtConnectionPoint[] previousOrder, ArtConnectionAsset asset)
        {
            Transform[] ordered = new Transform[_points.Length];
            bool[] used = new bool[_points.Length];

            for (int i = 0; i < ordered.Length; i++)
            {
                int previous = -1;

                for (int j = 0; j < previousOrder.Length; j++)
                {
                    if (previousOrder[j] != asset.Points[i])
                        continue;

                    previous = j;
                    break;
                }

                if (previous < 0 || used[previous] || _points[previous] == null)
                    return false;

                used[previous] = true;
                ordered[i] = _points[previous];
            }

            _points = ordered;
            return true;
        }

        private static void ParentPoints()
        {
            for (int i = 0; i < _points.Length; i++)
            {
                if (_points[i] == null)
                    continue;

                _points[i].SetParent(_folder, false);
            }

            for (int i = 0; i < _points.Length; i++)
            {
                if (_points[i] == null)
                    continue;

                _points[i].SetSiblingIndex(i);
            }

            if (_mode != ArtConnectionPointMode.Chain)
                return;

            for (int i = 1; i < _points.Length; i++)
            {
                if (_points[i] == null || _points[i - 1] == null)
                    continue;

                _points[i].SetParent(_points[i - 1], false);
            }
        }

        private static bool DataMatches(ArtConnectionAsset asset)
        {
            if (_points.Length != asset.Points.Count)
                return false;

            if (_mode == ArtConnectionPointMode.Chain)
            {
                for (int i = 0; i < _points.Length; i++)
                {
                    ArtConnectionPoint point = asset.Points[i];

                    if (Moved(point.Position, _points[i].localPosition) || Rotated(point.Rotation, _points[i].localRotation))
                        return false;
                }

                return true;
            }

            EnsureWorld(asset.Points.Count);
            asset.CopyWorldPose(_worldPositions, _worldRotations);

            for (int i = 0; i < _points.Length; i++)
            {
                if (Moved(_worldPositions[i], _points[i].localPosition) || Rotated(_worldRotations[i], _points[i].localRotation))
                    return false;
            }

            return true;
        }

        private static bool ProxiesMoved()
        {
            for (int i = 0; i < _points.Length; i++)
            {
                Transform point = _points[i];

                if (point == null)
                    return true;

                if (Moved(_syncedPositions[i], point.localPosition) || Rotated(_syncedRotations[i], point.localRotation))
                    return true;
            }

            return false;
        }

        private static void Remember()
        {
            int count = _points.Length;
            _syncedPositions = new Vector3[count];
            _syncedRotations = new Quaternion[count];

            for (int i = 0; i < count; i++)
            {
                Transform point = _points[i];

                if (point == null)
                    continue;

                _syncedPositions[i] = point.localPosition;
                _syncedRotations[i] = point.localRotation;
            }
        }

        private static void MatchPoints(ArtConnectionAsset asset)
        {
            while (_folder.childCount > 0)
                Object.DestroyImmediate(_folder.GetChild(0).gameObject);

            int count = asset.Points.Count;
            _points = new Transform[count];
            Transform parent = _folder;

            for (int i = 0; i < count; i++)
            {
                GameObject created = new GameObject(PointName(i)) { hideFlags = FLAGS };
                created.transform.SetParent(parent, false);
                _points[i] = created.transform;

                if (_mode == ArtConnectionPointMode.Chain)
                    parent = created.transform;
            }

            Register();
        }

        private static bool StructureMatches(ArtConnectionAsset asset)
        {
            if (_points == null || _points.Length != asset.Points.Count)
                return false;

            for (int i = 0; i < _points.Length; i++)
            {
                if (_points[i] == null)
                    return false;

                Transform expectedParent = _mode == ArtConnectionPointMode.Chain && i > 0 ? _points[i - 1] : _folder;

                if (_points[i].parent != expectedParent)
                    return false;
            }

            return true;
        }

        private static void Register()
        {
            _indexById.Clear();

            for (int i = 0; i < _points.Length; i++)
                _indexById[_points[i].GetInstanceID()] = i;
        }

        private static void EnsureWorld(int count)
        {
            if (_worldPositions.Length >= count)
                return;

            _worldPositions = new Vector3[count];
            _worldRotations = new Quaternion[count];
        }

        private static bool Moved(Vector3 stored, Vector3 current)
        {
            return (stored - current).sqrMagnitude > POSITION_EPSILON * POSITION_EPSILON;
        }

        private static bool Rotated(Quaternion stored, Quaternion current)
        {
            float dot = Quaternion.Dot(stored, current);
            return Mathf.Abs(dot) < ROTATION_DOT;
        }

        private static void HoldFolder()
        {
            if (_folder == null)
                return;

            _folder.localPosition = Vector3.zero;
            _folder.localRotation = Quaternion.identity;
            _folder.localScale = Vector3.one;
        }

        private static void ResetScale(Transform transform)
        {
            if (transform.localScale != Vector3.one)
                transform.localScale = Vector3.one;
        }

        private static string PointName(int index)
        {
            return "Point " + index;
        }
    }
}
