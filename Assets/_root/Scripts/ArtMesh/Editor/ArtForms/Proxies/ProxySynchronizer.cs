using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Proxies
{
    /// <summary>
    /// Двусторонняя синхронизация прокси ↔ данные вида. Синхронизация абсолютная (смещение = позиция − база).
    ///   • Корень прокси = трансформ вида: Position → offset (Z = глубина), Scale → scale. Поворот сбрасывается.
    ///   • Точки: полное 3D-смещение (Z = глубина точки).
    /// Вершины пишутся в вид сразу, поэтому Undo ассета их откатывает. Решётка копится в LatticeDelta и
    /// становится одним шагом Ctrl+Z на жест — см. LatticeGesture.
    /// </summary>
    public static class ProxySynchronizer
    {
        private const int VECTOR_COMPONENTS = 3;
        private const float MIN_SCALE = 1e-3f;
        private const float TRANSFORM_EPSILON = 1e-10f;
        private const float MOVE_EPSILON = 1e-12f;
        private const float SOFT_RADIUS_EPSILON = 1e-5f;
        private const long SOFT_COST_LIMIT = 3000000L;

        /// <summary>Читает положения прокси и корня и записывает в вид. true, если данные изменились.</summary>
        public static bool Sync(ProxySession session)
        {
            if (session.IsAlive == false)
                return false;

            if (session.Kind == ProxyKind.Shape)
                return SyncShape(session);

            ArtFormsRenderer renderer = session.Renderer;
            ArtFormsAsset asset = session.Asset;
            ArtFormsView view = session.View;
            Vector3[] deltas = session.Deltas;
            int count = session.Points.Length;

            if (session.Kind == ProxyKind.Lattice && session.Cols * session.Rows != count)
                return false;

            if (session.Kind == ProxyKind.Vertices)
            {
                ArtFormsGeometry geometry = asset.Geometry;

                if (geometry == null || geometry.IsValid == false)
                    return false;
            }

            bool dirty = false;
            Transform root = session.Root.transform;

            // 1) корень = трансформ вида
            if (root.localRotation != Quaternion.identity)
                root.localRotation = Quaternion.identity;

            Vector3 scale = root.localScale;

            for (int component = 0; component < VECTOR_COMPONENTS; component++)
            {
                if (Mathf.Abs(scale[component]) < MIN_SCALE)
                    scale[component] = scale[component] < 0f ? -MIN_SCALE : MIN_SCALE;
            }

            if (scale != root.localScale)
                root.localScale = scale;

            bool lattice = session.Kind == ProxyKind.Lattice;
            bool rootChanged = (view.Scale - scale).sqrMagnitude > TRANSFORM_EPSILON || (view.Offset - root.localPosition).sqrMagnitude > TRANSFORM_EPSILON;

            // 2) точки: смещение = локальная позиция − база − уже записанное
            List<int> moved = new List<int>();
            List<Vector3> displacement = new List<Vector3>();
            Vector3[] bases = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                Transform point = session.Points[i];

                if (point == null)
                    return false;               // прокси удалили руками

                bases[i] = ProxyGeometry.Base(session, i);
                Vector3 delta = point.localPosition - bases[i] - deltas[i];

                if (delta.sqrMagnitude > MOVE_EPSILON)
                {
                    moved.Add(i);
                    displacement.Add(delta);
                }
            }

            HashSet<int> touched = new HashSet<int>(moved);

            if (lattice && (rootChanged || moved.Count > 0))
                LatticeGesture.NoteBeforeChange(session);

            if (rootChanged)
            {
                if (lattice == false)
                    Undo.RecordObject(asset, "Edit ArtForms view transform");

                view.Scale = scale;
                view.Offset = root.localPosition;
                dirty = true;
            }

            if (moved.Count > 0)
            {
                if (lattice == false)
                    Undo.RecordObject(asset, "Edit ArtForms view");

                float radius = SoftFalloff.RadiusFor(session);
                bool soft = radius > SOFT_RADIUS_EPSILON && (long)count * moved.Count < SOFT_COST_LIMIT;

                for (int m = 0; m < moved.Count; m++)
                    deltas[moved[m]] += displacement[m];

                if (soft)
                    SoftFalloff.Apply(session, moved, displacement, deltas, touched, radius);

                dirty = true;
            }

            // точки, которых коснулось мягкое влияние, нужно переставить
            foreach (int index in touched)
                session.Points[index].localPosition = bases[index] + deltas[index];

            if (lattice)
                LatticeGesture.Remember(session);

            if (lattice && dirty)
                LatticeGesture.KeepOpen();

            if (dirty)
            {
                asset.MarkDataChanged();
                EditorUtility.SetDirty(asset);
                renderer.Refresh();
            }

            if (lattice && dirty == false)
                LatticeGesture.CommitIfReleased(session);

            return dirty;
        }

        private static bool SyncShape(ProxySession session)
        {
            ArtFormsAsset asset = session.Asset;
            Mesh mesh = asset.Mesh;
            Vector3[] vertices = mesh.vertices;
            bool moved = false;

            for (int i = 0; i < session.Points.Length; i++)
            {
                Transform point = session.Points[i];

                if (point == null)
                    return false;

                Vector3 position = point.localPosition;

                if ((position - vertices[i]).sqrMagnitude <= MOVE_EPSILON)
                    continue;

                vertices[i] = position;
                moved = true;
            }

            if (moved == false)
                return false;

            MeshShape.ApplyPositions(asset, vertices);
            return true;
        }

        /// <summary>Расставляет корень и все точки по данным вида (после Undo, внешних операций, смены параметров вида).</summary>
        public static void Reposition(ProxySession session)
        {
            if (session.IsAlive == false)
                return;

            session.Renderer.Refresh();
            ProxyGeometry.PlaceRoot(session);

            for (int i = 0; i < session.Points.Length; i++)
                ProxyGeometry.Place(session, i);
        }

        /// <summary>Фиксирует изменения данных, сделанные программно (подгонка по контуру и т.п.).</summary>
        public static void Commit(ProxySession session)
        {
            session.Asset.MarkDataChanged();
            EditorUtility.SetDirty(session.Asset);
            Reposition(session);
        }
    }
}
