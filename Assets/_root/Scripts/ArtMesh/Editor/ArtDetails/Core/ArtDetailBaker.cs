using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    /// <summary>
    /// Запекает меш части в под-ассет ArtDetailAsset и пишет UV общего листа.
    /// Квад и сетка — единичный прямоугольник, размер задаёт localScale части.
    /// </summary>
    public static class ArtDetailBaker
    {
        private const float HALF_EXTENT = ArtDetailPart.HALF_EXTENT;
        private const int INDICES_PER_QUAD = 6;
        private const int UINT16_VERTEX_LIMIT = 65000;
        private const string TIGHT_SPRITE_ERROR = "The sprite is tightly packed in an atlas. It needs Full Rect and no Sprite Atlas.";

        private static readonly Vector3 _faceNormal = new Vector3(0f, 0f, -1f);

        public static bool Bake(ArtDetailAsset asset, ArtDetailAuthoring authoring, int partIndex, out string error)
        {
            error = null;

            if (Prepare(asset, authoring, out error) == false)
                return false;

            if (partIndex < 0 || partIndex >= asset.Parts.Count)
            {
                error = "No such part.";
                return false;
            }

            if (BakePart(asset, authoring, partIndex, out error) == false)
                return false;

            asset.EnsureData();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return true;
        }

        public static bool BakeAll(ArtDetailAsset asset, ArtDetailAuthoring authoring, out string error)
        {
            error = null;

            if (Prepare(asset, authoring, out error) == false)
                return false;

            for (int i = 0; i < asset.Parts.Count; i++)
            {
                if (BakePart(asset, authoring, i, out error) == false)
                    return false;
            }

            asset.EnsureData();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>Квад с уже посчитанным прямоугольником UV. Для переноса старого tiling материала.</summary>
        public static void WriteQuad(ArtDetailAsset asset, ArtDetailPart part, Rect uv)
        {
            Mesh mesh = OwnMesh(asset, part);
            FillGrid(mesh, uv, 1, 1);
            part.Mesh = mesh;
            part.Mode = ArtDetailMeshMode.Quad;
            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(asset);
        }

        private static bool Prepare(ArtDetailAsset asset, ArtDetailAuthoring authoring, out string error)
        {
            error = null;

            if (asset == null)
            {
                error = "No ArtDetailAsset.";
                return false;
            }

            if (authoring == null)
            {
                error = "No authoring data (the asset must be saved in the project).";
                return false;
            }

            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(asset)))
            {
                error = "The detail asset is not saved.";
                return false;
            }

            authoring.ApplyToAsset();
            return SameSheet(authoring, out error);
        }

        private static bool SameSheet(ArtDetailAuthoring authoring, out string error)
        {
            error = null;
            Texture sheet = null;

            if (authoring.Parts == null)
                return true;

            for (int i = 0; i < authoring.Parts.Count; i++)
            {
                Sprite sprite = authoring.Parts[i].Sprite;

                if (sprite == null)
                    continue;

                if (IsTight(sprite))
                {
                    error = TIGHT_SPRITE_ERROR;
                    return false;
                }

                Texture texture = sprite.texture;

                if (sheet == null)
                    sheet = texture;
                else if (texture != sheet)
                {
                    error = "Sprites of a detail must come from one texture.";
                    return false;
                }
            }

            return true;
        }

        private static bool BakePart(ArtDetailAsset asset, ArtDetailAuthoring authoring, int partIndex, out string error)
        {
            error = null;
            ArtDetailPart part = asset.Parts[partIndex];
            ArtDetailPartAuthoring source = authoring.Parts[partIndex];
            Sprite sprite = source.Sprite;
            string partName = part.Name;

            if (sprite == null)
            {
                error = "No sprite is set for part \"" + partName + "\".";
                return false;
            }

            if (part.Material == null)
            {
                error = "Part \"" + partName + "\" has no material.";
                return false;
            }

            if (IsTight(sprite))
            {
                error = TIGHT_SPRITE_ERROR;
                return false;
            }

            if (UsesSheet(part, sprite, out error) == false)
                return false;

            Undo.RecordObject(asset, "Bake ArtDetail");
            Undo.RecordObject(part.Material, "Bake ArtDetail");
            Mesh mesh = OwnMesh(asset, part);

            if (part.Mode == ArtDetailMeshMode.Sprite)
            {
                if (FillSprite(mesh, sprite, out error) == false)
                    return false;
            }
            else
            {
                int columns = part.Mode == ArtDetailMeshMode.Grid ? Mathf.Max(1, part.Columns) : 1;
                int rows = part.Mode == ArtDetailMeshMode.Grid ? Mathf.Max(1, part.Rows) : 1;
                FillGrid(mesh, ArtDetailAuthoringRepository.SpriteUv(sprite), columns, rows);
                part.LatticeMin = ArtDetailPart.UnitMin;
                part.LatticeSize = Vector2.one;
            }

            part.Mesh = mesh;
            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(part.Material);
            return true;
        }

        private static bool UsesSheet(ArtDetailPart part, Sprite sprite, out string error)
        {
            error = null;
            Texture texture = part.Material.GetTexture("_MainTex");

            if (texture == null)
            {
                part.Material.SetTexture("_MainTex", sprite.texture);
                texture = sprite.texture;
            }

            part.Material.SetTextureScale("_MainTex", Vector2.one);
            part.Material.SetTextureOffset("_MainTex", Vector2.zero);

            if (texture != sprite.texture)
            {
                string partName = part.Name;
                error = "The material texture of part \"" + partName + "\" does not match the sprite.";
                return false;
            }

            return true;
        }

        private static bool IsTight(Sprite sprite)
        {
            return sprite != null && sprite.packed && sprite.packingMode == SpritePackingMode.Tight;
        }

        private static Mesh OwnMesh(ArtDetailAsset asset, ArtDetailPart part)
        {
            string assetPath = AssetDatabase.GetAssetPath(asset);
            Mesh mesh = part.Mesh;
            bool owned = mesh != null
                && AssetDatabase.GetAssetPath(mesh) == assetPath
                && AssetDatabase.IsSubAsset(mesh);

            if (owned)
            {
                mesh.Clear();
                mesh.name = MeshName(asset, part);
                return mesh;
            }

            mesh = new Mesh { name = MeshName(asset, part) };
            AssetDatabase.AddObjectToAsset(mesh, asset);
            part.Mesh = mesh;
            return mesh;
        }

        private static string MeshName(ArtDetailAsset asset, ArtDetailPart part)
        {
            string partName = string.IsNullOrEmpty(part.Name) ? "Part" : part.Name;
            string meshName = asset.name + " " + partName;
            return meshName;
        }

        private static void FillGrid(Mesh mesh, Rect uv, int columns, int rows)
        {
            int stride = columns + 1;
            int vertexCount = stride * (rows + 1);
            Vector3[] vertices = new Vector3[vertexCount];
            Vector2[] texels = new Vector2[vertexCount];
            Vector3[] normals = new Vector3[vertexCount];

            for (int row = 0; row <= rows; row++)
            {
                float v = row / (float)rows;

                for (int column = 0; column <= columns; column++)
                {
                    float u = column / (float)columns;
                    int index = row * stride + column;
                    vertices[index] = new Vector3(-HALF_EXTENT + u, -HALF_EXTENT + v, 0f);
                    texels[index] = new Vector2(uv.x + uv.width * u, uv.y + uv.height * v);
                    normals[index] = _faceNormal;
                }
            }

            int[] triangles = new int[columns * rows * INDICES_PER_QUAD];
            int cursor = 0;

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int bottomLeft = row * stride + column;
                    int bottomRight = bottomLeft + 1;
                    int topLeft = bottomLeft + stride;
                    int topRight = topLeft + 1;
                    triangles[cursor] = bottomLeft;
                    triangles[cursor + 1] = topLeft;
                    triangles[cursor + 2] = bottomRight;
                    triangles[cursor + 3] = topLeft;
                    triangles[cursor + 4] = topRight;
                    triangles[cursor + 5] = bottomRight;
                    cursor += INDICES_PER_QUAD;
                }
            }

            Fill(mesh, vertices, texels, normals, triangles);
        }

        private static bool FillSprite(Mesh mesh, Sprite sprite, out string error)
        {
            error = null;
            Vector2[] source = sprite.vertices;
            ushort[] indices = sprite.triangles;
            Vector2[] spriteUv = sprite.uv;

            if (source == null || source.Length == 0 || indices == null || indices.Length == 0)
            {
                error = "The sprite has no mesh.";
                return false;
            }

            if (spriteUv == null || spriteUv.Length != source.Length)
            {
                error = "The sprite UV does not match its vertices.";
                return false;
            }

            Vector3[] vertices = new Vector3[source.Length];
            Vector3[] normals = new Vector3[source.Length];
            int[] triangles = new int[indices.Length];

            for (int i = 0; i < source.Length; i++)
            {
                vertices[i] = new Vector3(source[i].x, source[i].y, 0f);
                normals[i] = _faceNormal;
            }

            for (int i = 0; i < indices.Length; i++)
                triangles[i] = indices[i];

            Fill(mesh, vertices, spriteUv, normals, triangles);
            return true;
        }

        private static void Fill(Mesh mesh, Vector3[] vertices, Vector2[] uv, Vector3[] normals, int[] triangles)
        {
            mesh.indexFormat = vertices.Length > UINT16_VERTEX_LIMIT ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }
    }
}
