using System;
using CampusBusDriver.Core.Events;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Registro inmutable de una jornada finalizada o abandonada dentro del historial de carrera (JUG-08, INT-06, GUA-02).
    /// </summary>
    public readonly struct CompletedShiftRecord
    {
        /// <summary>Número de jornada dentro de la temporada (1..260).</summary>
        public int ShiftNumber { get; }

        /// <summary>Semana en la que tuvo lugar la jornada (1..52).</summary>
        public int WeekIndex { get; }

        /// <summary>Día de la semana de la jornada (1..5).</summary>
        public int DayOfWeekIndex { get; }

        /// <summary>Identificador del evento diario activo en esa jornada.</summary>
        public string DailyEventId { get; }

        /// <summary>Pasajeros transportados hasta su parada de destino.</summary>
        public int PassengersTransported { get; }

        /// <summary>Objetivo mínimo de pasajeros exigido en la jornada.</summary>
        public int PassengerObjective { get; }

        /// <summary>Reputación antes de liquidar o abandonar la jornada.</summary>
        public double ReputationBefore { get; }

        /// <summary>Reputación resultante tras liquidar o abandonar la jornada.</summary>
        public double ReputationAfter { get; }

        /// <summary>Ingresos obtenidos en la jornada (0 en jornadas abandonadas).</summary>
        public double Earnings { get; }

        /// <summary>Indica si la jornada fue abandonada desde el menú de pausa.</summary>
        public bool WasAbandoned { get; }

        /// <summary>Número total de incidentes registrados durante la jornada.</summary>
        public int IncidentsCount { get; }

        /// <summary>Estrellas conseguidas en la jornada (0..3).</summary>
        public int StarsEarned { get; }

        /// <summary>Variación neta de reputación producida en la jornada.</summary>
        public double ReputationDelta => ReputationAfter - ReputationBefore;

        /// <summary>Indica si la jornada se completó alcanzando el objetivo mínimo de pasajeros.</summary>
        public bool ObjectiveMet => !WasAbandoned && PassengersTransported >= PassengerObjective;

        /// <summary>
        /// Crea un registro inmutable de jornada validando rangos e identificadores.
        /// </summary>
        public CompletedShiftRecord(
            int shiftNumber,
            int weekIndex,
            int dayOfWeekIndex,
            string dailyEventId,
            int passengersTransported,
            int passengerObjective,
            double reputationBefore,
            double reputationAfter,
            double earnings,
            bool wasAbandoned,
            int incidentsCount,
            int starsEarned = 0)
        {
            if (shiftNumber < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(shiftNumber), "El número de jornada debe ser >= 1.");
            }

            if (weekIndex < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(weekIndex), "La semana debe ser >= 1.");
            }

            if (dayOfWeekIndex < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(dayOfWeekIndex), "El día de la semana debe ser >= 1.");
            }

            if (passengersTransported < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(passengersTransported), "Los pasajeros transportados no pueden ser negativos.");
            }

            if (passengerObjective < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(passengerObjective), "El objetivo de pasajeros no puede ser negativo.");
            }

            if (incidentsCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(incidentsCount), "El número de incidentes no puede ser negativo.");
            }

            ValidateFinite(reputationBefore, nameof(reputationBefore));
            ValidateFinite(reputationAfter, nameof(reputationAfter));
            ValidateNonNegativeFinite(earnings, nameof(earnings));

            ShiftNumber = shiftNumber;
            WeekIndex = weekIndex;
            DayOfWeekIndex = dayOfWeekIndex;
            DailyEventId = string.IsNullOrWhiteSpace(dailyEventId) ? DailyEventDefinition.None.Id : dailyEventId;
            PassengersTransported = passengersTransported;
            PassengerObjective = passengerObjective;
            ReputationBefore = reputationBefore;
            ReputationAfter = reputationAfter;
            Earnings = wasAbandoned ? 0.0 : earnings;
            WasAbandoned = wasAbandoned;
            IncidentsCount = incidentsCount;
            StarsEarned = wasAbandoned ? 0 : Math.Max(0, Math.Min(3, starsEarned));
        }

        private static void ValidateFinite(double value, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(paramName, "El valor debe ser un número finito.");
            }
        }

        private static void ValidateNonNegativeFinite(double value, string paramName)
        {
            ValidateFinite(value, paramName);
            if (value < 0.0)
            {
                throw new ArgumentOutOfRangeException(paramName, "Los ingresos no pueden ser negativos.");
            }
        }
    }
}
