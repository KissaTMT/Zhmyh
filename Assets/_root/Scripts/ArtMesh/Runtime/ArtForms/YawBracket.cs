using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Слои по pitch и два соседа по кругу yaw. Общий разбор для смеси форм и позы детали.
    /// </summary>
    public static class YawBracket
    {
        public const float PITCH_TOLERANCE = 0.5f;
        public const float SAME_YAW_SPAN = 1e-4f;
        public const float YAW_SPAN_EPSILON = 1e-5f;
        public const float FULL_TURN = 360f;

        public static void PitchLayers(float[] pitches, bool[] enabled, int count, float pitch, out float below, out float above)
        {
            below = float.NegativeInfinity;
            above = float.PositiveInfinity;
            float minPitch = float.PositiveInfinity;
            float maxPitch = float.NegativeInfinity;

            for (int i = 0; i < count; i++)
            {
                if (IsEnabled(enabled, i) == false)
                    continue;

                float layerPitch = pitches[i];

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

        public static bool TryBracket(float[] yaws, float[] pitches, bool[] enabled, int count, float layerPitch, float yaw, out int previous, out int next, out float blend)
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

            for (int i = 0; i < count; i++)
            {
                if (IsEnabled(enabled, i) == false)
                    continue;

                if (Mathf.Abs(pitches[i] - layerPitch) >= PITCH_TOLERANCE)
                    continue;

                float repeatedYaw = Mathf.Repeat(yaws[i], FULL_TURN);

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
                previousYaw = lastYaw - FULL_TURN;
            }

            if (next < 0)
            {
                next = first;
                nextYaw = firstYaw + FULL_TURN;
            }

            float span = nextYaw - previousYaw;
            blend = span > YAW_SPAN_EPSILON ? Mathf.Clamp01((yaw - previousYaw) / span) : 0f;
            return true;
        }

        private static bool IsEnabled(bool[] enabled, int index)
        {
            if (enabled == null)
                return true;

            return enabled[index];
        }
    }
}
