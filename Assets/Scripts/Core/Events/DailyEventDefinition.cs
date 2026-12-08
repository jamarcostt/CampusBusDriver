using System;

namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Definición inmutable de un evento diario con impacto en reputación y/o jugabilidad (JUG-09, JUG-10, REP-08).
    /// </summary>
    public sealed class DailyEventDefinition
    {
        /// <summary>Evento neutro para jornadas sin incidencias especiales.</summary>
        public static DailyEventDefinition None { get; } = new DailyEventDefinition(
            id: "NONE",
            title: "Jornada Normal",
            description: "Sin eventos especiales previstos en la línea durante la jornada.",
            reputationDelta: 0.0,
            passengerDemandMultiplier: 1.0,
            speedLimitOffsetKmh: 0.0,
            pedestrianActivityMultiplier: 1.0);

        /// <summary>Identificador único del evento.</summary>
        public string Id { get; }

        /// <summary>Título visible del evento.</summary>
        public string Title { get; }

        /// <summary>Descripción breve del efecto del evento.</summary>
        public string Description { get; }

        /// <summary>Impacto fijo del evento sobre la reputación de la jornada (JUG-09 / REP-08).</summary>
        public double ReputationDelta { get; }

        /// <summary>Multiplicador aplicado a la demanda de pasajeros por parada (JUG-10).</summary>
        public double PassengerDemandMultiplier { get; }

        /// <summary>Desplazamiento en km/h aplicado al límite de velocidad de la jornada (JUG-10).</summary>
        public double SpeedLimitOffsetKmh { get; }

        /// <summary>Multiplicador aplicado a la actividad peatonal en cruces (JUG-10).</summary>
        public double PedestrianActivityMultiplier { get; }

        /// <summary>Multiplicador aplicado a la densidad del tráfico rodado (JUG-10).</summary>
        public double TrafficDensityMultiplier { get; }

        /// <summary>Indica si el evento altera algún parámetro de jugabilidad respecto a una jornada normal.</summary>
        public bool HasGameplayModifiers { get; }

        /// <summary>
        /// Crea la definición de un evento diario validando identificadores y modificadores.
        /// </summary>
        public DailyEventDefinition(
            string id,
            string title,
            string description,
            double reputationDelta = 0.0,
            double passengerDemandMultiplier = 1.0,
            double speedLimitOffsetKmh = 0.0,
            double pedestrianActivityMultiplier = 1.0,
            double trafficDensityMultiplier = 1.0)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador del evento no puede estar vacío.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("El título del evento no puede estar vacío.", nameof(title));
            }

            if (description is null)
            {
                throw new ArgumentNullException(nameof(description));
            }

            if (double.IsNaN(reputationDelta) || double.IsInfinity(reputationDelta))
            {
                throw new ArgumentOutOfRangeException(nameof(reputationDelta), "El delta de reputación debe ser finito.");
            }

            if (double.IsNaN(passengerDemandMultiplier) ||
                double.IsInfinity(passengerDemandMultiplier) ||
                passengerDemandMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(passengerDemandMultiplier),
                    "El multiplicador de demanda debe ser finito y mayor que cero.");
            }

            if (double.IsNaN(speedLimitOffsetKmh) || double.IsInfinity(speedLimitOffsetKmh))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(speedLimitOffsetKmh),
                    "El ajuste del límite de velocidad debe ser finito.");
            }

            if (double.IsNaN(pedestrianActivityMultiplier) ||
                double.IsInfinity(pedestrianActivityMultiplier) ||
                pedestrianActivityMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pedestrianActivityMultiplier),
                    "El multiplicador de actividad peatonal debe ser finito y mayor que cero.");
            }

            if (double.IsNaN(trafficDensityMultiplier) ||
                double.IsInfinity(trafficDensityMultiplier) ||
                trafficDensityMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(trafficDensityMultiplier),
                    "El multiplicador de densidad de tráfico debe ser finito y mayor que cero.");
            }

            Id = id;
            Title = title;
            Description = description;
            ReputationDelta = reputationDelta;
            PassengerDemandMultiplier = passengerDemandMultiplier;
            SpeedLimitOffsetKmh = speedLimitOffsetKmh;
            PedestrianActivityMultiplier = pedestrianActivityMultiplier;
            TrafficDensityMultiplier = trafficDensityMultiplier;
            HasGameplayModifiers =
                passengerDemandMultiplier != 1.0 ||
                speedLimitOffsetKmh != 0.0 ||
                pedestrianActivityMultiplier != 1.0 ||
                trafficDensityMultiplier != 1.0;
        }
    }
}
