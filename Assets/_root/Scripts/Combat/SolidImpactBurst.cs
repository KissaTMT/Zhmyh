using UnityEngine;

namespace _root.Scripts.Combat
{
    public sealed class SolidImpactBurst : MonoBehaviour
    {
        private const int CAPACITY = 48;
        private const int COUNT_MIN = 8;
        private const int COUNT_MAX = 14;
        private const float GRAVITY = 10f;
        private const float SPREAD = 0.55f;
        private const float LIFE_MIN = 0.35f;
        private const float LIFE_MAX = 0.6f;
        private const float SIZE_MIN = 0.04f;
        private const float SIZE_MAX = 0.1f;
        private const float SPEED_MIN = 1.2f;
        private const float SPEED_MAX = 3.2f;

        private static readonly Color _dust = new Color(0.78f, 0.72f, 0.62f, 0.9f);

        private LayerMask _mask;
        private SplatBurst _burst;

        public void Init(Shader shader)
        {
            if (_burst != null)
                return;

            _burst = gameObject.AddComponent<SplatBurst>();
            _burst.Init(shader, _dust, CAPACITY, GRAVITY);
        }

        public void Emit(Vector3 point, Vector3 impulse)
        {
            if (_burst == null)
                return;

            Vector3 normal = SurfaceHit.Normal(point, impulse, _mask);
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

        private void Awake()
        {
            _mask = LayerMask.GetMask("Default", "Hitbox", "Ground");
        }
    }
}
