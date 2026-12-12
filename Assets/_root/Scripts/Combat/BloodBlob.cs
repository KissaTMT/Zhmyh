using UnityEngine;

namespace _root.Scripts.Combat
{
    public static class BloodBlob
    {
        private const int SIZE = 32;

        private static Texture2D _texture;

        public static Texture2D Texture
        {
            get
            {
                if (_texture == null)
                    _texture = Create();

                return _texture;
            }
        }

        private static Texture2D Create()
        {
            Texture2D texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
            texture.name = "BloodBlob";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color[] pixels = new Color[SIZE * SIZE];
            float center = (SIZE - 1) * 0.5f;

            for (int y = 0; y < SIZE; y++)
            {
                for (int x = 0; x < SIZE; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - distance);
                    alpha *= alpha;
                    pixels[y * SIZE + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
