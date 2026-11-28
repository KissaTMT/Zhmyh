namespace _Project._root.Scripts.ArtMesh.ArtDetails.Editor.Window
{
    /// <summary>Вкладка окна ArtDetails Editor. Только отрисовка GUI и вызов функциональных классов.</summary>
    public interface IDetailTab
    {
        public string Title { get; }

        public void OnGUI(ArtDetailEditorContext context);
    }
}
