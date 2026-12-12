using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros configurables del sistema de reputación (REP-01..REP-10).
    /// </summary>
    public readonly struct ReputationTuning
    {
        /// <summary>Penalización máxima por no alcanzar el objetivo de pasajeros (REP-05).</summary>
        public double ShortfallPenaltyPoints { get; }

        /// <summary>Bonus base al alcanzar el objetivo de pasajeros (REP-05).</summary>
        public double ObjectiveMetBaseBonus { get; }

        /// <summary>Puntos extra por cada 100 % adicional sobre el objetivo (REP-05).</summary>
        public double ExtraBonusPerExtraRatio { get; }

        /// <summary>Tope del ratio extra aplicable al bonus (REP-05).</summary>
        public double MaxExtraRatio { get; }

        /// <summary>Cambio mínimo de reputación por jornada (REP-09).</summary>
        public double MinShiftDelta { get; }

        /// <summary>Cambio máximo de reputación por jornada (REP-09).</summary>
        public double MaxShiftDelta { get; }

        /// <summary>Reputación inicial de la partida (REP-01).</summary>
        public double InitialReputation { get; }

        /// <summary>Reputación mínima permitida (REP-01/REP-03).</summary>
        public double MinReputation { get; }

        /// <summary>Reputación máxima permitida (REP-01/REP-03).</summary>
        public double MaxReputation { get; }

        /// <summary>Penalización fija por abandonar el turno (REP-10).</summary>
        public double AbandonPenalty { get; }

        /// <summary>Puntos máximos de bonificación por tiempo sobrante al completar la ruta.</summary>
        public double MaxTimeBonusPoints { get; }

        /// <summary>Ratio mínimo de tiempo restante para obtener el 100 % de la bonificación temporal.</summary>
        public double FullBonusRemainingRatio { get; }

        /// <summary>Intervalo en minutos de reloj de juego en zona verde para ganar bonificación de calma.</summary>
        public double CalmGreenIntervalGameMinutes { get; }

        /// <summary>Puntos de reputación recuperados por cada intervalo en zona verde.</summary>
        public double CalmGreenBonusPoints { get; }

        /// <summary>
        /// Crea la configuración de reputación validando los rangos.
        /// </summary>
        public ReputationTuning(
            double shortfallPenaltyPoints,
            double objectiveMetBaseBonus,
            double extraBonusPerExtraRatio,
            double maxExtraRatio,
            double minShiftDelta,
            double maxShiftDelta,
            double initialReputation,
            double minReputation,
            double maxReputation,
            double abandonPenalty,
            double maxTimeBonusPoints = 3.0,
            double fullBonusRemainingRatio = 0.25,
            double calmGreenIntervalGameMinutes = 10.0,
            double calmGreenBonusPoints = 0.5)
        {
            if (shortfallPenaltyPoints < 0)
            {
                throw new ArgumentException("La penalización por déficit no puede ser negativa.", nameof(shortfallPenaltyPoints));
            }

            if (objectiveMetBaseBonus < 0)
            {
                throw new ArgumentException("El bonus base no puede ser negativo.", nameof(objectiveMetBaseBonus));
            }

            if (extraBonusPerExtraRatio < 0)
            {
                throw new ArgumentException("El bonus extra no puede ser negativo.", nameof(extraBonusPerExtraRatio));
            }

            if (maxExtraRatio < 0)
            {
                throw new ArgumentException("El ratio extra máximo no puede ser negativo.", nameof(maxExtraRatio));
            }

            if (abandonPenalty < 0)
            {
                throw new ArgumentException("La penalización por abandono no puede ser negativa.", nameof(abandonPenalty));
            }

            if (maxTimeBonusPoints < 0)
            {
                throw new ArgumentException("La bonificación máxima por tiempo no puede ser negativa.", nameof(maxTimeBonusPoints));
            }

            if (fullBonusRemainingRatio < 0)
            {
                throw new ArgumentException("El ratio de tiempo para bonus completo no puede ser negativo.", nameof(fullBonusRemainingRatio));
            }

            if (minReputation > initialReputation || initialReputation > maxReputation)
            {
                throw new ArgumentException("La reputación inicial debe estar entre la mínima y la máxima.");
            }

            if (minShiftDelta > 0 || maxShiftDelta < 0)
            {
                throw new ArgumentException("El rango de cambio por jornada debe incluir el cero.");
            }

            ShortfallPenaltyPoints = shortfallPenaltyPoints;
            ObjectiveMetBaseBonus = objectiveMetBaseBonus;
            ExtraBonusPerExtraRatio = extraBonusPerExtraRatio;
            MaxExtraRatio = maxExtraRatio;
            MinShiftDelta = minShiftDelta;
            MaxShiftDelta = maxShiftDelta;
            InitialReputation = initialReputation;
            MinReputation = minReputation;
            MaxReputation = maxReputation;
            AbandonPenalty = abandonPenalty;
            MaxTimeBonusPoints = maxTimeBonusPoints;
            FullBonusRemainingRatio = fullBonusRemainingRatio;
            CalmGreenIntervalGameMinutes = calmGreenIntervalGameMinutes > 0.0 ? calmGreenIntervalGameMinutes : 10.0;
            CalmGreenBonusPoints = calmGreenBonusPoints >= 0.0 ? calmGreenBonusPoints : 0.0;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static ReputationTuning Default => new ReputationTuning(
            shortfallPenaltyPoints: 7.0,
            objectiveMetBaseBonus: 6.0,
            extraBonusPerExtraRatio: 12.0,
            maxExtraRatio: 0.50,
            minShiftDelta: -10.0,
            maxShiftDelta: 12.0,
            initialReputation: 50.0,
            minReputation: 0.0,
            maxReputation: 100.0,
            abandonPenalty: 5.0,
            maxTimeBonusPoints: 3.0,
            fullBonusRemainingRatio: 0.25,
            calmGreenIntervalGameMinutes: 10.0,
            calmGreenBonusPoints: 0.5);
    }
}
