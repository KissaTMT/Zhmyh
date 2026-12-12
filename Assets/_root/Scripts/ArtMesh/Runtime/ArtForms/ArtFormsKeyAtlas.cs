using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Текстура дельт видов: строка на вид, ширина равна числу вершин.
    /// Решётка вида впекается в ту же строку. В игре берётся запечённая текстура, без хеша дельт.
    /// </summary>
    public static class ArtFormsKeyAtlas
    {
        private static readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();

        public static Texture2D Get(ArtFormsAsset asset)
        {
            if (asset == null || asset.Views == null || asset.VertexCount <= 0 || asset.Views.Count <= 0)
                return null;

            if (Application.isPlaying && asset.HasFreshAtlas)
                return asset.BakedAtlas;

            int id = asset.GetInstanceID();
            int stamp = asset.DataVersion;
            Entry entry;

            if (_entries.TryGetValue(id, out entry) && entry.Stamp == stamp && entry.Texture != null)
                return entry.Texture;

            if (entry == null)
            {
                entry = new Entry();
                _entries[id] = entry;
            }

            entry.Stamp = stamp;
            entry.Texture = Build(asset, entry);
            return entry.Texture;
        }

        public static Vector3[] Deltas(ArtFormsAsset asset)
        {
            if (asset == null)
                return null;

            if (Application.isPlaying && asset.HasFreshAtlas && asset.BakedDeltas != null && asset.BakedDeltas.Length > 0)
                return asset.BakedDeltas;

            Get(asset);
            Entry entry;

            if (_entries.TryGetValue(asset.GetInstanceID(), out entry) == false)
                return null;

            return entry.Deltas;
        }

        public static void Rebuild(ArtFormsAsset asset)
        {
            if (asset == null)
                return;

            int id = asset.GetInstanceID();
            Entry entry;

            if (_entries.TryGetValue(id, out entry) == false)
            {
                entry = new Entry();
                _entries[id] = entry;
            }

            entry.Stamp = int.MinValue;
            Get(asset);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            foreach (KeyValuePair<int, Entry> pair in _entries)
                Destroy(pair.Value.Texture);

            _entries.Clear();
        }

        private static Texture2D Build(ArtFormsAsset asset, Entry entry)
        {
            int width = asset.VertexCount;
            int height = asset.Views.Count;
            Texture2D current = entry.Texture;

            if (current == null || current.width != width || current.height != height)
            {
                Destroy(current);
                current = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                    name = "ArtFormsKeyAtlas"
                };
            }

            Vector4[] pixels = new Vector4[width * height];
            Vector3[] deltas = new Vector3[width];
            Vector3[] baked = new Vector3[width * height];

            for (int row = 0; row < height; row++)
            {
                ArtFormsView view = asset.Views[row];
                CopyDeltas(deltas, view);
                ArtFormsLatticeBake.Add(asset, deltas, view != null ? view.LatticeDelta : null);
                int rowStart = row * width;

                for (int column = 0; column < width; column++)
                {
                    Vector3 delta = deltas[column];
                    baked[rowStart + column] = delta;
                    pixels[rowStart + column] = new Vector4(delta.x, delta.y, delta.z, 0f);
                }
            }

            current.SetPixelData(pixels, 0);
            current.Apply(false, false);
            entry.Deltas = baked;
            return current;
        }

        private static void CopyDeltas(Vector3[] deltas, ArtFormsView view)
        {
            Vector3[] source = view != null ? view.VertexDelta : null;

            for (int column = 0; column < deltas.Length; column++)
            {
                if (source != null && column < source.Length)
                    deltas[column] = source[column];
                else
                    deltas[column] = Vector3.zero;
            }
        }

        private static void Destroy(Texture2D texture)
        {
            if (texture == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(texture);
            else
                UnityEngine.Object.DestroyImmediate(texture);
        }

        private sealed class Entry
        {
            public Texture2D Texture;
            public Vector3[] Deltas;
            public int Stamp = int.MinValue;
        }
    }
}
