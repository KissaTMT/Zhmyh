using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>Показывает ровно один вид без смешивания (превью, редактирование, тесты).</summary>
    public sealed class FixedViewSource : IArtFormsViewSource
    {
        public ArtFormsView View;

        public FixedViewSource(ArtFormsView view)
        {
            View = view;
        }

        public Vector3 Resolve(ArtFormsAsset asset, Transform part, ArtFormsViewBlender blender, ArtFormsState state)
        {
            blender.FromView(View, state);
            return View.Direction();
        }
    }
}
