using UnityEngine;
using UnityEngine.Serialization;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Core
{
    /// <summary>
    /// Данные авторинга арт-меша (только редактор): спрайты, якорь и параметры построения. Лежит рядом с ArtFormsAsset
    /// отдельным файлом «Имя.authoring.asset» и не связан с рантаймом: ни ссылок на спрайты, ни текстур в билде.
    /// </summary>
    public sealed class ArtFormsAuthoring : ScriptableObject
    {
        [FormerlySerializedAs("target")]
        public ArtFormsAsset Target;

        [FormerlySerializedAs("build")]
        public ArtFormsBuildSettings Build = new ArtFormsBuildSettings();

        [FormerlySerializedAs("sourceSprite")]
        public Sprite SourceSprite;                           // по нему строится меш

        [FormerlySerializedAs("contourSprite")]
        public Sprite ContourSprite;

        [FormerlySerializedAs("paletteRect")]
        public Rect PaletteRect = new Rect(0f, 0f, 1f, 1f);

        [FormerlySerializedAs("autoAnchor")]
        public bool AutoAnchor = true;

        [FormerlySerializedAs("anchor")]
        public Vector2 Anchor = new Vector2(DEFAULT_ANCHOR, DEFAULT_ANCHOR);        // якорь радиальной сетки, 0..1 в прямоугольнике спрайта

        public ArtFormsAsset ArcForm;       // отдельная форма дуги yaw −45…45, правится сама по себе

        public ArtFormsAsset ProfileForm;   // отдельная форма профиля на yaw ±90, правится сама по себе

        private const float DEFAULT_ANCHOR = 0.5f;
    }
}
