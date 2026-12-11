using System;
using System.Collections.Generic;
using System.Globalization;
using CampusBusDriver.Core.Achievements;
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
        private readonly HashSet<string> _unlockedAchievementIds;
        private readonly Dictionary<int, int> _bestStarsByShift;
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
            string createdUtcIso = null,
            IEnumerable<string> unlockedAchievementIds = null,
            int totalGoodStops = 0)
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
            _unlockedAchievementIds = new HashSet<string>(StringComparer.Ordinal);
            if (unlockedAchievementIds != null)
            {
                foreach (string id in unlockedAchievementIds)
                {
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        _unlockedAchievementIds.Add(id.Trim());
                    }
                }
            }

            TotalGoodStops = totalGoodStops < 0 ? 0 : totalGoodStops;
            _bestStarsByShift = new Dictionary<int, int>(_history.Count);
            for (int i = 0; i < _history.Count; i++)
            {
                CompletedShiftRecord rec = _history[i];
                if (!rec.WasAbandoned && rec.StarsEarned > 0)
                {
                    if (!_bestStarsByShift.TryGetValue(rec.ShiftNumber, out int prev) || rec.StarsEarned > prev)
                    {
                        _bestStarsByShift[rec.ShiftNumber] = rec.StarsEarned;
                    }
                }
            }
            RecomputeTotalStars();
            AchievementEvaluator.EvaluateCumulativeMilestones(Stats.TotalPassengersTransported, TotalGoodStops, _unlockedAchievementIds);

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

        /// <summary>Total de estrellas acumuladas en este perfil.</summary>
        public int TotalStars { get; private set; }

        /// <summary>Estrellas conseguidas en una jornada concreta (0..3).</summary>
        public int GetStarsForShift(int shiftNumber) =>
            _bestStarsByShift.TryGetValue(shiftNumber, out int stars) ? stars : 0;

        /// <summary>Total de paradas exitosas acumuladas en este perfil.</summary>
        public int TotalGoodStops { get; private set; }

        /// <summary>Identificadores de logros desbloqueados por este perfil.</summary>
        public IReadOnlyCollection<string> UnlockedAchievementIds => _unlockedAchievementIds;

        /// <summary>Indica si el perfil ya desbloqueó el logro especificado.</summary>
        public bool IsAchievementUnlocked(string achievementId) =>
            !string.IsNullOrWhiteSpace(achievementId) && _unlockedAchievementIds.Contains(achievementId);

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
            bool applyEarningsToWallet = true,
            AchievementShiftContext? achievementContext = null,
            int starsEarned = 0)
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
                incidentsCount: incidentsCount,
                starsEarned: starsEarned);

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

                if (record.StarsEarned > 0 &&
                    (!_bestStarsByShift.TryGetValue(record.ShiftNumber, out int prevStars) || record.StarsEarned > prevStars))
                {
                    _bestStarsByShift[record.ShiftNumber] = record.StarsEarned;
                    RecomputeTotalStars();
                }

                if (achievementContext.HasValue)
                {
                    TotalGoodStops += achievementContext.Value.GoodStopsInShift;
                    AchievementEvaluator.EvaluateCompletedShift(
                        Stats.TotalPassengersTransported,
                        TotalGoodStops,
                        TotalStars,
                        record.StarsEarned,
                        achievementContext.Value,
                        _unlockedAchievementIds);
                }
                else
                {
                    AchievementEvaluator.EvaluateCumulativeMilestones(
                        Stats.TotalPassengersTransported,
                        TotalGoodStops,
                        TotalStars,
                        _unlockedAchievementIds);
                }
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

        private void RecomputeTotalStars()
        {
            int sum = 0;
            foreach (int stars in _bestStarsByShift.Values)
            {
                sum += stars;
            }

            TotalStars = sum;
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
