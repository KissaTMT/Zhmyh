using System;
using System.Collections.Generic;
using _root.Scripts.ArtMesh.Authoring;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;
using _root.Scripts.ArtMesh.Authoring.ArtForms;
using _root.Scripts.ArtMesh.Runtime;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace _root.Scripts.ArtMesh.Editor
{
    /// <summary>
    /// Собирает префаб проводки: та же иерархия, без редакторских оболочек и с одним ArtMeshViewDriver.
    /// </summary>
    public static class ArtMeshRuntimePrefabBuilder
    {
        public static bool Build(string sourcePath, string outputPath, string rootName)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);

            if (asset == null)
            {
                Debug.LogError("ArtMesh source prefab is missing.");
                return false;
            }

            Scene previous = SceneManager.GetActiveScene();
            bool previousDirty = previous.IsValid() && previous.isDirty;
            Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            GameObject instance = null;
            bool saved = false;

            try
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, stage);

                if (instance == null || instance.GetComponent<ArtMeshAuthoringDriver>() == null)
                {
                    Debug.LogError(instance == null ? "ArtMesh source prefab did not instantiate." : MissingDriver(instance));
                    return false;
                }

                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(outputPath);

                if (existing == null)
                    saved = Create(instance, rootName, outputPath);
                else
                    saved = Rebuild(instance, rootName, outputPath);
            }
            finally
            {
                if (instance != null)
                    UnityEngine.Object.DestroyImmediate(instance);

                EditorSceneManager.CloseScene(stage, true);

                if (previous.IsValid())
                    SceneManager.SetActiveScene(previous);

                RestoreClean(previous, previousDirty);
            }

            if (saved == false)
                return false;

            Debug.Log("ArtMesh runtime prefab saved.");
            return true;
        }

        private static string MissingDriver(GameObject instance)
        {
            Component[] components = instance.GetComponents<Component>();
            string names = "";

            for (int i = 0; i < components.Length; i++)
            {
                if (i > 0)
                    names += ", ";

                if (components[i] == null)
                    names += "missing";
                else
                    names += components[i].GetType().Name;
            }

            int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(instance);
            string message = "ArtMesh source prefab has no authoring driver. Components: " + names + ". Missing scripts: " + missingScripts + ".";
            return message;
        }

        private static bool Create(GameObject instance, string rootName, string outputPath)
        {
            instance.name = rootName;
            Wiring wiring = Capture(instance);
            StripEditor(instance);
            Apply(instance, wiring);
            PrefabUtility.SaveAsPrefabAsset(instance, outputPath);
            return true;
        }

        private static bool Rebuild(GameObject instance, string rootName, string outputPath)
        {
            Wiring wiring = Capture(instance);
            StripEditor(instance);
            GameObject runtime = PrefabUtility.LoadPrefabContents(outputPath);

            try
            {
                runtime.name = rootName;
                ClearChildren(runtime.transform);
                MoveChildren(instance.transform, runtime.transform);
                Apply(runtime, wiring);
                PrefabUtility.SaveAsPrefabAsset(runtime, outputPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(runtime);
            }

            return true;
        }

        private static void RestoreClean(Scene scene, bool wasDirty)
        {
            if (wasDirty || scene.IsValid() == false || scene.isDirty == false)
                return;

            System.Reflection.MethodInfo[] methods = typeof(EditorSceneManager).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "ClearSceneDirtiness")
                    continue;

                methods[i].Invoke(null, new object[] { scene });
                return;
            }
        }

        private static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
        }

        private static void MoveChildren(Transform from, Transform to)
        {
            int count = from.childCount;
            Transform[] children = new Transform[count];

            for (int i = 0; i < count; i++)
                children[i] = from.GetChild(i);

            Scene scene = to.gameObject.scene;

            for (int i = 0; i < count; i++)
            {
                children[i].SetParent(null, false);
                SceneManager.MoveGameObjectToScene(children[i].gameObject, scene);
                children[i].SetParent(to, false);
            }
        }

        private struct Wiring
        {
            public ArtMeshViewDriver.BoneSlot[] Bones;
            public ArtMeshViewDriver.FormSlot[] Forms;
            public ArtMeshViewDriver.DetailSlot[] Details;
            public ArtMeshViewDriver.ChainSlot[] Chains;
            public ArtMeshViewDriver.BillboardSlot[] Billboards;
        }

        private static Wiring Capture(GameObject root)
        {
            ArtMeshViewBone[] bones = CollectBones(root.transform);
            ArtFormsRenderer[] forms = root.GetComponentsInChildren<ArtFormsRenderer>(true);

            if (forms.Length == 0)
                throw new System.InvalidOperationException("ArtMesh source has no forms.");

            ArtDetail[] details = root.GetComponentsInChildren<ArtDetail>(true);
            ArtConnectionPreview[] chains = root.GetComponentsInChildren<ArtConnectionPreview>(true);
            BillboardingMono[] billboards = root.GetComponentsInChildren<BillboardingMono>(true);
            Wiring wiring = new Wiring();
            wiring.Bones = BoneSlots(bones);
            wiring.Forms = FormSlots(forms, root.transform, bones);
            wiring.Details = DetailSlots(details, forms);
            wiring.Chains = ChainSlots(chains);
            wiring.Billboards = BillboardSlots(billboards);
            return wiring;
        }

        private static void StripEditor(GameObject root)
        {
            Strip<ArtFormsRenderer>(root);
            Strip<ArtDetail>(root);
            Strip<ArtConnectionPreview>(root);
            Strip<ArtMeshViewBone>(root);
            Strip<BillboardingMono>(root);
            Strip<ArtMeshAuthoringDriver>(root);
        }

        private static void Apply(GameObject root, Wiring wiring)
        {
            ArtMeshViewDriver driver = root.GetComponent<ArtMeshViewDriver>();

            if (driver == null)
                driver = root.AddComponent<ArtMeshViewDriver>();

            driver.Assign(wiring.Bones, wiring.Forms, wiring.Details, wiring.Chains, wiring.Billboards);
        }

        private static ArtMeshViewBone[] CollectBones(Transform root)
        {
            List<ArtMeshViewBone> bones = new List<ArtMeshViewBone>();

            for (int i = 0; i < root.childCount; i++)
            {
                ArtMeshViewBone bone = root.GetChild(i).GetComponent<ArtMeshViewBone>();

                if (bone == null)
                    continue;

                bones.Add(bone);
            }

            return bones.ToArray();
        }

        private static ArtMeshViewDriver.BoneSlot[] BoneSlots(ArtMeshViewBone[] bones)
        {
            ArtMeshViewDriver.BoneSlot[] slots = new ArtMeshViewDriver.BoneSlot[bones.Length];

            for (int i = 0; i < bones.Length; i++)
            {
                ArtMeshViewBone bone = bones[i];

                if (bone == null)
                    continue;

                ArtMeshViewDriver.BoneSlot slot = new ArtMeshViewDriver.BoneSlot();
                slot.Name = bone.gameObject.name;
                slot.Pose = bone.transform;
                slot.Bone = bone.Bone;
                slot.ViewSpace = FirstViewSpace(bone.transform);
                slots[i] = slot;
            }

            return slots;
        }

        private static Transform FirstViewSpace(Transform card)
        {
            ArtFormsRenderer[] forms = card.GetComponentsInChildren<ArtFormsRenderer>(true);

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i].ViewSpace != null)
                    return forms[i].ViewSpace;
            }

            if (forms.Length > 0)
                return forms[0].transform;

            return null;
        }

        private static ArtMeshViewDriver.FormSlot[] FormSlots(ArtFormsRenderer[] forms, Transform root, ArtMeshViewBone[] bones)
        {
            List<ArtMeshViewDriver.FormSlot> slots = new List<ArtMeshViewDriver.FormSlot>();

            for (int i = 0; i < forms.Length; i++)
            {
                ArtFormsRenderer form = forms[i];

                if (form == null)
                    continue;

                ArtMeshViewDriver.FormSlot slot = new ArtMeshViewDriver.FormSlot();
                slot.Form = form.transform;
                slot.Filter = form.GetComponent<MeshFilter>();
                slot.Renderer = form.GetComponent<MeshRenderer>();
                slot.Asset = form.Asset;
                slot.Material = form.Material;
                slot.ViewSpace = form.ViewSpace;
                slot.BoneIndex = BoneIndex(form.transform, root, bones);
                slots.Add(slot);
            }

            if (slots.Count == 0)
                throw new System.InvalidOperationException("ArtMesh source has no forms.");

            return slots.ToArray();
        }

        private static int BoneIndex(Transform form, Transform root, ArtMeshViewBone[] bones)
        {
            Transform cursor = form;

            while (cursor != null && cursor.parent != root)
                cursor = cursor.parent;

            if (cursor == null)
                return -1;

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i].transform == cursor)
                    return i;
            }

            return -1;
        }

        private static ArtMeshViewDriver.DetailSlot[] DetailSlots(ArtDetail[] details, ArtFormsRenderer[] forms)
        {
            ArtMeshViewDriver.DetailSlot[] slots = new ArtMeshViewDriver.DetailSlot[details.Length];

            for (int i = 0; i < details.Length; i++)
            {
                ArtDetail detail = details[i];

                if (detail == null)
                    continue;

                ArtMeshViewDriver.DetailSlot slot = new ArtMeshViewDriver.DetailSlot();
                slot.Detail = detail.transform;
                slot.FormIndex = FormIndex(forms, detail.Target);
                slot.Asset = detail.Asset;
                slot.Binding = CopyBinding(detail.Binding);
                slot.Mask = CopyMask(detail.Mask);
                slots[i] = slot;
            }

            return slots;
        }

        private static int FormIndex(ArtFormsRenderer[] forms, ArtFormsRenderer target)
        {
            if (target == null)
                return -1;

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] == target)
                    return i;
            }

            return -1;
        }

        private static ArtDetailBinding CopyBinding(ArtDetailBinding source)
        {
            ArtDetailBinding copy = new ArtDetailBinding();

            if (source == null)
                return copy;

            copy.IsBound = source.IsBound;
            copy.Triangle = source.Triangle;
            copy.Barycentric = source.Barycentric;
            copy.BasePosition = source.BasePosition;
            copy.VertexCount = source.VertexCount;
            return copy;
        }

        private static ArtDetailMaskSettings CopyMask(ArtDetailMaskSettings source)
        {
            ArtDetailMaskSettings copy = new ArtDetailMaskSettings();

            if (source == null)
                return copy;

            copy.Enabled = source.Enabled;
            copy.Inset = source.Inset;
            return copy;
        }

        private static ArtMeshViewDriver.ChainSlot[] ChainSlots(ArtConnectionPreview[] chains)
        {
            ArtMeshViewDriver.ChainSlot[] slots = new ArtMeshViewDriver.ChainSlot[chains.Length];

            for (int i = 0; i < chains.Length; i++)
            {
                ArtConnectionPreview chain = chains[i];

                if (chain == null)
                    continue;

                ArtMeshViewDriver.ChainSlot slot = new ArtMeshViewDriver.ChainSlot();
                slot.Name = chain.gameObject.name;
                slot.Asset = chain.Asset;
                slot.Space = chain.Space;
                if (chain.Asset != null && chain.Material == null)
                    throw new InvalidOperationException("Connection '" + chain.name + "' has no material.");

                slot.Material = chain.Material;
                slot.Host = chain.transform;
                slots[i] = slot;
            }

            return slots;
        }

        private static ArtMeshViewDriver.BillboardSlot[] BillboardSlots(BillboardingMono[] billboards)
        {
            ArtMeshViewDriver.BillboardSlot[] slots = new ArtMeshViewDriver.BillboardSlot[billboards.Length];

            for (int i = 0; i < billboards.Length; i++)
            {
                BillboardingMono billboard = billboards[i];

                if (billboard == null)
                    continue;

                ArtMeshViewDriver.BillboardSlot slot = new ArtMeshViewDriver.BillboardSlot
                {
                    Root = billboard.transform
                };
                slots[i] = slot;
            }

            return slots;
        }

        [MenuItem("Tools/ArtMesh/Bake Zhmyh", false, 121)]
        public static void BakeZhmyh()
        {
            const string SOURCE = "Assets/_root/ArtMesh/Editor/Models/Zhmyh/Zhmyh.prefab";
            const string OUTPUT = "Assets/_root/ArtMesh/Runtime/Models/Zhmyh/Zhmyh.prefab";
            const string ROOT = "Zhmyh";

            bool saved = Build(SOURCE, OUTPUT, ROOT);

            if (saved == false)
                throw new InvalidOperationException("ArtMesh bake failed.");

            AssetDatabase.SaveAssets();
        }

        private static void Strip<T>(GameObject root) where T : Component
        {
            T[] components = root.GetComponentsInChildren<T>(true);

            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] != null)
                    UnityEngine.Object.DestroyImmediate(components[i]);
            }
        }
    }
}
