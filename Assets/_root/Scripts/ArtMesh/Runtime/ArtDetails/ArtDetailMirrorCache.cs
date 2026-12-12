using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Один зеркальный меш на исходный меш и флаги отражения. Экземпляры держат ссылку.
    /// </summary>
    public static class ArtDetailMirrorCache
    {
        private static readonly List<Slot> _slots = new List<Slot>();

        public static Mesh Acquire(Mesh source, bool flipX, bool flipY)
        {
            if (source == null || (flipX == false && flipY == false))
                return null;

            Vector2[] uv = source.uv;

            if (uv == null || uv.Length == 0)
                return null;

            Vector2 start = uv[0];
            Vector2 end = uv[uv.Length - 1];
            int sourceId = source.GetInstanceID();
            int vertexCount = source.vertexCount;

            for (int i = 0; i < _slots.Count; i++)
            {
                Slot slot = _slots[i];

                if (slot.Matches(sourceId, vertexCount, flipX, flipY, start, end) == false)
                    continue;

                slot.References += 1;
                return slot.Mesh;
            }

            Mesh copy = ArtDetailUvMirror.Copy(source, flipX, flipY);

            if (copy == null)
                return null;

            Slot created = new Slot();
            created.Mesh = copy;
            created.References = 1;
            created.SourceId = sourceId;
            created.VertexCount = vertexCount;
            created.FlipX = flipX;
            created.FlipY = flipY;
            created.UvStart = start;
            created.UvEnd = end;
            _slots.Add(created);
            return copy;
        }

        public static void Release(Mesh mesh)
        {
            if (mesh == null)
                return;

            for (int i = 0; i < _slots.Count; i++)
            {
                Slot slot = _slots[i];

                if (slot.Mesh != mesh)
                    continue;

                slot.References -= 1;

                if (slot.References > 0)
                    return;

                Destroy(slot.Mesh);
                _slots.RemoveAt(i);
                return;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            for (int i = 0; i < _slots.Count; i++)
                Destroy(_slots[i].Mesh);

            _slots.Clear();
        }

        private static void Destroy(Mesh mesh)
        {
            if (mesh == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(mesh);
            else
                Object.DestroyImmediate(mesh);
        }

        private sealed class Slot
        {
            public Mesh Mesh;
            public int References;
            public int SourceId;
            public int VertexCount;
            public bool FlipX;
            public bool FlipY;
            public Vector2 UvStart;
            public Vector2 UvEnd;

            public bool Matches(int sourceId, int vertexCount, bool flipX, bool flipY, Vector2 start, Vector2 end)
            {
                return SourceId == sourceId
                    && VertexCount == vertexCount
                    && FlipX == flipX
                    && FlipY == flipY
                    && UvStart == start
                    && UvEnd == end;
            }
        }
    }
}
