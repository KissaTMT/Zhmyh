using System;
using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Смешивает виды в итоговое состояние. Виды одного pitch — ключи на круге yaw:
    /// между двумя соседними видами интерполируются только они, остальные на этот сектор не влияют.
    /// Несколько слоёв pitch смешиваются линейно между ближайшим нижним и верхним.
    /// Поэтому значение, одинаковое на двух соседних видах (например scale.x = 0), сохраняется на всей дуге между ними.
    /// </summary>
    public sealed class ArtFormsViewBlender
    {
        private const float PITCH_TOLERANCE = 0.5f;
        private const float SAME_YAW_SPAN = 1e-4f;
        private const float YAW_SPAN_EPSILON = 1e-5f;
        private const float FULL_TURN = 360f;

        private float[] _weights = new float[0];
        private Vector3[] _latticeScratch;
        private ArtFormsView _singleView;
        private bool _fromSingleView;

        /// <summary>Состояние ровно одного вида (превью, редактор).</summary>
        public void FromView(ArtFormsView view, ArtFormsState state)
        {
            _fromSingleView = true;
            _singleView = view;
            state.Clear();
            state.Scale = Vector3.zero;
            state.UsesPackedKeys = false;
            Accumulate(view, state, 1f, true);
        }

        /// <summary>Смесь видов для направления камеры l (локальные оси детали).</summary>
        public void Blend(ArtFormsAsset asset, Vector3 l, ArtFormsState state)
        {
            _fromSingleView = false;
            _singleView = null;
            state.Clear();
            List<ArtFormsView> views = asset.Views;

            if (views.Count == 0)
                return;                      // видов нет: чистая базовая форма

            state.Scale = Vector3.zero;

            if (_weights.Length < views.Count)
                _weights = new float[views.Count];

            for (int i = 0; i < views.Count; i++)
                _weights[i] = 0f;

            float yaw;
            float pitch;
            ArtFormsViewDirection.ToAngles(l, out yaw, out pitch);
            yaw = Mathf.Repeat(yaw, FULL_TURN);

            float below;
            float above;
            PitchLayers(views, pitch, out below, out above);

            if (Mathf.Abs(above - below) < PITCH_TOLERANCE)
            {
                ApplyLayer(views, below, yaw, 1f);
            }
            else
            {
                float pitchBlend = Mathf.Clamp01((pitch - below) / (above - below));
                ApplyLayer(views, below, yaw, 1f - pitchBlend);
                ApplyLayer(views, above, yaw, pitchBlend);
            }

            CollectKeys(views, state);
            bool writeVertices = Application.isPlaying == false;
            bool mixed = false;

            for (int i = 0; i < views.Count; i++)
            {
                if (_weights[i] <= 0f)
                    continue;

                mixed = true;
                Accumulate(views[i], state, _weights[i], writeVertices);
            }

            state.UsesPackedKeys = writeVertices == false && state.KeyCount > 0;

            if (mixed == false)
                state.Scale = Vector3.one;
        }

        /// <summary>
        /// Складывает решётки видов в отдельный буфер. В состояние не пишет: буфер добавляют при отрисовке.
        /// true, если в буфере есть смещение.
        /// </summary>
        public bool WriteEditorLattice(ArtFormsAsset asset, Vector3[] destination)
        {
            if (destination == null)
                return false;

            Array.Clear(destination, 0, destination.Length);

            if (asset == null)
                return false;

            if (_fromSingleView)
                return AddViewLattice(asset, _singleView, destination, 1f);

            List<ArtFormsView> views = asset.Views;

            if (views == null)
                return false;

            bool any = false;
            int count = Mathf.Min(views.Count, _weights.Length);

            for (int i = 0; i < count; i++)
            {
                if (_weights[i] <= 0f)
                    continue;

                if (AddViewLattice(asset, views[i], destination, _weights[i]))
                    any = true;
            }

            return any;
        }

        private void ApplyLayer(List<ArtFormsView> views, float layerPitch, float yaw, float layerWeight)
        {
            if (TryBracket(views, layerPitch, yaw, out int previous, out int next, out float blend) == false)
                return;

            if (previous == next)
            {
                _weights[previous] += layerWeight;
                return;
            }

            _weights[previous] += layerWeight * (1f - blend);
            _weights[next] += layerWeight * blend;
        }

        // Два соседних вида слоя на круге yaw. blend = 0 на предыдущем виде, 1 на следующем.
        private static bool TryBracket(List<ArtFormsView> views, float layerPitch, float yaw, out int previous, out int next, out float blend)
        {
            previous = -1;
            next = -1;
            blend = 0f;
            int first = -1;
            int last = -1;
            float previousYaw = float.NegativeInfinity;
            float nextYaw = float.PositiveInfinity;
            float firstYaw = float.PositiveInfinity;
            float lastYaw = float.NegativeInfinity;

            for (int i = 0; i < views.Count; i++)
            {
                ArtFormsView view = views[i];

                if (view.IsEnabled == false)
                    continue;

                if (Mathf.Abs(view.Pitch - layerPitch) >= PITCH_TOLERANCE)
                    continue;

                float repeatedYaw = Mathf.Repeat(view.Yaw, FULL_TURN);

                if (repeatedYaw < firstYaw)
                {
                    firstYaw = repeatedYaw;
                    first = i;
                }

                if (repeatedYaw > lastYaw)
                {
                    lastYaw = repeatedYaw;
                    last = i;
                }

                if (repeatedYaw <= yaw && repeatedYaw > previousYaw)
                {
                    previousYaw = repeatedYaw;
                    previous = i;
                }

                if (repeatedYaw > yaw && repeatedYaw < nextYaw)
                {
                    nextYaw = repeatedYaw;
                    next = i;
                }
            }

            if (first < 0)
                return false;

            if (lastYaw - firstYaw < SAME_YAW_SPAN)
            {
                previous = first;
                next = first;
                return true;
            }

            if (previous < 0)
            {
                previous = last;
                previousYaw = lastYaw - FULL_TURN;     // левее первого вида: предыдущий = последний по кругу
            }

            if (next < 0)
            {
                next = first;
                nextYaw = firstYaw + FULL_TURN;        // правее последнего: следующий = первый по кругу
            }

            float span = nextYaw - previousYaw;
            blend = span > YAW_SPAN_EPSILON ? Mathf.Clamp01((yaw - previousYaw) / span) : 0f;
            return true;
        }

        private static void PitchLayers(List<ArtFormsView> views, float pitch, out float below, out float above)
        {
            below = float.NegativeInfinity;
            above = float.PositiveInfinity;
            float minPitch = float.PositiveInfinity;
            float maxPitch = float.NegativeInfinity;

            for (int i = 0; i < views.Count; i++)
            {
                if (views[i].IsEnabled == false)
                    continue;

                float layerPitch = views[i].Pitch;

                if (layerPitch < minPitch)
                    minPitch = layerPitch;

                if (layerPitch > maxPitch)
                    maxPitch = layerPitch;

                if (layerPitch <= pitch && layerPitch > below)
                    below = layerPitch;

                if (layerPitch >= pitch && layerPitch < above)
                    above = layerPitch;
            }

            if (float.IsNegativeInfinity(below))
                below = minPitch;

            if (float.IsPositiveInfinity(above))
                above = maxPitch;
        }

        private void CollectKeys(List<ArtFormsView> views, ArtFormsState state)
        {
            state.KeyCount = 0;
            int count = Mathf.Min(views.Count, _weights.Length);

            for (int i = 0; i < count; i++)
            {
                if (_weights[i] <= 0f)
                    continue;

                if (state.KeyCount >= ArtFormsState.MAX_KEYS)
                    break;

                int slot = state.KeyCount;
                state.KeyIndex[slot] = i;
                state.KeyWeight[slot] = _weights[i];
                state.KeyCount = slot + 1;
            }
        }

        private static void Accumulate(ArtFormsView view, ArtFormsState state, float weight, bool writeVertices)
        {
            state.Scale += weight * view.Scale;
            state.Offset += weight * view.Offset;

            if (view.VertexDelta == null || view.VertexDelta.Length != state.VertexDelta.Length)
                return;

            if (writeVertices == false)
                return;

            for (int index = 0; index < state.VertexDelta.Length; index++)
            {
                Vector3 delta = view.VertexDelta[index];

                if (delta.sqrMagnitude > 0f)
                    state.HasVertexDelta = true;

                state.VertexDelta[index] += weight * delta;
            }
        }

        private bool AddViewLattice(ArtFormsAsset asset, ArtFormsView view, Vector3[] destination, float weight)
        {
            if (view == null || view.LatticeDelta == null || view.LatticeDelta.Length != asset.LatticeCount)
                return false;

            if (HasLatticeOffset(view.LatticeDelta) == false)
                return false;

            int count = destination.Length;

            if (_latticeScratch == null || _latticeScratch.Length != count)
                _latticeScratch = new Vector3[count];
            else
                Array.Clear(_latticeScratch, 0, count);

            ArtFormsLatticeBake.Add(asset, _latticeScratch, view.LatticeDelta);

            for (int i = 0; i < count; i++)
                destination[i] += weight * _latticeScratch[i];

            return true;
        }

        private static bool HasLatticeOffset(Vector3[] lattice)
        {
            for (int i = 0; i < lattice.Length; i++)
            {
                if (lattice[i].sqrMagnitude > 0f)
                    return true;
            }

            return false;
        }
    }
}
