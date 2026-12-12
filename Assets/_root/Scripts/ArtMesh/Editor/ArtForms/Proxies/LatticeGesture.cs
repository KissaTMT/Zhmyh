using System;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Proxies
{
    /// <summary>
    /// Один жест перетаскивания решётки — один шаг Ctrl+Z.
    /// Смещения лежат в <see cref="ArtFormsView.LatticeDelta"/>: это поле ассета, поэтому Undo его восстанавливает.
    /// Снимок пишется в момент отпускания мыши, а не каждый кадр: иначе шаг отмены был бы одним пикселем.
    /// </summary>
    public static class LatticeGesture
    {
        private const string UNDO_NAME = "Edit ArtForms lattice";
        private const float TRANSFORM_EPSILON = 1e-10f;
        private const float MOVE_EPSILON = 1e-12f;

        private const int POINTER_IDLE_FRAMES = 20;

        private static bool _open;
        private static bool _tracked;
        private static bool _pointerDown;
        private static int _pointerIdleFrames;
        private static ProxySession _session;
        private static Vector3[] _before;
        private static Vector3[] _latest;
        private static Vector3 _offsetBefore;
        private static Vector3 _scaleBefore;
        private static Vector3 _offsetLatest;
        private static Vector3 _scaleLatest;

        public static bool IsTracked => _tracked;

        /// <summary>Новая сессия прокси: незавершённый жест прошлой сессии больше не коммитится.</summary>
        public static void ResetTracking()
        {
            Abort();
            _tracked = false;
            _pointerDown = false;
        }

        /// <summary>Запоминает решётку и трансформ вида до первой правки жеста.</summary>
        public static void NoteBeforeChange(ProxySession session)
        {
            if (_open && _session == session)
                return;

            ArtFormsView view = session.View;

            if (view == null || view.LatticeDelta == null)
                return;

            _open = true;
            _session = session;
            _before = (Vector3[])view.LatticeDelta.Clone();
            _offsetBefore = view.Offset;
            _scaleBefore = view.Scale;
            Remember(view);
        }

        /// <summary>Текущее состояние живого жеста, чтобы отличить его от уже применённого Undo.</summary>
        public static void Remember(ProxySession session)
        {
            if (_open == false || _session != session)
                return;

            ArtFormsView view = session.View;

            if (view == null || view.LatticeDelta == null)
                return;

            Remember(view);
        }

        /// <summary>В этом кадре решётка изменилась — пауза для автокоммита начинается заново.</summary>
        public static void KeepOpen()
        {
            _pointerIdleFrames = 0;
        }

        /// <summary>Левая кнопка в Scene View ещё зажата: жест не закрываем, даже если кадр без смещения.</summary>
        public static void NotifyPointer(bool down)
        {
            _pointerDown = down;

            if (down)
                _pointerIdleFrames = 0;
        }

        /// <summary>Пишет жест, когда манипулятор отпущен и за этот кадр точки не двигались.</summary>
        public static void CommitIfReleased(ProxySession session)
        {
            if (_open == false || _session != session)
                return;

            if (EditorGUIUtility.hotControl != 0)
                return;

            if (_pointerDown)
            {
                _pointerIdleFrames++;

                if (_pointerIdleFrames < POINTER_IDLE_FRAMES)
                    return;
            }

            _pointerIdleFrames = 0;
            CommitOpen(session);
        }

        /// <summary>Пишет жест сразу, даже если кнопка мыши ещё зажата (закрытие прокси).</summary>
        public static void CommitOpen(ProxySession session)
        {
            if (_open == false || _session != session)
                return;

            ClearTransformHistory(session);

            ArtFormsView view = session.View;
            ArtFormsAsset asset = session.Asset;

            if (view == null || asset == null || view.LatticeDelta == null || _before == null || _before.Length != view.LatticeDelta.Length)
            {
                Abort();
                return;
            }

            bool rootChanged = RootMoved(view.Offset, _offsetBefore) || RootMoved(view.Scale, _scaleBefore);
            bool latticeChanged = Same(_before, view.LatticeDelta) == false;

            if (rootChanged == false && latticeChanged == false)
            {
                Abort();
                return;
            }

            Vector3 offsetAfter = view.Offset;
            Vector3 scaleAfter = view.Scale;
            Vector3[] after = (Vector3[])view.LatticeDelta.Clone();
            view.Offset = _offsetBefore;
            view.Scale = _scaleBefore;
            Array.Copy(_before, view.LatticeDelta, _before.Length);
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UNDO_NAME);
            Undo.RecordObject(asset, UNDO_NAME);
            view.Offset = offsetAfter;
            view.Scale = scaleAfter;
            Array.Copy(after, view.LatticeDelta, after.Length);
            Undo.FlushUndoRecordObjects();
            asset.MarkDataChanged();
            EditorUtility.SetDirty(asset);
            _tracked = true;
            Abort();
        }

        /// <summary>
        /// После Ctrl+Z / Ctrl+Y. false — массив решётки больше не совпадает с прокси, сессию надо закрыть без запекания.
        /// </summary>
        public static bool TryRestore(ProxySession session)
        {
            if (session == null || session.Kind != ProxyKind.Lattice)
                return false;

            ArtFormsView view = session.View;
            bool undoReplacedLattice = _open && _session == session && SameLive(view) == false;

            if (undoReplacedLattice)
                Abort();

            ClearTransformHistory(session);

            if (view == null || view.LatticeDelta == null || session.Points == null || view.LatticeDelta.Length != session.Points.Length)
                return false;

            session.Lattice = view.LatticeDelta;

            if (session.Renderer != null)
                session.Renderer.LatticePreview = session.Lattice;

            if (_open && _session == session)
                Remember(view);

            return true;
        }

        public static void ClearTransformHistory(ProxySession session)
        {
            if (session == null)
                return;

            if (session.Root != null)
                Undo.ClearUndo(session.Root.transform);

            Transform[] points = session.Points;

            if (points == null)
                return;

            for (int i = 0; i < points.Length; i++)
            {
                Transform point = points[i];

                if (point != null)
                    Undo.ClearUndo(point);
            }
        }

        private static void Abort()
        {
            _open = false;
            _session = null;
            _before = null;
            _latest = null;
            _pointerIdleFrames = 0;
        }

        private static void Remember(ArtFormsView view)
        {
            Vector3[] live = view.LatticeDelta;

            if (_latest == null || _latest.Length != live.Length)
                _latest = new Vector3[live.Length];

            Array.Copy(live, _latest, live.Length);
            _offsetLatest = view.Offset;
            _scaleLatest = view.Scale;
        }

        private static bool SameLive(ArtFormsView view)
        {
            if (view == null || _latest == null)
                return false;

            if (RootMoved(view.Offset, _offsetLatest) || RootMoved(view.Scale, _scaleLatest))
                return false;

            return Same(_latest, view.LatticeDelta);
        }

        private static bool Same(Vector3[] before, Vector3[] after)
        {
            if (before == null || after == null || before.Length != after.Length)
                return false;

            for (int i = 0; i < before.Length; i++)
            {
                if ((before[i] - after[i]).sqrMagnitude > MOVE_EPSILON)
                    return false;
            }

            return true;
        }

        private static bool RootMoved(Vector3 left, Vector3 right)
        {
            return (left - right).sqrMagnitude > TRANSFORM_EPSILON;
        }
    }
}
