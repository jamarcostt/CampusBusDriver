using CampusBusDriver.Core.Economy;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Instantánea inmutable del estado global de carrera emitida por <see cref="ICareerState.CareerUpdated"/>.
    /// </summary>
    public readonly struct CareerSnapshot
    {
        /// <summary>Identificador del perfil.</summary>
        public string ProfileId { get; }

        /// <summary>Nombre visible del conductor.</summary>
        public string DriverName { get; }

        /// <summary>Semilla base de la carrera.</summary>
        public int BaseSeed { get; }

        /// <summary>Posición actual en el calendario de temporada.</summary>
        public CalendarPosition Calendar { get; }

        /// <summary>Reputación actual de la carrera.</summary>
        public double CurrentReputation { get; }

        /// <summary>Instantánea del perfil económico asociado.</summary>
        public EconomyProfileSnapshot Economy { get; }

        /// <summary>Estadísticas acumuladas de campaña.</summary>
        public CampaignStats Stats { get; }

        /// <summary>Número total de registros en el historial.</summary>
        public int HistoryCount { get; }

        /// <summary>
        /// Crea una instantánea inmutable de la carrera.
        /// </summary>
        public CareerSnapshot(
            string profileId,
            string driverName,
            int baseSeed,
            CalendarPosition calendar,
            double currentReputation,
            EconomyProfileSnapshot economy,
            CampaignStats stats,
            int historyCount)
        {
            ProfileId = profileId;
            DriverName = driverName;
            BaseSeed = baseSeed;
            Calendar = calendar;
            CurrentReputation = currentReputation;
            Economy = economy;
            Stats = stats;
            HistoryCount = historyCount;
        }
    }
}
