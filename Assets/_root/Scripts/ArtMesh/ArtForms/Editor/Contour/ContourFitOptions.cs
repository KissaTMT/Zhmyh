namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>Настройки подгонки по контуру (состояние окна, не данные ассета).</summary>
    public sealed class ContourFitOptions
    {
        public bool MirrorContour;            // отразить контур по X
        public bool SnapPinned = true;        // притягивать выбранные вершины к контуру
        public bool Redistribute = true;      // остальные вершины кольца расставить по свободному контуру
        public bool PropagateInterior = true; // внутренние кольца следуют за внешним
        public bool ShowContour = true;
    }
}
