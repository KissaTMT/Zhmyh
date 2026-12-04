using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>
    /// Подгонка вершин по контуру (правки вершин вида). Контур сравнивается с формой после трансформа вида;
    /// глубина Z вершин не меняется. Возвращает сообщение для пользователя.
    /// </summary>
    public static class ContourFitService
    {
        /// <summary>Каждую выбранную вершину переносит в ближайшую точку контура.</summary>
        public static string SnapSelected(ProxySession session, Contour contour)
        {
            if (Check(session, out string error) == false)
                return error;

            List<int> selected = ProxySelectionTools.SelectedIndices(session);

            if (selected.Count == 0)
                return "Select proxy vertices.";

            ArtFormsAsset asset = session.Asset;
            ArtFormsGeometry geometry = asset.Geometry;
            ArtFormsView view = session.View;
            Vector2[] current = new Vector2[selected.Count];

            for (int index = 0; index < selected.Count; index++)
                current[index] = ViewTransform.VertexDisplay(asset, geometry, view, selected[index]);

            Undo.RecordObject(asset, "Snap vertices to contour");
            EnsureDeltas(view, geometry.VertexCount);

            for (int index = 0; index < selected.Count; index++)
            {
                contour.Project(current[index], out Vector2 projected, out _);
                view.VertexDelta[selected[index]] += ViewTransform.ToShapeDelta(view, projected - current[index]);
            }

            ProxySynchronizer.Commit(session);
            string countText = selected.Count.ToString();
            return "Snapped to the contour: " + countText + ".";
        }

        /// <summary>
        /// Выбранные вершины внешнего кольца закрепляются и притягиваются к контуру, остальные равномерно
        /// расставляются по свободному контуру. Если выбрано всё кольцо, якорем остаётся ближайшая к контуру
        /// вершина, а остальные идут по контуру по порядку. Внутренние кольца идут следом.
        /// </summary>
        public static string FitRim(ProxySession session, Contour contour, ContourFitOptions options)
        {
            if (Check(session, out string error) == false)
                return error;

            int rings = ProxySelectionTools.Rings(session);

            if (rings == 0)
                return "The mesh topology is not radial.";

            ArtFormsAsset asset = session.Asset;
            ArtFormsGeometry geometry = asset.Geometry;
            ArtFormsView view = session.View;
            int rayCount = ProxySelectionTools.Rays(session);
            int first = 1 + (rings - 1) * rayCount;

            HashSet<int> selected = new HashSet<int>(ProxySelectionTools.SelectedIndices(session));
            bool[] pinned = new bool[rayCount];
            int pinnedCount = 0;

            for (int k = 0; k < rayCount; k++)
            {
                if (selected.Contains(first + k))
                {
                    pinned[k] = true;
                    pinnedCount++;
                }
            }

            if (pinnedCount == 0)
                return "Select at least one outer-ring vertex.";

            Vector2[] rim = new Vector2[rayCount];

            for (int k = 0; k < rayCount; k++)
                rim[k] = ViewTransform.VertexDisplay(asset, geometry, view, first + k);

            if (options.Redistribute && pinnedCount == rayCount && rayCount > 1)
            {
                KeepSingleAnchor(pinned, rim, contour);
                pinnedCount = 1;
            }

            Vector2[] fitted = RimFitter.Fit(rim, pinned, contour, options.SnapPinned, options.Redistribute);

            Undo.RecordObject(asset, "Fit rim to contour");
            EnsureDeltas(view, geometry.VertexCount);

            for (int k = 0; k < rayCount; k++)
            {
                Vector3 delta = ViewTransform.ToShapeDelta(view, fitted[k] - rim[k]);
                view.VertexDelta[first + k] += delta;

                if (options.PropagateInterior == false)
                    continue;

                for (int ring = 1; ring < rings; ring++)
                    view.VertexDelta[1 + (ring - 1) * rayCount + k] += delta * Mathf.Pow((float)ring / rings, asset.Topology.RingBias);
            }

            ProxySynchronizer.Commit(session);
            int placed = options.Redistribute ? rayCount - pinnedCount : 0;
            string pinnedText = pinnedCount.ToString();
            string placedText = placed.ToString();
            return "Pinned vertices: " + pinnedText + ", others placed: " + placedText + ".";
        }

        /// <summary>Выделяет вершины внешнего кольца, которые не лежат на контуре (кандидаты на «лишние»).</summary>
        public static string SelectOffContour(ProxySession session, Contour contour, float tolerance)
        {
            if (Check(session, out string error) == false)
                return error;

            int rings = ProxySelectionTools.Rings(session);

            if (rings == 0)
                return "The mesh topology is not radial.";

            ArtFormsAsset asset = session.Asset;
            ArtFormsGeometry geometry = asset.Geometry;
            ArtFormsView view = session.View;
            int rayCount = ProxySelectionTools.Rays(session);
            int first = 1 + (rings - 1) * rayCount;
            List<int> off = new List<int>();

            for (int k = 0; k < rayCount; k++)
            {
                Vector2 point = ViewTransform.VertexDisplay(asset, geometry, view, first + k);
                contour.Project(point, out _, out float distance);

                if (distance > tolerance)
                    off.Add(first + k);
            }

            ProxySelectionTools.Select(session, off);
            string offText = off.Count.ToString();
            string rayText = rayCount.ToString();
            return "Off the contour: " + offText + " of " + rayText + ".";
        }

        private static bool Check(ProxySession session, out string error)
        {
            error = null;

            if (session == null || session.IsAlive == false || session.Kind != ProxyKind.Vertices)
            {
                error = "Vertex proxies are required.";
                return false;
            }

            ArtFormsGeometry geometry = session.Asset.Geometry;

            if (geometry == null || geometry.IsValid == false)
            {
                error = "The mesh has no ArtForms data. Build again.";
                return false;
            }

            return true;
        }

        /// <summary>Всё кольцо выбрано: ближайшая к контуру вершина остаётся якорем, остальные идут по контуру по порядку.</summary>
        private static void KeepSingleAnchor(bool[] pinned, Vector2[] rim, Contour contour)
        {
            int anchor = 0;
            float best = float.MaxValue;

            for (int k = 0; k < rim.Length; k++)
            {
                contour.Project(rim[k], out _, out float distance);

                if (distance < best)
                {
                    best = distance;
                    anchor = k;
                }
            }

            for (int k = 0; k < rim.Length; k++)
                pinned[k] = k == anchor;
        }

        private static void EnsureDeltas(ArtFormsView view, int count)
        {
            if (view.VertexDelta != null && view.VertexDelta.Length == count)
                return;

            view.VertexDelta = new Vector3[count];
        }
    }
}
