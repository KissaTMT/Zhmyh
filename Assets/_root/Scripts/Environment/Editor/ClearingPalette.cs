using UnityEngine;

namespace _root.Scripts.Environment.Editor
{
    public static class ClearingPalette
    {
        public const float FloorRadius = 62f;
        public const float FloorTop = 1f;
        public const float PathHalfWidth = 2.4f;
        public const float VergeWidth = 5.6f;
        public const float PathDrop = 0.08f;
        public const float ColonnadeRadius = 16f;
        public const int PierCount = 10;
        public const float PierHalfWidth = 0.72f;
        public const float PierHalfDepth = 0.88f;
        public const float PierChamfer = 0.18f;
        public const float PierEmbed = 0.2f;
        public const float BeamThickness = 0.76f;
        public const float BeamHalfDepth = 0.4f;
        public const float BeamChamfer = 0.1f;
        public const float BeamMinimumHeight = 5.6f;
        public const float BlockHalfWidth = 0.72f;
        public const float BlockHalfDepth = 0.48f;
        public const float BlockHeight = 0.62f;
        public const float BlockChamfer = 0.08f;
        public const float RingRadius = 55f;
        public const int RingCardCount = 12;
        public const float RingCardWidth = 34f;
        public const float FogStart = 28f;
        public const float FogEnd = 90f;
        public const int PaintSize = 1024;
        public const int LutSize = 16;
        public const float VolumePriority = 10f;
        public const float BlackLift = 0.045f;
        public const float ShadowRedScale = 0.9f;
        public const float ShadowGreenScale = 0.96f;
        public const float ShadowBlueScale = 1.06f;
        public const float ShadowBlueAdd = 0.015f;
        public const float SeamWidth = 0.018f;
        public const float DryEdge = 0.03f;

        public static readonly Color StoneLight = FromHex(0x8D, 0x87, 0x94);
        public static readonly Color StoneShadow = FromHex(0x3E, 0x3C, 0x4A);
        public static readonly Color PathLight = FromHex(0x7A, 0x73, 0x68);
        public static readonly Color PathShadow = FromHex(0x3A, 0x38, 0x40);
        public static readonly Color FoliageLight = FromHex(0x3C, 0x46, 0x50);
        public static readonly Color FoliageShadow = FromHex(0x16, 0x1C, 0x22);
        public static readonly Color FoliagePen = FromHex(0x4E, 0x58, 0x64);
        public static readonly Color Fog = FromHex(0x5A, 0x61, 0x78);
        public static readonly Color SeamBrush = new Color(1.05f, 0.98f, 0.9f, 1f);
        public static readonly Color DryBrush = new Color(1.08f, 1.04f, 0.96f, 1f);
        public static readonly Color GroundBrush = new Color(0.96f, 0.93f, 0.9f, 1f);
        public static readonly Color GroundPatch = new Color(0.84f, 0.82f, 0.8f, 1f);
        public static readonly Color MoonPuddle = new Color(1.08f, 1.04f, 0.96f, 1f);
        public static readonly Color WetEdge = new Color(0.9f, 0.9f, 0.86f, 1f);
        public static readonly Color PathTint = new Color(1f, 0.98f, 0.94f, 1f);
        public static readonly Color VergeTint = new Color(0.88f, 0.9f, 0.96f, 1f);
        public static readonly Color DistanceTint = new Color(0.72f, 0.76f, 0.9f, 1f);
        public static readonly Vector3 MoonDirection = new Vector3(-0.55f, 0.72f, 0.42f);

        public static readonly float[] PierHeights =
        {
            6.8f, 7.4f, 5f, 6.6f, 7.8f, 6.2f, 4.8f, 7.1f, 6.4f, 7.5f
        };

        public static readonly float[] CardHeights =
        {
            16f, 13f, 18f, 14f, 17f, 12.5f, 19f, 15f, 16.5f, 13.5f, 18.5f, 14.5f
        };

        public static readonly Color[] CardTints =
        {
            Color.white,
            new Color(0.9f, 0.94f, 1f, 1f),
            new Color(0.82f, 0.86f, 0.94f, 1f),
            new Color(0.94f, 0.96f, 1f, 1f)
        };

        public static Color FromHex(byte red, byte green, byte blue)
        {
            return new Color(red / 255f, green / 255f, blue / 255f, 1f);
        }

        public static float Hash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return (n & 0x7fffffff) / 2147483647f;
        }

        public static float GroundHeight(float x, float z)
        {
            float lateral = Mathf.Abs(x);

            if (lateral <= PathHalfWidth)
            {
                return FloorTop - PathDrop;
            }

            if (lateral >= VergeWidth)
            {
                return FloorTop;
            }

            float blend = (lateral - PathHalfWidth) / (VergeWidth - PathHalfWidth);
            return Mathf.Lerp(FloorTop - PathDrop, FloorTop, blend);
        }

        public static Color GroundColor(float x, float z)
        {
            float lateral = Mathf.Abs(x);
            Color color = VergeTint;

            if (lateral <= PathHalfWidth)
            {
                color = PathTint;
            }
            else if (lateral < VergeWidth)
            {
                float blend = (lateral - PathHalfWidth) / (VergeWidth - PathHalfWidth);
                color = Color.Lerp(PathTint, VergeTint, blend);
            }

            float radius = Mathf.Sqrt(x * x + z * z);
            float rim = Mathf.InverseLerp(ColonnadeRadius, FloorRadius, radius);
            return Color.Lerp(color, DistanceTint, rim);
        }
    }
}
