using System;
using CampusBusDriver.Core.Tuning;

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

        /// <summary>Segundos restantes de la fase actual cuando aplica espera o derribo.</summary>
        double PhaseRemainingSeconds { get; }

        /// <summary>Indica si el modelo opera en modo de cruce único.</summary>
        bool IsSingleCrossing { get; }

        /// <summary>Indica si el cruce único ha finalizado.</summary>
        bool IsCompleted { get; }

        /// <summary>Indica si el peatón está apresurando el cruce por el claxon.</summary>
        bool IsHurrying { get; }

        /// <summary>Multiplicador de velocidad actual aplicado al cruce.</summary>
        double SpeedMultiplier { get; }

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
        /// Intenta acelerar el cruce o retrasar la bajada del bordillo ante el aviso de claxon.
        /// </summary>
        bool TriggerHornHurry(double speedMultiplier = 2.3, double curbDelaySeconds = 1.8);

        /// <summary>
        /// Restablece el estado inicial del peatón en el bordillo indicado.
        /// </summary>
        void Reset(bool startAtOppositeCurb = false);

        /// <summary>
        /// Reconfigura y restablece la instancia para un cruce único sin asignar un nuevo modelo.
        /// </summary>
        void ResetForSingleCrossing(
            PedestrianTuning tuning,
            double crossingLengthMeters,
            bool startAtOppositeCurb,
            double waitAtCurbSeconds);
    }
}
