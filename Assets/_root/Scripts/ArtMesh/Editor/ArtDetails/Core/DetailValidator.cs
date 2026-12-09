using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    public struct DetailIssue
    {
        public string Text;
        public bool IsError;

        public DetailIssue(string text, bool isError)
        {
            Text = text;
            IsError = isError;
        }
    }

    /// <summary>Проверяет, что деталь настроена правильно, и объясняет, чего не хватает. Только чтение.</summary>
    public static class DetailValidator
    {
        private const string MASK_SHADER = "ArtDetails/MaskedUnlit";

        public static List<DetailIssue> Validate(ArtDetail detail)
        {
            List<DetailIssue> issues = new List<DetailIssue>();

            if (detail == null)
                return issues;

            ArtFormsRenderer target = detail.Target;

            if (target == null)
            {
                issues.Add(new DetailIssue("No target is set: the ArtFormsRenderer the detail sits on.", true));
                return issues;
            }

            ArtFormsAsset meshAsset = target.Asset;

            if (meshAsset == null || meshAsset.Mesh == null)
                issues.Add(new DetailIssue("The target has no baked mesh (ArtForms → Mesh → Bake).", true));
            else if (meshAsset.Geometry == null || meshAsset.Geometry.IsValid == false)
                issues.Add(new DetailIssue("The target mesh is not readable: enable Read/Write on the mesh (required for binding and the mask).", true));

            if (detail.IsChildOfTarget == false)
                issues.Add(new DetailIssue("The detail must be a direct child of the target. Otherwise the local Transform does not match the ArtForms axes.", false));

            if (detail.Asset == null)
                issues.Add(new DetailIssue("No ArtDetailAsset: there is nowhere to save views.", false));

            ArtDetailBinding binding = detail.Binding;

            if (binding.IsBound == false)
                issues.Add(new DetailIssue("The detail is not bound to a place on the mesh. Place it where it should sit and click Bind At Detail Position.", false));
            else if (meshAsset != null && meshAsset.Geometry != null && binding.VertexCount != meshAsset.Geometry.VertexCount)
                issues.Add(new DetailIssue("The binding is out of date (the mesh was rebaked). Click Rebind.", true));

            if (detail.Asset != null && detail.Asset.Parts != null)
            {
                for (int i = 0; i < detail.Asset.Parts.Count; i++)
                {
                    ArtDetailPart part = detail.Asset.Parts[i];
                    string partName = part.Name;

                    if (part.Mesh == null)
                        issues.Add(new DetailIssue("Part \"" + partName + "\": no mesh. Bake it on the Setup tab.", false));

                    if (part.Material == null)
                        issues.Add(new DetailIssue("Part \"" + partName + "\": no material.", false));
                }
            }

            if (detail.Mask.Enabled)
            {
                if (meshAsset != null && meshAsset.Mesh != null && meshAsset.Topology.IsRadialFor(meshAsset.VertexCount) == false)
                    issues.Add(new DetailIssue("The target mesh is not radial: a silhouette for the mask cannot be built, so the mask is disabled.", false));

                Renderer[] renderers = detail.GetComponentsInChildren<Renderer>(true);

                if (renderers.Length == 0)
                    issues.Add(new DetailIssue("The detail has no renderers. Add a part and bake the mesh.", false));

                foreach (Renderer renderer in renderers)
                {
                    Material material = renderer.sharedMaterial;

                    if (material == null || material.shader == null || material.shader.name != MASK_SHADER)
                    {
                        string rendererName = renderer.name;
                        string message = "Renderer \"" + rendererName + "\": the mask requires shader " + MASK_SHADER + ".";
                        issues.Add(new DetailIssue(message, false));
                        break;
                    }
                }
            }

            return issues;
        }
    }
}
