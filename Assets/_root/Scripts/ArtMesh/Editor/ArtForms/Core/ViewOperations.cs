using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Core
{
    /// <summary>Операции над списком видов ассета. Каждая записывается в Undo.</summary>
    public static class ViewOperations
    {
        private const float FULL_TURN = 360f;
        private const float PITCH_MIN = -90f;
        private const float PITCH_MAX = 90f;

        /// <summary>Вид без смещений на yaw 0. Нужен как «нулевая» точка смешивания.</summary>
        public static ArtFormsView AddBase(ArtFormsAsset asset)
        {
            Begin(asset, "Add Base view");
            ArtFormsView view = new ArtFormsView { Name = "Base" };
            asset.Views.Add(view);
            End(asset);
            return view;
        }

        /// <summary>Новый вид из текущего состояния (копия смешанных смещений) в заданном направлении камеры.</summary>
        public static ArtFormsView AddFromState(ArtFormsAsset asset, ArtFormsState state, float yaw, float pitch)
        {
            Begin(asset, "Add view from current");
            string countText = asset.Views.Count.ToString();
            string viewName = "view " + countText;
            ArtFormsView view = new ArtFormsView
            {
                Name = viewName,
                Yaw = Mathf.Repeat(yaw, FULL_TURN),
                Pitch = Mathf.Clamp(pitch, PITCH_MIN, PITCH_MAX),
                Scale = state.Scale,
                Offset = state.Offset,
                VertexDelta = state.HasVertexDelta ? (Vector3[])state.VertexDelta.Clone() : null
            };
            asset.Views.Add(view);
            End(asset);
            return view;
        }

        /// <summary>Независимая копия вида в конец списка: те же направление, scale, offset и правки вершин.</summary>
        public static ArtFormsView Duplicate(ArtFormsAsset asset, int index)
        {
            if (asset == null || index < 0 || index >= asset.Views.Count)
                return null;

            Begin(asset, "Copy view");
            ArtFormsView source = asset.Views[index];
            ArtFormsView copy = source.Clone();
            string sourceName = source.Name;
            copy.Name = sourceName + " Copy";
            asset.Views.Add(copy);
            End(asset);
            return copy;
        }

        public static void Reset(ArtFormsAsset asset, int index)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Reset view");
            ArtFormsView view = asset.Views[index];
            view.VertexDelta = null;
            view.LatticeDelta = null;
            view.Scale = Vector3.one;
            view.Offset = Vector3.zero;
            End(asset);
        }

        public static void Remove(ArtFormsAsset asset, int index)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Remove view");
            asset.Views.RemoveAt(index);
            End(asset);
        }

        public static void SetDirection(ArtFormsAsset asset, int index, float yaw, float pitch)
        {
            if (index < 0 || index >= asset.Views.Count)
                return;

            Begin(asset, "Set view direction");
            asset.Views[index].Yaw = Mathf.Repeat(yaw, FULL_TURN);
            asset.Views[index].Pitch = Mathf.Clamp(pitch, PITCH_MIN, PITCH_MAX);
            End(asset);
        }

        private static void Begin(ArtFormsAsset asset, string label)
        {
            Undo.RecordObject(asset, label);
        }

        private static void End(ArtFormsAsset asset)
        {
            asset.EnsureViewData();
            asset.MarkDataChanged();
            EditorUtility.SetDirty(asset);
        }
    }
}
