using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Proxies
{
    /// <summary>
    /// Прокси осей зеркала. Крепление повторяет offset и scale текущего кадра, сама ось лежит в пространстве формы:
    /// её localPosition — точка пересечения, поворот вокруг Z — направление. Не сохраняется в сцену.
    /// </summary>
    public static class MirrorAxisProxy
    {
        public const string ROOT_NAME = "ArtForms Mirror Axis Root";
        public const string AXIS_NAME = "ArtForms Mirror Axis";

        private const HideFlags FLAGS = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        private const HideFlags ROOT_FLAGS = FLAGS | HideFlags.HideInHierarchy;
        private const float HANDLE_SCALE = 0.04f;
        private const float MIN_HALF_SPAN = 0.15f;

        private static readonly Color _flipXLine = new Color(0.2f, 0.85f, 0.95f, 0.95f);
        private static readonly Color _flipYLine = new Color(0.95f, 0.8f, 0.15f, 0.95f);
        private static readonly Color _pivotColor = new Color(1f, 1f, 1f, 0.95f);

        public static Transform Find(ArtFormsRenderer renderer)
        {
            Transform root = FindRoot(renderer);

            if (root == null)
                return null;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);

                if (child.name == AXIS_NAME)
                    return child;
            }

            return null;
        }

        public static bool IsAxis(Transform transform)
        {
            return transform != null && transform.name == AXIS_NAME;
        }

        /// <summary>Держит крепление на текущем виде, чтобы ось оставалась на нарисованной форме.</summary>
        public static void FollowView(ArtFormsRenderer renderer)
        {
            Transform root = FindRoot(renderer);

            if (root == null || renderer == null)
                return;

            ArtFormsState state = renderer.State;
            Vector3 offset = state.Offset;
            Vector3 scale = state.Scale;

            if (root.localPosition != offset)
                root.localPosition = offset;

            if (root.localRotation != Quaternion.identity)
                root.localRotation = Quaternion.identity;

            if (root.localScale != scale)
                root.localScale = scale;
        }

        /// <summary>Создаёт ось в центре базового меша или выделяет уже стоящую.</summary>
        public static Transform Place(ArtFormsRenderer renderer, out string error)
        {
            error = null;

            if (renderer == null)
            {
                error = "Select a form part.";
                return null;
            }

            Transform existing = Find(renderer);

            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                return existing;
            }

            ArtFormsGeometry geometry = renderer.Asset != null ? renderer.Asset.Geometry : null;

            if (geometry == null || MirrorFrames.TryBounds(geometry.BasePos, out Vector2 center, out _) == false)
            {
                error = "The mesh is not built.";
                return null;
            }

            GameObject rootObject = new GameObject(ROOT_NAME) { hideFlags = ROOT_FLAGS };
            rootObject.transform.SetParent(renderer.transform, false);
            FollowView(renderer);
            GameObject axis = new GameObject(AXIS_NAME) { hideFlags = FLAGS };
            axis.transform.SetParent(rootObject.transform, false);
            axis.transform.localRotation = Quaternion.identity;
            axis.transform.localScale = Vector3.one;
            axis.transform.localPosition = new Vector3(center.x, center.y, 0f);
            Selection.activeGameObject = axis;
            return axis.transform;
        }

        public static void Destroy(ArtFormsRenderer renderer)
        {
            Transform root = FindRoot(renderer);

            if (root != null)
                UnityEngine.Object.DestroyImmediate(root.gameObject);
        }

        /// <summary>Линии через центр базового меша там, где он сейчас нарисован.</summary>
        public static void DrawMeshCenter(ArtFormsRenderer renderer)
        {
            if (renderer == null || Event.current == null || Event.current.type != EventType.Repaint)
                return;

            ArtFormsGeometry geometry = renderer.Asset != null ? renderer.Asset.Geometry : null;

            if (geometry == null || MirrorFrames.TryBounds(geometry.BasePos, out Vector2 center, out Vector2 size) == false)
                return;

            ArtFormsState state = renderer.State;
            Vector3 local = MirrorFrames.VisiblePoint(center, state.Scale, state.Offset);
            float halfX = Mathf.Max(size.x * 0.5f * Mathf.Abs(state.Scale.x), MIN_HALF_SPAN);
            float halfY = Mathf.Max(size.y * 0.5f * Mathf.Abs(state.Scale.y), MIN_HALF_SPAN);
            Vector3 world = renderer.transform.TransformPoint(local);
            Vector3 alongX = renderer.transform.TransformVector(new Vector3(halfX, 0f, 0f));
            Vector3 alongY = renderer.transform.TransformVector(new Vector3(0f, halfY, 0f));
            Handles.color = _flipXLine;
            Handles.DrawLine(world - alongY, world + alongY);
            Handles.color = _flipYLine;
            Handles.DrawLine(world - alongX, world + alongX);
        }

        [DrawGizmo(GizmoType.Pickable | GizmoType.Selected | GizmoType.NonSelected, typeof(Transform))]
        private static void DrawProxy(Transform transform, GizmoType type)
        {
            if (IsAxis(transform) == false)
                return;

            float halfX = MIN_HALF_SPAN;
            float halfY = MIN_HALF_SPAN;
            ArtFormsRenderer renderer = transform.GetComponentInParent<ArtFormsRenderer>();

            if (renderer != null && renderer.Asset != null && renderer.Asset.Geometry != null
                && MirrorFrames.TryBounds(renderer.Asset.Geometry.BasePos, out _, out Vector2 size))
            {
                halfX = Mathf.Max(size.x * 0.5f, MIN_HALF_SPAN);
                halfY = Mathf.Max(size.y * 0.5f, MIN_HALF_SPAN);
            }

            Vector3 center = transform.position;
            Vector3 alongX = transform.TransformVector(new Vector3(halfX, 0f, 0f));
            Vector3 alongY = transform.TransformVector(new Vector3(0f, halfY, 0f));
            Gizmos.color = _flipXLine;
            Gizmos.DrawLine(center - alongY, center + alongY);
            Gizmos.color = _flipYLine;
            Gizmos.DrawLine(center - alongX, center + alongX);
            float handle = HandleUtility.GetHandleSize(center) * HANDLE_SCALE;
            Gizmos.color = _pivotColor;
            Gizmos.DrawCube(center, Vector3.one * handle);
        }

        private static Transform FindRoot(ArtFormsRenderer renderer)
        {
            if (renderer == null)
                return null;

            Transform root = renderer.transform;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);

                if (child.name == ROOT_NAME)
                    return child;
            }

            return null;
        }
    }
}
