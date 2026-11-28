using System.Collections.Generic;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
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

        /// <summary>Состояние ровно одного вида (превью, редактор).</summary>
        public void FromView(ArtFormsView view, ArtFormsState state)
        {
            state.Clear();
            state.Scale = Vector3.zero;
            Accumulate(view, state, 1f);
        }

        /// <summary>Смесь видов для направления камеры l (локальные оси детали).</summary>
        public void Blend(ArtFormsAsset asset, Vector3 l, ArtFormsState state)
        {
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

            for (int i = 0; i < views.Count; i++)
            {
                if (_weights[i] > 0f)
                    Accumulate(views[i], state, _weights[i]);
            }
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

        private static void Accumulate(ArtFormsView v, ArtFormsState s, float w)
        {
            s.Scale += w * v.Scale;
            s.Offset += w * v.Offset;

            if (v.VertexDelta != null && v.VertexDelta.Length == s.VertexDelta.Length)
            {
                s.HasVertexDelta = true;

                for (int j = 0; j < s.VertexDelta.Length; j++)
                    s.VertexDelta[j] += w * v.VertexDelta[j];
            }
        }
    }
}
