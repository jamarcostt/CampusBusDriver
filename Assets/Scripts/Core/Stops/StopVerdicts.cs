using System;

namespace CampusBusDriver.Core.Stops
{
    /// <summary>
    /// Veredictos posibles de una visita a parada (JUG-17..JUG-21).
    /// </summary>
    [Flags]
    public enum StopVerdicts
    {
        /// <summary>Sin veredicto.</summary>
        None = 0,

        /// <summary>Parada bien realizada (JUG-18).</summary>
        Good = 1,

        /// <summary>Puertas abiertas fuera de zona o lejos de la acera (JUG-19).</summary>
        Mispositioned = 2,

        /// <summary>Parada saltada habiendo demanda (JUG-20).</summary>
        Skipped = 4,

        /// <summary>Arranque con puertas abiertas o pasajeros bajando (JUG-21).</summary>
        ImproperDeparture = 8
    }
}
