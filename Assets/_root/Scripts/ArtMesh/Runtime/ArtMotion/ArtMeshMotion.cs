using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Добавки одного кадра. Проигрыватель только заполняет буфер, трансформы пишет драйвер.
    /// </summary>
    public sealed class ArtMeshMotion
    {
        private Binding[] _bindings = new Binding[0];
        private ArtMeshPose[] _poses = new ArtMeshPose[0];
        private ArtDetailNode[] _details = new ArtDetailNode[0];
        private ArtConnection[] _connections = new ArtConnection[0];
        private Vector3[][] _chainPositions = new Vector3[0][];
        private Quaternion[][] _chainRotations = new Quaternion[0][];
        private bool[] _chainApplied = new bool[0];
        private bool[] _chainUsed = new bool[0];
        private int _generation;
        private bool _ready;
        private bool _viewNow;
        private bool _viewPrevious;

        public bool IsReady => _ready;

        public int Count => _bindings.Length;

        public int Generation => _generation;

        public bool FormsDue => _viewNow || _viewPrevious;

        public void Bind(Transform root, ArtMeshViewDriver.BoneSlot[] bones, ArtMeshViewDriver.FormSlot[] forms, ArtMeshViewDriver.DetailSlot[] details, ArtDetailNode[] nodes, ArtMeshViewDriver.ChainSlot[] chains, ArtConnection[] connections)
        {
            Release();
            _details = nodes ?? new ArtDetailNode[0];
            _connections = connections ?? new ArtConnection[0];
            List<Binding> bindings = new List<Binding>();

            if (bones != null)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    ArtMeshViewDriver.BoneSlot bone = bones[i];

                    if (bone.Pose != null)
                        bindings.Add(PoseBinding(root, bone.Pose));

                    if (bone.Bone != null)
                        bindings.Add(ViewBinding(root, bone.Bone, i));
                }
            }

            if (forms != null)
            {
                for (int i = 0; i < forms.Length; i++)
                {
                    if (forms[i].Form != null)
                        bindings.Add(TransformBinding(root, forms[i].Form));
                }
            }

            if (details != null)
            {
                for (int i = 0; i < details.Length; i++)
                {
                    if (details[i].Detail != null)
                        bindings.Add(DetailBinding(root, details[i].Detail, i));

                    AppendParts(root, details[i], i, nodes, bindings);
                }
            }

            PrepareChains(chains);
            AppendChainPoints(chains, bindings);
            _bindings = bindings.ToArray();
            _poses = new ArtMeshPose[_bindings.Length];
            Clear();
            _generation += 1;
            _ready = true;
        }

        public void Release()
        {
            _bindings = new Binding[0];
            _poses = new ArtMeshPose[0];
            _details = new ArtDetailNode[0];
            _connections = new ArtConnection[0];
            _chainPositions = new Vector3[0][];
            _chainRotations = new Quaternion[0][];
            _chainApplied = new bool[0];
            _chainUsed = new bool[0];
            _viewNow = false;
            _viewPrevious = false;
            _ready = false;
        }

        public bool TryIndex(string path, out int index)
        {
            index = -1;

            if (string.IsNullOrEmpty(path))
                return false;

            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i].Path != path)
                    continue;

                index = i;
                return true;
            }

            return false;
        }

        public void Clear()
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                _poses[i] = ArtMeshPose.Identity;
                Binding binding = _bindings[i];
                binding.Written = false;
                _bindings[i] = binding;
            }

            _viewNow = false;
        }

        public void Set(int index, ArtMeshPose pose)
        {
            if (index < 0 || index >= _bindings.Length)
                return;

            _poses[index] = pose;
            Binding binding = _bindings[index];
            binding.Written = true;
            _bindings[index] = binding;

            if (binding.Kind == ArtMeshTrackKind.ViewBone && (pose.Yaw != 0f || pose.Pitch != 0f))
                _viewNow = true;
        }

        public void Stop()
        {
            if (_ready == false)
                return;

            Clear();
            ApplyPoseBones();
            ApplyTransforms();
            PushDetails();
            PushChains();
            _viewNow = false;
            _viewPrevious = false;
        }

        public void ApplyPoseBones()
        {
            ApplyWritten(ArtMeshTrackKind.PoseBone, true);
        }

        public void ApplyTransforms()
        {
            ApplyWritten(ArtMeshTrackKind.Transform, false);
        }

        public void AddView(Transform bone, ref float yaw, ref float pitch)
        {
            if (bone == null)
                return;

            for (int i = 0; i < _bindings.Length; i++)
            {
                Binding binding = _bindings[i];

                if (binding.Kind != ArtMeshTrackKind.ViewBone || binding.Target != bone)
                    continue;

                yaw += _poses[i].Yaw;
                pitch += _poses[i].Pitch;
                return;
            }
        }

        public bool TryPoseRoll(Transform pose, out float roll)
        {
            roll = 0f;

            if (pose == null)
                return false;

            for (int i = 0; i < _bindings.Length; i++)
            {
                Binding binding = _bindings[i];

                if (binding.Kind != ArtMeshTrackKind.PoseBone || binding.Target != pose)
                    continue;

                if (binding.Written == false)
                    return false;

                roll = _poses[i].Roll;
                return true;
            }

            return false;
        }

        public void PushDetails()
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                Binding binding = _bindings[i];

                if (binding.Kind != ArtMeshTrackKind.Detail)
                    continue;

                ArtDetailNode node = NodeAt(binding.Primary);

                if (node == null)
                    continue;

                if (binding.Written)
                {
                    node.SetAdditive(ArtMeshPoseMath.ToDetail(_poses[i]));
                    binding.Applied = true;
                    _bindings[i] = binding;
                    continue;
                }

                if (binding.Applied == false)
                    continue;

                node.SetAdditive(ArtDetailPose.Identity);
                binding.Applied = false;
                _bindings[i] = binding;
            }
        }

        public void PushChains()
        {
            for (int i = 0; i < _chainUsed.Length; i++)
                _chainUsed[i] = false;

            for (int i = 0; i < _chainPositions.Length; i++)
                ClearChain(i);

            for (int i = 0; i < _bindings.Length; i++)
            {
                Binding binding = _bindings[i];

                if (binding.Kind != ArtMeshTrackKind.ChainPoint || binding.Written == false)
                    continue;

                if (binding.Primary < 0 || binding.Primary >= _chainPositions.Length)
                    continue;

                Vector3[] positions = _chainPositions[binding.Primary];
                Quaternion[] rotations = _chainRotations[binding.Primary];

                if (binding.Secondary < 0 || binding.Secondary >= positions.Length)
                    continue;

                positions[binding.Secondary] = _poses[i].Position;
                rotations[binding.Secondary] = _poses[i].Rotation;
                _chainUsed[binding.Primary] = true;
            }

            for (int i = 0; i < _connections.Length && i < _chainUsed.Length; i++)
            {
                ArtConnection connection = _connections[i];

                if (connection == null)
                    continue;

                if (_chainUsed[i])
                {
                    connection.SetPointDeltas(_chainPositions[i], _chainRotations[i], _chainPositions[i].Length);
                    _chainApplied[i] = true;
                    continue;
                }

                if (_chainApplied[i] == false)
                    continue;

                connection.ClearPointDeltas();
                _chainApplied[i] = false;
            }
        }

        public void Commit()
        {
            _viewPrevious = _viewNow;
            _viewNow = false;
        }

        private void ApplyWritten(ArtMeshTrackKind kind, bool poseBone)
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                Binding binding = _bindings[i];

                if (binding.Kind != kind || binding.Target == null)
                    continue;

                if (binding.Written)
                {
                    if (poseBone)
                        ArtMeshPoseMath.ApplyPoseBone(binding.Target, binding.Rest, _poses[i]);
                    else
                        ArtMeshPoseMath.ApplyTransform(binding.Target, binding.Rest, _poses[i]);

                    binding.Applied = true;
                    _bindings[i] = binding;
                    continue;
                }

                if (binding.Applied == false)
                    continue;

                ArtMeshPoseMath.ApplyRest(binding.Target, binding.Rest);
                binding.Applied = false;
                _bindings[i] = binding;
            }
        }

        private static Binding PoseBinding(Transform root, Transform pose)
        {
            return new Binding
            {
                Path = ArtMeshPaths.Of(root, pose),
                Kind = ArtMeshTrackKind.PoseBone,
                Target = pose,
                Rest = ArtMeshRest.From(pose)
            };
        }

        private static Binding ViewBinding(Transform root, Transform bone, int boneIndex)
        {
            return new Binding
            {
                Path = ArtMeshPaths.Of(root, bone),
                Kind = ArtMeshTrackKind.ViewBone,
                Target = bone,
                Primary = boneIndex,
                Rest = ArtMeshRest.From(bone)
            };
        }

        private static Binding TransformBinding(Transform root, Transform target)
        {
            return new Binding
            {
                Path = ArtMeshPaths.Of(root, target),
                Kind = ArtMeshTrackKind.Transform,
                Target = target,
                Rest = ArtMeshRest.From(target)
            };
        }

        private static Binding DetailBinding(Transform root, Transform detail, int detailIndex)
        {
            return new Binding
            {
                Path = ArtMeshPaths.Of(root, detail),
                Kind = ArtMeshTrackKind.Detail,
                Target = detail,
                Primary = detailIndex
            };
        }

        private static void AppendParts(Transform root, ArtMeshViewDriver.DetailSlot slot, int detailIndex, ArtDetailNode[] nodes, List<Binding> bindings)
        {
            if (slot.Asset == null || slot.Asset.Parts == null || nodes == null || detailIndex < 0 || detailIndex >= nodes.Length)
                return;

            ArtDetailNode node = nodes[detailIndex];

            if (node == null)
                return;

            for (int i = 0; i < slot.Asset.Parts.Count; i++)
            {
                Transform part = node.PartTransform(i);

                if (part == null)
                    continue;

                bindings.Add(TransformBinding(root, part));
            }
        }

        private void PrepareChains(ArtMeshViewDriver.ChainSlot[] chains)
        {
            int count = chains != null ? chains.Length : 0;
            _chainPositions = new Vector3[count][];
            _chainRotations = new Quaternion[count][];
            _chainApplied = new bool[count];
            _chainUsed = new bool[count];

            for (int i = 0; i < count; i++)
            {
                int points = 0;
                ArtConnectionAsset asset = chains[i].Asset;

                if (asset != null && asset.Points != null)
                    points = asset.Points.Count;

                _chainPositions[i] = new Vector3[points];
                _chainRotations[i] = new Quaternion[points];
                ClearChain(i);
            }
        }

        private static void AppendChainPoints(ArtMeshViewDriver.ChainSlot[] chains, List<Binding> bindings)
        {
            if (chains == null)
                return;

            for (int i = 0; i < chains.Length; i++)
            {
                ArtConnectionAsset asset = chains[i].Asset;

                if (asset == null || asset.Points == null || string.IsNullOrEmpty(chains[i].Name))
                    continue;

                for (int point = 0; point < asset.Points.Count; point++)
                {
                    bindings.Add(new Binding
                    {
                        Path = ArtMeshPaths.Point(chains[i].Name, point),
                        Kind = ArtMeshTrackKind.ChainPoint,
                        Primary = i,
                        Secondary = point
                    });
                }
            }
        }

        private void ClearChain(int index)
        {
            Vector3[] positions = _chainPositions[index];
            Quaternion[] rotations = _chainRotations[index];

            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = Vector3.zero;
                rotations[i] = Quaternion.identity;
            }
        }

        private ArtDetailNode NodeAt(int index)
        {
            if (index < 0 || index >= _details.Length)
                return null;

            return _details[index];
        }

        private struct Binding
        {
            public string Path;
            public ArtMeshTrackKind Kind;
            public Transform Target;
            public ArtMeshRest Rest;
            public int Primary;
            public int Secondary;
            public bool Written;
            public bool Applied;
        }
    }
}
