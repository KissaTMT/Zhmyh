using System;
using _Project._root.Scripts.ArtMesh.ArtConnections.Runtime;
using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.Legacy
{
    /// <summary>
    /// Legacy-персонаж. Вид — угол между forward персонажа и forward камеры.
    /// Билборд крутит только дочерний визуал.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(VIEW_ORDER)]
    public sealed class ArtBakedCharacter : MonoBehaviour
    {
        private const int VIEW_ORDER = 50;
        private const string BILLBOARD_NAME = "Billboard";
        private const int DEBUG_BILLBOARD_LOG_COUNT = 4;

        [SerializeField, FormerlySerializedAs("viewCamera")] private Camera _viewCamera;
        [SerializeField, FormerlySerializedAs("forms")] private Form[] _forms = new Form[0];
        [SerializeField, FormerlySerializedAs("details")] private Detail[] _details = new Detail[0];
        [SerializeField] private Connection[] _connections = new Connection[0];

        private ArtCharacterAssembler _assembler;

        // #region agent log
        private static int _debugBillboardLogs;
        // #endregion

        public void Setup(Camera camera, Form[] forms, Detail[] details, Connection[] connections)
        {
            _viewCamera = camera;
            _forms = forms != null ? forms : new Form[0];
            _details = details != null ? details : new Detail[0];
            _connections = connections != null ? connections : new Connection[0];

            if (isActiveAndEnabled)
                Rebuild();
        }

        private void OnEnable()
        {
            Rebuild();
        }

        private void LateUpdate()
        {
            Rebuild();
        }

        private void OnDisable()
        {
            if (_assembler == null)
                return;

            _assembler.Dispose();
            _assembler = null;
        }

        private void Rebuild()
        {
            if (gameObject.scene.IsValid() == false)
                return;

            if (_assembler == null)
                _assembler = new ArtCharacterAssembler();

            // #region agent log
            long debugBefore = System.GC.GetAllocatedBytesForCurrentThread();
            // #endregion
            Transform billboard = EnsureBillboard();
            // #region agent log
            long debugBillboardBytes = System.GC.GetAllocatedBytesForCurrentThread() - debugBefore;

            if (debugBillboardBytes > 0 && _debugBillboardLogs < DEBUG_BILLBOARD_LOG_COUNT)
            {
                _debugBillboardLogs++;
                long timestamp = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                string line = "{\"sessionId\":\"996056\",\"hypothesisId\":\"E\",\"location\":\"ArtBakedCharacter.EnsureBillboard\",\"message\":\"billboard lookup allocated\",\"data\":{\"bytes\":"
                    + debugBillboardBytes + "},\"timestamp\":" + timestamp + "}\n";
                System.IO.File.AppendAllText(
                    @"c:\Users\ethan\Documents\UnityProjects\Zhmyh\.cursor\debug-996056.log",
                    line);
            }

            // #endregion
            _assembler.Rebuild(transform, billboard, _viewCamera, _forms, _details, _connections);
        }

        private Transform EnsureBillboard()
        {
            Transform billboard = transform.Find(BILLBOARD_NAME);

            if (billboard == null)
            {
                GameObject child = new GameObject(BILLBOARD_NAME);
                child.transform.SetParent(transform, false);
                billboard = child.transform;
            }

            BillboardingMono billboarding = billboard.GetComponent<BillboardingMono>();

            if (billboarding == null)
                billboarding = billboard.gameObject.AddComponent<BillboardingMono>();

            billboarding.Root = billboard;

            if (_viewCamera != null)
                billboarding.RefTransform = _viewCamera.transform;

            return billboard;
        }

        [Serializable]
        public sealed class Form
        {
            [FormerlySerializedAs("asset")] public ArtFormsAsset Asset;
            [FormerlySerializedAs("material")] public Material Material;
            [HideInInspector, FormerlySerializedAs("position")] public Vector3 Position;
            [HideInInspector, FormerlySerializedAs("rotation")] public Quaternion Rotation = Quaternion.identity;
            [HideInInspector, FormerlySerializedAs("scale")] public Vector3 Scale = Vector3.one;
            public Transform Bone;
        }

        [Serializable]
        public sealed class Detail
        {
            [FormerlySerializedAs("asset")] public ArtDetailAsset Asset;
            [FormerlySerializedAs("form")] public int Form = -1;
            [FormerlySerializedAs("binding")] public ArtDetailBinding Binding = new ArtDetailBinding();
            [FormerlySerializedAs("mask")] public ArtDetailMaskSettings Mask = new ArtDetailMaskSettings();
            public Transform Root;
            public Transform[] Parts = new Transform[0];
        }

        [Serializable]
        public sealed class Connection
        {
            public ArtConnectionAsset Asset;
            public Material Material;
            public Transform Root;
            public Transform[] Points = new Transform[0];
        }
    }
}
