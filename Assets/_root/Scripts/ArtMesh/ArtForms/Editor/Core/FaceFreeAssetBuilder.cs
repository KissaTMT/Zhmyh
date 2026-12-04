using System;

using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Две отдельные формы для правки: дуга yaw −67.5…67.5 и профиль на ±90.
    /// Общий меш только собирается из них. Уже настроенные формы повторно не затирает.
    /// </summary>
    public static class FaceFreeAssetBuilder
    {
        private const string ASSET_PATH = "Assets/_root/ArtMeshAsstets/ArtMeshData/FaceFree.asset";
        private const string ARC_PATH = "Assets/_root/ArtMeshAsstets/ArtMeshData/FaceArc.asset";
        private const string PROFILE_PATH = "Assets/_root/ArtMeshAsstets/ArtMeshData/FaceProfile.asset";
        private const string FACE_PATH = "Assets/_root/ArtMeshAsstets/ArtMeshData/Face.asset";
        private const string FORMS_PATH = "Assets/_root/Sprites/Units/Zhmyh/Forms.png";
        private const string SOURCE_SPRITE_NAME = "Forms_0";
        private const string SHAPE_SPRITE_NAME = "Forms_1";
        private const string PREF = "ArtForms.FaceShapeVersion";
        private const int BUILD_VERSION = 12;
        private const int RAYS = 128;
        private const int RINGS = 1;
        private const float RING_BIAS = 0.3f;
        private const int RIM_SMOOTH = 0;
        private const float ALPHA = 0.01f;
        private const float YAW_FLAT = 0f;
        private const float ARC_LIMIT = 67.5f;
        private const float YAW_POSITIVE = 90f;
        private const float YAW_NEGATIVE = 270f;
        private const float YAW_MATCH = 0.5f;
        private const int RADIAL_COUNT = 1 + RAYS * RINGS;
        private const float HALF_OVERLAP = 0.15f;
        private const float ANCHOR = 0.5f;

        private static bool _started;

        [InitializeOnLoadMethod]
        private static void Schedule()
        {
            EditorApplication.delayCall += BuildOnce;
        }

        [MenuItem("Tools/ArtForms/Build Face Shape")]
        public static void Create()
        {
            if (EditorPrefs.GetInt(PREF, 0) >= BUILD_VERSION)
                throw new InvalidOperationException("Face shape is already built.");

            string error = Build();

            if (error != null)
                throw new InvalidOperationException(error);

            EditorPrefs.SetInt(PREF, BUILD_VERSION);
        }

        private static void BuildOnce()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += BuildOnce;
                return;
            }

            if (_started || EditorPrefs.GetInt(PREF, 0) >= BUILD_VERSION)
                return;

            _started = true;
            string error = Build();

            if (error == null)
            {
                EditorPrefs.SetInt(PREF, BUILD_VERSION);
                return;
            }

            _started = false;
            Debug.LogError(error);
        }

        public static string Compose(ArtFormsAuthoring authoring)
        {
            if (authoring == null || authoring.Target == null)
                return "No composed asset.";

            if (authoring.ArcForm == null || authoring.ProfileForm == null)
                return "Assign the arc form and the profile form.";

            return Compose(authoring.Target, authoring.ArcForm, authoring.ProfileForm);
        }

        private static string Build()
        {
            Sprite source = FindSprite(SOURCE_SPRITE_NAME);
            Sprite shape = FindSprite(SHAPE_SPRITE_NAME);

            if (source == null)
                return "Sprite Forms_0 was not found.";

            if (shape == null)
                return "Sprite Forms_1 was not found.";

            ArtFormsAsset face = AssetDatabase.LoadAssetAtPath<ArtFormsAsset>(FACE_PATH);

            if (face == null)
                return "Face asset was not found.";

            ArtFormsAsset arc = LoadOrCreate(ARC_PATH);

            if (arc.Mesh == null || arc.VertexCount != RADIAL_COUNT)
            {
                string arcError = BakeArc(arc, source, face);

                if (arcError != null)
                    return arcError;
            }
            else
            {
                string arcError = SyncArcViews(arc, face);

                if (arcError != null)
                    return arcError;
            }

            ArtFormsAsset profile = LoadOrCreate(PROFILE_PATH);

            if (profile.Mesh == null || profile.VertexCount < 3)
            {
                string profileError = BakeProfile(profile, arc, shape);

                if (profileError != null)
                    return profileError;
            }

            ArtFormsAsset asset = LoadOrCreate(ASSET_PATH);
            ArtFormsAuthoring authoring = ArtFormsAuthoringRepository.GetOrCreate(asset);

            if (authoring == null)
                return "Authoring file was not created.";

            authoring.ArcForm = arc;
            authoring.ProfileForm = profile;
            authoring.SourceSprite = source;
            authoring.AutoAnchor = false;
            authoring.Anchor = new Vector2(ANCHOR, ANCHOR);
            EditorUtility.SetDirty(authoring);
            string error = Compose(asset, arc, profile);

            if (error != null)
                return error;

            AssetDatabase.SaveAssets();
            string vertexCount = asset.VertexCount.ToString();
            Debug.Log("Face shape built: " + vertexCount + " vertices.");
            return null;
        }

        private static string Compose(ArtFormsAsset asset, ArtFormsAsset arc, ArtFormsAsset profile)
        {
            if (arc.Mesh == null || profile.Mesh == null)
                return "One of the forms has no mesh.";

            int arcCount = arc.VertexCount;
            int profileCount = profile.VertexCount;
            ArtFormsView arcFlat = FindYaw(arc, YAW_FLAT);
            ArtFormsView arcPositive = FarthestArcView(arc, true);
            ArtFormsView arcNegative = FarthestArcView(arc, false);

            if (Matches(arcFlat, arcCount) == false || Matches(arcPositive, arcCount) == false || Matches(arcNegative, arcCount) == false)
                return "Arc form needs view 0 and views toward yaw 67.5 and -67.5, with one delta per vertex.";

            Vector3[] arcVertices = arc.Mesh.vertices;
            int[] arcTriangles = arc.Mesh.triangles;
            Vector3[] profileVertices = PosedProfile(profile);
            int[] profileTriangles = profile.Mesh.triangles;
            Vector3[] vertices = new Vector3[arcCount + profileCount];
            int[] triangles = new int[arcTriangles.Length + profileTriangles.Length];
            System.Array.Copy(arcVertices, vertices, arcCount);
            System.Array.Copy(profileVertices, 0, vertices, arcCount, profileCount);
            System.Array.Copy(arcTriangles, triangles, arcTriangles.Length);

            for (int i = 0; i < profileTriangles.Length; i++)
                triangles[arcTriangles.Length + i] = profileTriangles[i] + arcCount;

            asset.PaletteUv = arc.PaletteUv;
            asset.Topology.Rays = arc.Topology.Rays;
            asset.Topology.Rings = arc.Topology.Rings;
            asset.Topology.RingBias = arc.Topology.RingBias;
            asset.Views = new System.Collections.Generic.List<ArtFormsView>();
            bool[] outlined = CombineOutline(arcCount, profile);
            MeshShape.Overwrite(asset, vertices, triangles, outlined);

            if (arc.Views != null)
            {
                for (int i = 0; i < arc.Views.Count; i++)
                {
                    ArtFormsView source = arc.Views[i];

                    if (InArc(source.Yaw) == false || Matches(source, arcCount) == false)
                        continue;

                    ArtFormsView view = EnsureView(asset, YawName(source.Yaw), source.Yaw);
                    WriteNear(asset, view, source, arcCount);
                }
            }

            ArtFormsView farPositive = EnsureView(asset, YawName(YAW_POSITIVE), YAW_POSITIVE);
            ArtFormsView farNegative = EnsureView(asset, YawName(YAW_NEGATIVE), YAW_NEGATIVE);
            float positiveSpan = Mathf.DeltaAngle(YAW_FLAT, arcPositive.Yaw);
            float negativeSpan = Mathf.Abs(Mathf.DeltaAngle(YAW_FLAT, arcNegative.Yaw));
            WriteFar(asset, farPositive, arcFlat, arcPositive, arcCount, YAW_POSITIVE / positiveSpan, false);
            WriteFar(asset, farNegative, arcFlat, arcNegative, arcCount, YAW_POSITIVE / negativeSpan, true);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return null;
        }

        private static string BakeArc(ArtFormsAsset arc, Sprite source, ArtFormsAsset face)
        {
            ArtFormsAuthoring authoring = ArtFormsAuthoringRepository.GetOrCreate(arc);

            if (authoring == null || authoring.Build == null)
                return "Arc authoring file was not created.";

            authoring.SourceSprite = source;
            authoring.AutoAnchor = false;
            authoring.Anchor = new Vector2(ANCHOR, ANCHOR);
            authoring.Build.Rays = RAYS;
            authoring.Build.Rings = RINGS;
            authoring.Build.RingBias = RING_BIAS;
            authoring.Build.RimSmooth = RIM_SMOOTH;
            authoring.Build.AlphaThreshold = ALPHA;
            arc.PaletteUv = face.PaletteUv;
            arc.Views = new System.Collections.Generic.List<ArtFormsView>();

            if (ArtFormsBaker.Build(arc, authoring, out string error) == false)
                return error;

            return SyncArcViews(arc, face);
        }

        private static string SyncArcViews(ArtFormsAsset arc, ArtFormsAsset face)
        {
            if (face.Views == null)
                return "Face has no views.";

            arc.Views = new System.Collections.Generic.List<ArtFormsView>();
            int copied = 0;

            for (int i = 0; i < face.Views.Count; i++)
            {
                ArtFormsView source = face.Views[i];

                if (InArc(source.Yaw) == false)
                    continue;

                if (Matches(source, RADIAL_COUNT) == false)
                {
                    string yawText = YawName(source.Yaw);
                    return "Face view " + yawText + " does not match the radial mesh.";
                }

                CopyView(arc, source);
                copied++;
            }

            if (copied == 0 || FindYaw(arc, YAW_FLAT) == null)
                return "Face has no view inside yaw -67.5..67.5.";

            EditorUtility.SetDirty(arc);
            return null;
        }

        private static bool InArc(float yaw)
        {
            return Mathf.Abs(Mathf.DeltaAngle(YAW_FLAT, yaw)) <= ARC_LIMIT + YAW_MATCH;
        }

        private static ArtFormsView FarthestArcView(ArtFormsAsset arc, bool positive)
        {
            ArtFormsView farthest = null;
            float best = 0f;

            if (arc.Views == null)
                return null;

            for (int i = 0; i < arc.Views.Count; i++)
            {
                ArtFormsView view = arc.Views[i];
                float signed = Mathf.DeltaAngle(YAW_FLAT, view.Yaw);

                if (InArc(view.Yaw) == false)
                    continue;

                if (positive)
                {
                    if (signed <= best)
                        continue;

                    best = signed;
                    farthest = view;
                }
                else
                {
                    if (signed >= best)
                        continue;

                    best = signed;
                    farthest = view;
                }
            }

            return farthest;
        }

        private static string BakeProfile(ArtFormsAsset profile, ArtFormsAsset arc, Sprite shape)
        {
            if (MeshShape.TryBuildProfile(arc.Mesh.vertices, RAYS, out Vector3[] vertices, out int[] triangles, out int[] seam, out int[] rim, out string error) == false)
                return error;

            Mesh poseMesh = new Mesh();
            poseMesh.vertices = vertices;
            Vector3[] pose = new Vector3[vertices.Length];

            if (HalfDeformer.TryPlace(poseMesh, shape, seam, rim, true, 0f, ALPHA, pose, out error) == false)
            {
                UnityEngine.Object.DestroyImmediate(poseMesh);
                return error;
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] += pose[i];
                vertices[i].z = 0f;
            }

            UnityEngine.Object.DestroyImmediate(poseMesh);
            profile.PaletteUv = arc.PaletteUv;
            profile.Topology.Rays = 0;
            profile.Topology.Rings = 0;
            profile.Views = new System.Collections.Generic.List<ArtFormsView>();
            EnsureView(profile, YawName(YAW_FLAT), YAW_FLAT);
            bool[] outlined = MeshShape.OpenSeamOutline(vertices.Length, seam, null);
            MeshShape.Overwrite(profile, vertices, triangles, outlined);
            ArtFormsAuthoring authoring = ArtFormsAuthoringRepository.GetOrCreate(profile);

            if (authoring != null)
            {
                authoring.SourceSprite = shape;
                authoring.ContourSprite = shape;
                authoring.AutoAnchor = false;
                authoring.Anchor = new Vector2(ANCHOR, ANCHOR);
                EditorUtility.SetDirty(authoring);
            }

            EditorUtility.SetDirty(profile);
            return null;
        }

        private static bool[] CombineOutline(int arcCount, ArtFormsAsset profile)
        {
            int profileCount = profile.VertexCount;
            bool[] source = profile.VertexOutlined;

            if (source == null || source.Length != profileCount)
                return null;

            bool anyBare = false;

            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == false)
                {
                    anyBare = true;
                    break;
                }
            }

            if (anyBare == false)
                return null;

            bool[] combined = new bool[arcCount + profileCount];

            for (int i = 0; i < arcCount; i++)
                combined[i] = true;

            for (int i = 0; i < profileCount; i++)
                combined[arcCount + i] = source[i];

            return combined;
        }

        private static Vector3[] PosedProfile(ArtFormsAsset profile)
        {
            Vector3[] vertices = profile.Mesh.vertices;
            ArtFormsView view = FindYaw(profile, YAW_FLAT);

            if (view == null || view.VertexDelta == null || view.VertexDelta.Length != vertices.Length)
                return vertices;

            Vector3[] posed = new Vector3[vertices.Length];

            for (int i = 0; i < vertices.Length; i++)
            {
                posed[i] = vertices[i] + view.VertexDelta[i];
                posed[i].z = 0f;
            }

            return posed;
        }

        private static bool Matches(ArtFormsView view, int count)
        {
            return view != null && view.VertexDelta != null && view.VertexDelta.Length == count;
        }

        private static void CopyView(ArtFormsAsset destination, ArtFormsView source)
        {
            ArtFormsView view = EnsureView(destination, YawName(source.Yaw), source.Yaw);
            view.Pitch = source.Pitch;
            view.Scale = source.Scale;
            view.Offset = source.Offset;
            view.VertexDelta = (Vector3[])source.VertexDelta.Clone();
            view.LatticeDelta = null;
        }

        private static void WriteNear(ArtFormsAsset asset, ArtFormsView view, ArtFormsView source, int arcCount)
        {
            view.Pitch = source.Pitch;
            view.Scale = source.Scale;
            view.Offset = source.Offset;
            Vector3[] vertices = asset.Mesh.vertices;
            Vector3[] deltas = new Vector3[vertices.Length];

            for (int i = 0; i < arcCount; i++)
                deltas[i] = source.VertexDelta[i];

            CollapseProfile(vertices, arcCount, -HALF_OVERLAP, deltas);
            view.VertexDelta = deltas;
            view.LatticeDelta = null;
        }

        private static void WriteFar(ArtFormsAsset asset, ArtFormsView view, ArtFormsView origin, ArtFormsView turned, int arcCount, float factor, bool mirrorProfile)
        {
            view.Pitch = origin.Pitch;
            view.Scale = origin.Scale;
            view.Offset = origin.Offset;
            Vector3[] vertices = asset.Mesh.vertices;
            Vector3[] deltas = new Vector3[vertices.Length];

            for (int i = 0; i < arcCount; i++)
            {
                Vector3 delta = origin.VertexDelta[i] + (turned.VertexDelta[i] - origin.VertexDelta[i]) * factor;
                delta.z = -HALF_OVERLAP;
                deltas[i] = delta;
            }

            for (int i = arcCount; i < vertices.Length; i++)
            {
                float x = mirrorProfile ? -vertices[i].x - vertices[i].x : 0f;
                deltas[i] = new Vector3(x, 0f, HALF_OVERLAP);
            }

            view.VertexDelta = deltas;
            view.LatticeDelta = null;
        }

        private static void CollapseProfile(Vector3[] vertices, int arcCount, float depth, Vector3[] deltas)
        {
            for (int i = arcCount; i < vertices.Length; i++)
                deltas[i] = new Vector3(-vertices[i].x, 0f, depth);
        }

        private static ArtFormsAsset LoadOrCreate(string path)
        {
            ArtFormsAsset asset = AssetDatabase.LoadAssetAtPath<ArtFormsAsset>(path);

            if (asset != null)
                return asset;

            asset = ScriptableObject.CreateInstance<ArtFormsAsset>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static ArtFormsView FindYaw(ArtFormsAsset face, float yaw)
        {
            if (face.Views == null)
                return null;

            for (int i = 0; i < face.Views.Count; i++)
            {
                ArtFormsView view = face.Views[i];

                if (Mathf.Abs(Mathf.DeltaAngle(view.Yaw, yaw)) <= YAW_MATCH)
                    return view;
            }

            return null;
        }

        private static string YawName(float yaw)
        {
            int rounded = Mathf.RoundToInt(yaw);
            return rounded.ToString();
        }

        private static ArtFormsView EnsureView(ArtFormsAsset asset, string name, float yaw)
        {
            for (int i = 0; i < asset.Views.Count; i++)
            {
                ArtFormsView view = asset.Views[i];

                if (view.Name != name)
                    continue;

                view.Yaw = yaw;
                view.Pitch = 0f;
                view.Scale = Vector3.one;
                view.Offset = Vector3.zero;
                return view;
            }

            ArtFormsView created = new ArtFormsView
            {
                Name = name,
                Yaw = yaw,
                Scale = Vector3.one,
                Offset = Vector3.zero
            };
            asset.Views.Add(created);
            return created;
        }

        private static Sprite FindSprite(string spriteName)
        {
            UnityEngine.Object[] loaded = AssetDatabase.LoadAllAssetsAtPath(FORMS_PATH);

            for (int i = 0; i < loaded.Length; i++)
            {
                Sprite sprite = loaded[i] as Sprite;

                if (sprite != null && sprite.name == spriteName)
                    return sprite;
            }

            return null;
        }
    }
}
