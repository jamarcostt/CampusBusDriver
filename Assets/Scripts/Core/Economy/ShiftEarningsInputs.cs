using System;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Shift;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Entradas inmutables necesarias para calcular los ingresos económicos de una jornada (ECO-01..ECO-03).
    /// </summary>
    public readonly struct ShiftEarningsInputs
    {
        /// <summary>Duración de la jornada en horas.</summary>
        public double ShiftHours { get; }

        /// <summary>Reputación final ya actualizada al término de la jornada.</summary>
        public double FinalReputation { get; }

        /// <summary>Total de pasajeros transportados hasta su destino.</summary>
        public int PassengersTransported { get; }

        /// <summary>Objetivo de pasajeros exigido en la jornada.</summary>
        public int PassengerObjective { get; }

        /// <summary>Indica si la jornada fue abandonada (ECO-03).</summary>
        public bool IsAbandoned { get; }

        /// <summary>
        /// Crea las entradas de cálculo validando rangos no negativos y finitos.
        /// </summary>
        public ShiftEarningsInputs(
            double shiftHours,
            double finalReputation,
            int passengersTransported,
            int passengerObjective,
            bool isAbandoned = false)
        {
            if (double.IsNaN(shiftHours) || double.IsInfinity(shiftHours) || shiftHours < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(shiftHours),
                    "Las horas de jornada deben ser un número finito no negativo.");
            }

            if (double.IsNaN(finalReputation) || double.IsInfinity(finalReputation))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(finalReputation),
                    "La reputación final debe ser finita.");
            }

            if (passengersTransported < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(passengersTransported),
                    "Los pasajeros transportados no pueden ser negativos.");
            }

            if (passengerObjective < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(passengerObjective),
                    "El objetivo de pasajeros no puede ser negativo.");
            }

            ShiftHours = shiftHours;
            FinalReputation = finalReputation;
            PassengersTransported = passengersTransported;
            PassengerObjective = passengerObjective;
            IsAbandoned = isAbandoned;
        }

        /// <summary>
        /// Construye las entradas a partir del horario de jornada y el resumen de pasajeros.
        /// </summary>
        public static ShiftEarningsInputs FromScheduleAndSummary(
            ShiftSchedule schedule,
            double finalReputation,
            ShiftPassengerSummary summary,
            bool isAbandoned = false)
        {
            return new ShiftEarningsInputs(
                shiftHours: schedule.DurationGameMinutes / 60.0,
                finalReputation: finalReputation,
                passengersTransported: summary.Transported,
                passengerObjective: summary.Objective,
                isAbandoned: isAbandoned);
        }
    }
}
