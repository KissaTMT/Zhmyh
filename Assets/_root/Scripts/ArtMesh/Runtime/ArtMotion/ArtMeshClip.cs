using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Клип добавок. Нет дорожки или ключей — нулевая добавка, базу это не двигает.
    /// </summary>
    [CreateAssetMenu(fileName = "ArtMeshClip", menuName = "ArtMesh/Clip")]
    public sealed class ArtMeshClip : ScriptableObject
    {
        private const float MIN_DURATION = 0.0001f;
        private const float KEY_TIME = 0.0001f;

        [FormerlySerializedAs("Duration")]
        [Min(MIN_DURATION)]
        [SerializeField] private float _duration = 1f;
        [FormerlySerializedAs("Loop")]
        [SerializeField] private bool _loop = true;
        [FormerlySerializedAs("PlaybackSpeed")]
        [Min(MIN_DURATION)]
        [SerializeField] private float _playbackSpeed = 1f;
        [SerializeField] private List<ArtMeshTrack> _tracks = new List<ArtMeshTrack>();

        public float Duration => _duration;

        public bool Loop => _loop;

        public float PlaybackSpeed => _playbackSpeed;

        public IReadOnlyList<ArtMeshTrack> Tracks
        {
            get
            {
                if (_tracks == null)
                    _tracks = new List<ArtMeshTrack>();

                return _tracks;
            }
        }

        public void SetTiming(float duration, bool loop, float playbackSpeed)
        {
            _duration = Mathf.Max(MIN_DURATION, duration);
            _loop = loop;
            _playbackSpeed = Mathf.Max(MIN_DURATION, playbackSpeed);
        }

        public bool TryTrack(string path, out ArtMeshTrack track)
        {
            track = null;

            if (string.IsNullOrEmpty(path) || _tracks == null)
                return false;

            for (int i = 0; i < _tracks.Count; i++)
            {
                ArtMeshTrack candidate = _tracks[i];

                if (candidate == null || candidate.Path != path)
                    continue;

                track = candidate;
                return true;
            }

            return false;
        }

        public ArtMeshTrack EnsureTrack(string path, ArtMeshTrackKind kind)
        {
            if (TryTrack(path, out ArtMeshTrack existing))
            {
                existing.Kind = kind;

                if (existing.Keys == null)
                    existing.Keys = new List<ArtMeshKey>();

                return existing;
            }

            if (_tracks == null)
                _tracks = new List<ArtMeshTrack>();

            ArtMeshTrack created = new ArtMeshTrack();
            created.Path = path;
            created.Kind = kind;
            created.Keys = new List<ArtMeshKey>();
            _tracks.Add(created);
            return created;
        }

        public ArtMeshPose Sample(string path, float normalized)
        {
            if (TryTrack(path, out ArtMeshTrack track) == false)
                return ArtMeshPose.Identity;

            return ArtMeshSampler.Sample(track, normalized, _loop);
        }

        public void SetKey(string path, ArtMeshTrackKind kind, float time, ArtMeshPose pose)
        {
            ArtMeshTrack track = EnsureTrack(path, kind);
            float clamped = Mathf.Clamp01(time);

            for (int i = 0; i < track.Keys.Count; i++)
            {
                ArtMeshKey key = track.Keys[i];

                if (Mathf.Abs(key.Time - clamped) > KEY_TIME)
                    continue;

                key.Pose = pose;
                key.Time = clamped;
                track.Keys[i] = key;
                return;
            }

            track.Keys.Add(new ArtMeshKey { Time = clamped, Pose = pose });
        }

        public void RemoveKey(string path, float time)
        {
            if (TryTrack(path, out ArtMeshTrack track) == false)
                return;

            for (int i = track.Keys.Count - 1; i >= 0; i--)
            {
                if (Mathf.Abs(track.Keys[i].Time - time) > KEY_TIME)
                    continue;

                track.Keys.RemoveAt(i);
            }
        }

        public void MoveKey(string path, float from, float to)
        {
            if (TryTrack(path, out ArtMeshTrack track) == false)
                return;

            float clamped = Mathf.Clamp01(to);

            for (int i = 0; i < track.Keys.Count; i++)
            {
                ArtMeshKey key = track.Keys[i];

                if (Mathf.Abs(key.Time - from) > KEY_TIME)
                    continue;

                key.Time = clamped;
                track.Keys[i] = key;
                return;
            }
        }
    }
}
