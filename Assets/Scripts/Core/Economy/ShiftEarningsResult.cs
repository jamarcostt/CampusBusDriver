namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Resultado inmutable y desglosado del cálculo de ingresos de una jornada (ECO-01..ECO-03).
    /// </summary>
    public readonly struct ShiftEarningsResult
    {
        /// <summary>Indica si la jornada fue abandonada y por tanto sin ingresos (ECO-03).</summary>
        public bool IsAbandoned { get; }

        /// <summary>Horas de duración de la jornada evaluada.</summary>
        public double ShiftHours { get; }

        /// <summary>Reputación final considerada para el multiplicador.</summary>
        public double FinalReputation { get; }

        /// <summary>Multiplicador aplicado por reputación (0.5..1.5 por defecto).</summary>
        public double ReputationMultiplier { get; }

        /// <summary>Pago base por horas antes del multiplicador de reputación.</summary>
        public double BaseHourlyPay { get; }

        /// <summary>Pago base ajustado por reputación (ECO-01).</summary>
        public double BasePay { get; }

        /// <summary>Pasajeros transportados por encima del objetivo (ECO-02).</summary>
        public int ExtraPassengers { get; }

        /// <summary>Bono económico por pasajeros extra (ECO-02).</summary>
        public double PassengerBonus { get; }

        /// <summary>Ingresos totales generados en la jornada.</summary>
        public double TotalEarnings { get; }

        /// <summary>
        /// Crea un resultado de ingresos de jornada.
        /// </summary>
        public ShiftEarningsResult(
            bool isAbandoned,
            double shiftHours,
            double finalReputation,
            double reputationMultiplier,
            double baseHourlyPay,
            double basePay,
            int extraPassengers,
            double passengerBonus,
            double totalEarnings)
        {
            IsAbandoned = isAbandoned;
            ShiftHours = shiftHours;
            FinalReputation = finalReputation;
            ReputationMultiplier = reputationMultiplier;
            BaseHourlyPay = baseHourlyPay;
            BasePay = basePay;
            ExtraPassengers = extraPassengers;
            PassengerBonus = passengerBonus;
            TotalEarnings = totalEarnings;
        }
    }
}
