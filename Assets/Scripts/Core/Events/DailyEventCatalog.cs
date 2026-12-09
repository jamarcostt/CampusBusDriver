using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Catálogo inmutable de eventos diarios con selección determinista por semilla de jornada (JUG-09, JUG-10).
    /// </summary>
    public sealed class DailyEventCatalog : IDailyEventCatalog
    {
        private readonly DailyEventDefinition[] _events;

        /// <summary>Lista de eventos especiales incluidos en el catálogo.</summary>
        public IReadOnlyList<DailyEventDefinition> Events => _events;

        /// <summary>
        /// Crea un catálogo validando que no existan entradas nulas ni identificadores duplicados.
        /// </summary>
        public DailyEventCatalog(IEnumerable<DailyEventDefinition> events)
        {
            if (events is null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            var copy = new List<DailyEventDefinition>();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (DailyEventDefinition dailyEvent in events)
            {
                if (dailyEvent is null)
                {
                    throw new ArgumentException("El catálogo no puede contener eventos nulos.", nameof(events));
                }

                if (!seenIds.Add(dailyEvent.Id))
                {
                    throw new ArgumentException("Los identificadores de evento deben ser únicos.", nameof(events));
                }

                copy.Add(dailyEvent);
            }

            _events = copy.ToArray();
        }

        /// <inheritdoc />
        public DailyEventDefinition GetById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador del evento no puede estar vacío.", nameof(id));
            }

            if (TryGetById(id, out DailyEventDefinition dailyEvent))
            {
                return dailyEvent;
            }

            throw new KeyNotFoundException($"No se encontró ningún evento diario con identificador '{id}'.");
        }

        /// <inheritdoc />
        public bool TryGetById(string id, out DailyEventDefinition dailyEvent)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                dailyEvent = null;
                return false;
            }

            for (int i = 0; i < _events.Length; i++)
            {
                if (string.Equals(_events[i].Id, id, StringComparison.Ordinal))
                {
                    dailyEvent = _events[i];
                    return true;
                }
            }

            if (string.Equals(id, DailyEventDefinition.None.Id, StringComparison.Ordinal))
            {
                dailyEvent = DailyEventDefinition.None;
                return true;
            }

            dailyEvent = null;
            return false;
        }

        /// <inheritdoc />
        public DailyEventDefinition SelectForDay(int daySeed)
        {
            if (_events.Length == 0)
            {
                return DailyEventDefinition.None;
            }

            var rng = new Random(daySeed);
            if (rng.Next(2) == 0)
            {
                return DailyEventDefinition.None;
            }

            return _events[rng.Next(_events.Length)];
        }

        /// <summary>
        /// Crea el catálogo por defecto con eventos temáticos de Cáceres.
        /// </summary>
        public static DailyEventCatalog CreateDefault()
        {
            return new DailyEventCatalog(new[]
            {
                new DailyEventDefinition(
                    id: "FREE_TRANSIT",
                    title: "Día del Transporte Público Gratis",
                    description: "Jornada gratuita en la red urbana de Cáceres: aumenta la demanda y mejora la reputación.",
                    reputationDelta: 2.0,
                    passengerDemandMultiplier: 1.35,
                    speedLimitOffsetKmh: 0.0,
                    pedestrianActivityMultiplier: 1.0,
                    trafficDensityMultiplier: 0.85),
                new DailyEventDefinition(
                    id: "CAMPUS_EXAMS",
                    title: "Exámenes en el Campus",
                    description: "Mayor afluencia de estudiantes hacia el Campus Universitario durante toda la jornada.",
                    reputationDelta: 0.0,
                    passengerDemandMultiplier: 1.45,
                    speedLimitOffsetKmh: 0.0,
                    pedestrianActivityMultiplier: 1.0,
                    trafficDensityMultiplier: 1.25),
                new DailyEventDefinition(
                    id: "ROAD_WORKS",
                    title: "Obras en Cánovas",
                    description: "Desvíos y reducción temporal de velocidad por trabajos en el eje de Cánovas.",
                    reputationDelta: -1.0,
                    passengerDemandMultiplier: 1.0,
                    speedLimitOffsetKmh: -10.0,
                    pedestrianActivityMultiplier: 1.0,
                    trafficDensityMultiplier: 1.20),
                new DailyEventDefinition(
                    id: "UNIVERSITY_FESTIVAL",
                    title: "Fiesta Universitaria",
                    description: "Más viajeros en la línea, mayor tránsito peatonal y ambiente favorable en la ciudad.",
                    reputationDelta: 1.0,
                    passengerDemandMultiplier: 1.25,
                    speedLimitOffsetKmh: 0.0,
                    pedestrianActivityMultiplier: 1.5,
                    trafficDensityMultiplier: 1.15),
                new DailyEventDefinition(
                    id: "RAINY_DAY",
                    title: "Lluvia Intensa",
                    description: "Precipitaciones en Cáceres: menor actividad peatonal y límite de velocidad reducido.",
                    reputationDelta: 0.0,
                    passengerDemandMultiplier: 1.0,
                    speedLimitOffsetKmh: -15.0,
                    pedestrianActivityMultiplier: 0.85,
                    trafficDensityMultiplier: 1.30),
            });
        }
    }
}
