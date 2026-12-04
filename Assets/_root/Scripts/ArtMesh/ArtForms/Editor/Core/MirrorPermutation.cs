using System.Collections.Generic;

using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Перестановка вершин «зеркальная соседка» (только редактор).
    /// Лучи идут от верха по часовой. Отражение по одной оси — луч (shift − k) в том же кольце; сдвиг подбирается так,
    /// чтобы соседка была ближе всего к зеркальному образу. По двум осям это поворот на 180°, обход не меняется, соседка — сама вершина.
    /// Если радиальной раскладки нет, открытый веер сажает вершины на отражённый контур в обратном порядке:
    /// отражение само по себе выворачивает обход, обратная посадка его сохраняет. Иначе соседки ищутся по позиции.
    /// Вершины поверх радиальной сетки (перегородка) отражаются по позиции: лежащие на оси зеркала остаются собой.
    /// Перестановка по одной оси — инволюция и не выворачивает меш.
    /// </summary>
    public static class MirrorPermutation
    {
        private const int FAN_CENTER = 0;
        private const int TRIANGLE_STRIDE = 3;
        private const int MIN_CONTOUR = 3;
        private const float REFLECT_EPSILON = 1e-8f;
        private const float PARTNER_DISTANCE = 0.05f;
        private const float PARTNER_DISTANCE_SQR = PARTNER_DISTANCE * PARTNER_DISTANCE;
        private const float EXTRA_FRACTION = 0.08f;
        private const float PAIR_FRACTION = 0.35f;

        public static int Index(int index, int rayCount, int shift)
        {
            if (index <= 0)
                return 0;

            int ray = (index - 1) % rayCount;
            int ring = (index - 1) / rayCount;
            return 1 + ring * rayCount + (((shift - ray) % rayCount) + rayCount) % rayCount;
        }

        /// <summary>Отражение по X через начало детали. partner[i] = индекс зеркальной соседки вершины i.</summary>
        public static int[] Build(ArtFormsAsset asset, out string error)
        {
            return Build(asset, true, false, MirrorFrame.PartOrigin, out error);
        }

        /// <summary>partner[i] = индекс зеркальной соседки. По X и Y сразу соседка — сама вершина.</summary>
        public static int[] Build(ArtFormsAsset asset, bool mirrorX, bool mirrorY, out string error)
        {
            return Build(asset, mirrorX, mirrorY, MirrorFrame.PartOrigin, out error);
        }

        /// <summary>То же, но отражение считается вокруг заданных осей, а не только через (0, 0).</summary>
        public static int[] Build(ArtFormsAsset asset, bool mirrorX, bool mirrorY, MirrorFrame frame, out string error)
        {
            error = null;
            ArtFormsGeometry geometry = asset != null ? asset.Geometry : null;

            if (geometry == null || geometry.IsValid == false)
            {
                error = "The mesh is not built.";
                return null;
            }

            int count = geometry.VertexCount;
            int[] partner = new int[count];

            if (mirrorX == false && mirrorY == false)
            {
                error = "Pick at least one mirror axis.";
                return null;
            }

            if (mirrorX && mirrorY)
            {
                for (int i = 0; i < count; i++)
                    partner[i] = i;

                return partner;
            }

            Vector2[] positions = new Vector2[count];

            for (int i = 0; i < count; i++)
                positions[i] = geometry.BasePos[i];

            ArtFormsTopology topology = asset.Topology;
            int rayCount = topology != null ? topology.Rays : 0;
            int ringCount = topology != null ? topology.Rings : 0;
            int radialCount = 1 + rayCount * ringCount;
            bool radial = rayCount > 0 && ringCount > 0 && count >= radialCount;

            if (radial)
            {
                int shift = FindShift(positions, rayCount, radialCount, frame, mirrorX, mirrorY);

                for (int i = 0; i < radialCount; i++)
                    partner[i] = Index(i, rayCount, shift);

                float limit = frame.IsPartOrigin
                    ? PARTNER_DISTANCE
                    : Mathf.Max(PARTNER_DISTANCE, BoundsDiagonal(positions, count) * EXTRA_FRACTION);
                PairExtras(positions, partner, radialCount, frame, mirrorX, mirrorY, limit * limit);
                return partner;
            }

            if (TrySeatOpenContour(geometry.Triangles, count, partner))
                return partner;

            PairByPosition(positions, partner, frame, mirrorX, mirrorY);
            return partner;
        }

        /// <summary>Соседки по отражённой позиции. Для узлов решётки, когда оси сдвинуты с начала детали.</summary>
        public static void PairByReflection(Vector2[] positions, MirrorFrame frame, bool mirrorX, bool mirrorY, int[] partner)
        {
            if (positions == null || partner == null || partner.Length < positions.Length)
                return;

            if (mirrorX == false && mirrorY == false)
            {
                for (int i = 0; i < positions.Length; i++)
                    partner[i] = i;

                return;
            }

            PairByPosition(positions, partner, frame, mirrorX, mirrorY);
        }

        /// <summary>
        /// Веер от вершины 0 без пары на другой стороне. Контур отражается, вершины садятся на него с конца к началу.
        /// </summary>
        private static bool TrySeatOpenContour(int[] triangles, int vertexCount, int[] partner)
        {
            List<int> rim;

            if (TryOpenRim(triangles, vertexCount, out rim) == false)
                return false;

            if (rim.Count != vertexCount - 1)
                return false;

            partner[FAN_CENTER] = FAN_CENTER;
            int last = rim.Count - 1;

            for (int i = 0; i < rim.Count; i++)
                partner[rim[i]] = rim[last - i];

            return true;
        }

        private static bool TryOpenRim(int[] triangles, int vertexCount, out List<int> rim)
        {
            rim = null;
            Dictionary<int, int> next = new Dictionary<int, int>();
            HashSet<int> destinations = new HashSet<int>();

            if (triangles == null || triangles.Length < TRIANGLE_STRIDE)
                return false;

            for (int triangle = 0; triangle < triangles.Length; triangle += TRIANGLE_STRIDE)
            {
                int from;
                int to;

                if (Spoke(triangles[triangle], triangles[triangle + 1], triangles[triangle + 2], out from, out to) == false)
                    return false;

                if (from <= FAN_CENTER || to <= FAN_CENTER || from >= vertexCount || to >= vertexCount)
                    return false;

                if (next.ContainsKey(from))
                    return false;

                next.Add(from, to);
                destinations.Add(to);
            }

            int start = -1;

            foreach (KeyValuePair<int, int> edge in next)
            {
                if (destinations.Contains(edge.Key))
                    continue;

                if (start >= 0)
                    return false;

                start = edge.Key;
            }

            if (start < 0)
                return false;

            List<int> chain = new List<int>();
            HashSet<int> seen = new HashSet<int>();
            int cursor = start;

            while (seen.Add(cursor))
            {
                chain.Add(cursor);

                if (next.TryGetValue(cursor, out int following) == false)
                    break;

                cursor = following;
            }

            if (chain.Count < MIN_CONTOUR)
                return false;

            rim = chain;
            return true;
        }

        private static bool Spoke(int a, int b, int c, out int from, out int to)
        {
            from = -1;
            to = -1;

            if (a == FAN_CENTER)
            {
                from = b;
                to = c;
                return from != FAN_CENTER && to != FAN_CENTER;
            }

            if (b == FAN_CENTER)
            {
                from = c;
                to = a;
                return from != FAN_CENTER && to != FAN_CENTER;
            }

            if (c == FAN_CENTER)
            {
                from = a;
                to = b;
                return from != FAN_CENTER && to != FAN_CENTER;
            }

            return false;
        }

        private static int FindShift(Vector2[] positions, int rayCount, int radialCount, MirrorFrame frame, bool mirrorX, bool mirrorY)
        {
            int best = 0;
            float bestError = float.MaxValue;

            for (int shift = 0; shift < rayCount; shift++)
            {
                float error = 0f;

                for (int i = 1; i < radialCount; i++)
                {
                    Vector2 mirrored = frame.Reflect(positions[i], mirrorX, mirrorY);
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

        private static void PairExtras(Vector2[] positions, int[] partner, int radialCount, MirrorFrame frame, bool mirrorX, bool mirrorY, float limitSqr)
        {
            bool[] taken = new bool[positions.Length];

            for (int i = 0; i < radialCount; i++)
                taken[partner[i]] = true;

            for (int i = radialCount; i < positions.Length; i++)
            {
                if (taken[i])
                    continue;

                Vector2 target = frame.Reflect(positions[i], mirrorX, mirrorY);
                int best = i;
                float bestDistance = (positions[i] - target).sqrMagnitude;

                for (int j = radialCount; j < positions.Length; j++)
                {
                    if (taken[j])
                        continue;

                    float distance = (positions[j] - target).sqrMagnitude;

                    if (distance + REFLECT_EPSILON >= bestDistance)
                        continue;

                    bestDistance = distance;
                    best = j;
                }

                if (bestDistance > limitSqr)
                    best = i;

                partner[i] = best;
                partner[best] = i;
                taken[i] = true;
                taken[best] = true;
            }
        }

        private static void PairByPosition(Vector2[] positions, int[] partner, MirrorFrame frame, bool mirrorX, bool mirrorY)
        {
            int count = positions.Length;
            bool[] taken = new bool[count];

            for (int i = 0; i < count; i++)
            {
                Vector2 target = frame.Reflect(positions[i], mirrorX, mirrorY);
                int best = i;
                float bestDistance = (positions[i] - target).sqrMagnitude;

                for (int j = 0; j < count; j++)
                {
                    if (j == i)
                        continue;

                    float distance = (positions[j] - target).sqrMagnitude;

                    if (distance + REFLECT_EPSILON >= bestDistance)
                        continue;

                    bestDistance = distance;
                    best = j;
                }

                if (best != i)
                    continue;

                partner[i] = i;
                taken[i] = true;
            }

            float limit = Mathf.Max(PARTNER_DISTANCE, BoundsDiagonal(positions, count) * PAIR_FRACTION);
            float limitCost = limit * limit * 2f;
            List<PartnerCandidate> candidates = new List<PartnerCandidate>();

            for (int i = 0; i < count; i++)
            {
                if (taken[i])
                    continue;

                Vector2 target = frame.Reflect(positions[i], mirrorX, mirrorY);

                for (int j = i + 1; j < count; j++)
                {
                    if (taken[j])
                        continue;

                    Vector2 other = frame.Reflect(positions[j], mirrorX, mirrorY);
                    float cost = (positions[j] - target).sqrMagnitude + (positions[i] - other).sqrMagnitude;

                    if (cost > limitCost)
                        continue;

                    candidates.Add(new PartnerCandidate(i, j, cost));
                }
            }

            candidates.Sort(CompareCost);

            for (int n = 0; n < candidates.Count; n++)
            {
                PartnerCandidate candidate = candidates[n];

                if (taken[candidate.First] || taken[candidate.Second])
                    continue;

                partner[candidate.First] = candidate.Second;
                partner[candidate.Second] = candidate.First;
                taken[candidate.First] = true;
                taken[candidate.Second] = true;
            }

            for (int i = 0; i < count; i++)
            {
                if (taken[i])
                    continue;

                partner[i] = i;
            }
        }

        private static float BoundsDiagonal(Vector2[] positions, int count)
        {
            if (count <= 0)
                return 0f;

            float minX = positions[0].x;
            float minY = positions[0].y;
            float maxX = minX;
            float maxY = minY;

            for (int i = 1; i < count; i++)
            {
                float x = positions[i].x;
                float y = positions[i].y;

                if (x < minX)
                    minX = x;

                if (y < minY)
                    minY = y;

                if (x > maxX)
                    maxX = x;

                if (y > maxY)
                    maxY = y;
            }

            float spanX = maxX - minX;
            float spanY = maxY - minY;
            return Mathf.Sqrt(spanX * spanX + spanY * spanY);
        }

        private static int CompareCost(PartnerCandidate left, PartnerCandidate right)
        {
            return left.Cost.CompareTo(right.Cost);
        }

        private struct PartnerCandidate
        {
            public readonly int First;
            public readonly int Second;
            public readonly float Cost;

            public PartnerCandidate(int first, int second, float cost)
            {
                First = first;
                Second = second;
                Cost = cost;
            }
        }
    }
}
