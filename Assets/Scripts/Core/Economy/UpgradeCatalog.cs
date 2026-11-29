using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Catálogo inmutable de las mejoras mecánicas y de cabina del autobús (ECO-04..ECO-11).
    /// </summary>
    public sealed class UpgradeCatalog : IUpgradeCatalog
    {
        private readonly UpgradeDefinition[] _upgrades;
        private readonly Dictionary<UpgradeCategory, UpgradeDefinition> _byCategory;
        private readonly Dictionary<string, UpgradeDefinition> _byId;

        /// <inheritdoc />
        public IReadOnlyList<UpgradeDefinition> Upgrades => _upgrades;

        /// <inheritdoc />
        public int TotalMaxLevels { get; }

        /// <summary>
        /// Crea un catálogo validando que no haya entradas nulas, categorías repetidas ni IDs duplicados.
        /// </summary>
        public UpgradeCatalog(IEnumerable<UpgradeDefinition> definitions)
        {
            if (definitions is null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            var list = new List<UpgradeDefinition>();
            _byCategory = new Dictionary<UpgradeCategory, UpgradeDefinition>();
            _byId = new Dictionary<string, UpgradeDefinition>(StringComparer.Ordinal);
            int totalMaxLevels = 0;

            foreach (UpgradeDefinition definition in definitions)
            {
                if (definition is null)
                {
                    throw new ArgumentException("El catálogo no puede contener mejoras nulas.", nameof(definitions));
                }

                if (_byCategory.ContainsKey(definition.Category))
                {
                    throw new ArgumentException(
                        $"La categoría '{definition.Category}' está duplicada en el catálogo.",
                        nameof(definitions));
                }

                if (_byId.ContainsKey(definition.Id))
                {
                    throw new ArgumentException(
                        $"El identificador '{definition.Id}' está duplicado en el catálogo.",
                        nameof(definitions));
                }

                _byCategory.Add(definition.Category, definition);
                _byId.Add(definition.Id, definition);
                list.Add(definition);
                totalMaxLevels += definition.MaxLevel;
            }

            _upgrades = list.ToArray();
            TotalMaxLevels = totalMaxLevels;
        }

        /// <inheritdoc />
        public UpgradeDefinition GetByCategory(UpgradeCategory category)
        {
            if (TryGetByCategory(category, out UpgradeDefinition definition))
            {
                return definition;
            }

            throw new KeyNotFoundException($"No existe ninguna mejora registrada para la categoría '{category}'.");
        }

        /// <inheritdoc />
        public bool TryGetByCategory(UpgradeCategory category, out UpgradeDefinition definition)
        {
            return _byCategory.TryGetValue(category, out definition);
        }

        /// <inheritdoc />
        public UpgradeDefinition GetById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador de la mejora no puede estar vacío.", nameof(id));
            }

            if (TryGetById(id, out UpgradeDefinition definition))
            {
                return definition;
            }

            throw new KeyNotFoundException($"No se encontró ninguna mejora con identificador '{id}'.");
        }

        /// <inheritdoc />
        public bool TryGetById(string id, out UpgradeDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                definition = null;
                return false;
            }

            return _byId.TryGetValue(id, out definition);
        }

        /// <summary>
        /// Crea el catálogo oficial por defecto usando <see cref="EconomyTuning.Default"/>.
        /// </summary>
        public static UpgradeCatalog CreateDefault() => CreateDefault(EconomyTuning.Default);

        /// <summary>
        /// Crea el catálogo oficial usando los parámetros de costes y niveles de <paramref name="tuning"/>.
        /// </summary>
        public static UpgradeCatalog CreateDefault(EconomyTuning tuning)
        {
            return new UpgradeCatalog(new[]
            {
                new UpgradeDefinition(
                    category: UpgradeCategory.Handling,
                    id: "HANDLING",
                    displayName: "Manejo",
                    description: "Mejora la respuesta direccional del autobús cuando transporta muchos pasajeros.",
                    tuning: tuning),
                new UpgradeDefinition(
                    category: UpgradeCategory.Speed,
                    id: "SPEED",
                    displayName: "Velocidad",
                    description: "Reduce la pérdida de velocidad punta cuando el autobús va cargado de pasajeros.",
                    tuning: tuning),
                new UpgradeDefinition(
                    category: UpgradeCategory.Acceleration,
                    id: "ACCELERATION",
                    displayName: "Aceleración",
                    description: "Aumenta la respuesta del motor y el par disponible al acelerar.",
                    tuning: tuning),
                new UpgradeDefinition(
                    category: UpgradeCategory.Doors,
                    id: "DOORS",
                    displayName: "Puertas",
                    description: "Acelera la apertura/cierre de puertas y el flujo de subida y bajada de pasajeros.",
                    tuning: tuning),
                new UpgradeDefinition(
                    category: UpgradeCategory.Comfort,
                    id: "COMFORT",
                    displayName: "Comodidad",
                    description: "Reduce un 10 % por nivel todas las subidas de estrés del conductor.",
                    tuning: tuning),
                new UpgradeDefinition(
                    category: UpgradeCategory.Horn,
                    id: "HORN",
                    displayName: "Claxon",
                    description: "Reduce el tiempo de enfriamiento entre usos del claxon.",
                    tuning: tuning),
            });
        }
    }
}
