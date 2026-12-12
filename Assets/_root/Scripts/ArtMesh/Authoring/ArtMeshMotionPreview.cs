using System.Collections.Generic;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Authoring
{
    /// <summary>
    /// Кадр клипа на болванке. Тот же сэмплер, что и в Play. Ассеты вида и цепей не пишет.
    /// </summary>
    public static class ArtMeshMotionPreview
    {
        private static readonly Dictionary<string, ArtMeshPose> _drafts = new Dictionary<string, ArtMeshPose>();
        private static readonly Dictionary<int, ArtMeshRest> _rests = new Dictionary<int, ArtMeshRest>();
        private static readonly List<Transform> _written = new List<Transform>();
        private static readonly List<ArtDetail> _details = new List<ArtDetail>();
        private static readonly List<ArtConnectionPreview> _chains = new List<ArtConnectionPreview>();
        private static Vector3[] _pointPositions = new Vector3[0];
        private static Quaternion[] _pointRotations = new Quaternion[0];
        private static ArtMeshClip _clip;
        private static float _normalized;
        private static bool _active;

        public static bool IsActive => _active;

        public static void Show(ArtMeshClip clip, float normalized)
        {
            _clip = clip;
            _normalized = Mathf.Clamp01(normalized);
            _active = clip != null;
        }

        public static void Hide()
        {
            _active = false;
            _clip = null;
            _drafts.Clear();
            Restore();
            _written.Clear();
            _details.Clear();
            _chains.Clear();
            _rests.Clear();
        }

        public static void RememberRest(Transform target, ArtMeshRest rest)
        {
            if (target == null)
                return;

            int id = target.GetInstanceID();

            if (_rests.ContainsKey(id))
                return;

            _rests[id] = rest;
        }

        public static bool TryRest(Transform target, out ArtMeshRest rest)
        {
            rest = default;

            if (target == null)
                return false;

            if (_rests.TryGetValue(target.GetInstanceID(), out rest))
                return true;

            rest = ArtMeshRest.From(target);
            _rests[target.GetInstanceID()] = rest;
            return true;
        }

        public static void SetDraft(string path, ArtMeshPose pose)
        {
            if (string.IsNullOrEmpty(path))
                return;

            _drafts[path] = pose;
        }

        public static void ClearDraft(string path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            _drafts.Remove(path);
        }

        public static void ClearDrafts()
        {
            _drafts.Clear();
        }

        public static ArtMeshPose PoseOf(string path)
        {
            if (TryPose(path, out ArtMeshPose pose))
                return pose;

            return ArtMeshPose.Identity;
        }

        public static void ApplyPoseBones(Transform root)
        {
            if (_active == false || root == null)
                return;

            ArtMeshViewBone[] bones = root.GetComponentsInChildren<ArtMeshViewBone>(true);

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null)
                    continue;

                ApplyTarget(bones[i].transform, ArtMeshPaths.Of(root, bones[i].transform), true);
            }
        }

        public static void ApplyForms(Transform root, ArtFormsRenderer[] forms)
        {
            if (_active == false || root == null || forms == null)
                return;

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] == null)
                    continue;

                ApplyTarget(forms[i].transform, ArtMeshPaths.Of(root, forms[i].transform), false);
            }
        }

        public static void AddView(Transform root, Transform bone, ref float yaw, ref float pitch)
        {
            if (_active == false || root == null || bone == null)
                return;

            if (TryPose(ArtMeshPaths.Of(root, bone), out ArtMeshPose pose) == false)
                return;

            yaw += pose.Yaw;
            pitch += pose.Pitch;
        }

        public static bool TryPoseRoll(Transform root, Transform pose, out float roll)
        {
            roll = 0f;

            if (_active == false || root == null || pose == null)
                return false;

            if (TryPose(ArtMeshPaths.Of(root, pose), out ArtMeshPose sampled) == false)
                return false;

            roll = sampled.Roll;
            return true;
        }

        public static void PushDetails(Transform root, ArtDetail[] details)
        {
            if (_active == false || root == null || details == null)
                return;

            for (int i = 0; i < details.Length; i++)
            {
                ArtDetail detail = details[i];

                if (detail == null)
                    continue;

                string path = ArtMeshPaths.Of(root, detail.transform);

                if (TryPose(path, out ArtMeshPose pose))
                {
                    detail.Node.SetAdditive(ArtMeshPoseMath.ToDetail(pose));
                    RememberDetail(detail);
                    continue;
                }

                if (ForgetDetail(detail) == false)
                    continue;

                detail.Node.SetAdditive(ArtDetailPose.Identity);
            }
        }

        public static void ApplyParts(Transform root, ArtDetail[] details)
        {
            if (_active == false || root == null || details == null)
                return;

            for (int i = 0; i < details.Length; i++)
            {
                ArtDetail detail = details[i];

                if (detail == null || detail.Asset == null || detail.Asset.Parts == null)
                    continue;

                for (int part = 0; part < detail.Asset.Parts.Count; part++)
                {
                    Transform target = detail.PartTransform(part);

                    if (target == null)
                        continue;

                    ApplyTarget(target, ArtMeshPaths.Of(root, target), false);
                }
            }
        }

        public static void PushChains(ArtConnectionPreview[] connections)
        {
            if (_active == false || connections == null)
                return;

            for (int i = 0; i < connections.Length; i++)
            {
                ArtConnectionPreview connection = connections[i];

                if (connection == null || connection.Asset == null || connection.Asset.Points == null)
                    continue;

                int count = connection.Asset.Points.Count;
                FitPoints(count);
                bool any = false;

                for (int point = 0; point < count; point++)
                {
                    _pointPositions[point] = Vector3.zero;
                    _pointRotations[point] = Quaternion.identity;
                    string path = ArtMeshPaths.Point(connection.gameObject.name, point);

                    if (TryPose(path, out ArtMeshPose pose) == false)
                        continue;

                    _pointPositions[point] = pose.Position;
                    _pointRotations[point] = pose.Rotation;
                    any = true;
                }

                if (any)
                {
                    connection.SetPointDeltas(_pointPositions, _pointRotations, count);
                    RememberChain(connection);
                    continue;
                }

                if (ForgetChain(connection) == false)
                    continue;

                connection.ClearPointDeltas();
            }
        }

        private static bool TryPose(string path, out ArtMeshPose pose)
        {
            pose = ArtMeshPose.Identity;

            if (_active == false || string.IsNullOrEmpty(path))
                return false;

            if (_drafts.TryGetValue(path, out pose))
                return true;

            if (_clip != null && _clip.TryTrack(path, out ArtMeshTrack track))
            {
                pose = ArtMeshSampler.Sample(track, _normalized, _clip.Loop);
                return true;
            }

            return false;
        }

        private static void ApplyTarget(Transform target, string path, bool poseBone)
        {
            if (target == null || TryRest(target, out ArtMeshRest rest) == false)
                return;

            if (TryPose(path, out ArtMeshPose pose))
            {
                if (poseBone)
                    ArtMeshPoseMath.ApplyPoseBone(target, rest, pose);
                else
                    ArtMeshPoseMath.ApplyTransform(target, rest, pose);

                RememberWritten(target);
                return;
            }

            if (ForgetWritten(target) == false)
                return;

            ArtMeshPoseMath.ApplyRest(target, rest);
        }

        private static void RememberWritten(Transform target)
        {
            if (_written.Contains(target))
                return;

            _written.Add(target);
        }

        private static bool ForgetWritten(Transform target)
        {
            return _written.Remove(target);
        }

        private static void RememberDetail(ArtDetail detail)
        {
            if (_details.Contains(detail))
                return;

            _details.Add(detail);
        }

        private static bool ForgetDetail(ArtDetail detail)
        {
            return _details.Remove(detail);
        }

        private static void RememberChain(ArtConnectionPreview connection)
        {
            if (_chains.Contains(connection))
                return;

            _chains.Add(connection);
        }

        private static bool ForgetChain(ArtConnectionPreview connection)
        {
            return _chains.Remove(connection);
        }

        private static void Restore()
        {
            for (int i = 0; i < _written.Count; i++)
            {
                Transform target = _written[i];

                if (target == null || _rests.TryGetValue(target.GetInstanceID(), out ArtMeshRest rest) == false)
                    continue;

                ArtMeshPoseMath.ApplyRest(target, rest);
            }

            for (int i = 0; i < _details.Count; i++)
            {
                if (_details[i] != null)
                    _details[i].Node.SetAdditive(ArtDetailPose.Identity);
            }

            for (int i = 0; i < _chains.Count; i++)
            {
                if (_chains[i] != null)
                    _chains[i].ClearPointDeltas();
            }
        }

        private static void FitPoints(int count)
        {
            if (_pointPositions.Length >= count && _pointRotations.Length >= count)
                return;

            _pointPositions = new Vector3[count];
            _pointRotations = new Quaternion[count];
        }
    }
}
