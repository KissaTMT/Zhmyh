using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Session
{
    /// <summary>
    /// Живое редактирование вида детали обычными инструментами Unity. На время сессии:
    ///   • цель показывает направление вида (источник вида ArtForms подменяется через публичный слой ViewSource);
    ///   • деталь перестаёт управляться компонентом (Driving = false), её двигает пользователь;
    ///   • каждый тик поза детали записывается в вид (абсолютная синхронизация: Undo и любые инструменты работают сами).
    /// </summary>
    public sealed class DetailEditSession
    {
        private const float POSITION_EPSILON = 1e-10f;
        private const float ANGLE_EPSILON = 1e-3f;

        private readonly ArtFormsRenderer _target;
        private readonly IArtFormsViewSource _previousSource;

        private DetailEditSession(ArtDetail detail, int viewIndex)
        {
            Detail = detail;
            ViewIndex = viewIndex;
            _target = detail.Target;
            _previousSource = _target.ViewSource;
        }

        public ArtDetail Detail { get; }

        public int ViewIndex { get; }

        private ArtDetailView View => Detail.Asset.Views[ViewIndex];

        public static DetailEditSession Begin(ArtDetail detail, int index, out string error)
        {
            error = null;

            if (detail == null || detail.Target == null)
            {
                error = "The detail has no target (ArtFormsRenderer).";
                return null;
            }

            ArtDetailAsset asset = detail.Asset;

            if (asset == null || index < 0 || index >= asset.Views.Count)
            {
                error = "No view is selected.";
                return null;
            }

            if (detail.Binding.IsBound == false)
            {
                error = "Bind the detail to the mesh first (Setup tab).";
                return null;
            }

            DetailEditSession session = new DetailEditSession(detail, index);
            ArtDetailView view = session.View;
            session._target.ViewSource = new ManualViewSource(view.Yaw, view.Pitch);
            session._target.Refresh();
            detail.Driving = false;
            detail.Refresh();

            if (detail.HasAnchor == false)
            {
                session.End();
                error = "The binding is invalid (was the mesh rebaked?). Click Rebind.";
                return null;
            }

            session.ApplyViewToTransform();
            return session;
        }

        /// <summary>Переносит данные вида в Transform детали (старт сессии, после Undo/Redo).</summary>
        public void ApplyViewToTransform()
        {
            _target.Refresh();
            Detail.Refresh();

            if (Detail.HasAnchor && ViewIndex < Detail.Asset.Views.Count)
                Detail.ApplyPose(View.ToPose());
        }

        /// <summary>Читает Transform детали и записывает в вид. true, если вид изменился.</summary>
        public bool Tick()
        {
            if (Detail == null || Detail.Asset == null || ViewIndex >= Detail.Asset.Views.Count)
                return false;

            _target.Refresh();
            Detail.Refresh(); // свежая точка привязки; поза не пишется, пока Driving = false

            if (Detail.HasAnchor == false)
                return false;

            ArtDetailPose pose = Detail.ReadPose();
            ArtDetailView view = View;
            bool changed = (pose.Position - view.Position).sqrMagnitude > POSITION_EPSILON
                || (pose.Scale - view.Scale).sqrMagnitude > POSITION_EPSILON
                || Quaternion.Angle(pose.Rotation, Quaternion.Euler(view.Euler)) > ANGLE_EPSILON;

            if (changed == false)
                return false;

            Undo.RecordObject(Detail.Asset, "Edit detail view");
            view.Set(pose.Position, Detail.transform.localEulerAngles, pose.Scale);
            EditorUtility.SetDirty(Detail.Asset);
            return true;
        }

        public void End()
        {
            if (Detail != null)
            {
                Detail.Driving = true;
                _target.ViewSource = _previousSource;
                _target.Refresh();
                Detail.Refresh();
            }
        }
    }
}
