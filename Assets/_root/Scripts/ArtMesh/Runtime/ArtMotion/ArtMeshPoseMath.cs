using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>Локальная база части до добавки клипа.</summary>
    public struct ArtMeshRest
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;

        public static ArtMeshRest From(Transform target)
        {
            return new ArtMeshRest
            {
                Position = target.localPosition,
                Rotation = target.localRotation,
                Scale = target.localScale
            };
        }
    }

    /// <summary>Складывает позу префаба и добавку клипа. Клип базу не хранит.</summary>
    public static class ArtMeshPoseMath
    {
        private const float SCALE_EPSILON = 0.0001f;
        private const float ROTATION_SQUARE_MIN = 0.5f;

        public static void ApplyPoseBone(Transform target, ArtMeshRest rest, ArtMeshPose pose)
        {
            target.localPosition = rest.Position + pose.Position;
            target.localRotation = rest.Rotation;
            target.localScale = Vector3.Scale(rest.Scale, pose.Scale);
        }

        /// <summary>
        /// Roll вокруг forward уже повёрнутой карточки. Точка остаётся на своей глубине.
        /// </summary>
        public static void ApplyCardRoll(Transform card, float roll)
        {
            if (card == null || roll == 0f)
                return;

            card.localRotation *= Quaternion.AngleAxis(roll, Vector3.forward);
        }

        public static void ApplyTransform(Transform target, ArtMeshRest rest, ArtMeshPose pose)
        {
            target.localPosition = rest.Position + pose.Position;
            target.localRotation = rest.Rotation * pose.Rotation;
            target.localScale = Vector3.Scale(rest.Scale, pose.Scale);
        }

        public static void ApplyRest(Transform target, ArtMeshRest rest)
        {
            target.localPosition = rest.Position;
            target.localRotation = rest.Rotation;
            target.localScale = rest.Scale;
        }

        public static ArtMeshPose DeltaPoseBone(ArtMeshRest rest, Transform proxy)
        {
            ArtMeshPose pose = DeltaTransform(rest, proxy);
            pose.Rotation = Quaternion.identity;
            pose.Roll = RollOf(Quaternion.Inverse(rest.Rotation) * proxy.localRotation);
            return pose;
        }

        public static ArtMeshPose DeltaTransform(ArtMeshRest rest, Transform proxy)
        {
            ArtMeshPose pose = ArtMeshPose.Identity;
            pose.Position = proxy.localPosition - rest.Position;
            pose.Rotation = Quaternion.Inverse(rest.Rotation) * proxy.localRotation;
            pose.Scale = DivideScale(proxy.localScale, rest.Scale);
            return pose;
        }

        public static ArtMeshPose DeltaView(float restYaw, float restPitch, float yaw, float pitch)
        {
            ArtMeshPose pose = ArtMeshPose.Identity;
            pose.Yaw = Mathf.DeltaAngle(restYaw, yaw);
            pose.Pitch = pitch - restPitch;
            return pose;
        }

        public static ArtMeshPose DeltaPoint(Vector3 assetPosition, Quaternion assetRotation, Vector3 localPosition, Quaternion localRotation)
        {
            ArtMeshPose pose = ArtMeshPose.Identity;
            pose.Position = localPosition - assetPosition;
            pose.Rotation = Quaternion.Inverse(assetRotation) * localRotation;
            return pose;
        }

        public static ArtMeshPose DeltaDetail(Vector3 anchor, ArtDetailPose view, Transform proxy)
        {
            ArtMeshPose pose = ArtMeshPose.Identity;
            pose.Position = proxy.localPosition - anchor - view.Position;
            pose.Rotation = Quaternion.Inverse(view.Rotation) * proxy.localRotation;
            pose.Scale = DivideScale(proxy.localScale, view.Scale);
            return pose;
        }

        public static ArtDetailPose ComposeDetail(ArtDetailPose view, ArtMeshPose extra)
        {
            return new ArtDetailPose(
                view.Position + extra.Position,
                view.Rotation * extra.Rotation,
                Vector3.Scale(view.Scale, extra.Scale));
        }

        public static ArtDetailPose ToDetail(ArtMeshPose pose)
        {
            return new ArtDetailPose(pose.Position, pose.Rotation, pose.Scale);
        }

        public static void PlaceDetail(Transform proxy, Vector3 anchor, ArtDetailPose view, ArtMeshPose extra)
        {
            ArtDetailPose composed = ComposeDetail(view, extra);
            proxy.localPosition = anchor + composed.Position;
            proxy.localRotation = composed.Rotation;
            proxy.localScale = composed.Scale;
        }

        public static float RollOf(Quaternion rotation)
        {
            float square = rotation.z * rotation.z + rotation.w * rotation.w;

            if (square < ROTATION_SQUARE_MIN)
                return 0f;

            float inverse = 1f / Mathf.Sqrt(square);
            float angle = 2f * Mathf.Atan2(rotation.z * inverse, rotation.w * inverse) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angle);
        }

        public static Vector3 DivideScale(Vector3 value, Vector3 rest)
        {
            return new Vector3(Divide(value.x, rest.x), Divide(value.y, rest.y), Divide(value.z, rest.z));
        }

        private static float Divide(float value, float rest)
        {
            if (Mathf.Abs(rest) < SCALE_EPSILON)
                return value;

            return value / rest;
        }
    }
}
