using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>Сравнение углов в градусах по кратчайшей дуге.</summary>
    public static class AngleMath
    {
        public const float MATCH_DEGREES = 0.25f;

        public static bool Matches(float current, float previous)
        {
            return Mathf.Abs(Mathf.DeltaAngle(current, previous)) <= MATCH_DEGREES;
        }
    }
}
