using UnityEngine;

namespace _root.Scripts.Brains.AI
{
    public sealed class WhistleTone
    {
        private const int SAMPLE_RATE = 44100;
        private const float DURATION = 0.62f;
        private const float FIRST_NOTE = 880f;
        private const float SECOND_NOTE = 1320f;
        private const float SPLIT = 0.28f;
        private const float ATTACK = 0.02f;
        private const float RELEASE = 0.08f;
        private const float VOLUME = 0.55f;
        private const float SPATIAL = 1f;

        private static AudioClip _clip;

        private AudioSource _source;
        private bool _played;

        public bool IsFinished => _played && _source != null && _source.isPlaying == false;

        public void Play(Transform host)
        {
            if (_played || host == null)
                return;

            if (_source == null)
            {
                _source = host.gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = SPATIAL;
                _source.volume = VOLUME;
                _source.dopplerLevel = 0f;
                _source.clip = Clip();
            }

            _source.Play();
            _played = true;
        }

        public void Stop()
        {
            if (_source != null)
                _source.Stop();

            _played = false;
        }

        private static AudioClip Clip()
        {
            if (_clip != null)
                return _clip;

            int count = (int)(SAMPLE_RATE * DURATION);
            float[] samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                float time = i / (float)SAMPLE_RATE;
                float frequency = time < SPLIT ? FIRST_NOTE : SECOND_NOTE;
                samples[i] = Mathf.Sin(Mathf.PI * 2f * frequency * time) * Envelope(time);
            }

            _clip = AudioClip.Create("Whistle", count, 1, SAMPLE_RATE, false);
            _clip.SetData(samples, 0);
            return _clip;
        }

        private static float Envelope(float time)
        {
            if (time < ATTACK)
                return time / ATTACK;

            float tail = DURATION - RELEASE;

            if (time > tail)
                return Mathf.Clamp01((DURATION - time) / RELEASE);

            return 1f;
        }
    }
}
