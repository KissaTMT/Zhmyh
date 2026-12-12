using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Один набор буферов обводки на ассет. Экземпляр держит ссылку и отпускает её в Dispose.
    /// </summary>
    public static class ArtFormsOutlineCache
    {
        private static readonly Dictionary<int, Slot> _slots = new Dictionary<int, Slot>();

        public static void Acquire(int assetId)
        {
            Slot slot;

            if (_slots.TryGetValue(assetId, out slot) == false)
            {
                slot = new Slot();
                _slots[assetId] = slot;
            }

            slot.References += 1;
        }

        public static void Release(int assetId)
        {
            Slot slot;

            if (_slots.TryGetValue(assetId, out slot) == false)
                return;

            slot.References -= 1;

            if (slot.References > 0)
                return;

            slot.Outline.Dispose();
            _slots.Remove(assetId);
        }

        public static void Bind(ArtFormsAsset asset, Mesh mesh, Vector3[] vertices, int[] triangles, bool[] outlined, MaterialPropertyBlock block)
        {
            if (asset == null || block == null)
                return;

            int id = asset.GetInstanceID();
            Slot slot;

            if (_slots.TryGetValue(id, out slot) == false)
            {
                slot = new Slot();
                _slots[id] = slot;
            }

            if (asset.HasFreshOutline)
                slot.Outline.UploadPrepared(asset.BakedOutlineVertices, asset.BakedOutlineTriangles, asset.BakedOutlineTriangleCount, block);
            else
                slot.Outline.Upload(mesh, vertices, triangles, outlined, block);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            foreach (KeyValuePair<int, Slot> pair in _slots)
                pair.Value.Outline.Dispose();

            _slots.Clear();
        }

        private sealed class Slot
        {
            public readonly ArtFormsOutline Outline = new ArtFormsOutline();
            public int References;
        }
    }
}
