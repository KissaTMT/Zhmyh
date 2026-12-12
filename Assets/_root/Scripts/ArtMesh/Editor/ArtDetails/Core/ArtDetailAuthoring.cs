using System;
using System.Collections.Generic;
using System.IO;
using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    /// <summary>Правки сетки одного вида. В билд не входят.</summary>
    [Serializable]
    public sealed class ArtDetailViewAuthoring
    {
        public List<ArtDetailPartDelta> PartDeltas = new List<ArtDetailPartDelta>();
    }

    /// <summary>Спрайт и режим сборки одной части. В билд не входит.</summary>
    [Serializable]
    public sealed class ArtDetailPartAuthoring
    {
        [FormerlySerializedAs("sprite")]
        public Sprite Sprite;

        [FormerlySerializedAs("mode")]
        public ArtDetailMeshMode Mode = ArtDetailMeshMode.Quad;

        [FormerlySerializedAs("columns")]
        public int Columns = ArtDetailAsset.DEFAULT_GRID;

        [FormerlySerializedAs("rows")]
        public int Rows = ArtDetailAsset.DEFAULT_GRID;

        [FormerlySerializedAs("latticeColumns")]
        public int LatticeColumns = ArtDetailAsset.DEFAULT_GRID;

        [FormerlySerializedAs("latticeRows")]
        public int LatticeRows = ArtDetailAsset.DEFAULT_GRID;
    }

    /// <summary>Спрайты и режим сборки частей. В билд не входит: скрипт лежит в папке редактора.</summary>
    public sealed class ArtDetailAuthoring : ScriptableObject
    {
        [FormerlySerializedAs("target")]
        public ArtDetailAsset Target;

        [FormerlySerializedAs("parts")]
        public List<ArtDetailPartAuthoring> Parts = new List<ArtDetailPartAuthoring>();

        public List<ArtDetailViewAuthoring> ViewDeltas = new List<ArtDetailViewAuthoring>();

        [HideInInspector]
        [FormerlySerializedAs("sprite")]
        public Sprite Sprite;

        [HideInInspector]
        [FormerlySerializedAs("meshMode")]
        public ArtDetailMeshMode MeshMode = ArtDetailMeshMode.Quad;

        [HideInInspector]
        [FormerlySerializedAs("gridColumns")]
        public int GridColumns = ArtDetailAsset.DEFAULT_GRID;

        [HideInInspector]
        [FormerlySerializedAs("gridRows")]
        public int GridRows = ArtDetailAsset.DEFAULT_GRID;

        [HideInInspector]
        [FormerlySerializedAs("latticeColumns")]
        public int LatticeColumns = ArtDetailAsset.DEFAULT_GRID;

        [HideInInspector]
        [FormerlySerializedAs("latticeRows")]
        public int LatticeRows = ArtDetailAsset.DEFAULT_GRID;

        public void UpgradeLegacy()
        {
            if (Parts == null)
                Parts = new List<ArtDetailPartAuthoring>();
        }

        public bool MatchAsset(ArtDetailAsset asset)
        {
            UpgradeLegacy();

            if (asset == null)
                return false;

            if (asset.Parts == null)
                asset.Parts = new List<ArtDetailPart>();

            bool changed = false;
            int previousCount = Parts.Count;

            while (Parts.Count < asset.Parts.Count)
            {
                ArtDetailPart part = asset.Parts[Parts.Count];
                Parts.Add(new ArtDetailPartAuthoring
                {
                    Mode = part.Mode,
                    Columns = part.Columns,
                    Rows = part.Rows,
                    LatticeColumns = part.LatticeColumns,
                    LatticeRows = part.LatticeRows
                });
                changed = true;
            }

            if (previousCount == 0 && Parts.Count > 0 && Sprite != null && Parts[0].Sprite == null)
            {
                Parts[0].Sprite = Sprite;
                changed = true;
            }

            while (Parts.Count > asset.Parts.Count)
            {
                Parts.RemoveAt(Parts.Count - 1);
                changed = true;
            }

            PullDeltas(asset);
            return changed;
        }

        public ArtDetailPartDelta Delta(ArtDetailAsset asset, int viewIndex, int partIndex)
        {
            PullDeltas(asset);

            while (ViewDeltas.Count <= viewIndex)
                ViewDeltas.Add(new ArtDetailViewAuthoring());

            ArtDetailViewAuthoring view = ViewDeltas[viewIndex];

            if (view.PartDeltas == null)
                view.PartDeltas = new List<ArtDetailPartDelta>();

            while (view.PartDeltas.Count <= partIndex)
                view.PartDeltas.Add(new ArtDetailPartDelta());

            return view.PartDeltas[partIndex];
        }

        private void PullDeltas(ArtDetailAsset asset)
        {
            if (asset == null || asset.Views == null)
                return;

            if (ViewDeltas == null)
                ViewDeltas = new List<ArtDetailViewAuthoring>();

            bool moved = false;

            for (int viewIndex = 0; viewIndex < asset.Views.Count; viewIndex++)
            {
                ArtDetailView view = asset.Views[viewIndex];

                if (view.PartDeltas == null || view.PartDeltas.Count == 0)
                    continue;

                while (ViewDeltas.Count <= viewIndex)
                    ViewDeltas.Add(new ArtDetailViewAuthoring());

                ArtDetailViewAuthoring stored = ViewDeltas[viewIndex];

                if (stored.PartDeltas == null)
                    stored.PartDeltas = new List<ArtDetailPartDelta>();

                if (stored.PartDeltas.Count == 0)
                    stored.PartDeltas.AddRange(view.PartDeltas);

                view.PartDeltas.Clear();
                moved = true;
            }

            if (moved == false)
                return;

            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(this);
        }

        public void ApplyToAsset()
        {
            if (Target == null)
                return;

            MatchAsset(Target);

            for (int i = 0; i < Parts.Count; i++)
            {
                ArtDetailPartAuthoring source = Parts[i];
                ArtDetailPart part = Target.Parts[i];
                part.Mode = source.Mode;
                part.Columns = Mathf.Max(1, source.Columns);
                part.Rows = Mathf.Max(1, source.Rows);
                part.LatticeColumns = Mathf.Clamp(source.LatticeColumns, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
                part.LatticeRows = Mathf.Clamp(source.LatticeRows, ArtDetailPart.MIN_LATTICE_DIMENSION, LatticeMath.MAX_DIM);
            }

            Target.EnsureData();
            EditorUtility.SetDirty(Target);
        }
    }

    public static class ArtDetailAuthoringRepository
    {
        public static string PathFor(ArtDetailAsset asset)
        {
            string assetPath = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            return ArtMeshAssetPaths.AuthoringPath(assetPath);
        }

        public static ArtDetailAuthoring Find(ArtDetailAsset asset)
        {
            string path = PathFor(asset);

            if (path == null)
                return null;

            ArtDetailAuthoring authoring = AssetDatabase.LoadAssetAtPath<ArtDetailAuthoring>(path);

            if (authoring == null)
                return null;

            if (authoring.Target != asset)
            {
                authoring.Target = asset;
                EditorUtility.SetDirty(authoring);
            }

            authoring.UpgradeLegacy();
            return authoring;
        }

        public static ArtDetailAuthoring GetOrCreate(ArtDetailAsset asset)
        {
            ArtDetailAuthoring authoring = Find(asset);

            if (authoring != null)
                return authoring;

            string path = PathFor(asset);

            if (path == null)
                return null;

            string folder = Path.GetDirectoryName(path);

            if (folder != null)
                ArtMeshAssetPaths.EnsureFolder(folder);

            authoring = ScriptableObject.CreateInstance<ArtDetailAuthoring>();
            authoring.Target = asset;
            authoring.MatchAsset(asset);
            AssetDatabase.CreateAsset(authoring, path);
            AssetDatabase.SaveAssets();
            return authoring;
        }

        public static Rect SpriteUv(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null)
                return new Rect(0f, 0f, 1f, 1f);

            Rect rectangle = sprite.textureRect;
            float width = sprite.texture.width;
            float height = sprite.texture.height;
            return new Rect(rectangle.x / width, rectangle.y / height, rectangle.width / width, rectangle.height / height);
        }
    }
}
