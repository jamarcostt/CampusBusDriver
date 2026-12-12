using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Motor sin estado que evalúa el cambio de reputación al final de una jornada.
    /// </summary>
    public sealed class ReputationEngine
    {
        private readonly ReputationTuning _reputationTuning;
        private readonly IncidentTuning _incidentTuning;
        private readonly StressTuning _stressTuning;

        /// <summary>
        /// Crea el motor a partir de la configuración completa de gameplay.
        /// </summary>
        public ReputationEngine(GameplayTuning tuning)
        {
            if (tuning is null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            _reputationTuning = tuning.Reputation;
            _incidentTuning = tuning.Incidents;
            _stressTuning = tuning.Stress;
        }

        /// <summary>
        /// Crea el motor a partir de las secciones de reputación e incidentes usando la configuración de estrés por defecto.
        /// </summary>
        public ReputationEngine(ReputationTuning reputationTuning, IncidentTuning incidentTuning)
            : this(reputationTuning, incidentTuning, StressTuning.Default)
        {
        }

        /// <summary>
        /// Crea el motor a partir de las secciones de reputación, incidentes y estrés.
        /// </summary>
        public ReputationEngine(
            ReputationTuning reputationTuning,
            IncidentTuning incidentTuning,
            StressTuning stressTuning)
        {
            _reputationTuning = reputationTuning;
            _incidentTuning = incidentTuning;
            _stressTuning = stressTuning;
        }

        /// <summary>
        /// Evalúa la jornada aplicando los cuatro componentes, el límite por jornada y el rango global (REP-04).
        /// </summary>
        public ReputationEvaluation Evaluate(double currentReputation, ReputationInputs inputs)
        {
            if (double.IsNaN(currentReputation) || double.IsInfinity(currentReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(currentReputation), "La reputación debe ser finita.");
            }

            double previous = Clamp(
                currentReputation,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);

            double passenger = PassengerReputationComponent.Calculate(
                inputs.PassengersTransported,
                inputs.PassengerObjective,
                _reputationTuning);

            double incident = IncidentReputationComponent.Calculate(inputs.Incidents, _incidentTuning);
            double stress = StressReputationComponent.Calculate(inputs.RedZoneSeconds, _stressTuning);
            double dailyEvent = DailyEventReputationComponent.Calculate(inputs.DailyEventReputationDelta);
            double timeBonus = TimeBonusReputationComponent.Calculate(
                inputs.RouteCompleted,
                inputs.PassengersTransported,
                inputs.PassengerObjective,
                inputs.RemainingGameMinutes,
                inputs.TotalShiftGameMinutes,
                _reputationTuning);
            double calmDriving = inputs.CalmDrivingBonus;

            double raw = passenger + incident + stress + dailyEvent + timeBonus + calmDriving;

            double clamped = Clamp(raw, _reputationTuning.MinShiftDelta, _reputationTuning.MaxShiftDelta);

            double newReputation = Clamp(
                previous + clamped,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);

            return new ReputationEvaluation(
                passenger,
                incident,
                stress,
                dailyEvent,
                timeBonus,
                raw,
                clamped,
                previous,
                newReputation,
                calmDriving);
        }

        /// <summary>
        /// Aplica la penalización fija por abandonar el turno (REP-10).
        /// </summary>
        public double ApplyAbandonPenalty(double currentReputation)
        {
            if (double.IsNaN(currentReputation) || double.IsInfinity(currentReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(currentReputation), "La reputación debe ser finita.");
            }

            return Clamp(
                currentReputation - _reputationTuning.AbandonPenalty,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);
        }

        /// <summary>
        /// Evalúa el delta de reputación en vivo durante el turno en curso sin penalizar aún por objetivo no alcanzado ni bonificar tiempo salvo ruta completada.
        /// </summary>
        public static double EvaluateInProgressDelta(ReputationInputs inputs, GameplayTuning tuning)
        {
            if (tuning is null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            double passenger = inputs.PassengerObjective > 0 && inputs.PassengersTransported >= inputs.PassengerObjective
                ? PassengerReputationComponent.Calculate(
                    inputs.PassengersTransported,
                    inputs.PassengerObjective,
                    tuning.Reputation)
                : 0.0;

            double incident = IncidentReputationComponent.Calculate(inputs.Incidents, tuning.Incidents);
            double stress = StressReputationComponent.Calculate(inputs.RedZoneSeconds, tuning.Stress);
            double dailyEvent = DailyEventReputationComponent.Calculate(inputs.DailyEventReputationDelta);
            double timeBonus = inputs.RouteCompleted
                ? TimeBonusReputationComponent.Calculate(
                    true,
                    inputs.PassengersTransported,
                    inputs.PassengerObjective,
                    inputs.RemainingGameMinutes,
                    inputs.TotalShiftGameMinutes,
                    tuning.Reputation)
                : 0.0;

            double raw = passenger + incident + stress + dailyEvent + timeBonus + inputs.CalmDrivingBonus;
            return Clamp(raw, tuning.Reputation.MinShiftDelta, tuning.Reputation.MaxShiftDelta);
        }

        /// <summary>
        /// Limita un valor de reputación al rango global configurado.
        /// </summary>
        public static double ClampReputation(double value, ReputationTuning tuning) =>
            Clamp(value, tuning.MinReputation, tuning.MaxReputation);

        private static double Clamp(double value, double min, double max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }
    }
}
