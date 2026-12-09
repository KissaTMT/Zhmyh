using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Authoring.ArtForms
{
    /// <summary>
    /// Оболочка формы на болванке. Ссылки лежат здесь, вид считает ArtForm.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtFormsRenderer.EXECUTION_ORDER)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ArtFormsRenderer : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 0;

        [FormerlySerializedAs("asset")] [SerializeField] private ArtFormsAsset _asset;
        [FormerlySerializedAs("material")] [SerializeField] private Material _material;

        [Header("View direction (default source)")]
        [FormerlySerializedAs("viewCamera")] [SerializeField] private Camera _viewCamera;
        [FormerlySerializedAs("viewSpace")] [SerializeField] private Transform _viewSpace;

        private ArtForm _form;

        public ArtForm Form
        {
            get
            {
                EnsureForm();
                return _form;
            }
        }

        public ArtFormsAsset Asset
        {
            get => _asset;
            set
            {
                _asset = value;
                Push();
                _form.Rebind();
                _form.Refresh();
            }
        }

        public Material Material => _material;

        public ArtFormsState State => Form.State;

        public Transform ViewSpace => _viewSpace;

        public float Yaw => Form.Yaw;

        public float Pitch => Form.Pitch;

        public int StateGeneration => Form.StateGeneration;

        public IArtFormsViewSource ViewSource
        {
            get => Form.ViewSource;
            set => Form.ViewSource = value;
        }

        public Vector3[] LatticePreview { get; set; }

        public void Rebind()
        {
            Push();
            _form.Rebind();
        }

        public void Refresh()
        {
            Push();
            _form.Refresh();
        }

        public Vector3 EditorLatticeOffset(int index)
        {
            if (_form == null)
                return Vector3.zero;

            return _form.EditorLatticeOffset(index);
        }

        private void OnEnable()
        {
            Push();
            _form.Rebind();
            _form.Refresh();
        }

        private void OnDisable()
        {
            if (_form != null)
                _form.Dispose();

            _form = null;
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled == false)
                return;

            Push();
            _form.Rebind();
            _form.Refresh();
        }

        private void LateUpdate()
        {
            if (_form != null && _form.Driven && _form.ViewSource == null)
                return;

            Refresh();
        }

        private void Push()
        {
            EnsureForm();
            _form.Configure(_asset, _material, _viewCamera, _viewSpace);
        }

        private void EnsureForm()
        {
            if (_form != null)
                return;

            _form = new ArtForm(transform, GetComponent<MeshFilter>(), GetComponent<MeshRenderer>());
        }
    }
}
