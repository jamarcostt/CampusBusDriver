using System;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Entradas necesarias para evaluar la reputación de una jornada.
    /// </summary>
    public readonly struct ReputationInputs
    {
        /// <summary>Pasajeros transportados en la jornada.</summary>
        public int PassengersTransported { get; }

        /// <summary>Objetivo de pasajeros de la jornada.</summary>
        public int PassengerObjective { get; }

        /// <summary>Recuento de incidentes de la jornada.</summary>
        public IncidentTally Incidents { get; }

        /// <summary>
        /// Crea las entradas validando que los contadores no sean negativos.
        /// </summary>
        public ReputationInputs(
            int passengersTransported,
            int passengerObjective,
            IncidentTally incidents)
        {
            if (passengersTransported < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(passengersTransported), "Los pasajeros transportados no pueden ser negativos.");
            }

            if (passengerObjective < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(passengerObjective), "El objetivo de pasajeros no puede ser negativo.");
            }

            PassengersTransported = passengersTransported;
            PassengerObjective = passengerObjective;
            Incidents = incidents;
        }
    }
}
