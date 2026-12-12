using System;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>
    /// Построение и запекание меша разделены.
    /// Build собирает вершины и треугольники из спрайта.
    /// Правка формы после этого пересчитывает UV обводки.
    /// Bake записывает UV уже собранного меша и не строит его заново.
    /// </summary>
    public static class ArtFormsBaker
    {
        public static bool Build(ArtFormsAsset asset, ArtFormsAuthoring authoring, out string error)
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

            Undo.RecordObject(asset, "Build ArtForms mesh");
            Undo.RecordObject(authoring, "Build ArtForms mesh");
            authoring.Anchor = anchor;
            Mesh mesh = EnsureMesh(asset);
            Undo.RecordObject(mesh, "Build ArtForms mesh");
            asset.Topology.Rays = authoring.Build.Rays;
            asset.Topology.Rings = authoring.Build.Rings;
            asset.Topology.RingBias = authoring.Build.RingBias;
            asset.VertexOutlined = null;
            MeshShape.Write(asset, data.Vertices, data.Triangles);
            if (asset.EnsureViewData())
                asset.MarkDataChanged();

            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(authoring);
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>Пересчитывает UV обводки текущего меша. Вершины и треугольники не меняет.</summary>
        public static bool Bake(ArtFormsAsset asset, out string error)
        {
            error = null;
            Mesh mesh = asset != null ? asset.Mesh : null;

            if (mesh == null)
            {
                error = "Build the mesh first.";
                return false;
            }

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            Undo.RecordObject(mesh, "Bake ArtForms");
            Undo.RecordObject(asset, "Bake ArtForms");
            MeshShape.Write(asset, vertices, triangles);
            asset.EnsureViewData();
            ArtFormsPayloadBaker.Write(asset);
            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return true;
        }

        private static Mesh EnsureMesh(ArtFormsAsset asset)
        {
            Mesh mesh = asset.Mesh;
            bool created = mesh == null || AssetDatabase.IsSubAsset(mesh) == false;

            if (created == false)
                return mesh;

            string meshName = asset.name + "_Mesh";
            mesh = new Mesh { name = meshName };
            AssetDatabase.AddObjectToAsset(mesh, asset);
            asset.Mesh = mesh;
            return mesh;
        }
    }
}
