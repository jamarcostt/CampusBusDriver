namespace CampusBusDriver.Core.Incidents
{
    /// <summary>
    /// Tipos de incidente registrables durante una jornada (REP-06).
    /// </summary>
    public enum IncidentKind
    {
        /// <summary>Parada mal posicionada.</summary>
        MispositionedStop,

        /// <summary>Arranque indebido.</summary>
        ImproperDeparture,

        /// <summary>Parada saltada.</summary>
        SkippedStop,

        /// <summary>Colisión.</summary>
        Collision,

        /// <summary>Atropello de peatón.</summary>
        PedestrianRunOver,

        /// <summary>Episodio de exceso de velocidad.</summary>
        SpeedingEpisode
    }
}
