namespace _Project._root.Scripts.ArtMesh.ArtConnections.Editor
{
    /// <summary>Вкладка окна ArtConnections. Только отрисовка и вызовы контекста.</summary>
    public interface IArtConnectionTab
    {
        public string Title { get; }

        public void OnGUI(ArtConnectionEditorContext context);
    }
}
