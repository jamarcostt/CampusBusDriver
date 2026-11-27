using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Definición inmutable de una mejora de autobús y su tabla de costes por nivel (ECO-04..ECO-11).
    /// </summary>
    public sealed class UpgradeDefinition
    {
        private readonly double[] _levelCosts;

        /// <summary>Categoría funcional de la mejora.</summary>
        public UpgradeCategory Category { get; }

        /// <summary>Identificador estable de la mejora para catálogo y persistencia.</summary>
        public string Id { get; }

        /// <summary>Nombre visible en el garaje.</summary>
        public string DisplayName { get; }

        /// <summary>Descripción de los efectos de la mejora.</summary>
        public string Description { get; }

        /// <summary>Nivel máximo alcanzable (5 por defecto).</summary>
        public int MaxLevel => _levelCosts.Length;

        /// <summary>Costes por nivel ordenados desde el nivel 1 hasta MaxLevel.</summary>
        public IReadOnlyList<double> LevelCosts => _levelCosts;

        /// <summary>
        /// Crea la definición de una mejora calculando sus costes desde <see cref="EconomyTuning"/>.
        /// </summary>
        public UpgradeDefinition(
            UpgradeCategory category,
            string id,
            string displayName,
            string description,
            EconomyTuning tuning)
            : this(category, id, displayName, description, tuning.BuildUpgradeCostTable())
        {
        }

        /// <summary>
        /// Crea la definición de una mejora con una tabla explícita de costes por nivel.
        /// </summary>
        public UpgradeDefinition(
            UpgradeCategory category,
            string id,
            string displayName,
            string description,
            IReadOnlyList<double> levelCosts)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador de la mejora no puede estar vacío.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("El nombre de la mejora no puede estar vacío.", nameof(displayName));
            }

            if (description is null)
            {
                throw new ArgumentNullException(nameof(description));
            }

            if (levelCosts is null)
            {
                throw new ArgumentNullException(nameof(levelCosts));
            }

            if (levelCosts.Count == 0)
            {
                throw new ArgumentException("La mejora debe definir al menos un nivel.", nameof(levelCosts));
            }

            var copiedCosts = new double[levelCosts.Count];
            for (int i = 0; i < levelCosts.Count; i++)
            {
                double cost = levelCosts[i];
                if (double.IsNaN(cost) || double.IsInfinity(cost) || cost < 0.0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(levelCosts),
                        "Todos los costes por nivel deben ser finitos y no negativos.");
                }

                copiedCosts[i] = cost;
            }

            Category = category;
            Id = id;
            DisplayName = displayName;
            Description = description;
            _levelCosts = copiedCosts;
        }

        /// <summary>
        /// Devuelve el coste requerido para subir al nivel objetivo (1..MaxLevel).
        /// </summary>
        public double GetCostForLevel(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > _levelCosts.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(targetLevel),
                    $"El nivel objetivo debe estar entre 1 y {_levelCosts.Length}.");
            }

            return _levelCosts[targetLevel - 1];
        }
    }
}
