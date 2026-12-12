using System.Collections.Generic;
using _root.Scripts.ArtMesh.Authoring;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using _root.Scripts.ArtMesh.Editor.ArtConnections;
using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor.ArtMotion
{
    /// <summary>
    /// Ручка текущего кадра. Сдвиг меняет добавку, базу вида и точки цепи не трогает.
    /// </summary>
    public sealed class ArtMeshClipHandles
    {
        private const float POSITION_EPSILON = 0.0001f;
        private const float SCALE_EPSILON = 0.0001f;
        private const float ROTATION_DOT = 0.999999f;

        private readonly List<Transform> _proxies = new List<Transform>();
        private readonly List<Vector3> _assignedPositions = new List<Vector3>();
        private readonly List<Quaternion> _assignedRotations = new List<Quaternion>();
        private readonly List<Vector3> _assignedScales = new List<Vector3>();
        private Vector3[] _chainPositions = new Vector3[0];
        private Quaternion[] _chainRotations = new Quaternion[0];
        private Vector3[] _localPositions = new Vector3[0];
        private Quaternion[] _localRotations = new Quaternion[0];
        private Vector3[] _deltaPositions = new Vector3[0];
        private Quaternion[] _deltaRotations = new Quaternion[0];
        private ArtMeshClipTarget _target;
        private Transform _root;
        private ArtConnectionPointMode _mode = ArtConnectionPointMode.Isolated;
        private bool _forcePlace;

        public ArtConnectionPointMode Mode
        {
            get => _mode;
            set
            {
                if (_mode == value)
                    return;

                _mode = value;
                _forcePlace = true;
            }
        }

        public void SetTarget(Transform root, ArtMeshClipTarget target)
        {
            string path = target != null ? target.Path : "";
            string current = _target != null ? _target.Path : "";

            if (_root == root && path == current)
                return;

            Clear();
            _root = root;
            _target = target;
            _forcePlace = true;
        }

        public void Clear()
        {
            for (int i = 0; i < _proxies.Count; i++)
            {
                if (_proxies[i] != null)
                    Object.DestroyImmediate(_proxies[i].gameObject);
            }

            _proxies.Clear();
            _assignedPositions.Clear();
            _assignedRotations.Clear();
            _assignedScales.Clear();
            _target = null;
            _forcePlace = true;
        }

        public void Sync(bool followOnly)
        {
            if (_target == null || _root == null)
                return;

            if (_target.Kind == ArtMeshTrackKind.ChainPoint)
            {
                SyncChain(followOnly);
                return;
            }

            SyncOne(followOnly);
        }

        private void SyncOne(bool followOnly)
        {
            EnsureCount(1, _target.Label);
            Transform parent = ParentOf(_target);

            if (parent != null && _proxies[0].parent != parent)
            {
                _proxies[0].SetParent(parent, false);
                _forcePlace = true;
            }

            ArtMeshPose pose = ArtMeshMotionPreview.PoseOf(_target.Path);
            bool moved = followOnly == false && _forcePlace == false && Moved(0);

            if (moved)
            {
                ReadOne();
                AssignFromProxy(0);
                return;
            }

            PlaceOne(pose);
            _forcePlace = false;
        }

        private void SyncChain(bool followOnly)
        {
            ArtConnectionAsset asset = _target.Connection != null ? _target.Connection.Asset : null;

            if (asset == null || asset.Points == null)
                return;

            int count = asset.Points.Count;
            EnsureCount(count, _target.Connection.gameObject.name);
            bool reparented = ParentChain(SpaceOf(_target.Connection), count);

            if (reparented)
                _forcePlace = true;

            bool moved = followOnly == false && _forcePlace == false && AnyMoved(count);

            if (moved)
            {
                ReadChain(asset, count);
                for (int i = 0; i < count; i++)
                    AssignFromProxy(i);

                return;
            }

            PlaceChain(asset, count);
            _forcePlace = false;
        }

        private void ReadOne()
        {
            Transform proxy = _proxies[0];

            if (_target.Kind == ArtMeshTrackKind.ViewBone)
            {
                if (_target.ViewSpace == null || _target.Transform == null)
                    return;

                float restYaw;
                float restPitch;
                float yaw;
                float pitch;
                ArtViewBone.Read(_target.Transform, _target.ViewSpace, out restYaw, out restPitch);
                ArtViewBone.Read(proxy, _target.ViewSpace, out yaw, out pitch);
                ArtMeshMotionPreview.SetDraft(_target.Path, ArtMeshPoseMath.DeltaView(restYaw, restPitch, yaw, pitch));
                return;
            }

            if (_target.Kind == ArtMeshTrackKind.Detail)
            {
                if (_target.Detail == null || _target.Detail.Node.TryViewPose(out ArtDetailPose view) == false)
                    return;

                ArtMeshMotionPreview.SetDraft(_target.Path, ArtMeshPoseMath.DeltaDetail(_target.Detail.Anchor, view, proxy));
                return;
            }

            if (_target.Transform == null || ArtMeshMotionPreview.TryRest(_target.Transform, out ArtMeshRest rest) == false)
                return;

            if (_target.Kind == ArtMeshTrackKind.PoseBone)
                ArtMeshMotionPreview.SetDraft(_target.Path, ArtMeshPoseMath.DeltaPoseBone(rest, proxy));
            else
                ArtMeshMotionPreview.SetDraft(_target.Path, ArtMeshPoseMath.DeltaTransform(rest, proxy));
        }

        private void PlaceOne(ArtMeshPose pose)
        {
            if (_target.Kind == ArtMeshTrackKind.ViewBone)
            {
                if (_target.ViewSpace == null || _target.Transform == null)
                    return;

                float restYaw;
                float restPitch;
                ArtViewBone.Read(_target.Transform, _target.ViewSpace, out restYaw, out restPitch);
                _proxies[0].localPosition = Vector3.zero;
                _proxies[0].localScale = Vector3.one;
                ArtViewBone.SetAngles(_proxies[0], _target.ViewSpace, restYaw + pose.Yaw, restPitch + pose.Pitch);
                AssignFromProxy(0);
                return;
            }

            if (_target.Kind == ArtMeshTrackKind.Detail)
            {
                if (_target.Detail == null || _target.Detail.Node.TryViewPose(out ArtDetailPose view) == false)
                    return;

                ArtMeshPoseMath.PlaceDetail(_proxies[0], _target.Detail.Anchor, view, pose);
                AssignFromProxy(0);
                return;
            }

            if (_target.Transform == null || ArtMeshMotionPreview.TryRest(_target.Transform, out ArtMeshRest rest) == false)
                return;

            Vector3 position = rest.Position + pose.Position;
            Quaternion rotation = _target.Kind == ArtMeshTrackKind.PoseBone
                ? rest.Rotation * Quaternion.AngleAxis(pose.Roll, Vector3.forward)
                : rest.Rotation * pose.Rotation;
            Vector3 scale = Vector3.Scale(rest.Scale, pose.Scale);
            Place(0, position, rotation, scale);
        }

        private void ReadChain(ArtConnectionAsset asset, int count)
        {
            Fit(count);

            if (_mode == ArtConnectionPointMode.Chain)
            {
                for (int i = 0; i < count; i++)
                {
                    ArtConnectionPoint point = asset.Points[i];
                    ArtMeshPose pose = ArtMeshPoseMath.DeltaPoint(point.Position, point.Rotation, _proxies[i].localPosition, _proxies[i].localRotation);
                    ArtMeshMotionPreview.SetDraft(ArtMeshPaths.Point(_target.Connection.gameObject.name, i), pose);
                }

                return;
            }

            for (int i = 0; i < count; i++)
            {
                _chainPositions[i] = _proxies[i].localPosition;
                _chainRotations[i] = _proxies[i].localRotation;
            }

            asset.LocalsFromChain(_chainPositions, _chainRotations, _localPositions, _localRotations);

            for (int i = 0; i < count; i++)
            {
                ArtConnectionPoint point = asset.Points[i];
                ArtMeshPose pose = ArtMeshPoseMath.DeltaPoint(point.Position, point.Rotation, _localPositions[i], _localRotations[i]);
                ArtMeshMotionPreview.SetDraft(ArtMeshPaths.Point(_target.Connection.gameObject.name, i), pose);
            }
        }

        private void PlaceChain(ArtConnectionAsset asset, int count)
        {
            Fit(count);

            if (_mode == ArtConnectionPointMode.Chain)
            {
                for (int i = 0; i < count; i++)
                {
                    ArtMeshPose pose = ArtMeshMotionPreview.PoseOf(ArtMeshPaths.Point(_target.Connection.gameObject.name, i));
                    ArtConnectionPoint point = asset.Points[i];
                    Place(i, point.Position + pose.Position, point.Rotation * pose.Rotation, Vector3.one);
                }

                return;
            }

            for (int i = 0; i < count; i++)
            {
                ArtMeshPose pose = ArtMeshMotionPreview.PoseOf(ArtMeshPaths.Point(_target.Connection.gameObject.name, i));
                _deltaPositions[i] = pose.Position;
                _deltaRotations[i] = pose.Rotation;
            }

            asset.CopyWorldPoseAdditive(_deltaPositions, _deltaRotations, _chainPositions, _chainRotations);

            for (int i = 0; i < count; i++)
                Place(i, _chainPositions[i], _chainRotations[i], Vector3.one);
        }

        private bool ParentChain(Transform space, int count)
        {
            if (space == null)
                return false;

            bool changed = false;

            for (int i = 0; i < count; i++)
            {
                Transform parent = _mode == ArtConnectionPointMode.Chain && i > 0 ? _proxies[i - 1] : space;

                if (_proxies[i].parent == parent)
                    continue;

                _proxies[i].SetParent(parent, false);
                changed = true;
            }

            return changed;
        }

        private Transform ParentOf(ArtMeshClipTarget target)
        {
            if (target.Kind == ArtMeshTrackKind.ViewBone)
                return target.Transform != null ? target.Transform : _root;

            if (target.Transform != null && target.Transform.parent != null)
                return target.Transform.parent;

            return _root;
        }

        private static Transform SpaceOf(ArtConnectionPreview connection)
        {
            if (connection.Space != null)
                return connection.Space;

            return connection.transform;
        }

        private void EnsureCount(int count, string label)
        {
            while (_proxies.Count > count)
            {
                int last = _proxies.Count - 1;

                if (_proxies[last] != null)
                    Object.DestroyImmediate(_proxies[last].gameObject);

                _proxies.RemoveAt(last);
                _assignedPositions.RemoveAt(last);
                _assignedRotations.RemoveAt(last);
                _assignedScales.RemoveAt(last);
            }

            while (_proxies.Count < count)
            {
                GameObject handle = new GameObject(label + " " + _proxies.Count.ToString());
                handle.hideFlags = HideFlags.DontSave;
                Transform proxy = handle.transform;

                if (_root != null)
                    proxy.SetParent(_root, false);

                _proxies.Add(proxy);
                _assignedPositions.Add(proxy.localPosition);
                _assignedRotations.Add(proxy.localRotation);
                _assignedScales.Add(proxy.localScale);
            }
        }

        private bool AnyMoved(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (Moved(i))
                    return true;
            }

            return false;
        }

        private bool Moved(int index)
        {
            Transform proxy = _proxies[index];

            if ((proxy.localPosition - _assignedPositions[index]).sqrMagnitude > POSITION_EPSILON * POSITION_EPSILON)
                return true;

            if (Quaternion.Dot(proxy.localRotation, _assignedRotations[index]) < ROTATION_DOT)
                return true;

            return (proxy.localScale - _assignedScales[index]).sqrMagnitude > SCALE_EPSILON * SCALE_EPSILON;
        }

        private void Place(int index, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            _proxies[index].localPosition = position;
            _proxies[index].localRotation = rotation;
            _proxies[index].localScale = scale;
            AssignFromProxy(index);
        }

        private void AssignFromProxy(int index)
        {
            _assignedPositions[index] = _proxies[index].localPosition;
            _assignedRotations[index] = _proxies[index].localRotation;
            _assignedScales[index] = _proxies[index].localScale;
        }

        private void Fit(int count)
        {
            if (_chainPositions.Length >= count)
                return;

            _chainPositions = new Vector3[count];
            _chainRotations = new Quaternion[count];
            _localPositions = new Vector3[count];
            _localRotations = new Quaternion[count];
            _deltaPositions = new Vector3[count];
            _deltaRotations = new Quaternion[count];
        }
    }
}
