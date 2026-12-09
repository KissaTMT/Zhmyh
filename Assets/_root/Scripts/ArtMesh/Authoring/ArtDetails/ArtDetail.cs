using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Authoring.ArtDetails
{
    /// <summary>
    /// Оболочка детали на болванке. Позу и маску считает ArtDetailNode.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtDetail.EXECUTION_ORDER)]
    public sealed class ArtDetail : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 20;

        [SerializeField]
        [FormerlySerializedAs("target")]
        private ArtFormsRenderer _target;

        [SerializeField]
        [FormerlySerializedAs("asset")]
        private ArtDetailAsset _asset;

        [SerializeField]
        [FormerlySerializedAs("binding")]
        private ArtDetailBinding _binding;

        [SerializeField]
        [FormerlySerializedAs("mask")]
        private ArtDetailMaskSettings _mask;

        private ArtDetailNode _node;

        public ArtFormsRenderer Target
        {
            get => _target;
            set
            {
                _target = value;
                Push();
                _node.Refresh();
            }
        }

        public ArtDetailAsset Asset
        {
            get => _asset;
            set
            {
                _asset = value;
                Push();
                _node.Refresh();
            }
        }

        public ArtDetailBinding Binding
        {
            get
            {
                EnsureNode();
                return _binding;
            }
        }

        public ArtDetailMaskSettings Mask
        {
            get
            {
                EnsureNode();
                return _mask;
            }
        }

        public IArtDetailPoseSource PoseSource
        {
            get => Node.PoseSource;
            set => Node.PoseSource = value;
        }

        public bool Driving
        {
            get => Node.Driving;
            set => Node.Driving = value;
        }

        public int EditedPartIndex
        {
            get => Node.EditedPartIndex;
            set => Node.EditedPartIndex = value;
        }

        public bool HasAnchor => Node.HasAnchor;

        public Vector3 Anchor => Node.Anchor;

        public bool IsChildOfTarget => _target != null && transform.parent == _target.transform;

        public ArtDetailNode Node
        {
            get
            {
                EnsureNode();
                return _node;
            }
        }

        public void RefreshRenderers()
        {
            Node.RefreshRenderers();
        }

        public void Refresh()
        {
            Push();
            _node.Refresh();
        }

        public void ApplyPose(ArtDetailPose pose)
        {
            Node.ApplyPose(pose);
        }

        public ArtDetailPose ReadPose()
        {
            return Node.ReadPose();
        }

        public Transform PartTransform(int index)
        {
            return Node.PartTransform(index);
        }

        private void OnEnable()
        {
            Push();
            _node.Refresh();
        }

        private void LateUpdate()
        {
            if (_target != null && _target.Form.Driven)
                return;

            Push();
            _node.Follow();
        }

        private void OnDisable()
        {
            if (_node != null)
                _node.Dispose();

            _node = null;
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled == false)
                return;

            EnsureNode();
            _node.DeferPartRebuild(true);
            Push();
            _node.Refresh();
            _node.DeferPartRebuild(false);
        }

        private void Push()
        {
            EnsureNode();

            if (_binding == null)
                _binding = new ArtDetailBinding();

            if (_mask == null)
                _mask = new ArtDetailMaskSettings();

            ArtForm form = _target != null ? _target.Form : null;
            _node.Configure(form, _asset, _binding, _mask);
        }

        private void EnsureNode()
        {
            if (_node != null)
                return;

            _node = new ArtDetailNode(transform);
        }
    }
}
