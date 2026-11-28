using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Перестановка вершин «зеркальная соседка» (только редактор).
    /// Лучи идут от верха по часовой. Отражение по одной оси — луч (shift − k) в том же кольце; сдвиг подбирается так,
    /// чтобы соседка была ближе всего к зеркальному образу. По двум осям это поворот на 180°, обход не меняется, соседка — сама вершина.
    /// Перестановка по одной оси — инволюция и не выворачивает меш.
    /// </summary>
    public static class MirrorPermutation
    {
        public static int Index(int index, int rayCount, int shift)
        {
            if (index <= 0)
                return 0;

            int ray = (index - 1) % rayCount;
            int ring = (index - 1) / rayCount;
            return 1 + ring * rayCount + (((shift - ray) % rayCount) + rayCount) % rayCount;
        }

        /// <summary>Отражение по X. partner[i] = индекс зеркальной соседки вершины i.</summary>
        public static int[] Build(ArtFormsAsset asset, out string error)
        {
            return Build(asset, true, false, out error);
        }

        /// <summary>partner[i] = индекс зеркальной соседки. По X и Y сразу соседка — сама вершина.</summary>
        public static int[] Build(ArtFormsAsset asset, bool mirrorX, bool mirrorY, out string error)
        {
            error = null;
            ArtFormsGeometry geometry = asset != null ? asset.Geometry : null;

            if (geometry == null || geometry.IsValid == false)
            {
                error = "The mesh is not baked.";
                return null;
            }

            ArtFormsTopology topology = asset.Topology;

            if (topology.IsRadialFor(geometry.VertexCount) == false)
            {
                error = "The mesh topology is not radial (Bake again).";
                return null;
            }

            int count = geometry.VertexCount;
            int[] partner = new int[count];

            if (mirrorX && mirrorY)
            {
                for (int i = 0; i < count; i++)
                    partner[i] = i;

                return partner;
            }

            int rayCount = topology.Rays;
            Vector2[] positions = new Vector2[count];

            for (int i = 0; i < count; i++)
                positions[i] = geometry.BasePos[i];

            int shift = FindShift(positions, rayCount, mirrorX, mirrorY);

            for (int i = 0; i < count; i++)
                partner[i] = Index(i, rayCount, shift);

            return partner;
        }

        private static int FindShift(Vector2[] positions, int rayCount, bool mirrorX, bool mirrorY)
        {
            int best = 0;
            float bestError = float.MaxValue;

            for (int shift = 0; shift < rayCount; shift++)
            {
                float error = 0f;

                for (int i = 1; i < positions.Length; i++)
                {
                    float x = mirrorX ? -positions[i].x : positions[i].x;
                    float y = mirrorY ? -positions[i].y : positions[i].y;
                    Vector2 mirrored = new Vector2(x, y);
                    error += (positions[Index(i, rayCount, shift)] - mirrored).sqrMagnitude;
                }

                if (error < bestError)
                {
                    bestError = error;
                    best = shift;
                }
            }

            return best;
        }
    }
}
