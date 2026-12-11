using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Achievements;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Contrato del agregado raíz de progresión de carrera (calendario, reputación, economía, estadísticas e historial).
    /// </summary>
    public interface ICareerState
    {
        /// <summary>Identificador único del perfil de carrera.</summary>
        string ProfileId { get; }

        /// <summary>Nombre del conductor.</summary>
        string DriverName { get; }

        /// <summary>Semilla base determinista para eventos y generación diaria.</summary>
        int BaseSeed { get; }

        /// <summary>Fecha ISO-8601 UTC de creación del perfil.</summary>
        string CreatedUtcIso { get; }

        /// <summary>Posición actual en el calendario de 52 semanas / 260 jornadas.</summary>
        CalendarPosition Calendar { get; }

        /// <summary>Reputación global vigente de la carrera.</summary>
        double CurrentReputation { get; }

        /// <summary>Perfil económico desacoplado asociado a la carrera.</summary>
        IEconomyProfile Economy { get; }

        /// <summary>Configuración de gameplay utilizada por la carrera.</summary>
        GameplayTuning Tuning { get; }

        /// <summary>Estadísticas acumuladas de campaña.</summary>
        CampaignStats Stats { get; }

        /// <summary>Historial cronológico de jornadas completadas y abandonadas.</summary>
        IReadOnlyList<CompletedShiftRecord> History { get; }

        /// <summary>Instantánea inmutable actual del estado de carrera.</summary>
        CareerSnapshot Snapshot { get; }

        /// <summary>Evento emitido cuando cambia cualquier estado relevante de la carrera.</summary>
        event Action<CareerSnapshot> CareerUpdated;

        /// <summary>Obtiene la semilla determinista de la jornada actual.</summary>
        int GetCurrentDaySeed();

        /// <summary>Previsualiza de forma determinista el evento diario correspondiente a la jornada actual.</summary>
        DailyEventDefinition PreviewCurrentDailyEvent(IDailyEventCatalog catalog = null);

        /// <summary>Construye la vista previa completa de la próxima jornada pendiente para la interfaz de inicio.</summary>
        NextShiftPreview PreviewNextShift(IDailyEventCatalog catalog = null, RouteDefinition route = null);

        /// <summary>
        /// Registra el resultado de una jornada completada, actualiza reputación, acredita ingresos si procede,
        /// avanza el calendario y actualiza estadísticas e historial.
        /// </summary>
        CompletedShiftRecord RecordCompletedShift(
            ReputationEvaluation repEval,
            ShiftEarningsResult earnings,
            DailyEventDefinition dailyEvent,
            int passengersTransported,
            int passengerObjective,
            int incidentsCount,
            bool applyEarningsToWallet = true,
            AchievementShiftContext? achievementContext = null,
            int starsEarned = 0);

        /// <summary>
        /// Registra el abandono de una jornada consolidando únicamente la nueva reputación penalizada,
        /// el contador de abandonos y el registro en historial sin avanzar el calendario (GUA-03).
        /// </summary>
        CompletedShiftRecord RecordAbandonedShift(
            double newReputation,
            DailyEventDefinition dailyEvent,
            int passengersTransported,
            int passengerObjective,
            int incidentsCount);

        /// <summary>Reinicia la carrera para comenzar una nueva temporada limpia.</summary>
        void ResetNewSeason(int? newBaseSeed = null, bool resetEconomy = true);
    }
}
