using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    public static partial class MeshShape
    {
        private static void GrowDeltas(ArtFormsAsset asset, int oldCount, int newCount)
        {
            if (asset.Views == null)
                return;

            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtFormsView view = asset.Views[i];

                if (view.VertexDelta == null || view.VertexDelta.Length == 0)
                    continue;

                if (view.VertexDelta.Length != oldCount)
                {
                    view.VertexDelta = null;
                    continue;
                }

                Vector3[] grown = new Vector3[newCount];
                System.Array.Copy(view.VertexDelta, grown, oldCount);
                view.VertexDelta = grown;
            }
        }

        private static void ShrinkDeltas(ArtFormsAsset asset, int removed)
        {
            if (asset.Views == null)
                return;

            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtFormsView view = asset.Views[i];
                Vector3[] source = view.VertexDelta;

                if (source == null || source.Length == 0)
                    continue;

                if (removed < 0 || removed >= source.Length)
                {
                    view.VertexDelta = null;
                    continue;
                }

                Vector3[] shrunk = new Vector3[source.Length - 1];
                int write = 0;

                for (int index = 0; index < source.Length; index++)
                {
                    if (index == removed)
                        continue;

                    shrunk[write] = source[index];
                    write++;
                }

                view.VertexDelta = shrunk;
            }
        }
    }
}
