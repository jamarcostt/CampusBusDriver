using System;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Definición inmutable de un artículo cosmético del autobús (ECO-12).
    /// </summary>
    public sealed class CosmeticItemDefinition
    {
        /// <summary>Identificador único del cosmético.</summary>
        public string Id { get; }

        /// <summary>Nombre visible en el garaje.</summary>
        public string DisplayName { get; }

        /// <summary>Descripción breve del diseño o accesorio.</summary>
        public string Description { get; }

        /// <summary>Categoría del cosmético.</summary>
        public CosmeticCategory Category { get; }

        /// <summary>Precio fijo en euros (ECO-12).</summary>
        public double Price { get; }

        /// <summary>Indica si el artículo está desbloqueado desde el inicio de la partida.</summary>
        public bool UnlockedByDefault { get; }

        /// <summary>Color principal asociado al cosmético.</summary>
        public CosmeticColorRgba PrimaryColor { get; }

        /// <summary>Color secundario de detalles o franjas.</summary>
        public CosmeticColorRgba SecondaryColor { get; }

        /// <summary>Clave visual desacoplada para que la capa Runtime resuelva mallas o materiales.</summary>
        public string VisualKey { get; }

        /// <summary>
        /// Crea la definición de un artículo cosmético validando identificador, nombre y precio.
        /// </summary>
        public CosmeticItemDefinition(
            string id,
            string displayName,
            string description,
            CosmeticCategory category,
            double price,
            bool unlockedByDefault = false,
            CosmeticColorRgba? primaryColor = null,
            CosmeticColorRgba? secondaryColor = null,
            string visualKey = null)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador del cosmético no puede estar vacío.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("El nombre del cosmético no puede estar vacío.", nameof(displayName));
            }

            if (description is null)
            {
                throw new ArgumentNullException(nameof(description));
            }

            if (double.IsNaN(price) || double.IsInfinity(price) || price < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(price), "El precio del cosmético debe ser finito y no negativo.");
            }

            CosmeticColorRgba resolvedPrimary = primaryColor ?? CosmeticColorRgba.White;
            CosmeticColorRgba resolvedSecondary = secondaryColor ?? resolvedPrimary;

            Id = id;
            DisplayName = displayName;
            Description = description;
            Category = category;
            Price = price;
            UnlockedByDefault = unlockedByDefault;
            PrimaryColor = resolvedPrimary;
            SecondaryColor = resolvedSecondary;
            VisualKey = string.IsNullOrWhiteSpace(visualKey) ? id : visualKey;
        }
    }
}
