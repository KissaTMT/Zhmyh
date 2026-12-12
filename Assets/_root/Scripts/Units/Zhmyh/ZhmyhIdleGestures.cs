using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEngine;

namespace _root.Scripts.Units.Zhmyh
{
    /// <summary>
    /// Паузы моргания, ушей и потягивания, пока Жмых стоит.
    /// Состояние покоя только вызывает тик.
    /// </summary>
    public sealed class ZhmyhIdleGestures
    {
        private const float BLINK_FIRST = 0.7f;
        private const float BLINK_GAP_MIN = 2.4f;
        private const float BLINK_GAP_MAX = 5.2f;
        private const float BLINK_DOUBLE_CHANCE = 0.35f;
        private const float BLINK_DOUBLE_GAP = 0.09f;
        private const float EAR_FIRST = 1.3f;
        private const float EAR_GAP_MIN = 2.8f;
        private const float EAR_GAP_MAX = 6.2f;
        private const float STRETCH_FIRST = 5f;
        private const float STRETCH_GAP_MIN = 8f;
        private const float STRETCH_GAP_MAX = 14f;
        private const float MIN_SPEED = 0.0001f;

        private readonly ArtMeshPlayer _view;
        private float _blinkWait = BLINK_FIRST;
        private float _earWait = EAR_FIRST;
        private float _stretchWait = STRETCH_FIRST;
        private int _blinksLeft;
        private bool _stretching;

        public ZhmyhIdleGestures(ArtMeshPlayer view)
        {
            _view = view;
        }

        public void Reset()
        {
            _blinkWait = BLINK_FIRST;
            _earWait = EAR_FIRST;
            _stretchWait = STRETCH_FIRST;
            _blinksLeft = 0;
            _stretching = false;
        }

        public void Tick(float delta)
        {
            if (_view == null)
                return;

            TickBlink(delta);
            TickEar(delta);
            TickStretch(delta);
        }

        private void TickBlink(float delta)
        {
            if (_view.Blink == null)
                return;

            _blinkWait -= delta;

            if (_blinkWait > 0f)
                return;

            _view.PlayAdditive(_view.Blink);
            float length = ClipLength(_view.Blink);

            if (_blinksLeft > 0)
            {
                _blinksLeft = 0;
                _blinkWait = length + Random.Range(BLINK_GAP_MIN, BLINK_GAP_MAX);
                return;
            }

            if (Random.value < BLINK_DOUBLE_CHANCE)
            {
                _blinksLeft = 1;
                _blinkWait = length + BLINK_DOUBLE_GAP;
                return;
            }

            _blinkWait = length + Random.Range(BLINK_GAP_MIN, BLINK_GAP_MAX);
        }

        private void TickEar(float delta)
        {
            if (_view.Ear == null)
                return;

            _earWait -= delta;

            if (_earWait > 0f)
                return;

            _view.PlayAdditive(_view.Ear);
            _earWait = ClipLength(_view.Ear) + Random.Range(EAR_GAP_MIN, EAR_GAP_MAX);
        }

        private void TickStretch(float delta)
        {
            if (_view.Stretch == null)
                return;

            _stretchWait -= delta;

            if (_stretchWait > 0f)
                return;

            if (_stretching)
            {
                _stretching = false;
                _view.Crossfade(_view.Idle);
                _stretchWait = Random.Range(STRETCH_GAP_MIN, STRETCH_GAP_MAX);
                return;
            }

            _view.Crossfade(_view.Stretch);
            _stretching = true;
            _stretchWait = ClipLength(_view.Stretch);
        }

        private static float ClipLength(ArtMeshClip clip)
        {
            float speed = clip.PlaybackSpeed;

            if (speed < MIN_SPEED)
                speed = MIN_SPEED;

            return clip.Duration / speed;
        }
    }
}
