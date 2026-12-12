using System.Collections.Generic;
using _root.Scripts.ArtMesh.Authoring;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtMotion;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor.ArtMotion
{
    public sealed class ArtMeshClipTarget
    {
        public string Path;
        public string Label;
        public ArtMeshTrackKind Kind;
        public Transform Transform;
        public Transform ViewSpace;
        public ArtDetail Detail;
        public ArtConnectionPreview Connection;
        public int PointIndex;
    }

    public static class ArtMeshClipCatalog
    {
        public static void Collect(Transform root, List<ArtMeshClipTarget> targets)
        {
            targets.Clear();

            if (root == null)
                return;

            ArtMeshViewBone[] bones = root.GetComponentsInChildren<ArtMeshViewBone>(true);

            for (int i = 0; i < bones.Length; i++)
            {
                ArtMeshViewBone bone = bones[i];

                if (bone == null)
                    continue;

                Add(targets, ArtMeshPaths.Of(root, bone.transform), bone.gameObject.name, ArtMeshTrackKind.PoseBone, bone.transform, null, null, null, -1);

                if (bone.Bone == null)
                    continue;

                Add(targets, ArtMeshPaths.Of(root, bone.Bone), bone.Bone.name, ArtMeshTrackKind.ViewBone, bone.Bone, FirstViewSpace(bone.transform), null, null, -1);
            }

            ArtFormsRenderer[] forms = root.GetComponentsInChildren<ArtFormsRenderer>(true);

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] == null)
                    continue;

                Add(targets, ArtMeshPaths.Of(root, forms[i].transform), forms[i].gameObject.name, ArtMeshTrackKind.Transform, forms[i].transform, null, null, null, -1);
            }

            ArtDetail[] details = root.GetComponentsInChildren<ArtDetail>(true);

            for (int i = 0; i < details.Length; i++)
            {
                ArtDetail detail = details[i];

                if (detail == null)
                    continue;

                Add(targets, ArtMeshPaths.Of(root, detail.transform), detail.gameObject.name, ArtMeshTrackKind.Detail, detail.transform, null, detail, null, -1);

                if (detail.Asset == null || detail.Asset.Parts == null)
                    continue;

                for (int part = 0; part < detail.Asset.Parts.Count; part++)
                {
                    Transform target = detail.PartTransform(part);

                    if (target == null)
                        continue;

                    string label = detail.gameObject.name + " / " + target.name;
                    Add(targets, ArtMeshPaths.Of(root, target), label, ArtMeshTrackKind.Transform, target, null, detail, null, part);
                }
            }

            ArtConnectionPreview[] connections = root.GetComponentsInChildren<ArtConnectionPreview>(true);

            for (int i = 0; i < connections.Length; i++)
            {
                ArtConnectionPreview connection = connections[i];

                if (connection == null || connection.Asset == null || connection.Asset.Points == null)
                    continue;

                for (int point = 0; point < connection.Asset.Points.Count; point++)
                {
                    string path = ArtMeshPaths.Point(connection.gameObject.name, point);
                    string label = connection.gameObject.name + " / " + point.ToString();
                    Add(targets, path, label, ArtMeshTrackKind.ChainPoint, null, null, null, connection, point);
                }
            }
        }

        public static void RememberRests(List<ArtMeshClipTarget> targets)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                ArtMeshClipTarget target = targets[i];

                if (target.Transform == null)
                    continue;

                if (target.Kind != ArtMeshTrackKind.PoseBone && target.Kind != ArtMeshTrackKind.Transform)
                    continue;

                ArtMeshMotionPreview.RememberRest(target.Transform, ArtMeshRest.From(target.Transform));
            }
        }

        private static Transform FirstViewSpace(Transform poseBone)
        {
            ArtFormsRenderer[] forms = poseBone.GetComponentsInChildren<ArtFormsRenderer>(true);

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] != null && forms[i].ViewSpace != null)
                    return forms[i].ViewSpace;
            }

            return null;
        }

        private static void Add(List<ArtMeshClipTarget> targets, string path, string label, ArtMeshTrackKind kind, Transform transform, Transform viewSpace, ArtDetail detail, ArtConnectionPreview connection, int pointIndex)
        {
            if (string.IsNullOrEmpty(path))
                return;

            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].Path == path)
                    return;
            }

            ArtMeshClipTarget target = new ArtMeshClipTarget();
            target.Path = path;
            target.Label = label;
            target.Kind = kind;
            target.Transform = transform;
            target.ViewSpace = viewSpace;
            target.Detail = detail;
            target.Connection = connection;
            target.PointIndex = pointIndex;
            targets.Add(target);
        }
    }
}
