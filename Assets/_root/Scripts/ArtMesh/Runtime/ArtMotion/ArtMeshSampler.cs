using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Считает добавку дорожки в доле цикла. Цикл смыкает последний ключ с первым.
    /// </summary>
    public static class ArtMeshSampler
    {
        private const float MIN_SPAN = 0.0001f;

        public static float Normalized(ArtMeshClip clip, float seconds)
        {
            if (clip == null)
                return 0f;

            float span = clip.Duration;

            if (span < MIN_SPAN)
                span = MIN_SPAN;

            float cursor = seconds * clip.PlaybackSpeed;

            if (clip.Loop)
                return Mathf.Repeat(cursor / span, 1f);

            return Mathf.Clamp01(cursor / span);
        }

        public static ArtMeshPose Sample(ArtMeshTrack track, float normalized, bool loop)
        {
            if (track == null || track.Keys == null || track.Keys.Count == 0)
                return ArtMeshPose.Identity;

            if (track.Keys.Count == 1)
                return track.Keys[0].Pose;

            int exact = Exact(track, normalized);

            if (exact >= 0)
                return track.Keys[exact].Pose;

            if (loop == false && normalized <= Earliest(track))
                return track.Keys[EarliestIndex(track)].Pose;

            if (loop == false && normalized >= Latest(track))
                return track.Keys[LatestIndex(track)].Pose;

            int previous = Previous(track, normalized);
            int next = Next(track, normalized);

            if (loop && previous < 0)
                previous = LatestIndex(track);

            if (loop && next < 0)
                next = EarliestIndex(track);

            if (previous < 0 || next < 0)
                return ArtMeshPose.Identity;

            if (previous == next)
                return track.Keys[previous].Pose;

            float previousTime = track.Keys[previous].Time;
            float nextTime = track.Keys[next].Time;
            float span = nextTime - previousTime;

            if (span <= 0f)
                span = (1f - previousTime) + nextTime;

            if (span < MIN_SPAN)
                return track.Keys[next].Pose;

            float along = normalized - previousTime;

            if (along < 0f)
                along = (1f - previousTime) + normalized;

            return ArtMeshPose.Lerp(track.Keys[previous].Pose, track.Keys[next].Pose, along / span);
        }

        private static int Exact(ArtMeshTrack track, float normalized)
        {
            for (int i = 0; i < track.Keys.Count; i++)
            {
                if (Mathf.Abs(track.Keys[i].Time - normalized) <= MIN_SPAN)
                    return i;
            }

            return -1;
        }

        private static int Previous(ArtMeshTrack track, float normalized)
        {
            int index = -1;
            float time = float.NegativeInfinity;

            for (int i = 0; i < track.Keys.Count; i++)
            {
                float keyTime = track.Keys[i].Time;

                if (keyTime > normalized || keyTime < time)
                    continue;

                time = keyTime;
                index = i;
            }

            return index;
        }

        private static int Next(ArtMeshTrack track, float normalized)
        {
            int index = -1;
            float time = float.PositiveInfinity;

            for (int i = 0; i < track.Keys.Count; i++)
            {
                float keyTime = track.Keys[i].Time;

                if (keyTime < normalized || keyTime > time)
                    continue;

                time = keyTime;
                index = i;
            }

            return index;
        }

        private static int EarliestIndex(ArtMeshTrack track)
        {
            int index = 0;

            for (int i = 1; i < track.Keys.Count; i++)
            {
                if (track.Keys[i].Time < track.Keys[index].Time)
                    index = i;
            }

            return index;
        }

        private static int LatestIndex(ArtMeshTrack track)
        {
            int index = 0;

            for (int i = 1; i < track.Keys.Count; i++)
            {
                if (track.Keys[i].Time > track.Keys[index].Time)
                    index = i;
            }

            return index;
        }

        private static float Earliest(ArtMeshTrack track)
        {
            return track.Keys[EarliestIndex(track)].Time;
        }

        private static float Latest(ArtMeshTrack track)
        {
            return track.Keys[LatestIndex(track)].Time;
        }
    }
}
