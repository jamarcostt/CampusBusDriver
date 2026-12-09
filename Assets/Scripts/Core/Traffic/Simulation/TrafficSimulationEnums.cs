namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Estado operativo de un agente de tráfico en la simulación.
    /// </summary>
    public enum TrafficAgentMode
    {
        Inactive = 0,
        Driving = 1,
        ChangingLane = 2,
        Yielding = 3,
        DisabledByCollision = 4
    }

    /// <summary>
    /// Estado de los intermitentes y luces de emergencia de un vehículo de tráfico.
    /// </summary>
    public enum TrafficTurnSignal
    {
        None = 0,
        Left = 1,
        Right = 2,
        Hazard = 3
    }

    /// <summary>
    /// Motivo por el que un vehículo de tráfico debe ser retirado y devuelto al pool.
    /// </summary>
    public enum TrafficDespawnReason
    {
        None = 0,
        ReachedExitSink = 1,
        TooFarFromBus = 2,
        BehindBusOutOfView = 3,
        DisabledOutOfRange = 4,
        StuckOutOfView = 5,
        InvalidLane = 6
    }

    /// <summary>
    /// Origen topológico del spawn de un vehículo de tráfico.
    /// </summary>
    public enum TrafficSpawnOriginKind
    {
        MainRoad = 0,
        AfluenteEntry = 1,
        InitialPrepopulate = 2
    }

    /// <summary>
    /// Nivel de detalle táctico de simulación según distancia al autobús del jugador.
    /// </summary>
    public enum TrafficLodTier
    {
        Near = 0,
        Medium = 1,
        Far = 2
    }
}
