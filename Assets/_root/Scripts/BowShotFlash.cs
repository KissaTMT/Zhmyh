using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts
{
    public sealed class BowShotFlash : MonoBehaviour
    {
        private const int STREAK_COUNT = 3;
        private const int CORE_COUNT = 1;
        private const int CORE_INDEX = 0;
        private const int TEXTURE_SIZE = 32;
        private const int SORTING_ORDER = 14;
        private const float CORE_LIFE = 0.08f;
        private const float STREAK_LIFE = 0.14f;
        private const float CORE_START = 0.35f;
        private const float CORE_END = 1.15f;
        private const float STREAK_WIDTH = 0.22f;
        private const float STREAK_LENGTH_MIN = 1.05f;
        private const float STREAK_LENGTH_MAX = 1.85f;
        private const float STREAK_SPREAD = 0.2f;
        private const float STREAK_GROW_START = 0.35f;
        private const float TRAVEL_PORTION = 0.4f;
        private const float LENGTH_CENTER = 0.5f;
        private const float WEAK_SCALE = 0.7f;
        private const float CAMERA_NUDGE = 0.04f;
        private const float SCALE_EPSILON = 0.0001f;
        private const float DIRECTION_EPSILON_SQR = 0.0001f;
        private const string SHADER_NAME = "Custom/URP/BloodSplat";

        private static readonly Color CORE_COLOR = new Color(1f, 0.95f, 0.86f, 0.95f);
        private static readonly Color STREAK_COLOR = new Color(1f, 0.58f, 0.3f, 0.85f);
        private static readonly Vector2 PIVOT = new Vector2(0.5f, 0.5f);

        private static Sprite _sprite;

        private Spark[] _sparks;
        private Material _material;
        private bool _playing;

        public void Init(Shader shader)
        {
            if (_sparks != null)
                return;

            if (shader == null)
                shader = Shader.Find(SHADER_NAME);

            if (shader == null)
                return;

            Sprite sprite = SharedSprite();
            _material = new Material(shader);
            _material.hideFlags = HideFlags.HideAndDontSave;
            _material.SetTexture("_BaseMap", sprite.texture);
            _material.SetColor("_BaseColor", Color.white);

            int count = STREAK_COUNT + CORE_COUNT;
            _sparks = new Spark[count];

            for (int i = 0; i < count; i++)
                _sparks[i] = CreateSpark(sprite);
        }

        public void Play(Vector3 origin, Vector3 direction, float draw)
        {
            if (_sparks == null)
                return;

            if (direction.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                return;

            Vector3 forward = direction.normalized;
            float scale = Mathf.Lerp(WEAK_SCALE, 1f, Mathf.Clamp01(draw));
            float lossy = LossyScale();
            Vector3 side = Side(forward);
            Vector3 lift = Vector3.Cross(forward, side);

            BeginCore(origin, forward, scale, lossy);
            BeginStreaks(origin, forward, side, lift, scale, lossy);
            _playing = true;
        }

        public void Stop()
        {
            _playing = false;

            if (_sparks == null)
                return;

            for (int i = 0; i < _sparks.Length; i++)
            {
                _sparks[i].Alive = false;
                _sparks[i].Renderer.enabled = false;
            }
        }

        public void Tick(float frameTime)
        {
            if (_playing == false || _sparks == null)
                return;

            if (frameTime < 0f)
                frameTime = -frameTime;

            Camera camera = Camera.main;
            bool alive = false;

            for (int i = 0; i < _sparks.Length; i++)
            {
                if (_sparks[i].Alive == false)
                    continue;

                _sparks[i].Age += frameTime;
                float life = _sparks[i].Life;

                if (life <= 0f || _sparks[i].Age >= life)
                {
                    _sparks[i].Alive = false;
                    _sparks[i].Renderer.enabled = false;
                    continue;
                }

                alive = true;
                Pose(i, _sparks[i].Age / life, camera);
            }

            if (alive == false)
                _playing = false;
        }

        private void OnDestroy()
        {
            if (_material == null)
                return;

            Destroy(_material);
            _material = null;
        }

        private void BeginCore(Vector3 origin, Vector3 forward, float scale, float lossy)
        {
            _sparks[CORE_INDEX].Origin = origin;
            _sparks[CORE_INDEX].Direction = forward;
            _sparks[CORE_INDEX].Life = CORE_LIFE;
            _sparks[CORE_INDEX].Age = 0f;
            _sparks[CORE_INDEX].Width = CORE_START * scale;
            _sparks[CORE_INDEX].Length = CORE_END * scale;
            _sparks[CORE_INDEX].Travel = 0f;
            _sparks[CORE_INDEX].Scale = lossy;
            _sparks[CORE_INDEX].IsCore = true;
            _sparks[CORE_INDEX].Alive = true;
            _sparks[CORE_INDEX].Renderer.enabled = true;
        }

        private void BeginStreaks(Vector3 origin, Vector3 forward, Vector3 side, Vector3 lift, float scale, float lossy)
        {
            for (int i = CORE_INDEX + 1; i < _sparks.Length; i++)
            {
                float sway = Random.Range(-STREAK_SPREAD, STREAK_SPREAD);
                float rise = Random.Range(-STREAK_SPREAD, STREAK_SPREAD);
                Vector3 direction = forward + side * sway + lift * rise;

                if (direction.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                    direction = forward;
                else
                    direction.Normalize();

                float length = Random.Range(STREAK_LENGTH_MIN, STREAK_LENGTH_MAX) * scale;
                _sparks[i].Origin = origin;
                _sparks[i].Direction = direction;
                _sparks[i].Life = STREAK_LIFE;
                _sparks[i].Age = 0f;
                _sparks[i].Width = STREAK_WIDTH * scale;
                _sparks[i].Length = length;
                _sparks[i].Travel = length * lossy * TRAVEL_PORTION;
                _sparks[i].Scale = lossy;
                _sparks[i].IsCore = false;
                _sparks[i].Alive = true;
                _sparks[i].Renderer.enabled = true;
            }
        }

        private void Pose(int index, float t, Camera camera)
        {
            Spark spark = _sparks[index];
            float fade = 1f - t;
            fade *= fade;
            float width = spark.Width;
            float length = spark.Length;
            Vector3 position = spark.Origin;

            if (spark.IsCore)
            {
                float size = Mathf.Lerp(spark.Width, spark.Length, t);
                width = size;
                length = size;
            }
            else
            {
                length = Mathf.Lerp(spark.Length * STREAK_GROW_START, spark.Length, t);
                float worldLength = length * spark.Scale;
                position += spark.Direction * (worldLength * LENGTH_CENTER + spark.Travel * t);
            }

            if (camera != null)
            {
                Vector3 toCamera = camera.transform.position - position;

                if (toCamera.sqrMagnitude > DIRECTION_EPSILON_SQR)
                    position += toCamera.normalized * CAMERA_NUDGE;
            }

            Transform sparkTransform = spark.Transform;
            sparkTransform.localScale = new Vector3(width, length, 1f);
            sparkTransform.SetPositionAndRotation(position, Facing(position, spark.Direction, camera));

            Color color = CORE_COLOR;

            if (spark.IsCore == false)
                color = STREAK_COLOR;

            color.a *= fade;
            spark.Renderer.color = color;
        }

        private float LossyScale()
        {
            float scale = Mathf.Abs(transform.lossyScale.x);

            if (scale <= SCALE_EPSILON)
                return 1f;

            return scale;
        }

        private Spark CreateSpark(Sprite sprite)
        {
            GameObject sparkObject = new GameObject("ShotSpark");
            sparkObject.hideFlags = HideFlags.HideAndDontSave;
            sparkObject.transform.SetParent(transform, false);

            SpriteRenderer renderer = sparkObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = SORTING_ORDER;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;

            Spark spark = new Spark();
            spark.Transform = sparkObject.transform;
            spark.Renderer = renderer;
            return spark;
        }

        private static Quaternion Facing(Vector3 origin, Vector3 along, Camera camera)
        {
            Vector3 toCamera = Vector3.back;

            if (camera != null)
                toCamera = camera.transform.position - origin;

            if (toCamera.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                toCamera = Vector3.back;

            toCamera.Normalize();
            Vector3 up = Vector3.ProjectOnPlane(along, toCamera);

            if (up.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                up = Vector3.up;
            else
                up.Normalize();

            return Quaternion.LookRotation(toCamera, up);
        }

        private static Vector3 Side(Vector3 forward)
        {
            Vector3 side = Vector3.Cross(forward, Vector3.up);

            if (side.sqrMagnitude <= DIRECTION_EPSILON_SQR)
                side = Vector3.Cross(forward, Vector3.right);

            return side.normalized;
        }

        private static Sprite SharedSprite()
        {
            if (_sprite != null)
                return _sprite;

            Texture2D texture = new Texture2D(TEXTURE_SIZE, TEXTURE_SIZE, TextureFormat.RGBA32, false);
            texture.name = "BowShotFlash";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color[] pixels = new Color[TEXTURE_SIZE * TEXTURE_SIZE];
            float center = (TEXTURE_SIZE - 1) * 0.5f;

            for (int y = 0; y < TEXTURE_SIZE; y++)
            {
                for (int x = 0; x < TEXTURE_SIZE; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - distance);
                    alpha *= alpha;
                    pixels[y * TEXTURE_SIZE + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);

            _sprite = Sprite.Create(texture, new Rect(0f, 0f, TEXTURE_SIZE, TEXTURE_SIZE), PIVOT, TEXTURE_SIZE);
            _sprite.name = "BowShotFlash";
            _sprite.hideFlags = HideFlags.HideAndDontSave;
            return _sprite;
        }

        private struct Spark
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector3 Origin;
            public Vector3 Direction;
            public float Life;
            public float Age;
            public float Width;
            public float Length;
            public float Travel;
            public float Scale;
            public bool IsCore;
            public bool Alive;
        }
    }
}
