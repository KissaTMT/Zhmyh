using _root.Scripts.ArtMesh.Editor.ArtDetails.Core;
using _root.Scripts.ArtMesh.Editor.ArtDetails.Scene;
using _root.Scripts.ArtMesh.Editor.ArtDetails.Session;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Window
{
    /// <summary>
    /// Состояние редактирования, общее для окна и вкладок: цель, сессия редактирования вида, предпросмотр направления.
    /// Без отрисовки. ArtForms-цель меняется только через её публичный слой ViewSource.
    /// </summary>
    public sealed class ArtDetailEditorContext
    {
        public string Message = "";

        private const float POSITION_EPSILON = 1e-10f;
        private const float ANGLE_EPSILON = 1e-3f;

        private IArtFormsViewSource _sourceBeforePreview;
        private bool _previewApplied;

        public ArtDetail Detail { get; private set; }

        public DetailEditSession Session { get; private set; }

        public bool ManualPreview { get; private set; }

        public float PreviewYaw { get; private set; }

        public float PreviewPitch { get; private set; }

        public ArtFormsRenderer Target => Detail != null ? Detail.Target : null;

        public ArtDetailAsset Asset => Detail != null ? Detail.Asset : null;

        public bool IsEditing => Session != null;

        public int ViewIndex => Session != null ? Session.ViewIndex : -1;

        public int PartIndex { get; private set; } = -1;

        public bool IsEditingPart => PartIndex >= 0;

        public void SetDetail(ArtDetail detail)
        {
            Release();
            Detail = detail;
            Message = "";
        }

        /// <summary>Снимает всё, что редактор навесил (сессию, предпросмотр).</summary>
        public void Release()
        {
            DetailGridProxy.Destroy();
            EndEdit();
            EndPartEdit();
            ManualPreview = false;
            ApplyPreview();
        }

        // ------------------------------------------------------------ предпросмотр направления

        public void SetPreview(bool on, float yaw, float pitch)
        {
            if (IsEditing)
                return;

            ManualPreview = on;
            PreviewYaw = yaw;
            PreviewPitch = pitch;
            ApplyPreview();
        }

        // ------------------------------------------------------------ редактирование вида

        public void BeginEdit(int index)
        {
            EndEdit();
            ManualPreview = false;
            ApplyPreview();
            Session = DetailEditSession.Begin(Detail, index, out string error);

            if (Session == null)
                Message = error;
            else
            {
                Message = "";
                DetailGizmos.AlwaysVisible = true;
            }

            SceneView.RepaintAll();
        }

        public void EndEdit()
        {
            if (Session != null)
                Session.End();

            Session = null;
            DetailGizmos.AlwaysVisible = false;
            SceneView.RepaintAll();
        }

        public void BeginPartEdit(int index)
        {
            EndPartEdit();

            if (Detail == null || Asset == null || Asset.Parts == null)
                return;

            if (index < 0 || index >= Asset.Parts.Count)
                return;

            PartIndex = index;
            Detail.EditedPartIndex = index;
            Detail.Refresh();
        }

        public void EndPartEdit()
        {
            PartIndex = -1;

            if (Detail == null)
                return;

            Detail.EditedPartIndex = -1;
            Detail.Refresh();
        }

        public bool Tick()
        {
            bool changed = TickView();

            if (TickPart())
                changed = true;

            if (DetailGridProxy.Capture())
                changed = true;

            return changed;
        }

        public void OnUndoRedo()
        {
            if (Session != null)
            {
                if (Asset == null || Session.ViewIndex >= Asset.Views.Count)
                    EndEdit();
                else
                    Session.ApplyViewToTransform();
            }

            if (PartIndex < 0 || Detail == null)
                return;

            int index = PartIndex;
            Detail.EditedPartIndex = -1;
            Detail.Refresh();
            Detail.EditedPartIndex = index;
        }

        private void ApplyPreview()
        {
            ArtFormsRenderer target = Target;

            if (target == null)
            {
                _previewApplied = false;
                return;
            }

            if (ManualPreview)
            {
                if (_previewApplied == false)
                {
                    _sourceBeforePreview = target.ViewSource;
                    _previewApplied = true;
                }

                target.ViewSource = new ManualViewSource(PreviewYaw, PreviewPitch);
            }
            else if (_previewApplied)
            {
                target.ViewSource = _sourceBeforePreview;
                _sourceBeforePreview = null;
                _previewApplied = false;
            }

            target.Refresh();

            if (Detail != null)
                Detail.Refresh();

            SceneView.RepaintAll();
        }

        private bool TickView()
        {
            if (Session == null)
                return false;

            if (Detail == null || Asset == null || Session.ViewIndex >= Asset.Views.Count)
            {
                EndEdit();
                return true;
            }

            return Session.Tick();
        }

        private bool TickPart()
        {
            if (PartIndex < 0)
                return false;

            if (Detail == null || Asset == null || Asset.Parts == null || PartIndex >= Asset.Parts.Count)
            {
                EndPartEdit();
                return true;
            }

            Detail.EditedPartIndex = PartIndex;
            Detail.Refresh();
            Transform child = Detail.PartTransform(PartIndex);

            if (child == null)
                return false;

            ArtDetailPart part = Asset.Parts[PartIndex];
            Vector3 scale = ArtDetailUvMirror.WithStoredSign(child.localScale, part.LocalScale);
            bool changed = (child.localPosition - part.LocalPosition).sqrMagnitude > POSITION_EPSILON
                || (scale - part.LocalScale).sqrMagnitude > POSITION_EPSILON
                || Quaternion.Angle(child.localRotation, Quaternion.Euler(part.LocalEuler)) > ANGLE_EPSILON;

            if (changed == false)
                return false;

            Undo.RecordObject(Asset, "Edit detail part");
            part.LocalPosition = child.localPosition;
            part.LocalEuler = child.localEulerAngles;
            part.LocalScale = scale;
            EditorUtility.SetDirty(Asset);
            return true;
        }
    }
}
