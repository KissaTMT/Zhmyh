using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Текстура дельт видов: строка на вид, ширина равна числу вершин.
    /// Решётка вида впекается в ту же строку и в ScriptableObject не пишется.
    /// </summary>
    public static class ArtFormsKeyAtlas
    {
        private const int HASH_PRIME = 31;

        private static readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();

        public static Texture2D Get(ArtFormsAsset asset)
        {
            if (asset == null || asset.Views == null || asset.VertexCount <= 0 || asset.Views.Count <= 0)
                return null;

            int id = asset.GetInstanceID();
            int stamp = Stamp(asset);
            Entry entry;

            if (_entries.TryGetValue(id, out entry) && entry.Stamp == stamp && entry.Texture != null)
                return entry.Texture;

            if (entry == null)
            {
                entry = new Entry();
                _entries[id] = entry;
            }

            entry.Stamp = stamp;
            entry.Texture = Build(asset, entry.Texture);
            return entry.Texture;
        }

        private static int Stamp(ArtFormsAsset asset)
        {
            unchecked
            {
                int hash = asset.VertexCount;
                hash = hash * HASH_PRIME + asset.Views.Count;

                for (int i = 0; i < asset.Views.Count; i++)
                    hash = HashView(hash, asset.Views[i]);

                return hash;
            }
        }

        private static int HashView(int hash, ArtFormsView view)
        {
            if (view == null)
                return hash * HASH_PRIME;

            hash = HashPoints(hash, view.VertexDelta);
            hash = HashPoints(hash, view.LatticeDelta);
            return hash;
        }

        private static int HashPoints(int hash, Vector3[] points)
        {
            int length = points != null ? points.Length : 0;
            hash = hash * HASH_PRIME + length;

            for (int i = 0; i < length; i++)
            {
                Vector3 point = points[i];
                hash = hash * HASH_PRIME + point.x.GetHashCode();
                hash = hash * HASH_PRIME + point.y.GetHashCode();
                hash = hash * HASH_PRIME + point.z.GetHashCode();
            }

            return hash;
        }

        private static Texture2D Build(ArtFormsAsset asset, Texture2D current)
        {
            int width = asset.VertexCount;
            int height = asset.Views.Count;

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

            for (int row = 0; row < height; row++)
            {
                ArtFormsView view = asset.Views[row];
                CopyDeltas(deltas, view);
                ArtFormsLatticeBake.Add(asset, deltas, view != null ? view.LatticeDelta : null);
                int rowStart = row * width;

                for (int column = 0; column < width; column++)
                {
                    Vector3 delta = deltas[column];
                    pixels[rowStart + column] = new Vector4(delta.x, delta.y, delta.z, 0f);
                }
            }

            current.SetPixelData(pixels, 0);
            current.Apply(false, false);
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
            public int Stamp = int.MinValue;
        }
    }
}
