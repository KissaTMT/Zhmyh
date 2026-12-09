using UnityEngine;

namespace _root.Scripts.Environment.Editor
{
    public sealed class ClearingMeshes
    {
        public Mesh Floor;
        public Mesh Colonnade;
        public Mesh Block;
        public Mesh[] Trunks;
        public Mesh Forest;
    }

    public static class ClearingGeometry
    {
        private const int FloorRings = 28;
        private const int FloorSegments = 64;
        private const int TrunkSides = 5;
        private const float TrunkRadiusScaleMin = 0.78f;
        private const float TrunkRadiusScaleSpan = 0.4f;
        private const float BlockYaw = 0.4f;
        private const float RingFooting = 0.4f;

        private static readonly Vector3[] TrunkPositions =
        {
            new Vector3(-6f, 0f, -5f),
            new Vector3(7f, 0f, 2f),
            new Vector3(-5f, 0f, 8f)
        };

        private static readonly float[] TrunkHeights = { 9f, 7.5f, 11f };
        private static readonly float[] TrunkRadii = { 0.55f, 0.42f, 0.7f };

        public static ClearingMeshes Build()
        {
            ClearingMeshes meshes = new ClearingMeshes();
            meshes.Floor = BuildFloor();
            meshes.Colonnade = BuildColonnade();
            meshes.Block = BuildBlock();
            meshes.Trunks = BuildTrunks();
            meshes.Forest = BuildForest();
            return meshes;
        }

        private static Mesh BuildFloor()
        {
            ClearingMeshDraft draft = new ClearingMeshDraft();
            float centerHeight = ClearingPalette.GroundHeight(0f, 0f);
            int center = draft.AddVertex(new Vector3(0f, centerHeight, 0f), Vector3.up, Uv(0f, 0f), ClearingPalette.GroundColor(0f, 0f));
            int[,] rings = new int[FloorRings, FloorSegments];

            for (int ring = 1; ring <= FloorRings; ring++)
            {
                float radius = ClearingPalette.FloorRadius * ring / FloorRings;

                for (int segment = 0; segment < FloorSegments; segment++)
                {
                    float angle = segment * Mathf.PI * 2f / FloorSegments;
                    float x = Mathf.Sin(angle) * radius;
                    float z = Mathf.Cos(angle) * radius;
                    float height = ClearingPalette.GroundHeight(x, z);
                    rings[ring - 1, segment] = draft.AddVertex(new Vector3(x, height, z), Vector3.up, Uv(x, z), ClearingPalette.GroundColor(x, z));
                }
            }

            for (int segment = 0; segment < FloorSegments; segment++)
            {
                int next = (segment + 1) % FloorSegments;
                draft.AddTriangle(center, rings[0, segment], rings[0, next]);
            }

            for (int ring = 1; ring < FloorRings; ring++)
            {
                for (int segment = 0; segment < FloorSegments; segment++)
                {
                    int next = (segment + 1) % FloorSegments;
                    int innerCurrent = rings[ring - 1, segment];
                    int innerNext = rings[ring - 1, next];
                    int outerCurrent = rings[ring, segment];
                    int outerNext = rings[ring, next];
                    draft.AddTriangle(innerCurrent, outerCurrent, outerNext);
                    draft.AddTriangle(innerCurrent, outerNext, innerNext);
                }
            }

            return draft.ToMesh("Floor");
        }

        private static Mesh BuildColonnade()
        {
            ClearingMeshDraft draft = new ClearingMeshDraft();
            float step = Mathf.PI * 2f / ClearingPalette.PierCount;
            float bottom = ClearingPalette.FloorTop - ClearingPalette.PierEmbed;
            Vector2[] profile = Octagon(ClearingPalette.PierHalfWidth, ClearingPalette.PierHalfDepth, ClearingPalette.PierChamfer);
            Vector3[] positions = new Vector3[ClearingPalette.PierCount];

            for (int pier = 0; pier < ClearingPalette.PierCount; pier++)
            {
                float angle = pier * step + step * 0.5f;
                positions[pier] = new Vector3(Mathf.Sin(angle) * ClearingPalette.ColonnadeRadius, 0f, Mathf.Cos(angle) * ClearingPalette.ColonnadeRadius);
                AddUprightPrism(draft, positions[pier], angle, profile, bottom, ClearingPalette.PierHeights[pier], Color.white);
            }

            for (int pier = 0; pier < ClearingPalette.PierCount; pier++)
            {
                int next = (pier + 1) % ClearingPalette.PierCount;
                float height = Mathf.Min(ClearingPalette.PierHeights[pier], ClearingPalette.PierHeights[next]);

                if (height < ClearingPalette.BeamMinimumHeight)
                {
                    continue;
                }

                float centerY = height - ClearingPalette.BeamThickness * 0.5f;
                Vector3 start = positions[pier] + Vector3.up * centerY;
                Vector3 end = positions[next] + Vector3.up * centerY;
                AddBeam(draft, start, end, Color.white);
            }

            return draft.ToMesh("Colonnade");
        }

        private static Mesh BuildBlock()
        {
            ClearingMeshDraft draft = new ClearingMeshDraft();
            Vector3 position = new Vector3(3.4f, 0f, -3f);
            float ground = ClearingPalette.GroundHeight(position.x, position.z);
            Vector2[] profile = Octagon(ClearingPalette.BlockHalfWidth, ClearingPalette.BlockHalfDepth, ClearingPalette.BlockChamfer);
            AddUprightPrism(draft, position, BlockYaw, profile, ground, ground + ClearingPalette.BlockHeight, Color.white);
            return draft.ToMesh("Block");
        }

        private static Mesh[] BuildTrunks()
        {
            Mesh[] trunks = new Mesh[TrunkPositions.Length];

            for (int trunk = 0; trunk < TrunkPositions.Length; trunk++)
            {
                ClearingMeshDraft draft = new ClearingMeshDraft();
                Vector3 position = TrunkPositions[trunk];
                float ground = ClearingPalette.GroundHeight(position.x, position.z);
                Vector2[] profile = IrregularRing(TrunkSides, TrunkRadii[trunk], trunk);
                AddUprightPrism(draft, position, 0f, profile, ground - ClearingPalette.PierEmbed, ground + TrunkHeights[trunk], Color.white);
                trunks[trunk] = draft.ToMesh("Trunk " + trunk);
            }

            return trunks;
        }

        private static Mesh BuildForest()
        {
            ClearingMeshDraft draft = new ClearingMeshDraft();
            float step = Mathf.PI * 2f / ClearingPalette.RingCardCount;

            for (int card = 0; card < ClearingPalette.RingCardCount; card++)
            {
                float angle = card * step;
                float height = ClearingPalette.CardHeights[card];
                float halfWidth = ClearingPalette.RingCardWidth * 0.5f;
                float halfHeight = height * 0.5f;
                float baseY = ClearingPalette.FloorTop - RingFooting;
                Vector3 radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Vector3 tangent = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));
                Vector3 center = radial * ClearingPalette.RingRadius + Vector3.up * (baseY + halfHeight);
                Vector3 a = center - tangent * halfWidth - Vector3.up * halfHeight;
                Vector3 b = center + tangent * halfWidth - Vector3.up * halfHeight;
                Vector3 c = center + tangent * halfWidth + Vector3.up * halfHeight;
                Vector3 d = center - tangent * halfWidth + Vector3.up * halfHeight;
                Color tint = ClearingPalette.CardTints[card % ClearingPalette.CardTints.Length];
                draft.AddQuad(a, b, c, d, -radial, tint);
            }

            return draft.ToMesh("Forest");
        }

        private static void AddUprightPrism(ClearingMeshDraft draft, Vector3 origin, float yaw, Vector2[] profile, float bottom, float top, Color color)
        {
            Vector3 tangent = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 radial = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3[] bottomRing = new Vector3[profile.Length];
            Vector3[] topRing = new Vector3[profile.Length];

            for (int point = 0; point < profile.Length; point++)
            {
                Vector3 offset = tangent * profile[point].x + radial * profile[point].y;
                bottomRing[point] = origin + offset + Vector3.up * bottom;
                topRing[point] = origin + offset + Vector3.up * top;
            }

            AddRing(draft, bottomRing, topRing, origin, color);
            Vector3 capCenter = origin + Vector3.up * top;
            AddCap(draft, topRing, capCenter, Vector3.up, color);
        }

        private static void AddBeam(ClearingMeshDraft draft, Vector3 start, Vector3 end, Color color)
        {
            Vector3 axis = end - start;
            float length = axis.magnitude;

            if (length <= 0f)
            {
                return;
            }

            axis /= length;
            Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 raised = Vector3.Cross(axis, side).normalized;
            Vector2[] profile = Octagon(ClearingPalette.BeamHalfDepth, ClearingPalette.BeamThickness * 0.5f, ClearingPalette.BeamChamfer);
            Vector3[] startRing = new Vector3[profile.Length];
            Vector3[] endRing = new Vector3[profile.Length];

            for (int point = 0; point < profile.Length; point++)
            {
                Vector3 offset = side * profile[point].x + raised * profile[point].y;
                startRing[point] = start + offset;
                endRing[point] = end + offset;
            }

            AddRing(draft, startRing, endRing, (start + end) * 0.5f, color);
        }

        private static void AddRing(ClearingMeshDraft draft, Vector3[] startRing, Vector3[] endRing, Vector3 axisOrigin, Color color)
        {
            int count = startRing.Length;

            for (int point = 0; point < count; point++)
            {
                int next = (point + 1) % count;
                Vector3 mid = (startRing[point] + startRing[next]) * 0.5f - axisOrigin;
                draft.AddQuad(startRing[point], startRing[next], endRing[next], endRing[point], mid, color);
            }
        }

        private static void AddCap(ClearingMeshDraft draft, Vector3[] ring, Vector3 center, Vector3 desiredNormal, Color color)
        {
            for (int point = 0; point < ring.Length; point++)
            {
                int next = (point + 1) % ring.Length;
                draft.AddTriangle(center, ring[point], ring[next], desiredNormal, color);
            }
        }

        private static Vector2[] Octagon(float halfWidth, float halfHeight, float chamfer)
        {
            return new[]
            {
                new Vector2(halfWidth - chamfer, halfHeight),
                new Vector2(halfWidth, halfHeight - chamfer),
                new Vector2(halfWidth, -halfHeight + chamfer),
                new Vector2(halfWidth - chamfer, -halfHeight),
                new Vector2(-halfWidth + chamfer, -halfHeight),
                new Vector2(-halfWidth, -halfHeight + chamfer),
                new Vector2(-halfWidth, halfHeight - chamfer),
                new Vector2(-halfWidth + chamfer, halfHeight)
            };
        }

        private static Vector2[] IrregularRing(int sides, float radius, int seed)
        {
            Vector2[] profile = new Vector2[sides];

            for (int point = 0; point < sides; point++)
            {
                float angle = point * Mathf.PI * 2f / sides;
                float scale = TrunkRadiusScaleMin + ClearingPalette.Hash(point, seed) * TrunkRadiusScaleSpan;
                profile[point] = new Vector2(Mathf.Cos(angle) * radius * scale, Mathf.Sin(angle) * radius * scale);
            }

            return profile;
        }

        private static Vector2 Uv(float x, float z)
        {
            float diameter = ClearingPalette.FloorRadius * 2f;
            return new Vector2(x / diameter + 0.5f, z / diameter + 0.5f);
        }
    }
}
