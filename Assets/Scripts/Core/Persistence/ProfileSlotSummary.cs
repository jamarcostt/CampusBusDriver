namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// Resumen inmutable de un perfil guardado para listados en el selector de partidas (INT-02).
    /// </summary>
    public readonly struct ProfileSlotSummary
    {
        /// <summary>Identificador del perfil.</summary>
        public string ProfileId { get; }

        /// <summary>Nombre visible del conductor.</summary>
        public string DriverName { get; }

        /// <summary>Semana actual en el calendario (1..52).</summary>
        public int WeekIndex { get; }

        /// <summary>Día de la semana actual en el calendario (1..5).</summary>
        public int DayOfWeekIndex { get; }

        /// <summary>Total de jornadas completadas.</summary>
        public int ShiftsCompleted { get; }

        /// <summary>Reputación vigente del perfil.</summary>
        public double CurrentReputation { get; }

        /// <summary>Saldo actual del monedero.</summary>
        public double WalletBalance { get; }

        /// <summary>Última fecha de guardado en formato ISO-8601 UTC.</summary>
        public string LastSavedUtcIso { get; }

        /// <summary>Indica si la temporada de 260 jornadas ya ha sido completada.</summary>
        public bool IsSeasonCompleted { get; }

        /// <summary>Total de estrellas acumuladas en el perfil.</summary>
        public int TotalStars { get; }

        /// <summary>
        /// Crea un resumen de ranura de perfil.
        /// </summary>
        public ProfileSlotSummary(
            string profileId,
            string driverName,
            int weekIndex,
            int dayOfWeekIndex,
            int shiftsCompleted,
            double currentReputation,
            double walletBalance,
            string lastSavedUtcIso,
            bool isSeasonCompleted,
            int totalStars = 0)
        {
            ProfileId = profileId;
            DriverName = driverName;
            WeekIndex = weekIndex;
            DayOfWeekIndex = dayOfWeekIndex;
            ShiftsCompleted = shiftsCompleted;
            CurrentReputation = currentReputation;
            WalletBalance = walletBalance;
            LastSavedUtcIso = lastSavedUtcIso;
            IsSeasonCompleted = isSeasonCompleted;
            TotalStars = totalStars < 0 ? 0 : totalStars;
        }
    }
}
