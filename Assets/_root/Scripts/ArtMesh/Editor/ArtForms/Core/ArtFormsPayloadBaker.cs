using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>
    /// Пишет в ассет атлас ключей, плоские дельты и обводку. Игра читает их по DataVersion и не собирает заново.
    /// </summary>
    public static class ArtFormsPayloadBaker
    {
        private const float VERTEX_EPSILON_SQR = 1e-8f;

        public static void Write(ArtFormsAsset asset)
        {
            if (asset == null || asset.Mesh == null || asset.VertexCount <= 0)
                return;

            asset.EnsureViewData();
            CheckVertexOrder(asset);
            ArtFormsKeyAtlas.Rebuild(asset);
            Texture2D built = ArtFormsKeyAtlas.Get(asset);
            Vector3[] deltas = ArtFormsKeyAtlas.Deltas(asset);
            Texture2D atlas = StoreAtlas(asset, built);
            Vector3[] deltaCopy = deltas != null ? (Vector3[])deltas.Clone() : System.Array.Empty<Vector3>();
            ArtFormsOutline outline = new ArtFormsOutline();
            Vector4[] vertices;
            Vector4[] triangles;
            int triangleCount;
            ArtFormsGeometry geometry = asset.Geometry;
            outline.CopyBake(geometry.BasePos, geometry.Triangles, asset.VertexOutlined, out vertices, out triangles, out triangleCount);
            outline.Dispose();
            asset.StoreBake(atlas, deltaCopy, vertices, triangles, triangleCount);
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(atlas);
        }

        private static void CheckVertexOrder(ArtFormsAsset asset)
        {
            Vector3[] meshVertices = asset.Mesh.vertices;
            Vector3[] written = asset.Geometry != null ? asset.Geometry.BasePos : null;

            if (written == null || meshVertices == null || written.Length != meshVertices.Length)
                throw new System.InvalidOperationException("ArtForms mesh vertex order does not match the outline index.");

            for (int i = 0; i < written.Length; i++)
            {
                if ((written[i] - meshVertices[i]).sqrMagnitude > VERTEX_EPSILON_SQR)
                    throw new System.InvalidOperationException("ArtForms vertex " + i + " is not the shader SV_VertexID.");
            }
        }

        private static Texture2D StoreAtlas(ArtFormsAsset asset, Texture2D built)
        {
            if (built == null)
                return null;

            Texture2D atlas = asset.BakedAtlas;

            if (atlas == null || atlas.width != built.width || atlas.height != built.height)
            {
                if (atlas != null)
                    Object.DestroyImmediate(atlas, true);

                atlas = new Texture2D(built.width, built.height, TextureFormat.RGBAFloat, false, true)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = asset.name + "_Atlas"
                };
                AssetDatabase.AddObjectToAsset(atlas, asset);
            }

            atlas.LoadRawTextureData(built.GetRawTextureData());
            atlas.Apply(false, false);
            return atlas;
        }
    }
}
