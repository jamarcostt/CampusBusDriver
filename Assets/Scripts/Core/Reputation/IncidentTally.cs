using System;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Recuento inmutable de incidentes ocurridos durante una jornada.
    /// </summary>
    public readonly struct IncidentTally : IEquatable<IncidentTally>
    {
        /// <summary>Paradas mal posicionadas.</summary>
        public int MispositionedStops { get; }

        /// <summary>Arranques indebidos.</summary>
        public int ImproperDepartures { get; }

        /// <summary>Paradas saltadas.</summary>
        public int SkippedStops { get; }

        /// <summary>Colisiones.</summary>
        public int Collisions { get; }

        /// <summary>Atropellos de peatón.</summary>
        public int PedestrianRunOvers { get; }

        /// <summary>Episodios de exceso de velocidad.</summary>
        public int SpeedingEpisodes { get; }

        /// <summary>Suma total de incidentes.</summary>
        public int TotalIncidents =>
            MispositionedStops + ImproperDepartures + SkippedStops +
            Collisions + PedestrianRunOvers + SpeedingEpisodes;

        /// <summary>
        /// Crea un recuento validando que ningún contador sea negativo.
        /// </summary>
        public IncidentTally(
            int mispositionedStops,
            int improperDepartures,
            int skippedStops,
            int collisions,
            int pedestrianRunOvers,
            int speedingEpisodes)
        {
            if (mispositionedStops < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(mispositionedStops), "El contador no puede ser negativo.");
            }

            if (improperDepartures < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(improperDepartures), "El contador no puede ser negativo.");
            }

            if (skippedStops < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(skippedStops), "El contador no puede ser negativo.");
            }

            if (collisions < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(collisions), "El contador no puede ser negativo.");
            }

            if (pedestrianRunOvers < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pedestrianRunOvers), "El contador no puede ser negativo.");
            }

            if (speedingEpisodes < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(speedingEpisodes), "El contador no puede ser negativo.");
            }

            MispositionedStops = mispositionedStops;
            ImproperDepartures = improperDepartures;
            SkippedStops = skippedStops;
            Collisions = collisions;
            PedestrianRunOvers = pedestrianRunOvers;
            SpeedingEpisodes = speedingEpisodes;
        }

        /// <summary>Recuento vacío.</summary>
        public static IncidentTally Empty => new IncidentTally(0, 0, 0, 0, 0, 0);

        /// <summary>Añade paradas mal posicionadas devolviendo un nuevo recuento.</summary>
        public IncidentTally WithMispositionedStop(int count = 1) =>
            new IncidentTally(MispositionedStops + Validate(count), ImproperDepartures, SkippedStops, Collisions, PedestrianRunOvers, SpeedingEpisodes);

        /// <summary>Añade arranques indebidos devolviendo un nuevo recuento.</summary>
        public IncidentTally WithImproperDeparture(int count = 1) =>
            new IncidentTally(MispositionedStops, ImproperDepartures + Validate(count), SkippedStops, Collisions, PedestrianRunOvers, SpeedingEpisodes);

        /// <summary>Añade paradas saltadas devolviendo un nuevo recuento.</summary>
        public IncidentTally WithSkippedStop(int count = 1) =>
            new IncidentTally(MispositionedStops, ImproperDepartures, SkippedStops + Validate(count), Collisions, PedestrianRunOvers, SpeedingEpisodes);

        /// <summary>Añade colisiones devolviendo un nuevo recuento.</summary>
        public IncidentTally WithCollision(int count = 1) =>
            new IncidentTally(MispositionedStops, ImproperDepartures, SkippedStops, Collisions + Validate(count), PedestrianRunOvers, SpeedingEpisodes);

        /// <summary>Añade atropellos devolviendo un nuevo recuento.</summary>
        public IncidentTally WithPedestrianRunOver(int count = 1) =>
            new IncidentTally(MispositionedStops, ImproperDepartures, SkippedStops, Collisions, PedestrianRunOvers + Validate(count), SpeedingEpisodes);

        /// <summary>Añade episodios de exceso de velocidad devolviendo un nuevo recuento.</summary>
        public IncidentTally WithSpeedingEpisode(int count = 1) =>
            new IncidentTally(MispositionedStops, ImproperDepartures, SkippedStops, Collisions, PedestrianRunOvers, SpeedingEpisodes + Validate(count));

        /// <summary>Combina dos recuentos sumando sus contadores.</summary>
        public static IncidentTally operator +(IncidentTally left, IncidentTally right) =>
            new IncidentTally(
                left.MispositionedStops + right.MispositionedStops,
                left.ImproperDepartures + right.ImproperDepartures,
                left.SkippedStops + right.SkippedStops,
                left.Collisions + right.Collisions,
                left.PedestrianRunOvers + right.PedestrianRunOvers,
                left.SpeedingEpisodes + right.SpeedingEpisodes);

        /// <inheritdoc />
        public bool Equals(IncidentTally other) =>
            MispositionedStops == other.MispositionedStops &&
            ImproperDepartures == other.ImproperDepartures &&
            SkippedStops == other.SkippedStops &&
            Collisions == other.Collisions &&
            PedestrianRunOvers == other.PedestrianRunOvers &&
            SpeedingEpisodes == other.SpeedingEpisodes;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is IncidentTally other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = MispositionedStops;
                hash = (hash * 397) ^ ImproperDepartures;
                hash = (hash * 397) ^ SkippedStops;
                hash = (hash * 397) ^ Collisions;
                hash = (hash * 397) ^ PedestrianRunOvers;
                hash = (hash * 397) ^ SpeedingEpisodes;
                return hash;
            }
        }

        /// <summary>Compara dos recuentos por igualdad.</summary>
        public static bool operator ==(IncidentTally left, IncidentTally right) => left.Equals(right);

        /// <summary>Compara dos recuentos por desigualdad.</summary>
        public static bool operator !=(IncidentTally left, IncidentTally right) => !left.Equals(right);

        private static int Validate(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "El contador no puede ser negativo.");
            }

            return count;
        }
    }
}
