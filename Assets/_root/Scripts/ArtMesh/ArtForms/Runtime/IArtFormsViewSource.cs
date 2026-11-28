using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Runtime
{
    /// <summary>
    /// Источник вида для окна редактора. Пустой источник у компонента значит камеру.
    /// Окно ставит фиксированный или ручной вид и вызывает Refresh.
    /// </summary>
    public interface IArtFormsViewSource
    {
        /// <summary>Заполняет state и возвращает направление «деталь → камера» (локальные оси), чтобы показать yaw/pitch.</summary>
        public Vector3 Resolve(ArtFormsAsset asset, Transform part, ArtFormsViewBlender blender, ArtFormsState state);
    }
}
