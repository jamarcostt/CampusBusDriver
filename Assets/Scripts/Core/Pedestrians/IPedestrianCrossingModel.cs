using System;

namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Contrato del modelo puro de cruce de peatones y detección de atropello (JUG-16).
    /// </summary>
    public interface IPedestrianCrossingModel
    {
        /// <summary>Fase actual del ciclo de cruce.</summary>
        PedestrianCrossingPhase Phase { get; }

        /// <summary>Progreso normalizado sobre el paso de cebra en el rango [0, 1].</summary>
        double Progress01 { get; }

        /// <summary>Indica si el desplazamiento se dirige hacia el extremo 1.0 (true) o hacia 0.0 (false).</summary>
        bool MovingToEnd { get; }

        /// <summary>Número acumulado de atropellos registrados.</summary>
        int RunOverCount { get; }

        /// <summary>Longitud del cruce en metros.</summary>
        double CrossingLengthMeters { get; }

        /// <summary>Fotografía inmutable del estado actual.</summary>
        PedestrianCrossingSnapshot Snapshot { get; }

        /// <summary>Se dispara cuando se registra un atropello válido.</summary>
        event Action RunOverOccurred;

        /// <summary>Se dispara cuando cambia el estado observable del peatón.</summary>
        event Action<PedestrianCrossingSnapshot> StateChanged;

        /// <summary>
        /// Avanza la simulación del cruce en segundos reales.
        /// </summary>
        void Advance(double realDeltaSeconds);

        /// <summary>
        /// Intenta registrar un atropello dada la velocidad actual del autobús en km/h.
        /// </summary>
        bool TryRegisterRunOver(double busSpeedKmh);

        /// <summary>
        /// Restablece el estado inicial del peatón en el bordillo indicado.
        /// </summary>
        void Reset(bool startAtOppositeCurb = false);
    }
}
