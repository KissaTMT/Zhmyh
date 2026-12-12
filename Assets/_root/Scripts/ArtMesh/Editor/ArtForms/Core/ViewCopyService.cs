using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>
    /// Независимая копия выбранных видов в другую форму. Совпадающие yaw и pitch перезаписываются.
    /// Отражение при копировании — те же оси и части, что у Mirror. Решётка копируется вместе с видом.
    /// При другом числе вершин правки вершин сбрасываются.
    /// </summary>
    public static class ViewCopyService
    {
        private const float ANGLE_MATCH = 0.5f;

        public static string Copy(ArtFormsAsset source, ArtFormsAsset destination, IReadOnlyList<int> viewIndices, bool mirrorX, bool mirrorY, bool mirrorOffset, bool mirrorVertices, bool mirrorAngles, MirrorPivot pivot, Transform axisProxy)
        {
            if (source == null || destination == null)
                return "Both forms are required.";

            if (source == destination)
                return "The source and destination are the same form.";

            if (HasView(source, viewIndices) == false)
                return "Select at least one view.";

            bool mirror = (mirrorX || mirrorY) && (mirrorOffset || mirrorVertices || mirrorAngles);
            bool needsFrame = mirror && mirrorVertices;
            source.EnsureViewData();
            destination.EnsureViewData();
            bool sameVertices = source.VertexCount > 0 && source.VertexCount == destination.VertexCount;
            bool mirrorShape = mirror && mirrorVertices && sameVertices;
            string shapeWarning = null;
            Undo.RecordObject(destination, "Copy form views");

            for (int i = 0; i < viewIndices.Count; i++)
            {
                int index = viewIndices[i];

                if (index < 0 || index >= source.Views.Count)
                    continue;

                ArtFormsView sourceView = source.Views[index];
                ArtFormsView copy = sourceView.Clone();

                if (sameVertices == false)
                    copy.VertexDelta = null;

                MirrorFrame frame = MirrorFrame.PartOrigin;

                if (needsFrame && MirrorFrames.TryResolve(pivot, source, axisProxy, out frame, out string frameError) == false)
                    return frameError;

                bool mirrorShapeThis = mirrorShape;

                if (mirrorShapeThis && MirrorPermutation.Build(source, mirrorX, mirrorY, frame, out string mirrorError) == null)
                {
                    mirrorShapeThis = false;
                    shapeWarning = string.IsNullOrEmpty(mirrorError) ? "Vertices were not mirrored." : "Vertices were not mirrored: " + mirrorError;
                }

                if (mirror && ViewMirrorService.TryMirror(source, copy, mirrorX, mirrorY, mirrorOffset, mirrorShapeThis, mirrorAngles, frame, out string error) == false)
                    return error;

                int existing = Find(destination, copy.Yaw, copy.Pitch);

                if (existing >= 0)
                    destination.Views[existing] = copy;
                else
                    destination.Views.Add(copy);
            }

            destination.EnsureViewData();
            destination.MarkDataChanged();
            EditorUtility.SetDirty(destination);

            if (sameVertices == false)
                return "Vertex counts do not match: vertex edits were cleared.";

            return shapeWarning;
        }

        private static bool HasView(ArtFormsAsset source, IReadOnlyList<int> viewIndices)
        {
            if (viewIndices == null || source.Views == null)
                return false;

            for (int i = 0; i < viewIndices.Count; i++)
            {
                int index = viewIndices[i];

                if (index >= 0 && index < source.Views.Count)
                    return true;
            }

            return false;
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
