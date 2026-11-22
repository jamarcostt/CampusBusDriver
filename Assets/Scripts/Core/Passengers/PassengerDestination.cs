using System;

namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Origen y destino de un pasajero dentro de la línea.
    /// </summary>
    public readonly struct PassengerDestination : IEquatable<PassengerDestination>
    {
        /// <summary>Índice de la parada de origen.</summary>
        public int OriginStopIndex { get; }

        /// <summary>Índice de la parada de destino.</summary>
        public int DestinationStopIndex { get; }

        /// <summary>
        /// Crea el trayecto de un pasajero validando índices y que origen y destino difieran.
        /// </summary>
        public PassengerDestination(int originStopIndex, int destinationStopIndex)
        {
            if (originStopIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(originStopIndex), "El origen no puede ser negativo.");
            }

            if (destinationStopIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(destinationStopIndex), "El destino no puede ser negativo.");
            }

            if (originStopIndex == destinationStopIndex)
            {
                throw new ArgumentException("El origen y el destino deben ser distintos.", nameof(destinationStopIndex));
            }

            OriginStopIndex = originStopIndex;
            DestinationStopIndex = destinationStopIndex;
        }

        /// <inheritdoc />
        public bool Equals(PassengerDestination other) =>
            OriginStopIndex == other.OriginStopIndex &&
            DestinationStopIndex == other.DestinationStopIndex;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is PassengerDestination other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                return (OriginStopIndex * 397) ^ DestinationStopIndex;
            }
        }

        /// <summary>Compara dos trayectos por igualdad.</summary>
        public static bool operator ==(PassengerDestination left, PassengerDestination right) => left.Equals(right);

        /// <summary>Compara dos trayectos por desigualdad.</summary>
        public static bool operator !=(PassengerDestination left, PassengerDestination right) => !left.Equals(right);
    }
}
