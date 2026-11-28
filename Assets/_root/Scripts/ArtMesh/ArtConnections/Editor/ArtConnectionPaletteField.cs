using _Project._root.Scripts.ArtMesh.ArtConnections.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtConnections.Editor
{
    /// <summary>Клик по листу пишет центр текселя в цвет куска или всего соединения.</summary>
    public static class ArtConnectionPaletteField
    {
        private const float PREVIEW_HEIGHT = 160f;
        private const float MARKER_SIZE = 6f;
        private const float MARKER_HALF_FACTOR = 0.5f;
        private const float TEXEL_CENTER = 0.5f;
        private const string TEXTURE_PROPERTY = "_MainTex";

        public static void Draw(ArtConnectionAsset asset, int segment, Material material, bool whole)
        {
            if (asset == null)
                return;

            if (whole == false && (asset.Segments == null || segment < 0 || segment >= asset.Segments.Count))
                return;

            Texture texture = material != null ? material.GetTexture(TEXTURE_PROPERTY) : null;

            if (texture == null)
            {
                EditorGUILayout.HelpBox("Assign a shared sheet to the connection or form material.", MessageType.Info);
                return;
            }

            Rect preview = GUILayoutUtility.GetRect(PREVIEW_HEIGHT, PREVIEW_HEIGHT, GUILayout.ExpandWidth(true));
            EditorGUI.DrawPreviewTexture(preview, texture, null, ScaleMode.StretchToFill);
            Vector2 paletteUv = whole ? asset.PaletteUv : asset.Segments[segment].PaletteUv;
            DrawMarker(preview, paletteUv);
            Pick(preview, texture, asset, segment, whole);
            DrawSwatch(texture, paletteUv);
        }

        private static void Pick(Rect preview, Texture texture, ArtConnectionAsset asset, int segment, bool whole)
        {
            Event current = Event.current;

            if (current.type != EventType.MouseDown || current.button != 0)
                return;

            if (preview.Contains(current.mousePosition) == false)
                return;

            float u = (current.mousePosition.x - preview.x) / preview.width;
            float v = 1f - (current.mousePosition.y - preview.y) / preview.height;
            u = Mathf.Clamp01(u);
            v = Mathf.Clamp01(v);
            int width = Mathf.Max(1, texture.width);
            int height = Mathf.Max(1, texture.height);
            Vector2 texel = new Vector2((Mathf.Floor(u * width) + TEXEL_CENTER) / width, (Mathf.Floor(v * height) + TEXEL_CENTER) / height);
            Undo.RecordObject(asset, "Pick connection palette");

            if (whole)
                asset.PaletteUv = texel;
            else
                asset.Segments[segment].PaletteUv = texel;

            EditorUtility.SetDirty(asset);
            current.Use();
            GUI.changed = true;
        }

        private static void DrawMarker(Rect preview, Vector2 paletteUv)
        {
            float x = preview.x + paletteUv.x * preview.width - MARKER_SIZE * MARKER_HALF_FACTOR;
            float y = preview.y + (1f - paletteUv.y) * preview.height - MARKER_SIZE * MARKER_HALF_FACTOR;
            EditorGUI.DrawRect(new Rect(x, y, MARKER_SIZE, MARKER_SIZE), Color.red);
        }

        private static void DrawSwatch(Texture texture, Vector2 paletteUv)
        {
            Color color = Color.white;
            Texture2D pixels = texture as Texture2D;

            if (pixels != null && pixels.isReadable)
            {
                int x = Mathf.Clamp(Mathf.FloorToInt(paletteUv.x * pixels.width), 0, pixels.width - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt(paletteUv.y * pixels.height), 0, pixels.height - 1);
                color = pixels.GetPixel(x, y);
            }

            Rect row = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            EditorGUI.DrawRect(new Rect(row.x, row.y, row.height, row.height), color);
        }
    }
}
