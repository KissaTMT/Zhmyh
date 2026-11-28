using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Editor
{
    /// <summary>
    /// Кликабельные кубики на прокси. Компонентов на объектах нет: гизмо смотрит в реестр.
    /// Оранжевый — начало, зелёный — точка, ярче — выбранный объект.
    /// </summary>
    public static class ArtConnectionProxyGizmos
    {
        private const float SIZE = 0.025f;
        private const float ROOT_SCALE = 1.45f;
        private const float SELECTED_SCALE = 1.6f;
        private const float CAMERA_PUSH = 2f;

        private static readonly Color _root = new Color(1f, 0.55f, 0.2f, 0.9f);
        private static readonly Color _point = new Color(0.3f, 0.9f, 0.4f, 0.9f);
        private static readonly Color _selected = new Color(1f, 0.45f, 0.1f);

        [DrawGizmo(GizmoType.Pickable | GizmoType.NonSelected | GizmoType.Selected, typeof(Transform))]
        private static void Draw(Transform transform, GizmoType type)
        {
            int index;

            if (ArtConnectionProxy.TryGet(transform, out index) == false)
                return;

            bool selected = Selection.Contains(transform.gameObject);
            float size = HandleUtility.GetHandleSize(transform.position) * SIZE;

            if (index == 0)
                size *= ROOT_SCALE;

            if (selected)
                size *= SELECTED_SCALE;

            Vector3 position = transform.position;

            if (Camera.current != null)
                position -= Camera.current.transform.forward * size * CAMERA_PUSH;

            Gizmos.color = selected ? _selected : index == 0 ? _root : _point;
            Gizmos.DrawCube(position, Vector3.one * size);
        }
    }
}
