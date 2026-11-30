using System;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Acumulador inmutable de estadísticas globales de campaña (INT-06, GUA-02).
    /// </summary>
    public readonly struct CampaignStats
    {
        /// <summary>Total de jornadas completadas con éxito.</summary>
        public int TotalShiftsCompleted { get; }

        /// <summary>Total de jornadas abandonadas.</summary>
        public int TotalShiftsAbandoned { get; }

        /// <summary>Total acumulado de pasajeros transportados en jornadas completadas.</summary>
        public int TotalPassengersTransported { get; }

        /// <summary>Total acumulado de incidentes registrados en jornadas completadas.</summary>
        public int TotalIncidents { get; }

        /// <summary>Ingresos acumulados por liquidación de jornadas.</summary>
        public double TotalEarnings { get; }

        /// <summary>Reputación máxima alcanzada durante la campaña.</summary>
        public double HighestReputation { get; }

        /// <summary>Reputación mínima registrada durante la campaña.</summary>
        public double LowestReputation { get; }

        /// <summary>Número de jornadas en las que se alcanzó el objetivo de pasajeros.</summary>
        public int ObjectiveMetCount { get; }

        /// <summary>
        /// Crea un resumen estadístico de campaña validando contadores e intervalos.
        /// </summary>
        public CampaignStats(
            int totalShiftsCompleted,
            int totalShiftsAbandoned,
            int totalPassengersTransported,
            int totalIncidents,
            double totalEarnings,
            double highestReputation,
            double lowestReputation,
            int objectiveMetCount)
        {
            if (totalShiftsCompleted < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalShiftsCompleted));
            }

            if (totalShiftsAbandoned < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalShiftsAbandoned));
            }

            if (totalPassengersTransported < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalPassengersTransported));
            }

            if (totalIncidents < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalIncidents));
            }

            if (objectiveMetCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(objectiveMetCount));
            }

            if (double.IsNaN(totalEarnings) || double.IsInfinity(totalEarnings) || totalEarnings < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalEarnings));
            }

            if (double.IsNaN(highestReputation) || double.IsInfinity(highestReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(highestReputation));
            }

            if (double.IsNaN(lowestReputation) || double.IsInfinity(lowestReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(lowestReputation));
            }

            TotalShiftsCompleted = totalShiftsCompleted;
            TotalShiftsAbandoned = totalShiftsAbandoned;
            TotalPassengersTransported = totalPassengersTransported;
            TotalIncidents = totalIncidents;
            TotalEarnings = totalEarnings;
            HighestReputation = Math.Max(highestReputation, lowestReputation);
            LowestReputation = Math.Min(highestReputation, lowestReputation);
            ObjectiveMetCount = objectiveMetCount;
        }

        /// <summary>
        /// Crea las estadísticas iniciales para el comienzo de una carrera con la reputación dada.
        /// </summary>
        public static CampaignStats CreateInitial(double initialReputation)
        {
            if (double.IsNaN(initialReputation) || double.IsInfinity(initialReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(initialReputation));
            }

            return new CampaignStats(
                totalShiftsCompleted: 0,
                totalShiftsAbandoned: 0,
                totalPassengersTransported: 0,
                totalIncidents: 0,
                totalEarnings: 0.0,
                highestReputation: initialReputation,
                lowestReputation: initialReputation,
                objectiveMetCount: 0);
        }

        /// <summary>
        /// Devuelve unas estadísticas actualizadas al registrar una jornada completada o abandonada.
        /// </summary>
        public CampaignStats RecordShift(CompletedShiftRecord record)
        {
            double highest = Math.Max(HighestReputation, record.ReputationAfter);
            double lowest = Math.Min(LowestReputation, record.ReputationAfter);

            if (record.WasAbandoned)
            {
                // GUA-03: una jornada abandonada no consolida estadísticas operativas, pero la jornada se consume y el calendario avanza.
                return new CampaignStats(
                    totalShiftsCompleted: TotalShiftsCompleted,
                    totalShiftsAbandoned: TotalShiftsAbandoned + 1,
                    totalPassengersTransported: TotalPassengersTransported,
                    totalIncidents: TotalIncidents,
                    totalEarnings: TotalEarnings,
                    highestReputation: highest,
                    lowestReputation: lowest,
                    objectiveMetCount: ObjectiveMetCount);
            }

            return new CampaignStats(
                totalShiftsCompleted: TotalShiftsCompleted + 1,
                totalShiftsAbandoned: TotalShiftsAbandoned,
                totalPassengersTransported: TotalPassengersTransported + record.PassengersTransported,
                totalIncidents: TotalIncidents + record.IncidentsCount,
                totalEarnings: TotalEarnings + record.Earnings,
                highestReputation: highest,
                lowestReputation: lowest,
                objectiveMetCount: ObjectiveMetCount + (record.ObjectiveMet ? 1 : 0));
        }
    }
}
