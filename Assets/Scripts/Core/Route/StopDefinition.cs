using System;

namespace CampusBusDriver.Core.Route
{
    /// <summary>
    /// Definición inmutable de una parada de la línea.
    /// </summary>
    public readonly struct StopDefinition : IEquatable<StopDefinition>
    {
        /// <summary>Identificador único de la parada.</summary>
        public string Id { get; }

        /// <summary>Nombre visible de la parada.</summary>
        public string DisplayName { get; }

        /// <summary>Orden de la parada dentro de la línea (base cero).</summary>
        public int Order { get; }

        /// <summary>
        /// Crea una definición de parada validando identificador, nombre y orden.
        /// </summary>
        public StopDefinition(string id, string displayName, int order)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador de la parada no puede estar vacío.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("El nombre visible de la parada no puede estar vacío.", nameof(displayName));
            }

            if (order < 0)
            {
                throw new ArgumentException("El orden de la parada no puede ser negativo.", nameof(order));
            }

            Id = id;
            DisplayName = displayName;
            Order = order;
        }

        /// <inheritdoc />
        public bool Equals(StopDefinition other) =>
            string.Equals(Id, other.Id, StringComparison.Ordinal) && Order == other.Order;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is StopDefinition other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Id is null ? 0 : StringComparer.Ordinal.GetHashCode(Id);
                return (hash * 397) ^ Order;
            }
        }

        /// <summary>Compara dos paradas por igualdad.</summary>
        public static bool operator ==(StopDefinition left, StopDefinition right) => left.Equals(right);

        /// <summary>Compara dos paradas por desigualdad.</summary>
        public static bool operator !=(StopDefinition left, StopDefinition right) => !left.Equals(right);
    }
}
