namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>
    /// Настройки мягкого влияния при перемещении прокси (состояние окна). Радиус измеряется в ШАГАХ ТОПОЛОГИИ,
    /// а не в мировых единицах: так результат не зависит от плотности вершин. 0 = выключено (двигаются только выбранные).
    /// </summary>
    public sealed class ProxyOptions
    {
        public float LatticeBrush = 0f;    // в ячейках сетки
        public float VertexBrush = 0f;     // в шагах по кольцам и лучам меша
    }
}
