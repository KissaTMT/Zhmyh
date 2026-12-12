using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Один основной клип, одна замена дорожек поверх него и сколько угодно добавок.
    /// Замена переписывает только свои дорожки. Остальное остаётся у основного клипа.
    /// В трансформы не пишет: к кадру драйвера готов только буфер поз.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(EXECUTION_ORDER)]
    [AddComponentMenu("ArtMesh/Player")]
    public sealed class ArtMeshPlayer : MonoBehaviour
    {
        public const int EXECUTION_ORDER = -15;

        private const float MIN_BLEND = 0f;

        [SerializeField] private ArtMeshClip _idle;
        [SerializeField] private ArtMeshClip _walk;
        [SerializeField] private ArtMeshClip _jump;
        [SerializeField] private ArtMeshClip _run;
        [SerializeField] private ArtMeshClip _dash;
        [SerializeField] private ArtMeshClip _blink;
        [SerializeField] private ArtMeshClip _ear;
        [SerializeField] private ArtMeshClip _stretch;
        [SerializeField] private ArtMeshClip _aim;
        [SerializeField] private ArtMeshClip _climbIdle;
        [SerializeField] private ArtMeshClip _climbMove;
        [Min(MIN_BLEND)]
        [SerializeField] private float _blendDuration = 0.15f;
        [Tooltip("Number keys switch the clip. Leave off when character states drive it.")]
        [SerializeField] private bool _debugKeys;

        private readonly List<AdditivePlay> _additives = new List<AdditivePlay>();
        private ArtMeshPose[] _poses = new ArtMeshPose[0];
        private bool[] _fromTouched = new bool[0];
        private bool[] _toTouched = new bool[0];
        private bool[] _touched = new bool[0];
        private ArtMeshViewDriver _driver;
        private ArtMeshClip _current;
        private ArtMeshClip _from;
        private int[] _currentIndices = new int[0];
        private int[] _fromIndices = new int[0];
        private int _currentGeneration = -1;
        private int _fromGeneration = -1;
        private int _currentCount = -1;
        private int _fromCount = -1;
        private float _time;
        private float _fromTime;
        private float _blend = 1f;
        private float _blendSpan;
        private int[] _overlayIndices = new int[0];
        private ArtMeshClip _overlay;
        private int _overlayGeneration = -1;
        private int _overlayCount = -1;
        private float _overlayTime;
        private float _overlayWeight;
        private float _overlayTarget;
        private float _overlayNormalized;
        private bool _overlayDriven;
        private int _timeflow = 1;
        private int _direction = 1;

        public ArtMeshClip Idle => _idle;

        public ArtMeshClip Walk => _walk;

        public ArtMeshClip Jump => _jump;

        public ArtMeshClip Run => _run;

        public ArtMeshClip Dash => _dash;

        public ArtMeshClip Blink => _blink;

        public ArtMeshClip Ear => _ear;

        public ArtMeshClip Stretch => _stretch;

        public ArtMeshClip Aim => _aim;

        public ArtMeshClip ClimbIdle => _climbIdle;

        public ArtMeshClip ClimbMove => _climbMove;

        public ArtMeshClip Current => _current;

        public bool IsReversing => _direction < 0;

        public bool IsAtStart => _time <= 0f;

        public void PlayIdle()
        {
            Crossfade(_idle);
        }

        public void PlayWalk()
        {
            Crossfade(_walk);
        }

        public void PlayRun()
        {
            Crossfade(_run);
        }

        public void PlayJump()
        {
            Play(_jump);
        }

        public void PlayDash()
        {
            Play(_dash);
        }

        public void Play(ArtMeshClip clip)
        {
            _from = null;
            _current = clip;
            _time = StartTime(clip);
            _fromTime = 0f;
            _blend = 1f;
            _blendSpan = 0f;
            _direction = 1;
        }

        public void Reverse()
        {
            if (_current == null)
                return;

            _direction = -1;
        }

        public void SetTimeflow(int sign)
        {
            _timeflow = sign < 0 ? -1 : 1;
        }

        public void Crossfade(ArtMeshClip clip)
        {
            Crossfade(clip, _blendDuration);
        }

        public void Crossfade(ArtMeshClip clip, float duration)
        {
            if (clip == null || _current == null || duration <= 0f)
            {
                Play(clip);
                return;
            }

            if (_current == clip && _from == null)
                return;

            _from = _current;
            _fromTime = _time;
            _current = clip;
            _time = StartTime(clip);
            _blend = 0f;
            _blendSpan = duration;
            _direction = 1;
        }

        public void PlayOverlay(ArtMeshClip clip)
        {
            if (clip == null)
                return;

            if (_overlay == clip && _overlayTarget > 0f)
                return;

            _overlay = clip;
            _overlayTime = 0f;
            _overlayTarget = 1f;
            _overlayGeneration = -1;
        }

        public void StopOverlay(ArtMeshClip clip)
        {
            if (_overlay == null || _overlay != clip)
                return;

            _overlayTarget = 0f;
        }

        public void SetOverlayNormalized(float normalized)
        {
            if (normalized < 0f)
                normalized = 0f;

            if (normalized > 1f)
                normalized = 1f;

            _overlayNormalized = normalized;
            _overlayDriven = true;
        }

        public void PlayAdditive(ArtMeshClip clip)
        {
            if (clip == null)
                return;

            AdditivePlay play = new AdditivePlay();
            play.Clip = clip;
            play.Time = StartTime(clip);
            play.Generation = -1;
            play.TrackCount = -1;
            play.Indices = new int[0];
            _additives.Add(play);
        }

        public void StopAdditive(ArtMeshClip clip)
        {
            if (clip == null)
                return;

            for (int i = _additives.Count - 1; i >= 0; i--)
            {
                if (_additives[i].Clip != clip)
                    continue;

                _additives.RemoveAt(i);
            }
        }

        private void OnEnable()
        {
            _driver = GetComponent<ArtMeshViewDriver>();
        }

        private void OnDisable()
        {
            if (_driver != null && _driver.Motion != null)
                _driver.Motion.Stop();
        }

        private void Update()
        {
            if (_debugKeys == false || Application.isPlaying == false)
                return;

            if (Input.GetKeyDown(KeyCode.Alpha1))
                PlayIdle();

            if (Input.GetKeyDown(KeyCode.Alpha2))
                PlayRun();
        }

        private void LateUpdate()
        {
            if (Application.isPlaying == false)
                return;

            if (_driver == null)
                _driver = GetComponent<ArtMeshViewDriver>();

            if (_driver == null || _driver.Motion == null || _driver.Motion.IsReady == false)
                return;

            ArtMeshMotion motion = _driver.Motion;
            Fill(motion);
            Advance();
        }

        private void Fill(ArtMeshMotion motion)
        {
            int count = motion.Count;
            Ensure(count);
            motion.Clear();

            for (int i = 0; i < count; i++)
            {
                _poses[i] = ArtMeshPose.Identity;
                _fromTouched[i] = false;
                _toTouched[i] = false;
                _touched[i] = false;
            }

            float weight = _from == null ? 1f : Mathf.Clamp01(_blend);
            WriteClip(_from, _fromTime, Map(_from, motion, ref _fromIndices, ref _fromGeneration, ref _fromCount), weight, true);
            WriteClip(_current, _time, Map(_current, motion, ref _currentIndices, ref _currentGeneration, ref _currentCount), weight, false);
            WriteOverlay(motion);
            WriteAdditives(motion);

            for (int i = 0; i < count; i++)
            {
                if (_touched[i] == false)
                    continue;

                motion.Set(i, _poses[i]);
            }
        }

        private void WriteClip(ArtMeshClip clip, float seconds, int[] indices, float weight, bool fromClip)
        {
            if (clip == null || indices == null)
                return;

            float normalized = ArtMeshSampler.Normalized(clip, seconds);
            IReadOnlyList<ArtMeshTrack> tracks = clip.Tracks;
            int count = tracks.Count;

            if (indices.Length < count)
                count = indices.Length;

            for (int i = 0; i < count; i++)
            {
                int index = indices[i];
                ArtMeshTrack track = tracks[i];

                if (index < 0 || track == null)
                    continue;

                ArtMeshPose sampled = ArtMeshSampler.Sample(track, normalized, clip.Loop);

                if (fromClip)
                {
                    _poses[index] = sampled;
                    _fromTouched[index] = true;
                    _touched[index] = true;
                    continue;
                }

                ArtMeshPose fromPose = _fromTouched[index] ? _poses[index] : ArtMeshPose.Identity;
                _poses[index] = ArtMeshPose.Lerp(fromPose, sampled, weight);
                _toTouched[index] = true;
                _touched[index] = true;
            }

            if (fromClip)
                return;

            for (int i = 0; i < _fromTouched.Length; i++)
            {
                if (_fromTouched[i] == false || _toTouched[i])
                    continue;

                _poses[i] = ArtMeshPose.Lerp(_poses[i], ArtMeshPose.Identity, weight);
                _touched[i] = true;
            }
        }

        private void WriteAdditives(ArtMeshMotion motion)
        {
            for (int i = _additives.Count - 1; i >= 0; i--)
            {
                AdditivePlay play = _additives[i];
                ArtMeshClip clip = play.Clip;

                if (clip == null)
                {
                    _additives.RemoveAt(i);
                    continue;
                }

                float normalized = ArtMeshSampler.Normalized(clip, play.Time);
                int[] indices = Map(clip, motion, ref play.Indices, ref play.Generation, ref play.TrackCount);
                IReadOnlyList<ArtMeshTrack> tracks = clip.Tracks;
                int count = tracks.Count;

                if (indices.Length < count)
                    count = indices.Length;

                for (int trackIndex = 0; trackIndex < count; trackIndex++)
                {
                    int index = indices[trackIndex];
                    ArtMeshTrack track = tracks[trackIndex];

                    if (index < 0 || track == null)
                        continue;

                    _poses[index] = ArtMeshPose.Add(_poses[index], ArtMeshSampler.Sample(track, normalized, clip.Loop));
                    _touched[index] = true;
                }

                bool finished = clip.Loop == false && Finished(play.Time, clip);

                if (finished)
                    _additives.RemoveAt(i);
                else
                    _additives[i] = play;
            }
        }

        private void Advance()
        {
            float delta = Time.deltaTime;
            float step = delta * _timeflow;
            _time += step * _direction;
            _fromTime += step;
            Hold(_current, ref _time);

            if (_from != null)
            {
                if (_blendSpan > 0f)
                    _blend += Mathf.Abs(step) / _blendSpan;

                if (_blend >= 1f)
                {
                    _blend = 1f;
                    _from = null;
                }

                if (_blend < 0f)
                    _blend = 0f;
            }

            for (int i = 0; i < _additives.Count; i++)
            {
                AdditivePlay play = _additives[i];
                play.Time += step;
                Hold(play.Clip, ref play.Time);
                _additives[i] = play;
            }

            AdvanceOverlay(step);
        }

        private void WriteOverlay(ArtMeshMotion motion)
        {
            if (_overlay == null || _overlayWeight <= 0f)
                return;

            float normalized = ArtMeshSampler.Normalized(_overlay, _overlayTime);
            int[] indices = Map(_overlay, motion, ref _overlayIndices, ref _overlayGeneration, ref _overlayCount);
            IReadOnlyList<ArtMeshTrack> tracks = _overlay.Tracks;
            int count = tracks.Count;

            if (indices.Length < count)
                count = indices.Length;

            for (int trackIndex = 0; trackIndex < count; trackIndex++)
            {
                int index = indices[trackIndex];
                ArtMeshTrack track = tracks[trackIndex];

                if (index < 0 || track == null)
                    continue;

                ArtMeshPose sampled = ArtMeshSampler.Sample(track, normalized, _overlay.Loop);
                ArtMeshPose underneath = _touched[index] ? _poses[index] : ArtMeshPose.Identity;
                _poses[index] = ArtMeshPose.Lerp(underneath, sampled, _overlayWeight);
                _touched[index] = true;
            }
        }

        private void AdvanceOverlay(float step)
        {
            if (_overlay == null)
                return;

            if (_overlayDriven)
            {
                float span = Span(_overlay);
                float target = _overlayNormalized * span;
                _overlayTime = Mathf.MoveTowards(_overlayTime, target, Mathf.Abs(step));
            }
            else
            {
                _overlayTime += step;
                Hold(_overlay, ref _overlayTime);
            }

            if (_blendDuration <= 0f)
                _overlayWeight = _overlayTarget;
            else
                _overlayWeight = Mathf.MoveTowards(_overlayWeight, _overlayTarget, Mathf.Abs(step) / _blendDuration);

            if (_overlayTarget > 0f || _overlayWeight > 0f)
                return;

            _overlay = null;
            _overlayTime = 0f;
            _overlayWeight = 0f;
            _overlayNormalized = 0f;
            _overlayDriven = false;
            _overlayGeneration = -1;
        }

        private bool Finished(float seconds, ArtMeshClip clip)
        {
            if (_timeflow < 0)
                return seconds <= 0f;

            return seconds > 0f && seconds >= Span(clip);
        }

        private static void Hold(ArtMeshClip clip, ref float seconds)
        {
            if (clip == null || clip.Loop)
                return;

            float span = Span(clip);

            if (seconds > span)
                seconds = span;

            if (seconds < 0f)
                seconds = 0f;
        }

        private float StartTime(ArtMeshClip clip)
        {
            if (clip == null || _timeflow >= 0)
                return 0f;

            return Span(clip);
        }

        private static float Span(ArtMeshClip clip)
        {
            float speed = clip.PlaybackSpeed;

            if (speed <= 0f)
                speed = 1f;

            return clip.Duration / speed;
        }

        private void Ensure(int count)
        {
            if (_poses.Length == count)
                return;

            _poses = new ArtMeshPose[count];
            _fromTouched = new bool[count];
            _toTouched = new bool[count];
            _touched = new bool[count];
        }

        private static int[] Map(ArtMeshClip clip, ArtMeshMotion motion, ref int[] indices, ref int generation, ref int trackCount)
        {
            if (clip == null || motion == null)
                return indices;

            int count = clip.Tracks.Count;

            if (indices != null && generation == motion.Generation && trackCount == count)
                return indices;

            indices = new int[count];
            generation = motion.Generation;
            trackCount = count;

            for (int i = 0; i < count; i++)
            {
                ArtMeshTrack track = clip.Tracks[i];
                indices[i] = -1;

                if (track == null || motion.TryIndex(track.Path, out int index) == false)
                    continue;

                indices[i] = index;
            }

            return indices;
        }

        private struct AdditivePlay
        {
            public ArtMeshClip Clip;
            public float Time;
            public int Generation;
            public int TrackCount;
            public int[] Indices;
        }
    }
}
