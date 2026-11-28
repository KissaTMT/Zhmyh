namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Window
{
    /// <summary>Вкладка окна ArtForms Editor. Только отрисовка GUI и вызов функциональных классов.</summary>
    public interface IArtFormsTab
    {
        public string Title { get; }

        public void OnGUI(ArtFormsEditorContext context);
    }
}
