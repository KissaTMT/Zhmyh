using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Editor.ArtForms.Core;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Scene
{
    /// <summary>Хэндл якоря радиальной сетки. Двигает authoring.anchor; меш пересобирается кнопкой Build.</summary>
    public static class AnchorHandleTool
    {
        private const float HANDLE_SIZE = 0.05f;

        private static readonly Color _anchorColor = new Color(.2f, .6f, 1f);

        public static void Draw(ArtFormsRenderer renderer, ArtFormsAuthoring authoring)
        {
            if (renderer == null || authoring == null || authoring.SourceSprite == null)
                return;

            Sprite sprite = authoring.SourceSprite;
            Rect rect = sprite.textureRect;
            Vector2 local = (new Vector2(authoring.Anchor.x * rect.width, authoring.Anchor.y * rect.height) - sprite.pivot) / sprite.pixelsPerUnit;

            Matrix4x4 previous = Handles.matrix;
            Handles.matrix = renderer.transform.localToWorldMatrix;
            Vector3 localPoint = new Vector3(local.x, local.y, 0f);
            float size = HANDLE_SIZE * HandleUtility.GetHandleSize(renderer.transform.TransformPoint(localPoint));

            Handles.color = _anchorColor;
            EditorGUI.BeginChangeCheck();
            Vector3 nextPoint = Handles.FreeMoveHandle(localPoint, size, Vector3.zero, Handles.DotHandleCap);
            Handles.Label(localPoint, "  mesh anchor (then Build)");

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(authoring, "Move ArtForms anchor");
                Vector2 point = new Vector2(nextPoint.x, nextPoint.y) * sprite.pixelsPerUnit + sprite.pivot;
                authoring.Anchor = new Vector2(point.x / rect.width, point.y / rect.height);
                authoring.AutoAnchor = false;
                EditorUtility.SetDirty(authoring);
            }

            Handles.matrix = previous;
        }
    }
}
