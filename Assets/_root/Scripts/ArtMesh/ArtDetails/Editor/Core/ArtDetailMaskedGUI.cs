using UnityEditor;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Core
{
    /// <summary>
    /// Инспектор ArtDetails/MaskedUnlit. Прямоугольник спрайта лежит в UV меша, не в Tiling/Offset.
    /// </summary>
    public class ArtDetailMaskedGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            editor.PropertiesDefaultGUI(properties);
            editor.EnableInstancingField();
        }
    }
}
