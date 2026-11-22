namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Resultado de un intento de embarque en una parada.
    /// </summary>
    public enum BoardingOutcome
    {
        /// <summary>Todos los pasajeros en espera subieron.</summary>
        Boarded,

        /// <summary>Subieron pasajeros pero quedaron otros en espera.</summary>
        PartiallyBoarded,

        /// <summary>El autobús está lleno y no subió nadie.</summary>
        RejectedFull,

        /// <summary>Las puertas están cerradas y no subió nadie.</summary>
        RejectedDoorsClosed
    }
}
