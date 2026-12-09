using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Authoring.ArtConnections
{
    /// <summary>
    /// Оболочка трубки на болванке. Меш считает ArtConnection.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtConnectionPreview.EXECUTION_ORDER)]
    [AddComponentMenu("ArtConnections/Connection Preview")]
    public sealed class ArtConnectionPreview : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 50;

        [SerializeField] private ArtConnectionAsset _asset;
        [SerializeField] private Transform _character;
        [SerializeField] private Material _material;

        private ArtConnection _connection;
        private bool _driven;

        public ArtConnectionAsset Asset => _asset;

        public Transform Character => _character;

        public Material Material => _material;

        public ArtConnectionChain Chain
        {
            get
            {
                Push();
                _connection.Rebuild();
                return _connection.Chain;
            }
        }

        public bool Driven
        {
            get => _driven;
            set => _driven = value;
        }

        public ArtConnection Connection
        {
            get
            {
                EnsureConnection();
                return _connection;
            }
        }

        public void Rebuild()
        {
            Push();
            _connection.Rebuild();
        }

        public void SetPose(Vector3[] positions, Quaternion[] rotations, int count)
        {
            Connection.SetPose(positions, rotations, count);
        }

        public void ClearPose()
        {
            Connection.ClearPose();
        }

        private void OnEnable()
        {
            Rebuild();
        }

        private void LateUpdate()
        {
            if (_driven)
                return;

            Rebuild();
        }

        private void OnDisable()
        {
            if (_connection != null)
                _connection.Hide();
        }

        private void OnDestroy()
        {
            if (_connection != null)
                _connection.Dispose();

            _connection = null;
        }

        private void Push()
        {
            EnsureConnection();
            Transform space = _character != null ? _character : transform;
            _connection.Configure(_asset, space, _material);
        }

        private void EnsureConnection()
        {
            if (_connection != null)
                return;

            _connection = new ArtConnection(GetInstanceID());
        }
    }
}
