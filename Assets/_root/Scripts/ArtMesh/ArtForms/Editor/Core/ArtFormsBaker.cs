using System;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Запекает меш из Source Sprite (данные авторинга) в под-ассет ArtFormsAsset и обновляет зависящие данные:
    /// раскладку вершин, область сетки, данные видов.
    /// </summary>
    public static class ArtFormsBaker
    {
        private const int INDEX_32_VERTEX_THRESHOLD = 65000;
        private const float MIN_LATTICE_PAD = 0.05f;
        private const float LATTICE_PAD_FRACTION = 0.15f;
        private const float MIRROR_SPAN = 2f;

        public static bool Bake(ArtFormsAsset asset, ArtFormsAuthoring authoring, out string error)
        {
            error = null;

            if (asset == null)
            {
                error = "No ArtFormsAsset.";
                return false;
            }

            if (authoring == null)
            {
                error = "No authoring data (the asset must be in the project).";
                return false;
            }

            if (authoring.SourceSprite == null)
            {
                error = "Source Sprite is not assigned.";
                return false;
            }

            RadialMeshData data;
            Vector2 anchor = authoring.Anchor;

            try
            {
                data = RadialMeshBuilder.Build(authoring.SourceSprite, authoring.Build, ref anchor, authoring.AutoAnchor);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }

            Undo.RecordObject(asset, "Bake ArtForms");
            Undo.RecordObject(authoring, "Bake ArtForms");
            authoring.Anchor = anchor;

            Mesh mesh = asset.Mesh;
            bool created = mesh == null || AssetDatabase.IsSubAsset(mesh) == false;

            if (created)
            {
                string assetName = asset.name;
                string meshName = assetName + "_Mesh";
                mesh = new Mesh { name = meshName };
            }
            else
                mesh.Clear();

            mesh.indexFormat = data.Vertices.Length > INDEX_32_VERTEX_THRESHOLD
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = data.Vertices;
            mesh.SetUVs(0, data.Normals);           // UV0 = нормаль внешнего кольца для фрагментной обводки
            mesh.subMeshCount = 1;
            mesh.SetTriangles(data.Triangles, 0);
            mesh.bounds = data.Bounds;

            if (created)
                AssetDatabase.AddObjectToAsset(mesh, asset);

            asset.Mesh = mesh;
            asset.Topology.Rays = authoring.Build.Rays;
            asset.Topology.Rings = authoring.Build.Rings;
            asset.Topology.RingBias = authoring.Build.RingBias;

            UpdateLatticeArea(asset, data.Vertices);
            asset.InvalidateGeometry();
            asset.EnsureViewData();

            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(authoring);
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>Сетка симметрична относительно x = 0 (нужно для зеркальных видов) и чуть больше формы (под обводку).</summary>
        private static void UpdateLatticeArea(ArtFormsAsset asset, Vector3[] vertices)
        {
            float halfWidth = 0f;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            foreach (Vector3 vertex in vertices)
            {
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(vertex.x));
                minY = Mathf.Min(minY, vertex.y);
                maxY = Mathf.Max(maxY, vertex.y);
            }

            float pad = Mathf.Max(MIN_LATTICE_PAD, (maxY - minY) * LATTICE_PAD_FRACTION);
            asset.LatticeMin = new Vector2(-halfWidth - pad, minY - pad);
            asset.LatticeSize = new Vector2(MIRROR_SPAN * (halfWidth + pad), maxY - minY + MIRROR_SPAN * pad);
        }
    }
}
