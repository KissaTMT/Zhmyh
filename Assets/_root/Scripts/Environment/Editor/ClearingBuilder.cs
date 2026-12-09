using System.IO;
using _root.Scripts.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace _root.Scripts.Environment.Editor
{
    public static class ClearingBuilder
    {
        private const string RootFolder = "Assets/_root/Environment";
        private const string MeshFolder = "Assets/_root/Environment/Meshes";
        private const string TextureFolder = "Assets/_root/Environment/Textures";
        private const string MaterialFolder = "Assets/_root/Environment/Materials";
        private const string PrefabPath = "Assets/_root/Environment/Clearing.prefab";
        private const string NightProfilePath = "Assets/_root/URP/Profiles/Night.asset";
        private const string ScenePath = "Assets/_root/Scenes/Workroom.unity";
        private const string ShellShaderName = "Custom/URP/PaintedShell";
        private const string CardShaderName = "Custom/URP/PaintedCard";
        private const string SkyShaderName = "Custom/URP/PaintedNightSky";
        private const string ClearingName = "Clearing";
        private const string TreeName = "Tree";
        private const string ObstacleName = "Obstacle cource";
        private const string MirroredObstacleName = "Obstacle cource (1)";
        private const string PostProcessingName = "Post Processing";

        [MenuItem("Tools/Environment/Build Night Clearing")]
        public static void BuildNightClearing()
        {
            AssetDatabase.ImportAsset("Assets/_root/Shaders/PaintedShell.shader");
            AssetDatabase.ImportAsset("Assets/_root/Shaders/PaintedCard.shader");
            AssetDatabase.ImportAsset("Assets/_root/Shaders/PaintedNightSky.shader");
            Shader shellShader = Shader.Find(ShellShaderName);
            Shader cardShader = Shader.Find(CardShaderName);
            Shader skyShader = Shader.Find(SkyShaderName);

            if (shellShader == null || cardShader == null || skyShader == null)
            {
                throw new System.InvalidOperationException("Painted environment shaders are missing.");
            }

            Scene active = EditorSceneManager.GetActiveScene();
            Scene scene = active;

            if (active.path != ScenePath)
            {
                if (active.isDirty)
                {
                    EditorSceneManager.SaveScene(active);
                }

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            DestroyNamed(ClearingName);
            EnsureFolders();

            Texture2D stone = SaveTexture("Stone.png", ClearingPainter.BuildStone(), false);
            Texture2D ground = SaveTexture("Ground.png", ClearingPainter.BuildGround(), false);
            Texture2D bark = SaveTexture("Bark.png", ClearingPainter.BuildBark(), false);
            Texture2D forest = SaveTexture("Forest.png", ClearingPainter.BuildForest(), true);
            Texture2D lut = SaveLut(ClearingPainter.BuildLut());

            Material stoneMaterial = SaveShell("Stone.mat", shellShader, stone, ClearingPalette.StoneLight, ClearingPalette.StoneShadow);
            Material groundMaterial = SaveShell("Ground.mat", shellShader, ground, ClearingPalette.PathLight, ClearingPalette.PathShadow);
            Material barkMaterial = SaveShell("Bark.mat", shellShader, bark, ClearingPalette.FoliageLight, ClearingPalette.FoliageShadow);
            Material forestMaterial = SaveCard(cardShader, forest);
            Material skyMaterial = SaveSky(skyShader);

            ClearingMeshes meshes = ClearingGeometry.Build();
            SaveMesh(meshes.Floor, "Floor");
            SaveMesh(meshes.Colonnade, "Colonnade");
            SaveMesh(meshes.Block, "Block");
            SaveMesh(meshes.Forest, "Forest");

            for (int trunk = 0; trunk < meshes.Trunks.Length; trunk++)
            {
                SaveMesh(meshes.Trunks[trunk], "Trunk" + trunk);
            }

            DeleteIfExists(PrefabPath);
            GameObject prefab = BuildPrefab(meshes, groundMaterial, stoneMaterial, barkMaterial, forestMaterial);
            PrefabUtility.InstantiatePrefab(prefab);

            DressScene(skyMaterial, lut);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Night clearing built in Workroom.");
        }

        private static void DressScene(Material skyMaterial, Texture2D lut)
        {
            VolumeProfile profile = SaveNightProfile(lut);
            RenderSettings.skybox = skyMaterial;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = ClearingPalette.Fog;
            RenderSettings.fogStartDistance = ClearingPalette.FogStart;
            RenderSettings.fogEndDistance = ClearingPalette.FogEnd;

            UniversalRenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (pipeline != null)
            {
                SerializedObject serializedPipeline = new SerializedObject(pipeline);
                serializedPipeline.FindProperty("m_MainLightShadowsSupported").boolValue = true;
                serializedPipeline.FindProperty("m_AnyShadowsSupported").boolValue = true;
                serializedPipeline.ApplyModifiedPropertiesWithoutUndo();
            }

            Light sun = FindDirectionalLight();
            Vector3 towardMoon = ClearingPalette.MoonDirection.normalized;
            sun.transform.rotation = Quaternion.LookRotation(-towardMoon, Vector3.up);
            sun.color = Color.white;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Hard;

            if (sun.GetComponent<NightKey>() == null)
            {
                sun.gameObject.AddComponent<NightKey>();
            }

            Volume volume = FindPostProcessing();
            volume.sharedProfile = profile;
            volume.isGlobal = true;
            volume.priority = ClearingPalette.VolumePriority;

            DeactivateTerrains();
            DeactivateNamed(TreeName);
            DeactivateNamed(ObstacleName);
            DeactivateNamed(MirroredObstacleName);
        }

        private static GameObject BuildPrefab(ClearingMeshes meshes, Material groundMaterial, Material stoneMaterial, Material barkMaterial, Material forestMaterial)
        {
            GameObject root = new GameObject(ClearingName);

            try
            {
                CreateShell(root.transform, "Floor", meshes.Floor, groundMaterial, true);
                CreateShell(root.transform, "Colonnade", meshes.Colonnade, stoneMaterial, false);
                CreateShell(root.transform, "Block", meshes.Block, stoneMaterial, false);
                GameObject trunks = new GameObject("Trunks");
                trunks.transform.SetParent(root.transform, false);

                for (int trunk = 0; trunk < meshes.Trunks.Length; trunk++)
                {
                    CreateShell(trunks.transform, "Trunk " + trunk, meshes.Trunks[trunk], barkMaterial, false);
                }

                CreateCard(root.transform, "Forest", meshes.Forest, forestMaterial);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void CreateShell(Transform parent, string objectName, Mesh mesh, Material material, bool collide)
        {
            GameObject gameObject = new GameObject(objectName);
            gameObject.transform.SetParent(parent, false);
            MeshFilter filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;

            if (collide)
            {
                MeshCollider collider = gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = false;
            }
        }

        private static void CreateCard(Transform parent, string objectName, Mesh mesh, Material material)
        {
            GameObject gameObject = new GameObject(objectName);
            gameObject.transform.SetParent(parent, false);
            MeshFilter filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static VolumeProfile SaveNightProfile(Texture2D lut)
        {
            DeleteIfExists(NightProfilePath);
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, NightProfilePath);

            Tonemapping tonemapping = AddProfileComponent<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            ColorLookup lookup = AddProfileComponent<ColorLookup>(profile);
            lookup.texture.Override(lut);
            lookup.contribution.Override(1f);

            Bloom bloom = AddProfileComponent<Bloom>(profile);
            bloom.intensity.Override(0f);

            Vignette vignette = AddProfileComponent<Vignette>(profile);
            vignette.intensity.Override(0f);

            LiftGammaGain grade = AddProfileComponent<LiftGammaGain>(profile);
            Vector4 neutral = new Vector4(1f, 1f, 1f, 0f);
            grade.lift.Override(neutral);
            grade.gamma.Override(neutral);
            grade.gain.Override(neutral);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T AddProfileComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static Material SaveShell(string fileName, Shader shader, Texture2D brush, Color light, Color shadow)
        {
            string path = MaterialFolder + "/" + fileName;
            DeleteIfExists(path);
            Material material = new Material(shader);
            material.SetTexture("_BaseMap", brush);
            material.SetColor("_LightColor", light);
            material.SetColor("_ShadowColor", shadow);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material SaveCard(Shader shader, Texture2D painting)
        {
            string path = MaterialFolder + "/Forest.mat";
            DeleteIfExists(path);
            Material material = new Material(shader);
            material.SetTexture("_BaseMap", painting);
            material.SetFloat("_Cutoff", 0.5f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material SaveSky(Shader shader)
        {
            string path = MaterialFolder + "/NightSky.mat";
            DeleteIfExists(path);
            Material material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void SaveMesh(Mesh mesh, string fileName)
        {
            string path = MeshFolder + "/" + fileName + ".asset";
            DeleteIfExists(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        private static Texture2D SaveTexture(string fileName, Texture2D texture, bool alphaIsTransparency)
        {
            string path = TextureFolder + "/" + fileName;
            DeleteIfExists(path);
            File.WriteAllBytes(AbsolutePath(path), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.spriteImportMode = SpriteImportMode.None;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = alphaIsTransparency == false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = alphaIsTransparency;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D SaveLut(Texture2D texture)
        {
            string path = TextureFolder + "/NightLut.png";
            DeleteIfExists(path);
            File.WriteAllBytes(AbsolutePath(path), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.spriteImportMode = SpriteImportMode.None;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Light FindDirectionalLight()
        {
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    return lights[i];
                }
            }

            throw new System.InvalidOperationException("Workroom has no directional light.");
        }

        private static Volume FindPostProcessing()
        {
            Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i].gameObject.name == PostProcessingName)
                {
                    return volumes[i];
                }
            }

            throw new System.InvalidOperationException("Workroom has no post processing volume.");
        }

        private static void DeactivateTerrains()
        {
            Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < terrains.Length; i++)
            {
                terrains[i].gameObject.SetActive(false);
            }
        }

        private static void DeactivateNamed(string objectName)
        {
            Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && transforms[i].name == objectName)
                {
                    transforms[i].gameObject.SetActive(false);
                }
            }
        }

        private static void DestroyNamed(string objectName)
        {
            Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && transforms[i].name == objectName && transforms[i].parent == null)
                {
                    Object.DestroyImmediate(transforms[i].gameObject);
                }
            }
        }

        private static void EnsureFolders()
        {
            EnsureFolder(RootFolder);
            EnsureFolder(MeshFolder);
            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string name = Path.GetFileName(path);

            if (AssetDatabase.IsValidFolder(parent) == false)
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, name);
        }

        private static void DeleteIfExists(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static string AbsolutePath(string assetPath)
        {
            string relative = assetPath.Substring("Assets/".Length);
            return Path.Combine(Application.dataPath, relative);
        }
    }
}
