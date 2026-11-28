using System.Collections.Generic;
using _Project._root.Scripts.ArtMesh.ArtConnections.Runtime;
using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.Legacy.Editor
{
    /// <summary>
    /// Снимает формы, детали и соединения с болванки.
    /// У каждой формы, части и точки соединения остаётся кость.
    /// </summary>
    public static class ArtCharacterBuilder
    {
        private const string BILLBOARD_NAME = "Billboard";
        private const string CONNECTIONS_NAME = "Connections";
        private const string POINT_PREFIX = "Point ";
        private const string BONE_NAME = "Bone";
        private const string SOURCE_PREFAB = "Assets/_root/ArtMeshAsstets/Zhmyh.prefab";
        private const string BAKED_PREFAB = "Assets/_root/Zhmyh.prefab";

        [MenuItem("Tools/ArtMesh/Bake Legacy Zhmyh")]
        public static void BakeRootZhmyh()
        {
            string error;
            bool baked = TryBakeRootZhmyh(out error);

            if (baked)
                return;

            if (Application.isBatchMode)
                throw new System.InvalidOperationException(error);

            EditorUtility.DisplayDialog("Legacy Character", error, "OK");
        }

        public static GameObject Create(Transform source, Camera camera, string prefabPath, out string error)
        {
            error = null;

            if (source == null)
            {
                error = "No source.";
                return null;
            }

            ArtFormsRenderer[] renderers = source.GetComponentsInChildren<ArtFormsRenderer>(true);
            List<ArtFormsRenderer> drawn = new List<ArtFormsRenderer>();

            for (int i = 0; i < renderers.Length; i++)
            {
                if (CanDraw(renderers[i]))
                    drawn.Add(renderers[i]);
            }

            if (drawn.Count == 0)
            {
                error = "The source has no forms with a mesh.";
                return null;
            }

            GameObject character = new GameObject(source.name);
            character.SetActive(false);
            PlaceLike(character.transform, source);
            Transform billboard = CreateBillboard(character.transform, camera);
            ArtBakedCharacter.Form[] forms = new ArtBakedCharacter.Form[drawn.Count];

            for (int i = 0; i < drawn.Count; i++)
            {
                forms[i] = CaptureForm(character.transform, drawn[i]);
                forms[i].Bone = CreateFormBone(billboard, drawn[i].name, forms[i]);
            }

            List<ArtBakedCharacter.Detail> details = CaptureDetails(source, drawn, forms);
            ArtBakedCharacter.Connection[] connections = CaptureConnections(source, character.transform);
            ArtBakedCharacter baked = character.AddComponent<ArtBakedCharacter>();
            baked.Setup(camera, forms, details.ToArray(), connections);
            int formCount = forms.Length;
            int detailCount = details.Count;
            int connectionCount = connections.Length;
            Debug.Log("Legacy character bones ready. Forms: " + formCount + ", details: " + detailCount + ", connections: " + connectionCount);

            return Save(character, prefabPath);
        }

        public static bool TryBakeRootZhmyh(out string error)
        {
            GameObject sourceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SOURCE_PREFAB);

            if (sourceAsset == null)
            {
                error = "Source prefab is missing.";
                return false;
            }

            GameObject source = (GameObject)PrefabUtility.InstantiatePrefab(sourceAsset);

            try
            {
                GameObject character = Create(source.transform, null, BAKED_PREFAB, out error);

                if (character == null)
                    return false;

                Debug.Log("Baked " + BAKED_PREFAB);
                Object.DestroyImmediate(character);
                return true;
            }
            finally
            {
                if (source != null)
                    Object.DestroyImmediate(source);
            }
        }

        private static bool CanDraw(ArtFormsRenderer form)
        {
            if (form == null || form.Asset == null || form.Asset.Mesh == null || form.Material == null)
                return false;

            if (form.Asset.Views == null)
                return false;

            MeshRenderer renderer = form.GetComponent<MeshRenderer>();

            if (renderer == null || renderer.enabled == false)
                return false;

            return IsShown(form.gameObject);
        }

        private static bool IsShown(GameObject go)
        {
            if (go.scene.IsValid())
                return go.activeInHierarchy;

            return go.activeSelf;
        }

        private static void PlaceLike(Transform character, Transform source)
        {
            if (source.gameObject.scene.IsValid())
                character.SetParent(source.parent, false);

            character.localPosition = source.localPosition;
            character.localRotation = source.localRotation;
            character.localScale = source.localScale;
        }

        private static Transform CreateBillboard(Transform character, Camera camera)
        {
            GameObject billboardObject = new GameObject(BILLBOARD_NAME);
            billboardObject.transform.SetParent(character, false);
            BillboardingMono billboarding = billboardObject.AddComponent<BillboardingMono>();
            billboarding.Root = billboardObject.transform;

            if (camera != null)
                billboarding.RefTransform = camera.transform;

            return billboardObject.transform;
        }

        private static Transform CreateFormBone(Transform billboard, string name, ArtBakedCharacter.Form form)
        {
            Transform bone = CreateChild(billboard, name);
            bone.localPosition = form.Position;
            bone.localRotation = form.Rotation;
            bone.localScale = form.Scale;
            return bone;
        }

        private static ArtBakedCharacter.Form CaptureForm(Transform character, ArtFormsRenderer form)
        {
            Matrix4x4 local = character.worldToLocalMatrix * form.transform.localToWorldMatrix;
            Quaternion billboardYaw = BillboardYaw(character, form.transform);

            return new ArtBakedCharacter.Form
            {
                Asset = form.Asset,
                Material = form.Material,
                Position = Quaternion.Inverse(billboardYaw) * local.GetPosition(),
                Rotation = Quaternion.Inverse(billboardYaw) * local.rotation,
                Scale = new Vector3(
                    local.GetColumn(0).magnitude,
                    local.GetColumn(1).magnitude,
                    local.GetColumn(2).magnitude)
            };
        }

        private static Quaternion BillboardYaw(Transform character, Transform form)
        {
            BillboardingMono billboard = form.GetComponentInParent<BillboardingMono>();

            if (billboard == null)
                return Quaternion.identity;

            Transform visual = billboard.Root != null ? billboard.Root : billboard.transform;
            Matrix4x4 visualLocal = character.worldToLocalMatrix * visual.localToWorldMatrix;
            return Quaternion.Euler(0f, visualLocal.rotation.eulerAngles.y, 0f);
        }

        private static List<ArtBakedCharacter.Detail> CaptureDetails(
            Transform source,
            List<ArtFormsRenderer> forms,
            ArtBakedCharacter.Form[] bakedForms)
        {
            List<ArtBakedCharacter.Detail> details = new List<ArtBakedCharacter.Detail>();
            ArtDetail[] found = source.GetComponentsInChildren<ArtDetail>(true);

            for (int i = 0; i < found.Length; i++)
            {
                ArtDetail detail = found[i];

                if (detail == null || detail.Asset == null || IsShown(detail.gameObject) == false)
                    continue;

                if (detail.isActiveAndEnabled == false && detail.gameObject.scene.IsValid())
                    continue;

                int formIndex = FormIndex(forms, detail.Target);

                if (formIndex < 0 || bakedForms[formIndex].Bone == null)
                    continue;

                ArtBakedCharacter.Detail baked = new ArtBakedCharacter.Detail
                {
                    Asset = detail.Asset,
                    Form = formIndex,
                    Binding = Copy(detail.Binding),
                    Mask = Copy(detail.Mask),
                    Root = CreateChild(bakedForms[formIndex].Bone, detail.name),
                    Parts = CreatePartBones(detail.Asset)
                };
                ParentParts(baked.Root, baked.Parts);
                details.Add(baked);
            }

            return details;
        }

        private static Transform[] CreatePartBones(ArtDetailAsset asset)
        {
            if (asset.Parts == null)
                return new Transform[0];

            Transform[] parts = new Transform[asset.Parts.Count];

            for (int i = 0; i < asset.Parts.Count; i++)
            {
                ArtDetailPart part = asset.Parts[i];
                GameObject boneObject = new GameObject(part != null && string.IsNullOrEmpty(part.Name) == false ? part.Name : BONE_NAME);
                Transform bone = boneObject.transform;

                if (part != null)
                {
                    bone.localPosition = part.LocalPosition;
                    bone.localRotation = Quaternion.Euler(part.LocalEuler);
                    bone.localScale = ArtDetailUvMirror.SceneScale(part.LocalScale);
                }

                parts[i] = bone;
            }

            return parts;
        }

        private static void ParentParts(Transform root, Transform[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                Transform part = parts[i];

                if (part == null)
                    continue;

                string name = UniqueName(root, part.name);
                part.name = name;
                part.SetParent(root, false);
            }
        }

        private static ArtBakedCharacter.Connection[] CaptureConnections(Transform source, Transform character)
        {
            ArtConnectionPreview[] found = source.GetComponentsInChildren<ArtConnectionPreview>(true);
            List<ArtBakedCharacter.Connection> connections = new List<ArtBakedCharacter.Connection>();
            Transform folder = null;

            for (int i = 0; i < found.Length; i++)
            {
                ArtConnectionPreview preview = found[i];

                if (preview == null || preview.Asset == null || preview.Asset.Points == null)
                    continue;

                if (IsShown(preview.gameObject) == false)
                    continue;

                if (preview.isActiveAndEnabled == false && preview.gameObject.scene.IsValid())
                    continue;

                if (preview.Asset.Points.Count < ArtConnectionAsset.MIN_POINTS)
                    continue;

                if (folder == null)
                    folder = CreateChild(character, CONNECTIONS_NAME);

                Transform root = CreateChild(folder, preview.name);
                Transform space = preview.Character != null ? preview.Character : source;
                PlaceInCharacter(character, root, space);
                connections.Add(new ArtBakedCharacter.Connection
                {
                    Asset = preview.Asset,
                    Material = preview.Material,
                    Root = root,
                    Points = CreatePointBones(root, preview.Asset)
                });
            }

            return connections.ToArray();
        }

        private static Transform[] CreatePointBones(Transform root, ArtConnectionAsset asset)
        {
            Transform[] points = new Transform[asset.Points.Count];
            Transform parent = root;

            for (int i = 0; i < asset.Points.Count; i++)
            {
                ArtConnectionPoint point = asset.Points[i];
                Transform bone = CreateChild(parent, POINT_PREFIX + i);

                if (point != null)
                {
                    bone.localPosition = point.Position;
                    bone.localRotation = ArtConnectionPoint.NormalizeRotation(point.Rotation);
                }

                bone.localScale = Vector3.one;
                points[i] = bone;
                parent = bone;
            }

            return points;
        }

        private static void PlaceInCharacter(Transform character, Transform bone, Transform space)
        {
            Matrix4x4 local = character.worldToLocalMatrix * space.localToWorldMatrix;
            bone.localPosition = local.GetPosition();
            bone.localRotation = local.rotation;
            bone.localScale = new Vector3(
                local.GetColumn(0).magnitude,
                local.GetColumn(1).magnitude,
                local.GetColumn(2).magnitude);
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            GameObject child = new GameObject(UniqueName(parent, name));
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private static string UniqueName(Transform parent, string name)
        {
            string candidate = string.IsNullOrEmpty(name) ? BONE_NAME : name;

            if (HasChild(parent, candidate) == false)
                return candidate;

            int suffix = 2;

            while (HasChild(parent, candidate + " " + suffix))
                suffix++;

            return candidate + " " + suffix;
        }

        private static bool HasChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).name == name)
                    return true;
            }

            return false;
        }

        private static int FormIndex(List<ArtFormsRenderer> forms, ArtFormsRenderer target)
        {
            if (target == null)
                return -1;

            for (int i = 0; i < forms.Count; i++)
            {
                if (forms[i] == target)
                    return i;
            }

            return -1;
        }

        private static ArtDetailBinding Copy(ArtDetailBinding source)
        {
            if (source == null)
                return new ArtDetailBinding();

            return new ArtDetailBinding
            {
                IsBound = source.IsBound,
                Triangle = source.Triangle,
                Barycentric = source.Barycentric,
                BasePosition = source.BasePosition,
                VertexCount = source.VertexCount
            };
        }

        private static ArtDetailMaskSettings Copy(ArtDetailMaskSettings source)
        {
            if (source == null)
                return new ArtDetailMaskSettings();

            return new ArtDetailMaskSettings
            {
                Enabled = source.Enabled,
                Inset = source.Inset
            };
        }

        private static GameObject Save(GameObject character, string path)
        {
            ApplyExistingPlacement(character, path);
            character.SetActive(true);
            Transform parent = character.transform.parent;
            Vector3 position = character.transform.localPosition;
            Quaternion rotation = character.transform.localRotation;
            Vector3 scale = character.transform.localScale;

            PrefabUtility.SaveAsPrefabAsset(character, path);
            Object.DestroyImmediate(character);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(path));
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = scale;
            Undo.RegisterCreatedObjectUndo(instance, "Create Character");
            return instance;
        }

        private static void ApplyExistingPlacement(GameObject character, string path)
        {
            GameObject previous = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (previous == null)
                return;

            character.transform.SetParent(null, false);
            character.transform.localPosition = previous.transform.localPosition;
            character.transform.localRotation = previous.transform.localRotation;
            character.transform.localScale = previous.transform.localScale;
        }
    }
}
