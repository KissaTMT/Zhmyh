using System.Collections.Generic;
using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Core
{
    /// <summary>
    /// Независимая копия видов в другую деталь того же типа. Совпадающие yaw и pitch перезаписываются.
    /// </summary>
    public static class DetailViewCopyService
    {
        private const float ANGLE_MATCH = 0.5f;

        public static string Copy(ArtDetailAsset source, ArtDetailAsset destination, bool mirrorX)
        {
            if (source == null || destination == null)
                return "Both details are required.";

            if (source == destination)
                return "The source and destination are the same detail.";

            source.EnsureData();
            destination.EnsureData();
            bool sameGrid = SameGrid(source, destination);
            Undo.RecordObject(destination, "Copy detail views");

            for (int i = 0; i < source.Views.Count; i++)
            {
                ArtDetailView copy = CopyView(source.Views[i], mirrorX, sameGrid);
                int existing = Find(destination, copy.Yaw, copy.Pitch);

                if (existing >= 0)
                    destination.Views[existing] = copy;
                else
                    destination.Views.Add(copy);
            }

            destination.EnsureData();
            EditorUtility.SetDirty(destination);

            if (sameGrid || HasGrid(source) == false)
                return null;

            return "The grids do not match: vertex edits were reset.";
        }

        private static bool HasGrid(ArtDetailAsset asset)
        {
            if (asset.Parts == null)
                return false;

            for (int i = 0; i < asset.Parts.Count; i++)
            {
                if (asset.Parts[i].Mode == ArtDetailMeshMode.Grid)
                    return true;
            }

            return false;
        }

        private static bool SameGrid(ArtDetailAsset source, ArtDetailAsset destination)
        {
            if (source.Parts == null || destination.Parts == null)
                return source.Parts == destination.Parts;

            if (source.Parts.Count != destination.Parts.Count)
                return false;

            for (int i = 0; i < source.Parts.Count; i++)
            {
                ArtDetailPart left = source.Parts[i];
                ArtDetailPart right = destination.Parts[i];

                if (left.Mode != right.Mode)
                    return false;

                if (left.Mode != ArtDetailMeshMode.Grid)
                    continue;

                if (left.Columns != right.Columns || left.Rows != right.Rows)
                    return false;

                if (left.LatticeColumns != right.LatticeColumns || left.LatticeRows != right.LatticeRows)
                    return false;
            }

            return true;
        }

        private static ArtDetailView CopyView(ArtDetailView view, bool mirrorX, bool sameGrid)
        {
            float yaw = view.Yaw;

            if (mirrorX)
                yaw = Mathf.Repeat(ArtDetailView.YAW_MAX - view.Yaw, ArtDetailView.YAW_MAX);

            Vector3 position = view.Position;

            if (mirrorX)
                position = new Vector3(-view.Position.x, view.Position.y, view.Position.z);

            Vector3 euler = view.Euler;

            if (mirrorX)
                euler = new Vector3(view.Euler.x, -view.Euler.y, -view.Euler.z);

            ArtDetailView copy = new ArtDetailView
            {
                Name = view.Name,
                Yaw = yaw,
                Pitch = view.Pitch,
                Position = position,
                Euler = euler,
                Scale = view.Scale
            };

            if (sameGrid == false || view.PartDeltas == null)
                return copy;

            copy.PartDeltas = new List<ArtDetailPartDelta>(view.PartDeltas.Count);

            for (int i = 0; i < view.PartDeltas.Count; i++)
            {
                ArtDetailPartDelta partDelta = view.PartDeltas[i];
                Vector3[] source = partDelta.Vertices;
                Vector3[] vertices = source != null ? (Vector3[])source.Clone() : null;
                Vector3[] lattice = partDelta.Lattice != null ? (Vector3[])partDelta.Lattice.Clone() : null;

                if (mirrorX && vertices != null)
                {
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                        vertices[vertex] = new Vector3(-vertices[vertex].x, vertices[vertex].y, vertices[vertex].z);
                }

                if (mirrorX && lattice != null)
                {
                    for (int node = 0; node < lattice.Length; node++)
                        lattice[node] = new Vector3(-lattice[node].x, lattice[node].y, lattice[node].z);
                }

                copy.PartDeltas.Add(new ArtDetailPartDelta { Vertices = vertices, Lattice = lattice });
            }

            return copy;
        }

        private static int Find(ArtDetailAsset asset, float yaw, float pitch)
        {
            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtDetailView view = asset.Views[i];

                if (Mathf.Abs(Mathf.DeltaAngle(view.Yaw, yaw)) <= ANGLE_MATCH && Mathf.Abs(view.Pitch - pitch) <= ANGLE_MATCH)
                    return i;
            }

            return -1;
        }
    }
}
