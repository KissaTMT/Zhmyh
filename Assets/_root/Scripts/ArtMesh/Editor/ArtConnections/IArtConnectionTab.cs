namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>Вкладка окна ArtConnections. Только отрисовка и вызовы контекста.</summary>
    public interface IArtConnectionTab
    {
        public string Title { get; }

        public void OnGUI(ArtConnectionEditorContext context);
    }
}
