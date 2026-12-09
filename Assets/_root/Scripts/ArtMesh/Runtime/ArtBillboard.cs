using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Держит мировой yaw карточки равным yaw камеры. Yaw родителя вычитается,
    /// поэтому поворот корня не уводит плоскость карточки от камеры.
    /// </summary>
    public static class ArtBillboard
    {
        public static void Apply(Transform card, Transform camera)
        {
            if (card == null || camera == null)
                return;

            float parentYaw = 0f;

            if (card.parent != null)
                parentYaw = card.parent.eulerAngles.y;

            Vector3 local = card.localEulerAngles;
            local.y = camera.eulerAngles.y - parentYaw;
            card.localEulerAngles = local;
        }
    }
}
