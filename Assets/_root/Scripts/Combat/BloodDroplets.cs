using UnityEngine;

namespace _root.Scripts.Combat
{
    public sealed class BloodDroplets : MonoBehaviour
    {
        private const int CAPACITY = 160;
        private const int COUNT_MIN = 42;
        private const int COUNT_MAX = 68;
        private const float GRAVITY = 14f;
        private const float SPREAD = 0.9f;
        private const float LIFE_MIN = 0.55f;
        private const float LIFE_MAX = 1.15f;
        private const float SIZE_MIN = 0.07f;
        private const float SIZE_MAX = 0.22f;
        private const float SPEED_MIN = 3f;
        private const float SPEED_MAX = 8.5f;

        private static readonly Color _blood = new Color(0.72f, 0.02f, 0.03f, 1f);

        private SplatBurst _burst;

        public void Init(Shader shader)
        {
            if (_burst != null)
                return;

            _burst = gameObject.AddComponent<SplatBurst>();
            _burst.Init(shader, _blood, CAPACITY, GRAVITY);
        }

        public void Emit(Vector3 point, Vector3 normal)
        {
            if (_burst == null)
                return;

            _burst.Play(
                point,
                normal,
                Random.Range(COUNT_MIN, COUNT_MAX + 1),
                SPREAD,
                LIFE_MIN,
                LIFE_MAX,
                SIZE_MIN,
                SIZE_MAX,
                SPEED_MIN,
                SPEED_MAX);
        }
    }
}
