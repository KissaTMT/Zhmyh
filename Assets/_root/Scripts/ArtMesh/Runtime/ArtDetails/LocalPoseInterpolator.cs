using System.Collections.Generic;
using UnityEngine;
using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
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
        private static float[] _yaws = new float[8];
        private static float[] _pitches = new float[8];
        private static bool[] _layer = new bool[8];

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

            if (Mathf.Abs(above - below) < YawBracket.PITCH_TOLERANCE)
                return Layer(views, below, yaw);

            float t = Mathf.Clamp01((pitch - below) / (above - below));
            return ArtDetailPose.Lerp(Layer(views, below, yaw), Layer(views, above, yaw), t);
        }

        private static ArtDetailPose Layer(List<ArtDetailView> views, float layerPitch, float yaw)
        {
            int count = views.Count;
            Ensure(count);

            for (int i = 0; i < count; i++)
            {
                ArtDetailView view = views[i];
                _yaws[i] = view.Yaw;
                _pitches[i] = view.Pitch;
                _layer[i] = Mathf.Abs(view.Pitch - layerPitch) < YawBracket.PITCH_TOLERANCE;
            }

            int previous;
            int next;
            float blend;

            if (YawBracket.TryBracket(_yaws, _pitches, _layer, count, layerPitch, yaw, out previous, out next, out blend) == false)
                return ArtDetailPose.Identity;

            if (previous == next || blend <= YawBracket.YAW_SPAN_EPSILON)
                return views[previous].ToPose();

            if (blend >= 1f - YawBracket.YAW_SPAN_EPSILON)
                return views[next].ToPose();

            return ArtDetailPose.Lerp(views[previous].ToPose(), views[next].ToPose(), blend);
        }

        private static void Ensure(int count)
        {
            if (_yaws.Length >= count)
                return;

            _yaws = new float[count];
            _pitches = new float[count];
            _layer = new bool[count];
        }
    }
}
