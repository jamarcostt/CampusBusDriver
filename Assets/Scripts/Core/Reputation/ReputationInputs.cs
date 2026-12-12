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

        /// <summary>Segundos acumulados en zona roja de estrés durante la jornada.</summary>
        public double RedZoneSeconds { get; }

        /// <summary>Impacto fijo en reputación del evento diario de la jornada.</summary>
        public double DailyEventReputationDelta { get; }

        /// <summary>Indica si se completó el recorrido completo de la línea.</summary>
        public bool RouteCompleted { get; }

        /// <summary>Minutos de juego restantes al finalizar la jornada.</summary>
        public double RemainingGameMinutes { get; }

        /// <summary>Duración total de la jornada en minutos de juego.</summary>
        public double TotalShiftGameMinutes { get; }

        /// <summary>Bonificación acumulada por mantener el estrés en zona verde cada 10 minutos de reloj.</summary>
        public double CalmDrivingBonus { get; }

        /// <summary>
        /// Crea las entradas validando que los contadores no sean negativos.
        /// </summary>
        public ReputationInputs(
            int passengersTransported,
            int passengerObjective,
            IncidentTally incidents)
            : this(passengersTransported, passengerObjective, incidents, 0.0, 0.0, false, 0.0, 0.0)
        {
        }

        /// <summary>
        /// Crea las entradas completas validando contadores, tiempo en zona roja y delta de evento diario.
        /// </summary>
        public ReputationInputs(
            int passengersTransported,
            int passengerObjective,
            IncidentTally incidents,
            double redZoneSeconds,
            double dailyEventReputationDelta)
            : this(passengersTransported, passengerObjective, incidents, redZoneSeconds, dailyEventReputationDelta, false, 0.0, 0.0)
        {
        }

        /// <summary>
        /// Crea las entradas completas incluyendo datos de finalización de ruta y tiempo sobrante.
        /// </summary>
        public ReputationInputs(
            int passengersTransported,
            int passengerObjective,
            IncidentTally incidents,
            double redZoneSeconds,
            double dailyEventReputationDelta,
            bool routeCompleted,
            double remainingGameMinutes,
            double totalShiftGameMinutes,
            double calmDrivingBonus = 0.0)
        {
            if (passengersTransported < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(passengersTransported), "Los pasajeros transportados no pueden ser negativos.");
            }

            if (passengerObjective < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(passengerObjective), "El objetivo de pasajeros no puede ser negativo.");
            }

            if (double.IsNaN(redZoneSeconds) || double.IsInfinity(redZoneSeconds) || redZoneSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(redZoneSeconds), "Los segundos en zona roja deben ser finitos y no negativos.");
            }

            if (double.IsNaN(dailyEventReputationDelta) || double.IsInfinity(dailyEventReputationDelta))
            {
                throw new ArgumentOutOfRangeException(nameof(dailyEventReputationDelta), "El delta de reputación del evento diario debe ser finito.");
            }

            if (double.IsNaN(remainingGameMinutes) || double.IsInfinity(remainingGameMinutes) || remainingGameMinutes < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(remainingGameMinutes), "Los minutos restantes deben ser finitos y no negativos.");
            }

            if (double.IsNaN(totalShiftGameMinutes) || double.IsInfinity(totalShiftGameMinutes) || totalShiftGameMinutes < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalShiftGameMinutes), "La duración total debe ser finita y no negativa.");
            }

            PassengersTransported = passengersTransported;
            PassengerObjective = passengerObjective;
            Incidents = incidents;
            RedZoneSeconds = redZoneSeconds;
            DailyEventReputationDelta = dailyEventReputationDelta;
            RouteCompleted = routeCompleted;
            RemainingGameMinutes = remainingGameMinutes;
            TotalShiftGameMinutes = totalShiftGameMinutes;
            CalmDrivingBonus = calmDrivingBonus > 0.0 && !double.IsNaN(calmDrivingBonus) && !double.IsInfinity(calmDrivingBonus)
                ? calmDrivingBonus
                : 0.0;
        }
    }
}
