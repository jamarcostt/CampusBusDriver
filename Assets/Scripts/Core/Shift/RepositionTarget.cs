namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Destino lógico para la recolocación del autobús tras un atasco.
    /// </summary>
    public readonly struct RepositionTarget
    {
        /// <summary>Índice de la parada de destino cuando no se trata del spawn inicial.</summary>
        public int StopIndex { get; }

        /// <summary>Indica si la recolocación debe realizarse en el punto de aparición inicial.</summary>
        public bool IsInitialSpawn { get; }

        /// <summary>
        /// Crea un destino de recolocación.
        /// </summary>
        public RepositionTarget(int stopIndex, bool isInitialSpawn)
        {
            StopIndex = stopIndex;
            IsInitialSpawn = isInitialSpawn;
        }
    }
}
