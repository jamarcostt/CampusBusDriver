using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Calculador sin estado de los ingresos económicos por jornada según ECO-01..ECO-03.
    /// </summary>
    public sealed class ShiftEarningsCalculator : IShiftEarningsCalculator
    {
        private readonly EconomyTuning _economyTuning;
        private readonly ReputationTuning _reputationTuning;

        /// <summary>
        /// Crea el calculador a partir de la configuración completa de gameplay.
        /// </summary>
        public ShiftEarningsCalculator(GameplayTuning tuning)
        {
            if (tuning is null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            _economyTuning = tuning.Economy;
            _reputationTuning = tuning.Reputation;
        }

        /// <summary>
        /// Crea el calculador a partir de las secciones económica y de reputación.
        /// </summary>
        public ShiftEarningsCalculator(EconomyTuning economyTuning, ReputationTuning reputationTuning)
        {
            _economyTuning = economyTuning;
            _reputationTuning = reputationTuning;
        }

        /// <summary>
        /// Crea el calculador usando la configuración de reputación por defecto.
        /// </summary>
        public ShiftEarningsCalculator(EconomyTuning economyTuning)
            : this(economyTuning, ReputationTuning.Default)
        {
        }

        /// <inheritdoc />
        public ShiftEarningsResult Calculate(ShiftEarningsInputs inputs)
        {
            double clampedReputation = Clamp(
                inputs.FinalReputation,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);

            double reputationMultiplier = CalculateReputationMultiplier(clampedReputation);

            if (inputs.IsAbandoned)
            {
                return new ShiftEarningsResult(
                    isAbandoned: true,
                    shiftHours: inputs.ShiftHours,
                    finalReputation: clampedReputation,
                    reputationMultiplier: reputationMultiplier,
                    baseHourlyPay: 0.0,
                    basePay: 0.0,
                    extraPassengers: 0,
                    passengerBonus: 0.0,
                    totalEarnings: 0.0);
            }

            double baseHourlyPay = inputs.ShiftHours * _economyTuning.HourlyBasePay;
            double basePay = baseHourlyPay * reputationMultiplier;

            int extraPassengers = Math.Max(0, inputs.PassengersTransported - inputs.PassengerObjective);
            double passengerBonus = extraPassengers * _economyTuning.BonusPerExtraPassenger;
            double totalEarnings = basePay + passengerBonus;

            return new ShiftEarningsResult(
                isAbandoned: false,
                shiftHours: inputs.ShiftHours,
                finalReputation: clampedReputation,
                reputationMultiplier: reputationMultiplier,
                baseHourlyPay: baseHourlyPay,
                basePay: basePay,
                extraPassengers: extraPassengers,
                passengerBonus: passengerBonus,
                totalEarnings: totalEarnings);
        }

        private double CalculateReputationMultiplier(double clampedReputation)
        {
            double range = _reputationTuning.MaxReputation - _reputationTuning.MinReputation;
            if (range <= 0.0)
            {
                return _economyTuning.MaxReputationPayMultiplier;
            }

            double ratio = Clamp((clampedReputation - _reputationTuning.MinReputation) / range, 0.0, 1.0);
            return _economyTuning.MinReputationPayMultiplier +
                   ratio * (_economyTuning.MaxReputationPayMultiplier - _economyTuning.MinReputationPayMultiplier);
        }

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
