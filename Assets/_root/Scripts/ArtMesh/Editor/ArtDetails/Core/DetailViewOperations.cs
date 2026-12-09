using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using UnityEditor;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtDetails;

namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Core
{
    /// <summary>Операции над списком видов детали. Каждая записывается в Undo.</summary>
    public static class DetailViewOperations
    {
        /// <summary>Вид с нулевой позой на yaw 0 (нулевая точка смешивания).</summary>
        public static ArtDetailView AddIdentity(ArtDetailAsset asset)
        {
            Begin(asset, "Add detail view");
            ArtDetailView view = new ArtDetailView { Name = "Base" };
            asset.Views.Add(view);
            End(asset);
            return view;
        }

        /// <summary>Новый вид из текущей позы детали в заданном направлении.</summary>
        public static ArtDetailView AddFromCurrent(ArtDetailAsset asset, ArtDetail detail, float yaw, float pitch)
        {
            Begin(asset, "Add detail view from current");
            ArtDetailPose pose = detail.ReadPose();
            int viewNumber = asset.Views.Count;
            string viewName = "view " + viewNumber;
            ArtDetailView view = new ArtDetailView
            {
                Name = viewName,
                Yaw = Mathf.Repeat(yaw, ArtDetailView.YAW_MAX),
                Pitch = Mathf.Clamp(pitch, ArtDetailView.PITCH_MIN, ArtDetailView.PITCH_MAX)
            };
            view.Set(pose.Position, detail.transform.localEulerAngles, pose.Scale);
            asset.Views.Add(view);
            End(asset);
            return view;
        }

        /// <summary>Записывает текущую позу детали в существующий вид.</summary>
        public static void Capture(ArtDetailAsset asset, int index, ArtDetail detail)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Capture detail pose");
            ArtDetailPose pose = detail.ReadPose();
            asset.Views[index].Set(pose.Position, detail.transform.localEulerAngles, pose.Scale);
            End(asset);
        }

        public static void Reset(ArtDetailAsset asset, int index)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Reset detail view");
            asset.Views[index].Set(Vector3.zero, Vector3.zero, Vector3.one);
            End(asset);
        }

        public static void Remove(ArtDetailAsset asset, int index)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Remove detail view");
            asset.Views.RemoveAt(index);
            End(asset);
        }

        public static void SetDirection(ArtDetailAsset asset, int index, float yaw, float pitch)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Set detail view direction");
            asset.Views[index].Yaw = Mathf.Repeat(yaw, ArtDetailView.YAW_MAX);
            asset.Views[index].Pitch = Mathf.Clamp(pitch, ArtDetailView.PITCH_MIN, ArtDetailView.PITCH_MAX);
            End(asset);
        }

        private static void Begin(ArtDetailAsset asset, string label)
        {
            asset.EnsureData();
            Undo.RecordObject(asset, label);
        }

        private static void End(ArtDetailAsset asset)
        {
            EditorUtility.SetDirty(asset);
        }
    }
}
