using System;
using System.Collections.Generic;
using System.Globalization;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Agregado raíz de la progresión de carrera: coordina calendario anual (260 jornadas),
    /// reputación persistente, economía, estadísticas globales e historial de jornadas (JUG-05, JUG-08, INT-06).
    /// </summary>
    public sealed class CareerState : ICareerState
    {
        private static readonly IDailyEventCatalog DefaultEventCatalog = DailyEventCatalog.CreateDefault();

        private readonly List<CompletedShiftRecord> _history;
        private readonly IReadOnlyList<CompletedShiftRecord> _readOnlyHistory;
        private bool _suppressEconomyEvents;

        /// <summary>
        /// Crea una nueva carrera limpia a partir de <paramref name="tuning"/>.
        /// </summary>
        public CareerState(
            string profileId,
            string driverName,
            GameplayTuning tuning = null,
            int baseSeed = CareerCalendarConfig.DefaultBaseSeed,
            CareerCalendarConfig? calendarConfig = null,
            string createdUtcIso = null)
            : this(
                profileId: profileId,
                driverName: driverName,
                baseSeed: baseSeed,
                calendar: new CalendarPosition(0, calendarConfig ?? CareerCalendarConfig.Default),
                currentReputation: (tuning ?? GameplayTuning.Default).Reputation.InitialReputation,
                economy: new EconomyProfile(tuning ?? GameplayTuning.Default),
                stats: CampaignStats.CreateInitial((tuning ?? GameplayTuning.Default).Reputation.InitialReputation),
                history: null,
                createdUtcIso: createdUtcIso)
        {
        }

        /// <summary>
        /// Crea o rehidrata una carrera con todas sus dependencias y estado explícito.
        /// </summary>
        public CareerState(
            string profileId,
            string driverName,
            int baseSeed,
            CalendarPosition calendar,
            double currentReputation,
            EconomyProfile economy,
            CampaignStats stats,
            IEnumerable<CompletedShiftRecord> history = null,
            string createdUtcIso = null)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                throw new ArgumentException("El identificador de perfil no puede estar vacío.", nameof(profileId));
            }

            if (double.IsNaN(currentReputation) || double.IsInfinity(currentReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(currentReputation), "La reputación debe ser finita.");
            }

            Economy = economy ?? throw new ArgumentNullException(nameof(economy));
            Tuning = Economy.Tuning;

            ProfileId = profileId.Trim();
            DriverName = string.IsNullOrWhiteSpace(driverName) ? "Conductor" : driverName.Trim();
            BaseSeed = baseSeed;
            Calendar = calendar;
            CurrentReputation = ReputationEngine.ClampReputation(currentReputation, Tuning.Reputation);
            Stats = stats;
            CreatedUtcIso = string.IsNullOrWhiteSpace(createdUtcIso)
                ? DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)
                : createdUtcIso;

            _history = history != null ? new List<CompletedShiftRecord>(history) : new List<CompletedShiftRecord>();
            _readOnlyHistory = _history.AsReadOnly();

            Economy.ProfileChanged += HandleEconomyChanged;
        }

        /// <inheritdoc />
        public string ProfileId { get; }

        /// <inheritdoc />
        public string DriverName { get; }

        /// <inheritdoc />
        public int BaseSeed { get; private set; }

        /// <inheritdoc />
        public string CreatedUtcIso { get; }

        /// <inheritdoc />
        public CalendarPosition Calendar { get; private set; }

        /// <inheritdoc />
        public double CurrentReputation { get; private set; }

        /// <summary>Perfil económico completo asociado a la carrera.</summary>
        public EconomyProfile Economy { get; }

        /// <inheritdoc />
        IEconomyProfile ICareerState.Economy => Economy;

        /// <inheritdoc />
        public GameplayTuning Tuning { get; }

        /// <inheritdoc />
        public CampaignStats Stats { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<CompletedShiftRecord> History => _readOnlyHistory;

        /// <inheritdoc />
        public CareerSnapshot Snapshot => new CareerSnapshot(
            ProfileId,
            DriverName,
            BaseSeed,
            Calendar,
            CurrentReputation,
            Economy.Snapshot,
            Stats,
            _history.Count);

        /// <inheritdoc />
        public event Action<CareerSnapshot> CareerUpdated;

        /// <summary>
        /// Factoría explícita para iniciar una carrera limpia desde <paramref name="tuning"/>.
        /// </summary>
        public static CareerState CreateNew(
            string profileId,
            string driverName,
            GameplayTuning tuning = null,
            int baseSeed = CareerCalendarConfig.DefaultBaseSeed,
            CareerCalendarConfig? calendarConfig = null,
            string createdUtcIso = null)
        {
            return new CareerState(profileId, driverName, tuning, baseSeed, calendarConfig, createdUtcIso);
        }

        /// <inheritdoc />
        public int GetCurrentDaySeed()
        {
            return Calendar.GetDaySeed(BaseSeed);
        }

        /// <inheritdoc />
        public DailyEventDefinition PreviewCurrentDailyEvent(IDailyEventCatalog catalog = null)
        {
            IDailyEventCatalog effectiveCatalog = catalog ?? DefaultEventCatalog;
            return effectiveCatalog.SelectForDay(GetCurrentDaySeed());
        }

        /// <inheritdoc />
        public NextShiftPreview PreviewNextShift(IDailyEventCatalog catalog = null, RouteDefinition route = null)
        {
            return NextShiftPreview.FromCareer(this, catalog, route);
        }

        /// <inheritdoc />
        public CompletedShiftRecord RecordCompletedShift(
            ReputationEvaluation repEval,
            ShiftEarningsResult earnings,
            DailyEventDefinition dailyEvent,
            int passengersTransported,
            int passengerObjective,
            int incidentsCount,
            bool applyEarningsToWallet = true)
        {
            ValidateShiftCounts(passengersTransported, passengerObjective, incidentsCount);

            double repBefore = CurrentReputation;
            double repAfter = ReputationEngine.ClampReputation(repEval.NewReputation, Tuning.Reputation);
            double recordedEarnings = earnings.IsAbandoned || earnings.TotalEarnings <= 0.0
                ? 0.0
                : earnings.TotalEarnings;

            var record = new CompletedShiftRecord(
                shiftNumber: Calendar.CurrentShiftNumber,
                weekIndex: Calendar.WeekIndex,
                dayOfWeekIndex: Calendar.DayOfWeekIndex,
                dailyEventId: (dailyEvent ?? DailyEventDefinition.None).Id,
                passengersTransported: passengersTransported,
                passengerObjective: passengerObjective,
                reputationBefore: repBefore,
                reputationAfter: repAfter,
                earnings: recordedEarnings,
                wasAbandoned: false,
                incidentsCount: incidentsCount);

            _suppressEconomyEvents = true;
            try
            {
                if (applyEarningsToWallet && !earnings.IsAbandoned && recordedEarnings > 0.0)
                {
                    Economy.Wallet.Credit(recordedEarnings);
                }

                CurrentReputation = repAfter;
                Calendar = Calendar.Advance();
                Stats = Stats.RecordShift(record);
                _history.Add(record);
            }
            finally
            {
                _suppressEconomyEvents = false;
            }

            CareerUpdated?.Invoke(Snapshot);
            return record;
        }

        /// <inheritdoc />
        public CompletedShiftRecord RecordAbandonedShift(
            double newReputation,
            DailyEventDefinition dailyEvent,
            int passengersTransported,
            int passengerObjective,
            int incidentsCount)
        {
            if (double.IsNaN(newReputation) || double.IsInfinity(newReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(newReputation), "La reputación debe ser finita.");
            }

            ValidateShiftCounts(passengersTransported, passengerObjective, incidentsCount);

            double repBefore = CurrentReputation;
            double repAfter = ReputationEngine.ClampReputation(newReputation, Tuning.Reputation);

            var record = new CompletedShiftRecord(
                shiftNumber: Calendar.CurrentShiftNumber,
                weekIndex: Calendar.WeekIndex,
                dayOfWeekIndex: Calendar.DayOfWeekIndex,
                dailyEventId: (dailyEvent ?? DailyEventDefinition.None).Id,
                passengersTransported: passengersTransported,
                passengerObjective: passengerObjective,
                reputationBefore: repBefore,
                reputationAfter: repAfter,
                earnings: 0.0,
                wasAbandoned: true,
                incidentsCount: incidentsCount);

            // GUA-03: la jornada abandonada consume el día y avanza el calendario, aunque no
            // consolide estadísticas operativas; solo persiste la penalización de reputación.
            CurrentReputation = repAfter;
            Calendar = Calendar.Advance();
            Stats = Stats.RecordShift(record);
            _history.Add(record);

            CareerUpdated?.Invoke(Snapshot);
            return record;
        }

        /// <inheritdoc />
        public void ResetNewSeason(int? newBaseSeed = null, bool resetEconomy = true)
        {
            _suppressEconomyEvents = true;
            try
            {
                if (newBaseSeed.HasValue)
                {
                    BaseSeed = newBaseSeed.Value;
                }

                double initialReputation = Tuning.Reputation.InitialReputation;
                Calendar = new CalendarPosition(0, Calendar.Config);
                CurrentReputation = initialReputation;
                Stats = CampaignStats.CreateInitial(initialReputation);
                _history.Clear();

                if (resetEconomy)
                {
                    Economy.Wallet.RestoreState(Tuning.Economy.InitialBalance, 0.0, 0.0);

                    var zeroUpgrades = new Dictionary<UpgradeCategory, int>();
                    for (int i = 0; i < Economy.Upgrades.Catalog.Upgrades.Count; i++)
                    {
                        zeroUpgrades[Economy.Upgrades.Catalog.Upgrades[i].Category] = 0;
                    }

                    Economy.Upgrades.RestoreLevels(zeroUpgrades);
                    Economy.Cosmetics.RestoreState(null, null);
                }
            }
            finally
            {
                _suppressEconomyEvents = false;
            }

            CareerUpdated?.Invoke(Snapshot);
        }

        private void HandleEconomyChanged(EconomyProfileSnapshot _)
        {
            if (_suppressEconomyEvents)
            {
                return;
            }

            CareerUpdated?.Invoke(Snapshot);
        }

        private static void ValidateShiftCounts(int passengersTransported, int passengerObjective, int incidentsCount)
        {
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

            if (incidentsCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(incidentsCount),
                    "El número de incidentes no puede ser negativo.");
            }
        }
    }
}
