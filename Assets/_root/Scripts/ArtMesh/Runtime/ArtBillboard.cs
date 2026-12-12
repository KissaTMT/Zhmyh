using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Держит мировой yaw карточки равным yaw камеры.
    /// Вверх карточки берётся у родителя, поэтому поворот корня, в том числе вниз головой, не уводит плоскость.
    /// Каждый кадр пишет этот поворот заново: roll карточки ставится следом и не должен остаться в наклоне.
    /// </summary>
    public static class ArtBillboard
    {
        private const float MIN_FORWARD_SQR = 1e-8f;

        public static void Apply(Transform card, Transform camera)
        {
            if (card == null || camera == null)
                return;

            Vector3 up = card.parent != null ? card.parent.up : Vector3.up;
            Vector3 facing = Vector3.ProjectOnPlane(FlatForward(camera), up);

            if (facing.sqrMagnitude <= MIN_FORWARD_SQR)
                return;

            card.rotation = Quaternion.LookRotation(facing.normalized, up);
        }

        private static Vector3 FlatForward(Transform transform)
        {
            float radians = YawOf(transform) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        private static float YawOf(Transform transform)
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;

            if (forward.sqrMagnitude <= MIN_FORWARD_SQR)
                return 0f;

            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }
    }
}
