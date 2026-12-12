using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Матрица «объект рендерера → оси формы» из локальных TRS.
    /// Мировое произведение на больших координатах не используется, пока форма — предок рендерера.
    /// </summary>
    public static class ArtDetailFormFrame
    {
        public static Matrix4x4 PartToForm(Transform renderer, Transform form)
        {
            if (renderer == null || form == null)
                return Matrix4x4.identity;

            if (IsAncestor(form, renderer) == false)
                return form.worldToLocalMatrix * renderer.localToWorldMatrix;

            Matrix4x4 chain = Matrix4x4.identity;
            Transform cursor = renderer;

            while (cursor != null && cursor != form)
            {
                chain = Matrix4x4.TRS(cursor.localPosition, cursor.localRotation, cursor.localScale) * chain;
                cursor = cursor.parent;
            }

            return chain;
        }

        private static bool IsAncestor(Transform ancestor, Transform child)
        {
            Transform cursor = child;

            while (cursor != null)
            {
                if (cursor == ancestor)
                    return true;

                cursor = cursor.parent;
            }

            return false;
        }
    }
}
