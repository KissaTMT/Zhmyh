using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEngine;
using UnityEngine.Serialization;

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
        [SerializeField, FormerlySerializedAs("_character")] private Transform _space;
        [SerializeField] private Material _material;

        private ArtConnection _connection;
        private bool _driven;

        public ArtConnectionAsset Asset => _asset;

        public Transform Space => _space;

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

        public void SetPointDeltas(Vector3[] positions, Quaternion[] rotations, int count)
        {
            Connection.SetPointDeltas(positions, rotations, count);
        }

        public void ClearPointDeltas()
        {
            Connection.ClearPointDeltas();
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
            Transform space = _space != null ? _space : transform;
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
