using System;

namespace CampusBusDriver.Core.Stress
{
    /// <summary>
    /// Contrato del medidor reactivo de estrés del conductor (EST-01..EST-07).
    /// </summary>
    public interface IStressMeter
    {
        /// <summary>Nivel actual de estrés.</summary>
        double Value { get; }

        /// <summary>Nivel normalizado de estrés en el rango [0, 1].</summary>
        double Normalized { get; }

        /// <summary>Zona de umbral actual.</summary>
        StressThresholdZone Zone { get; }

        /// <summary>Segundos reales acumulados en zona roja durante la jornada.</summary>
        double RedZoneSeconds { get; }

        /// <summary>Nivel efectivo de la mejora de comodidad aplicado.</summary>
        int ComfortLevel { get; }

        /// <summary>Fotografía inmutable del estado actual.</summary>
        StressSnapshot Snapshot { get; }

        /// <summary>Se dispara cuando cambia el valor de estrés o el tiempo acumulado en zona roja.</summary>
        event Action<StressSnapshot> StressChanged;

        /// <summary>Se dispara cuando el estrés cruza a una zona de umbral distinta.</summary>
        event Action<StressThresholdZone> ZoneChanged;

        /// <summary>Reinicia el estrés y el tiempo acumulado en zona roja a cero (EST-02).</summary>
        void Reset();

        /// <summary>Aplica la subida de estrés por uso del claxon (EST-05).</summary>
        void ApplyHorn();

        /// <summary>Aplica la subida de estrés por colisión (EST-05).</summary>
        void ApplyCollision();

        /// <summary>Aplica la subida de estrés por atropello de peatón (EST-05).</summary>
        void ApplyPedestrianRunOver();

        /// <summary>Aplica una subida genérica de estrés modulada por la mejora de comodidad (EST-05).</summary>
        void ApplyIncrease(double rawAmount);

        /// <summary>Aplica la reducción de estrés por una parada bien hecha (EST-06).</summary>
        void ApplyGoodStop();

        /// <summary>
        /// Avanza la simulación continua de estrés en segundos reales (EST-05, EST-06, EST-07).
        /// </summary>
        void Advance(double realDeltaSeconds, bool isSpeeding);
    }
}
