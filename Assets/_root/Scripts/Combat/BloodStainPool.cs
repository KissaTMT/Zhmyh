using UnityEngine;
using UnityEngine.Rendering;

namespace _root.Scripts.Combat
{
    public sealed class BloodStainPool : MonoBehaviour
    {
        private const int CAPACITY = 160;
        private const float BIAS = 0.008f;
        private const float SIZE_MIN = 0.18f;
        private const float SIZE_MAX = 0.42f;
        private const float SCALE_EPSILON = 0.0001f;
        private const float NORMAL_EPSILON = 0.0001f;
        private const float UP_DOT = 0.99f;

        private static readonly Color _blood = new Color(0.42f, 0.02f, 0.03f, 0.9f);

        private static Mesh _quad;

        private Material _material;
        private Slot[] _slots;
        private int _cursor;

        public void Init(Shader shader)
        {
            if (_slots != null || shader == null)
                return;

            _material = new Material(shader);
            _material.hideFlags = HideFlags.HideAndDontSave;
            _material.SetTexture("_BaseMap", BloodBlob.Texture);
            _material.SetColor("_BaseColor", _blood);

            _slots = new Slot[CAPACITY];

            for (int i = 0; i < CAPACITY; i++)
                _slots[i].Transform = CreateQuad();
        }

        public int Place(Vector3 point, Vector3 normal, Transform host)
        {
            if (_slots == null || normal.sqrMagnitude <= NORMAL_EPSILON)
                return 0;

            int index = _cursor;
            _cursor = (_cursor + 1) % CAPACITY;
            Slot slot = _slots[index];

            if (slot.Transform == null)
                slot.Transform = CreateQuad();

            int generation = slot.Generation + 1;

            if (generation <= 0)
                generation = 1;

            slot.Generation = generation;
            _slots[index] = slot;

            Transform stain = slot.Transform;
            Vector3 seat = point + normal * BIAS;
            Quaternion rotation = WorldRotation(normal);

            if (host == null)
            {
                stain.SetParent(transform, true);
                stain.position = seat;
                stain.rotation = rotation;
                float size = Random.Range(SIZE_MIN, SIZE_MAX);
                stain.localScale = new Vector3(size, size, size);
            }
            else
            {
                stain.SetParent(host, false);
                stain.localPosition = host.InverseTransformPoint(seat);
                stain.localRotation = Quaternion.Inverse(host.rotation) * rotation;
                stain.localScale = LocalScale(host.lossyScale.x);
            }

            stain.gameObject.SetActive(true);
            return generation * CAPACITY + index;
        }

        public void Release(int id)
        {
            if (_slots == null || id <= 0)
                return;

            int index = id % CAPACITY;
            int generation = id / CAPACITY;

            if (index < 0 || index >= CAPACITY)
                return;

            if (_slots[index].Generation != generation)
                return;

            if (_slots[index].Transform == null)
                return;

            _slots[index].Transform.gameObject.SetActive(false);
        }

        private Transform CreateQuad()
        {
            GameObject quad = new GameObject("BloodStain");
            quad.transform.SetParent(transform, false);
            MeshFilter filter = quad.AddComponent<MeshFilter>();
            filter.sharedMesh = Quad();
            MeshRenderer renderer = quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            quad.SetActive(false);
            return quad.transform;
        }

        private static Vector3 LocalScale(float lossy)
        {
            if (lossy <= SCALE_EPSILON)
                lossy = 1f;

            float local = Random.Range(SIZE_MIN, SIZE_MAX) / lossy;
            return new Vector3(local, local, local);
        }

        private static Quaternion WorldRotation(Vector3 normal)
        {
            Vector3 forward = normal.normalized;
            Vector3 up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > UP_DOT ? Vector3.forward : Vector3.up;
            float spin = Random.Range(0f, 360f);
            return Quaternion.LookRotation(forward, up) * Quaternion.AngleAxis(spin, Vector3.forward);
        }

        private static Mesh Quad()
        {
            if (_quad != null)
                return _quad;

            _quad = new Mesh();
            _quad.name = "BloodStainQuad";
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
            _quad.colors = new Color[]
            {
                Color.white,
                Color.white,
                Color.white,
                Color.white
            };
            _quad.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
            _quad.RecalculateNormals();
            _quad.UploadMeshData(true);
            return _quad;
        }

        private struct Slot
        {
            public Transform Transform;
            public int Generation;
        }
    }
}
