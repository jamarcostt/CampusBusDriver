namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Sentido o naturaleza de una trayectoria de tráfico.
    /// </summary>
    public enum TrafficDirectionKind
    {
        Ida = 0,
        Vuelta = 1,
        Rotonda = 2,
        Afluente = 3
    }

    /// <summary>
    /// Tipo de disposición de carriles respecto a la trayectoria escaneada.
    /// </summary>
    public enum TrafficRoadLayoutKind
    {
        Sep = 0,
        Comp = 1,
        Dual = 2,
        Manual = 3
    }

    /// <summary>
    /// Tipo de transición dirigida entre dos carriles en el grafo vial.
    /// </summary>
    public enum TrafficTransitionKind
    {
        Continuation = 0,
        Split = 1,
        Merge = 2,
        RoundaboutEntry = 3,
        RoundaboutExit = 4,
        RoundaboutLoop = 5,
        BranchExit = 6,
        BranchEntry = 7
    }

    /// <summary>
    /// Nivel de severidad de un diagnóstico emitido durante la compilación de la red vial.
    /// </summary>
    public enum TrafficDiagnosticSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    /// <summary>
    /// Rol topológico de un carril dentro del grafo vial.
    /// </summary>
    public enum TrafficLaneRole
    {
        MainRoad = 0,
        Roundabout = 1,
        AfluenteExitSink = 2,
        AfluenteEntrySource = 3,
        AfluenteTransitConnector = 4,
        AfluenteDisconnected = 5
    }
}
