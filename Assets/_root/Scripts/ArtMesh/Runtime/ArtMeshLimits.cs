namespace _root.Scripts.ArtMesh.Runtime
{
    /// <summary>
    /// Общие потолки системы. Числа в шейдерах (маска 32, массив из 16 векторов) должны совпадать с этими константами.
    /// </summary>
    public static class ArtMeshLimits
    {
        public const int MAX_KEYS = 4;
        public const int MASK_POINTS = 32;
        public const int MASK_VECTORS = 16;
        public const int SILHOUETTE_RAYS = 128;
        public const int MAX_CHAIN_POINTS = 32;
    }
}
