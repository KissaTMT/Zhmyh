using System.Collections.Generic;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Смешивает виды детали в позу по направлению. Режим задаётся в ассете (ArtDetailBlendMode):
    /// Local (по умолчанию) интерполирует только между соседними видами, Shepard смешивает все виды (1/d^power).
    /// В обоих режимах позиция и масштаб линейные, поворот по кватернионам.
    /// </summary>
    public sealed class ArtDetailPoseBlender
    {
        private const float EXACT_DIRECTION_ANGLE = 1e-3f;
        private const float QUATERNION_LENGTH_EPSILON = 1e-6f;

        private float[] _weights = new float[0];

        public ArtDetailPose Blend(ArtDetailAsset asset, float yaw, float pitch)
        {
            if (asset == null || asset.Views == null || asset.Views.Count == 0)
                return ArtDetailPose.Identity;

            if (asset.BlendMode == ArtDetailBlendMode.Local)
                return LocalPoseInterpolator.Evaluate(asset.Views, yaw, pitch);

            return BlendShepard(asset, yaw, pitch);
        }

        // Все виды влияют на любой угол: вес = 1 / (угол до направления)^power. Поворот: взвешенное среднее кватернионов.
        private ArtDetailPose BlendShepard(ArtDetailAsset asset, float yaw, float pitch)
        {
            List<ArtDetailView> views = asset.Views;
            Vector3 direction = ArtFormsViewDirection.FromAngles(yaw, pitch);

            if (_weights.Length != views.Count)
                _weights = new float[views.Count];

            int exact = -1;
            float sum = 0f;

            for (int i = 0; i < views.Count; i++)
            {
                float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(direction, views[i].Direction()), -1f, 1f));

                if (angle < EXACT_DIRECTION_ANGLE)
                {
                    exact = i;
                    break;
                }

                _weights[i] = 1f / Mathf.Pow(angle, asset.WeightPower);
                sum += _weights[i];
            }

            if (exact >= 0)
            {
                for (int i = 0; i < views.Count; i++)
                    _weights[i] = 0f;

                _weights[exact] = 1f;
                sum = 1f;
            }

            Vector3 position = Vector3.zero;
            Vector3 scale = Vector3.zero;
            Vector4 quaternionSum = Vector4.zero;
            Quaternion reference = Quaternion.identity;
            bool hasReference = false;

            for (int i = 0; i < views.Count; i++)
            {
                float weight = _weights[i] / sum;

                if (weight <= 0f)
                    continue;

                ArtDetailView view = views[i];
                position += weight * view.Position;
                scale += weight * view.Scale;
                Quaternion rotation = Quaternion.Euler(view.Euler);

                if (hasReference == false)
                {
                    reference = rotation;
                    hasReference = true;
                }
                else if (Quaternion.Dot(reference, rotation) < 0f)
                    rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);   // та же ориентация, другая полусфера

                quaternionSum += weight * new Vector4(rotation.x, rotation.y, rotation.z, rotation.w);
            }

            float length = Mathf.Sqrt(
                quaternionSum.x * quaternionSum.x
                + quaternionSum.y * quaternionSum.y
                + quaternionSum.z * quaternionSum.z
                + quaternionSum.w * quaternionSum.w);
            Quaternion blendedRotation = length > QUATERNION_LENGTH_EPSILON
                ? new Quaternion(quaternionSum.x / length, quaternionSum.y / length, quaternionSum.z / length, quaternionSum.w / length)
                : Quaternion.identity;
            return new ArtDetailPose(position, blendedRotation, scale);
        }
    }
}
