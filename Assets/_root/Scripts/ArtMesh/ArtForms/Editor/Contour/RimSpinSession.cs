using System;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>
    /// Интерактивная прокрутка кольца по контуру. При старте снимает снимок правок вершин и позиций кольца;
    /// каждое Apply(spin) считается от этого снимка, поэтому ползунок идемпотентен и обратим. Cancel возвращает снимок.
    /// Единственная ответственность: применить результат RimSpinner к данным вида.
    /// </summary>
    public sealed class RimSpinSession
    {
        private readonly ProxySession _session;
        private readonly Contour _contour;
        private readonly bool _propagateInterior;
        private readonly Vector3[] _snapshot;
        private readonly Vector2[] _rim0;
        private readonly bool[] _locked;
        private readonly int _rays;
        private readonly int _rings;
        private readonly int _first;

        public int RimCount => _rays;

        public int LockedCount { get; }

        private RimSpinSession(ProxySession session, Contour contour, bool propagate, Vector3[] snapshot, Vector2[] rim0, bool[] locked, int rays, int rings)
        {
            _session = session;
            _contour = contour;
            _propagateInterior = propagate;
            _snapshot = snapshot;
            _rim0 = rim0;
            _locked = locked;
            _rays = rays;
            _rings = rings;
            _first = 1 + (rings - 1) * rays;

            foreach (bool lockedVertex in locked)
            {
                if (lockedVertex)
                    LockedCount++;
            }
        }

        public static RimSpinSession Begin(ProxySession session, Contour contour, ContourFitOptions options, out string error)
        {
            error = null;

            if (session == null || session.IsAlive == false || session.Kind != ProxyKind.Vertices)
            {
                error = "Vertex proxies are required.";
                return null;
            }

            ArtFormsAsset asset = session.Asset;
            ArtFormsGeometry geometry = asset.Geometry;
            ArtFormsView view = session.View;

            if (geometry == null || geometry.IsValid == false)
            {
                error = "The mesh has no ArtForms data. Build again.";
                return null;
            }

            int rings = ProxySelectionTools.Rings(session);

            if (rings == 0)
            {
                error = "The mesh topology is not radial.";
                return null;
            }

            int rayCount = ProxySelectionTools.Rays(session);
            int first = 1 + (rings - 1) * rayCount;
            Vector2[] rim0 = new Vector2[rayCount];
            bool[] locked = new bool[rayCount];

            for (int k = 0; k < rayCount; k++)
            {
                rim0[k] = ViewTransform.VertexDisplay(asset, geometry, view, first + k);
                locked[k] = session.LockedVertices.Contains(first + k);
            }

            Vector3[] snapshot;

            if (view.VertexDelta != null && view.VertexDelta.Length == geometry.VertexCount)
                snapshot = (Vector3[])view.VertexDelta.Clone();
            else
                snapshot = new Vector3[geometry.VertexCount];

            if (view.VertexDelta == null || view.VertexDelta.Length != snapshot.Length)
                view.VertexDelta = new Vector3[snapshot.Length];

            return new RimSpinSession(session, contour, options.PropagateInterior, snapshot, rim0, locked, rayCount, rings);
        }

        /// <summary>Пересчитывает кольцо для сдвига spin (в слотах) от снимка и записывает в вид.</summary>
        public void Apply(float spin)
        {
            if (_session.IsAlive == false)
                return;

            ArtFormsAsset asset = _session.Asset;
            ArtFormsView view = _session.View;
            Vector2[] fitted = RimSpinner.Spin(_rim0, _locked, _contour, spin);

            Undo.RecordObject(asset, "Spin rim along contour");
            Array.Copy(_snapshot, view.VertexDelta, _snapshot.Length);

            for (int k = 0; k < _rays; k++)
            {
                Vector3 delta = ViewTransform.ToShapeDelta(view, fitted[k] - _rim0[k]);
                view.VertexDelta[_first + k] += delta;

                if (_propagateInterior == false)
                    continue;

                for (int ring = 1; ring < _rings; ring++)
                    view.VertexDelta[1 + (ring - 1) * _rays + k] += delta * Mathf.Pow((float)ring / _rings, asset.Topology.RingBias);
            }

            ProxySynchronizer.Commit(_session);
        }

        /// <summary>Возвращает правки вершин к моменту начала прокрутки.</summary>
        public void Cancel()
        {
            if (_session.IsAlive == false)
                return;

            Undo.RecordObject(_session.Asset, "Cancel rim spin");
            Array.Copy(_snapshot, _session.View.VertexDelta, _snapshot.Length);
            ProxySynchronizer.Commit(_session);
        }
    }
}
