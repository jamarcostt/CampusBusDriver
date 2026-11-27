using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Catálogo inmutable de pinturas y accesorios cosméticos del autobús (ECO-12).
    /// </summary>
    public sealed class CosmeticCatalog : ICosmeticCatalog
    {
        private readonly CosmeticItemDefinition[] _items;
        private readonly Dictionary<string, CosmeticItemDefinition> _byId;
        private readonly Dictionary<CosmeticCategory, CosmeticItemDefinition[]> _byCategory;

        /// <inheritdoc />
        public IReadOnlyList<CosmeticItemDefinition> Items => _items;

        /// <summary>
        /// Crea un catálogo de cosméticos validando que no existan nulos ni IDs duplicados.
        /// </summary>
        public CosmeticCatalog(IEnumerable<CosmeticItemDefinition> items)
        {
            if (items is null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            var list = new List<CosmeticItemDefinition>();
            _byId = new Dictionary<string, CosmeticItemDefinition>(StringComparer.Ordinal);
            var grouped = new Dictionary<CosmeticCategory, List<CosmeticItemDefinition>>();

            foreach (CosmeticItemDefinition item in items)
            {
                if (item is null)
                {
                    throw new ArgumentException("El catálogo no puede contener cosméticos nulos.", nameof(items));
                }

                if (_byId.ContainsKey(item.Id))
                {
                    throw new ArgumentException(
                        $"El identificador '{item.Id}' está duplicado en el catálogo de cosméticos.",
                        nameof(items));
                }

                _byId.Add(item.Id, item);
                list.Add(item);

                if (!grouped.TryGetValue(item.Category, out List<CosmeticItemDefinition> categoryList))
                {
                    categoryList = new List<CosmeticItemDefinition>();
                    grouped.Add(item.Category, categoryList);
                }

                categoryList.Add(item);
            }

            _items = list.ToArray();
            _byCategory = new Dictionary<CosmeticCategory, CosmeticItemDefinition[]>();
            foreach (KeyValuePair<CosmeticCategory, List<CosmeticItemDefinition>> pair in grouped)
            {
                _byCategory[pair.Key] = pair.Value.ToArray();
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<CosmeticItemDefinition> GetByCategory(CosmeticCategory category)
        {
            if (_byCategory.TryGetValue(category, out CosmeticItemDefinition[] items))
            {
                return items;
            }

            return Array.Empty<CosmeticItemDefinition>();
        }

        /// <inheritdoc />
        public CosmeticItemDefinition GetById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador del cosmético no puede estar vacío.", nameof(id));
            }

            if (TryGetById(id, out CosmeticItemDefinition item))
            {
                return item;
            }

            throw new KeyNotFoundException($"No se encontró ningún cosmético con identificador '{id}'.");
        }

        /// <inheritdoc />
        public bool TryGetById(string id, out CosmeticItemDefinition item)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                item = null;
                return false;
            }

            return _byId.TryGetValue(id, out item);
        }

        /// <inheritdoc />
        public CosmeticItemDefinition GetDefaultEquipped(CosmeticCategory category)
        {
            IReadOnlyList<CosmeticItemDefinition> items = GetByCategory(category);
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].UnlockedByDefault)
                {
                    return items[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Crea el catálogo por defecto con pinturas temáticas de Cáceres y accesorios del autobús.
        /// </summary>
        public static CosmeticCatalog CreateDefault()
        {
            return new CosmeticCatalog(new[]
            {
                new CosmeticItemDefinition(
                    id: "PAINT_CAMPUS_GREEN",
                    displayName: "Verde Campus Cáceres",
                    description: "Librea oficial base de la línea universitaria de Cáceres.",
                    category: CosmeticCategory.BusPaint,
                    price: 0.0,
                    unlockedByDefault: true,
                    primaryColor: CosmeticColorRgba.FromRgb255(34, 122, 74),
                    secondaryColor: CosmeticColorRgba.FromRgb255(238, 242, 236),
                    visualKey: "paint_campus_green"),
                new CosmeticItemDefinition(
                    id: "PAINT_CANOVAS_BLUE",
                    displayName: "Azul Eje Cánovas",
                    description: "Acabado azul cobalto con franja plateada urbana.",
                    category: CosmeticCategory.BusPaint,
                    price: 150.0,
                    unlockedByDefault: false,
                    primaryColor: CosmeticColorRgba.FromRgb255(28, 88, 168),
                    secondaryColor: CosmeticColorRgba.FromRgb255(218, 224, 232),
                    visualKey: "paint_canovas_blue"),
                new CosmeticItemDefinition(
                    id: "PAINT_HERITAGE_CRIMSON",
                    displayName: "Granate Casco Antiguo",
                    description: "Pintura burdeos inspirada en el conjunto monumental de Cáceres.",
                    category: CosmeticCategory.BusPaint,
                    price: 250.0,
                    unlockedByDefault: false,
                    primaryColor: CosmeticColorRgba.FromRgb255(132, 34, 48),
                    secondaryColor: CosmeticColorRgba.FromRgb255(242, 224, 190),
                    visualKey: "paint_heritage_crimson"),
                new CosmeticItemDefinition(
                    id: "PAINT_SPECIAL_GOLD",
                    displayName: "Dorado Edición Campus",
                    description: "Edición especial dorada con detalles en grafito.",
                    category: CosmeticCategory.BusPaint,
                    price: 500.0,
                    unlockedByDefault: false,
                    primaryColor: CosmeticColorRgba.FromRgb255(214, 162, 42),
                    secondaryColor: CosmeticColorRgba.FromRgb255(44, 48, 56),
                    visualKey: "paint_special_gold"),
                new CosmeticItemDefinition(
                    id: "ACC_NONE",
                    displayName: "Sin Accesorio",
                    description: "Configuración exterior estándar sin accesorios adicionales.",
                    category: CosmeticCategory.BusAccessory,
                    price: 0.0,
                    unlockedByDefault: true,
                    primaryColor: CosmeticColorRgba.White,
                    secondaryColor: CosmeticColorRgba.White,
                    visualKey: "acc_none"),
                new CosmeticItemDefinition(
                    id: "ACC_LED_SIGN",
                    displayName: "Luminoso LED Campus",
                    description: "Cartel luminoso frontal de alta visibilidad para la Línea Campus.",
                    category: CosmeticCategory.BusAccessory,
                    price: 180.0,
                    unlockedByDefault: false,
                    primaryColor: CosmeticColorRgba.FromRgb255(255, 196, 48),
                    secondaryColor: CosmeticColorRgba.FromRgb255(30, 34, 40),
                    visualKey: "acc_led_sign"),
                new CosmeticItemDefinition(
                    id: "ACC_CHROME_TRIM",
                    displayName: "Embellecedores Cromados",
                    description: "Detalles y espejos cromados de acabado premium.",
                    category: CosmeticCategory.BusAccessory,
                    price: 220.0,
                    unlockedByDefault: false,
                    primaryColor: CosmeticColorRgba.FromRgb255(210, 218, 226),
                    secondaryColor: CosmeticColorRgba.FromRgb255(160, 170, 180),
                    visualKey: "acc_chrome_trim"),
                new CosmeticItemDefinition(
                    id: "ACC_BIKE_RACK",
                    displayName: "Portabicicletas Urbano",
                    description: "Soporte delantero adaptado para movilidad sostenible universitaria.",
                    category: CosmeticCategory.BusAccessory,
                    price: 300.0,
                    unlockedByDefault: false,
                    primaryColor: CosmeticColorRgba.FromRgb255(68, 74, 82),
                    secondaryColor: CosmeticColorRgba.FromRgb255(228, 122, 34),
                    visualKey: "acc_bike_rack"),
            });
        }
    }
}
