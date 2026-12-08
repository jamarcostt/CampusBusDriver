namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Fase del ciclo de cruce de un peatón en un paso de cebra (JUG-16).
    /// </summary>
    public enum PedestrianCrossingPhase
    {
        /// <summary>Esperando en el bordillo antes de iniciar el cruce.</summary>
        WaitingAtCurb = 0,

        /// <summary>Cruzando la calzada hacia el bordillo opuesto.</summary>
        Crossing = 1,

        /// <summary>Derribado temporalmente tras sufrir un atropello.</summary>
        KnockedDown = 2,

        /// <summary>Cruce único completado; el peatón permanece inactivo.</summary>
        Completed = 3
    }
}
