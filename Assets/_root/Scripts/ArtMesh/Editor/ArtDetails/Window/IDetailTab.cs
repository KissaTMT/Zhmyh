namespace _root.Scripts.ArtMesh.Editor.ArtDetails.Window
{
    /// <summary>Вкладка окна ArtDetails Editor. Только отрисовка GUI и вызов функциональных классов.</summary>
    public interface IDetailTab
    {
        public string Title { get; }

        public void OnGUI(ArtDetailEditorContext context);
    }
}
