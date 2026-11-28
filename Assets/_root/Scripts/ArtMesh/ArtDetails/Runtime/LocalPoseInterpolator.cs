using System.Collections.Generic;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Локальная интерполяция видов детали (как ключи параметров в Live2D). Чистая функция без выделения памяти.
    ///
    /// Виды группируются в слои по pitch (допуск PitchTolerance). Внутри слоя yaw замкнут в круг 0…360:
    /// поза берётся интерполяцией ровно между двумя СОСЕДНИМИ видами (предыдущим и следующим по кругу), остальные виды слоя
    /// не влияют. Если слоёв несколько, поза считается в двух соседних слоях и линейно смешивается по pitch.
    /// Поэтому между двумя видами с нулевым Scale.X деталь остаётся строго невидимой, а в самих видах поза точная.
    /// </summary>
    public static class LocalPoseInterpolator
    {
        private const float PITCH_TOLERANCE = 0.5f;
        private const float SAME_YAW_SPAN = 1e-4f;
        private const float YAW_SPAN_EPSILON = 1e-5f;

        public static ArtDetailPose Evaluate(List<ArtDetailView> views, float yaw, float pitch)
        {
            if (views == null || views.Count == 0)
                return ArtDetailPose.Identity;

            yaw = Mathf.Repeat(yaw, ArtDetailView.YAW_MAX);

            // ближайшие слои по pitch снизу и сверху от запроса
            float below = float.NegativeInfinity;
            float above = float.PositiveInfinity;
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
                below = minPitch;     // запрос ниже всех слоёв

            if (float.IsPositiveInfinity(above))
                above = maxPitch;     // запрос выше всех слоёв

            if (Mathf.Abs(above - below) < PITCH_TOLERANCE)
                return Layer(views, below, yaw);

            float t = Mathf.Clamp01((pitch - below) / (above - below));
            return ArtDetailPose.Lerp(Layer(views, below, yaw), Layer(views, above, yaw), t);
        }

        // Поза слоя одного pitch на заданном yaw: интерполяция между соседними видами по кругу.
        private static ArtDetailPose Layer(List<ArtDetailView> views, float layerPitch, float yaw)
        {
            int previous = -1;
            int next = -1;
            int first = -1;
            int last = -1;
            float previousYaw = float.NegativeInfinity;
            float nextYaw = float.PositiveInfinity;
            float firstYaw = float.PositiveInfinity;
            float lastYaw = float.NegativeInfinity;

            for (int i = 0; i < views.Count; i++)
            {
                ArtDetailView view = views[i];

                if (Mathf.Abs(view.Pitch - layerPitch) >= PITCH_TOLERANCE)
                    continue;

                float repeatedYaw = Mathf.Repeat(view.Yaw, ArtDetailView.YAW_MAX);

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
                return ArtDetailPose.Identity;

            if (lastYaw - firstYaw < SAME_YAW_SPAN)
                return views[first].ToPose();          // в слое один вид

            if (previous < 0)
            {
                previous = last;
                previousYaw = lastYaw - ArtDetailView.YAW_MAX;               // левее первого вида: предыдущий = последний по кругу
            }

            if (next < 0)
            {
                next = first;
                nextYaw = firstYaw + ArtDetailView.YAW_MAX;             // правее последнего: следующий = первый по кругу
            }

            float span = nextYaw - previousYaw;
            float blend = span > YAW_SPAN_EPSILON ? Mathf.Clamp01((yaw - previousYaw) / span) : 0f;
            return ArtDetailPose.Lerp(views[previous].ToPose(), views[next].ToPose(), blend);
        }
    }
}
