using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>
    /// Рисует кликабельные кубики на прокси-точках. Используется DrawGizmo по Transform с проверкой в реестре,
    /// поэтому на самих объектах нет никаких компонентов (Pickable делает их выбираемыми в Scene View).
    /// Белый = обычная точка, оранжевый = выбрана, красный = заблокирована.
    /// </summary>
    public static class ProxyGizmos
    {
        private const float HANDLE_SCALE = 0.025f;
        private const float SELECTED_SCALE = 1.6f;
        private const float CAMERA_PUSH = 2f;
        private const float LOCKED_WIRE_SCALE = 1.5f;

        private static readonly Color _normal = new Color(1f, 1f, 1f, .9f);
        private static readonly Color _selected = new Color(1f, .45f, .1f);
        private static readonly Color _locked = new Color(1f, .15f, .15f);

        [DrawGizmo(GizmoType.Pickable | GizmoType.NonSelected | GizmoType.Selected, typeof(Transform))]
        private static void Draw(Transform transform, GizmoType type)
        {
            if (ProxyRegistry.TryGet(transform, out ProxySession session, out int index) == false)
                return;

            bool selected = Selection.Contains(transform.gameObject);
            bool locked = session.LockedVertices.Contains(index);
            float size = HandleUtility.GetHandleSize(transform.position) * HANDLE_SCALE * (selected ? SELECTED_SCALE : 1f);
            Vector3 position = transform.position;

            if (Camera.current != null)
                position -= Camera.current.transform.forward * size * CAMERA_PUSH;   // чтобы меш не закрывал точку

            Gizmos.color = selected ? _selected : (locked ? _locked : _normal);
            Gizmos.DrawCube(position, Vector3.one * size);

            if (selected && locked)
            {
                Gizmos.color = _locked;
                Gizmos.DrawWireCube(position, Vector3.one * size * LOCKED_WIRE_SCALE);
            }
        }
    }
}
