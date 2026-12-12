using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>
    /// Клик по листу материала пишет центр текселя в paletteUv ассета формы.
    /// </summary>
    public static class ArtFormsPaletteField
    {
        private const float PREVIEW_HEIGHT = 160f;
        private const float MARKER_SIZE = 6f;
        private const float HALF = 0.5f;
        private const float LABEL_GAP = 6f;
        private const string TEXTURE_PROPERTY = "_MainTex";

        public static void Draw(ArtFormsRenderer renderer)
        {
            ArtFormsAsset asset = renderer.Asset;
            Material material = renderer.Material;

            if (asset == null || material == null)
                return;

            Texture texture = material.GetTexture(TEXTURE_PROPERTY);
            EditorGUI.BeginChangeCheck();
            Texture picked = (Texture)EditorGUILayout.ObjectField("Sheet", texture, typeof(Texture), false);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(material, "Assign form sheet");
                material.SetTexture(TEXTURE_PROPERTY, picked);
                texture = picked;
            }

            if (texture == null)
            {
                EditorGUILayout.HelpBox("Assign the shared sheet (Zhmyh.png) on the material. The form color is taken from its palette.", MessageType.Info);
                return;
            }

            Rect preview = GUILayoutUtility.GetRect(PREVIEW_HEIGHT, PREVIEW_HEIGHT, GUILayout.ExpandWidth(true));
            EditorGUI.DrawPreviewTexture(preview, texture, null, ScaleMode.StretchToFill);
            DrawMarker(preview, asset.PaletteUv);
            Pick(preview, texture, asset);
            DrawSwatch(texture, asset.PaletteUv);
        }

        private static void Pick(Rect preview, Texture texture, ArtFormsAsset asset)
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
            Vector2 texel = new Vector2(
                (Mathf.Floor(u * width) + HALF) / width,
                (Mathf.Floor(v * height) + HALF) / height);

            Undo.RecordObject(asset, "Pick form palette");
            asset.PaletteUv = texel;
            asset.MarkDataChanged();
            EditorUtility.SetDirty(asset);
            current.Use();
            GUI.changed = true;
        }

        private static void DrawMarker(Rect preview, Vector2 paletteUv)
        {
            float x = preview.x + paletteUv.x * preview.width - MARKER_SIZE * HALF;
            float y = preview.y + (1f - paletteUv.y) * preview.height - MARKER_SIZE * HALF;
            EditorGUI.DrawRect(new Rect(x, y, MARKER_SIZE, MARKER_SIZE), Color.red);
        }

        private static void DrawSwatch(Texture texture, Vector2 paletteUv)
        {
            Color color = Color.white;
            bool readable = false;
            Texture2D pixels = texture as Texture2D;

            if (pixels != null && pixels.isReadable)
            {
                int x = Mathf.Clamp(Mathf.FloorToInt(paletteUv.x * pixels.width), 0, pixels.width - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt(paletteUv.y * pixels.height), 0, pixels.height - 1);
                color = pixels.GetPixel(x, y);
                readable = true;
            }

            Rect row = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            Rect swatch = new Rect(row.x, row.y, row.height, row.height);
            EditorGUI.DrawRect(swatch, color);
            Rect label = new Rect(swatch.xMax + LABEL_GAP, row.y, row.width - row.height - LABEL_GAP, row.height);
            string caption;

            if (readable)
                caption = "Swatch Color";
            else
                caption = "The texture is not Read/Write enabled, so the swatch color cannot be shown in the inspector.";

            EditorGUI.LabelField(label, caption);
        }
    }
}
