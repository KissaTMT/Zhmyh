using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.Combat
{
    public sealed class SplatBurst : MonoBehaviour
    {
        private const float LIFT = 0.04f;
        private const float DIRECTION_EPSILON = 0.0001f;

        private static Mesh _quad;

        private Transform[] _drops;
        private Vector3[] _velocities;
        private float[] _lives;
        private float[] _spins;
        private int _capacity;
        private int _cursor;
        private float _gravity;

        public void Init(Shader shader, Color color, int capacity, float gravity)
        {
            if (_drops != null || shader == null || capacity <= 0)
                return;

            _capacity = capacity;
            _gravity = gravity;
            _drops = new Transform[capacity];
            _velocities = new Vector3[capacity];
            _lives = new float[capacity];
            _spins = new float[capacity];

            Material material = new Material(shader);
            material.hideFlags = HideFlags.HideAndDontSave;
            material.SetTexture("_BaseMap", BloodBlob.Texture);
            material.SetColor("_BaseColor", color);

            for (int i = 0; i < capacity; i++)
                _drops[i] = CreateDrop(material);
        }

        public void Play(
            Vector3 point,
            Vector3 normal,
            int count,
            float spread,
            float minLife,
            float maxLife,
            float minSize,
            float maxSize,
            float minSpeed,
            float maxSpeed)
        {
            if (_drops == null || count <= 0)
                return;

            Vector3 outward = normal.sqrMagnitude <= DIRECTION_EPSILON ? Vector3.up : normal.normalized;
            Vector3 origin = point + outward * LIFT;

            for (int i = 0; i < count; i++)
            {
                int index = _cursor;
                _cursor = (_cursor + 1) % _capacity;
                Vector3 direction = outward + Random.insideUnitSphere * spread;

                if (direction.sqrMagnitude <= DIRECTION_EPSILON)
                    direction = outward;
                else
                    direction.Normalize();

                _velocities[index] = direction * Random.Range(minSpeed, maxSpeed);
                _lives[index] = Random.Range(minLife, maxLife);
                _spins[index] = Random.Range(-240f, 240f);

                Transform drop = _drops[index];
                drop.position = origin;
                drop.rotation = Quaternion.LookRotation(direction, Vector3.up);
                float size = Random.Range(minSize, maxSize);
                drop.localScale = new Vector3(size, size, size);
                drop.gameObject.SetActive(true);
            }
        }

        private void Update()
        {
            if (_drops == null)
                return;

            float step = Time.deltaTime;
            Vector3 gravity = Vector3.down * _gravity * step;

            for (int i = 0; i < _capacity; i++)
            {
                if (_lives[i] <= 0f)
                    continue;

                _lives[i] -= step;

                if (_lives[i] <= 0f)
                {
                    _drops[i].gameObject.SetActive(false);
                    continue;
                }

                _velocities[i] += gravity;
                _drops[i].position += _velocities[i] * step;
                _drops[i].Rotate(0f, _spins[i] * step, 0f, Space.World);
            }
        }

        private Transform CreateDrop(Material material)
        {
            GameObject drop = new GameObject("BloodDrop");
            drop.transform.SetParent(transform, false);
            MeshFilter filter = drop.AddComponent<MeshFilter>();
            filter.sharedMesh = Quad();
            MeshRenderer renderer = drop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            drop.SetActive(false);
            return drop.transform;
        }

        private static Mesh Quad()
        {
            if (_quad != null)
                return _quad;

            _quad = new Mesh();
            _quad.name = "BloodDropQuad";
            _quad.hideFlags = HideFlags.HideAndDontSave;
            _quad.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            _quad.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            _quad.colors = new Color[] { Color.white, Color.white, Color.white, Color.white };
            _quad.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
            _quad.RecalculateNormals();
            _quad.UploadMeshData(true);
            return _quad;
        }
    }
}
