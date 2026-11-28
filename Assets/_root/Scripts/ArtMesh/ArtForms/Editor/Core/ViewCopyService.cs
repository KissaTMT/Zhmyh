using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Независимая копия видов в другую форму. Совпадающие yaw и pitch перезаписываются.
    /// Отражение при копировании — те же оси и части, что у Mirror. Решётка в копию не переносится.
    /// При другом числе вершин правки вершин сбрасываются.
    /// </summary>
    public static class ViewCopyService
    {
        private const float ANGLE_MATCH = 0.5f;

        public static string Copy(ArtFormsAsset source, ArtFormsAsset destination, bool mirrorX, bool mirrorY, bool mirrorOffset, bool mirrorVertices, bool mirrorAngles)
        {
            if (source == null || destination == null)
                return "Both forms are required.";

            if (source == destination)
                return "The source and destination are the same form.";

            bool mirror = (mirrorX || mirrorY) && (mirrorOffset || mirrorVertices || mirrorAngles);
            source.EnsureViewData();
            destination.EnsureViewData();
            bool sameVertices = source.VertexCount > 0 && source.VertexCount == destination.VertexCount;
            bool mirrorShape = mirror && mirrorVertices && sameVertices;
            string shapeWarning = null;

            if (mirrorShape && MirrorPermutation.Build(source, mirrorX, mirrorY, out string mirrorError) == null)
            {
                mirrorShape = false;
                shapeWarning = string.IsNullOrEmpty(mirrorError) ? "Vertices were not mirrored." : "Vertices were not mirrored: " + mirrorError;
            }

            Undo.RecordObject(destination, "Copy form views");

            for (int i = 0; i < source.Views.Count; i++)
            {
                ArtFormsView copy = source.Views[i].Clone();
                copy.LatticeDelta = null;

                if (sameVertices == false)
                    copy.VertexDelta = null;

                if (mirror && ViewMirrorService.TryMirror(source, copy, mirrorX, mirrorY, mirrorOffset, mirrorShape, mirrorAngles, out string error) == false)
                    return error;

                int existing = Find(destination, copy.Yaw, copy.Pitch);

                if (existing >= 0)
                    destination.Views[existing] = copy;
                else
                    destination.Views.Add(copy);
            }

            destination.EnsureViewData();
            EditorUtility.SetDirty(destination);

            if (sameVertices == false)
                return "Vertex counts do not match: vertex edits were cleared.";

            return shapeWarning;
        }

        private static int Find(ArtFormsAsset asset, float yaw, float pitch)
        {
            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtFormsView view = asset.Views[i];

                if (Mathf.Abs(Mathf.DeltaAngle(view.Yaw, yaw)) <= ANGLE_MATCH && Mathf.Abs(view.Pitch - pitch) <= ANGLE_MATCH)
                    return i;
            }

            return -1;
        }
    }
}
