using UnityEditor;
using UnityEngine;

using ArtContour = _root.Scripts.ArtMesh.Editor.ArtForms.Contour.Contour;
using _root.Scripts.ArtMesh.Editor.ArtForms.Contour;
using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Editor.ArtForms.Proxies;
using _root.Scripts.ArtMesh.Editor.ArtForms.Scene;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>
    /// Состояние редактирования, общее для окна и вкладок: цель, данные авторинга, редактируемый вид, источник вида,
    /// сессия прокси, прокрутка кольца, настройки. Без отрисовки: окно и вкладки только читают и вызывают его методы.
    /// Рантайм-компонентом управляет только через публичный слой ViewSource (IArtFormsViewSource).
    /// </summary>
    public sealed class ArtFormsEditorContext
    {
        public readonly ProxyOptions ProxyOptions = new ProxyOptions();
        public readonly ContourFitOptions ContourOptions = new ContourFitOptions();
        public readonly ContourProvider Contours = new ContourProvider();
        public string Message = "";

        private const float OFFSET_EPSILON = 1e-10f;

        private ArtFormsAuthoring _authoring;

        public ArtFormsRenderer Target { get; private set; }
        public ProxySession Session { get; private set; }
        public int ViewIndex { get; private set; } = -1;
        public RimSpinSession Spin { get; internal set; }
        public float SpinValue { get; internal set; }

        // предпросмотр направления без камеры
        public bool ManualPreview { get; private set; }
        public float ManualYaw { get; private set; }
        public float ManualPitch { get; private set; }

        public ArtFormsAsset Asset => Target != null ? Target.Asset : null;
        public bool IsEditing => Asset != null && ViewIndex >= 0 && ViewIndex < Asset.Views.Count;
        public ArtFormsView EditedView => IsEditing ? Asset.Views[ViewIndex] : null;
        public bool HasVertexSession => Session != null && Session.IsAlive && Session.Kind == ProxyKind.Vertices;

        /// <summary>Данные авторинга текущего ассета (спрайты, параметры построения). create = создать файл, если его нет.</summary>
        public ArtFormsAuthoring Authoring(bool create)
        {
            ArtFormsAsset asset = Asset;

            if (asset == null)
                return null;

            if (_authoring != null && _authoring.Target == asset)
                return _authoring;

            _authoring = create ? ArtFormsAuthoringRepository.GetOrCreate(asset) : ArtFormsAuthoringRepository.Find(asset);
            return _authoring;
        }

        public void SetTarget(ArtFormsRenderer renderer)
        {
            if (Target != renderer)
                MirrorAxisProxy.Destroy(Target);

            Release();
            Target = renderer;
            _authoring = null;
            Message = "";
            Contours.Invalidate();

            if (renderer != null)
                ProxyFactory.CleanupOrphans(renderer);
        }

        /// <summary>Снимает всё, что редактор навесил на цель (прокси, источник вида, каркас).</summary>
        public void Release()
        {
            EndEdit();
            ManualPreview = false;
            ApplyViewSource();
        }

        public void SetManualPreview(bool on, float yaw, float pitch)
        {
            ManualPreview = on;
            ManualYaw = yaw;
            ManualPitch = pitch;
            ApplyViewSource();
        }

        // ------------------------------------------------------------ редактирование вида

        /// <summary>Показывает ровно один вид (превью) и включает каркас.</summary>
        public void BeginEdit(int index)
        {
            if (Target == null || Asset == null || index < 0 || index >= Asset.Views.Count)
                return;

            DestroyProxies();
            ViewIndex = index;
            ApplyViewSource();
            WireframeGizmo.Enabled = true;
            ShowUnbakedLattice();
        }

        public void EndEdit()
        {
            DestroyProxies();
            ViewIndex = -1;
            ApplyViewSource();
            WireframeGizmo.Enabled = false;
            ClearLatticePreview();
        }

        public void CreateProxies(ProxyKind kind)
        {
            if (IsEditing == false)
                return;

            DestroyProxies();
            Session = ProxyFactory.Create(Target, ViewIndex, kind, ProxyOptions, out string error);

            if (Session == null)
            {
                Message = error;
                return;
            }

            Message = "";
            Selection.activeGameObject = Session.Root;
            SceneViewAligner.AlignToFront(Target.transform);
            SceneView.RepaintAll();
        }

        public void CreateShapeProxies()
        {
            DestroyProxies();
            Session = ProxyFactory.CreateShape(Target, ProxyOptions, out string error);

            if (Session == null)
            {
                Message = error;
                return;
            }

            Message = "";
            Selection.activeGameObject = Session.Root;
            SceneViewAligner.AlignToFront(Target.transform);
            SceneView.RepaintAll();
        }

        public void RefreshShapeProxies()
        {
            if (Session == null || Session.Kind != ProxyKind.Shape)
                return;

            CreateShapeProxies();
        }

        public void DestroyProxies()
        {
            KeepLattice();
            Spin = null;                      // прокрутка без сессии прокси не имеет смысла; данные остаются как есть
            ProxyFactory.Destroy(Session);
            Session = null;

            if (IsEditing)
                ShowUnbakedLattice();
            else
                ClearLatticePreview();
        }

        /// <summary>Расставляет прокси по данным вида (после изменения параметров вида или Undo).</summary>
        public void RepositionProxies()
        {
            if (Session != null)
                ProxySynchronizer.Reposition(Session);
        }

        /// <summary>После Undo/Redo список видов мог поменять объекты: перепривязываем источник вида и прокси.</summary>
        public void OnUndoRedo()
        {
            if (Target == null)
                return;

            if (IsEditing == false)
            {
                if (ViewIndex >= 0)
                    EndEdit();

                ClearLatticePreview();
                return;
            }

            if (Session != null && Session.Kind == ProxyKind.Lattice && LatticeGesture.TryRestore(Session) == false)
                DiscardLatticeProxies();

            ApplyViewSource();

            if (Session != null)
                ProxySynchronizer.Reposition(Session);
            else
                ShowUnbakedLattice();
        }

        /// <summary>Вызывается каждый кадр: читает прокси и пишет в данные. true, если данные изменились.</summary>
        public bool Tick()
        {
            if (Session == null)
                return false;

            if (Session.IsAlive == false)
            {
                DestroyProxies();
                return true;
            }

            return ProxySynchronizer.Sync(Session);
        }

        // ------------------------------------------------------------ контур

        /// <summary>Контур для отрисовки в Scene View (из кэша). Виден при редактировании вида в любом режиме.</summary>
        public ArtContour OverlayContour()
        {
            if (IsEditing == false || ContourOptions.ShowContour == false)
                return null;

            ArtFormsAuthoring authoring = Authoring(false);

            if (authoring == null || authoring.ContourSprite == null)
                return null;

            return Contours.Get(authoring.ContourSprite, ContourOptions.MirrorContour, authoring.Build.AlphaThreshold, false, out _);
        }

        // ------------------------------------------------------------ блокировки

        /// <summary>Блокирует (или разблокирует) выбранные вершины внешнего кольца. Остальные выбранные игнорируются.</summary>
        public string LockSelected(bool lockIt)
        {
            return ArtFormsLockService.Lock(this, lockIt);
        }

        public string ClearLocks()
        {
            return ArtFormsLockService.Clear(this);
        }

        // ------------------------------------------------------------ прокрутка кольца по контуру

        public string BeginSpin()
        {
            return ArtFormsSpinService.Begin(this);
        }

        public void ApplySpin(float value)
        {
            ArtFormsSpinService.Apply(this, value);
        }

        /// <summary>keep = true оставляет результат, false возвращает правки к моменту начала прокрутки.</summary>
        public void EndSpin(bool keep)
        {
            ArtFormsSpinService.End(this, keep);
        }

        // ------------------------------------------------------------ источник вида

        /// <summary>Единственное место, где редактор влияет на то, что показывает компонент.</summary>
        private void ApplyViewSource()
        {
            if (Target == null)
                return;

            if (IsEditing)
                Target.ViewSource = new FixedViewSource(EditedView);
            else if (ManualPreview)
                Target.ViewSource = new ManualViewSource(ManualYaw, ManualPitch);
            else
                Target.ViewSource = null;

            Target.Refresh();
            SceneView.RepaintAll();
        }

        private void DiscardLatticeProxies()
        {
            Spin = null;
            LatticeGesture.ResetTracking();

            if (Session != null && Session.Renderer != null)
                Session.Renderer.LatticePreview = null;

            ProxyFactory.Destroy(Session);
            Session = null;
        }

        private void ShowUnbakedLattice()
        {
            if (Target == null)
                return;

            ArtFormsAsset asset = Asset;
            ArtFormsView view = EditedView;
            Vector3[] lattice = view != null ? view.LatticeDelta : null;

            if (asset != null && lattice != null && lattice.Length == asset.LatticeCount)
                Target.LatticePreview = lattice;
            else
                Target.LatticePreview = null;

            Target.Refresh();
            SceneView.RepaintAll();
        }

        private void ClearLatticePreview()
        {
            if (Target == null || Target.LatticePreview == null)
                return;

            Target.LatticePreview = null;
            Target.Refresh();
            SceneView.RepaintAll();
        }

        /// <summary>Оставляет решётку на виде. В вершины не запекает: её читает только редактор.</summary>
        private void KeepLattice()
        {
            if (Session == null || Session.Kind != ProxyKind.Lattice)
                return;

            LatticeGesture.CommitOpen(Session);

            ArtFormsView view = Session.View;
            ArtFormsAsset asset = Session.Asset;

            if (view == null || asset == null)
                return;

            Vector3[] lattice = view.LatticeDelta;
            bool trackedLattice = lattice != null && lattice.Length == asset.LatticeCount;

            if (trackedLattice == false)
                return;

            if (HasOffset(lattice))
            {
                asset.MarkDataChanged();
                EditorUtility.SetDirty(asset);
                return;
            }

            if (LatticeGesture.IsTracked)
            {
                Undo.RecordObject(asset, "Edit ArtForms lattice");
                view.LatticeDelta = null;
                asset.MarkDataChanged();
                EditorUtility.SetDirty(asset);
                return;
            }

            view.LatticeDelta = null;
        }

        private static bool HasOffset(Vector3[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i].sqrMagnitude > OFFSET_EPSILON)
                    return true;
            }

            return false;
        }
    }
}
