using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Route
{
    /// <summary>
    /// Definición inmutable de una línea con sus paradas ordenadas.
    /// </summary>
    public sealed class RouteDefinition
    {
        private readonly StopDefinition[] _stops;

        /// <summary>Identificador de la línea.</summary>
        public string LineId { get; }

        /// <summary>Nombre visible de la línea.</summary>
        public string LineName { get; }

        /// <summary>Paradas de la línea en orden ascendente.</summary>
        public IReadOnlyList<StopDefinition> Stops => _stops;

        /// <summary>Número de paradas de la línea.</summary>
        public int StopCount => _stops.Length;

        /// <summary>
        /// Crea la línea validando identificadores, número mínimo de paradas y orden consecutivo.
        /// </summary>
        public RouteDefinition(string lineId, string lineName, IEnumerable<StopDefinition> stops)
        {
            if (string.IsNullOrWhiteSpace(lineId))
            {
                throw new ArgumentException("El identificador de la línea no puede estar vacío.", nameof(lineId));
            }

            if (string.IsNullOrWhiteSpace(lineName))
            {
                throw new ArgumentException("El nombre de la línea no puede estar vacío.", nameof(lineName));
            }

            if (stops is null)
            {
                throw new ArgumentNullException(nameof(stops));
            }

            StopDefinition[] copy = new List<StopDefinition>(stops).ToArray();

            if (copy.Length < 2)
            {
                throw new ArgumentException("La línea debe tener al menos dos paradas.", nameof(stops));
            }

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < copy.Length; i++)
            {
                if (copy[i].Order != i)
                {
                    throw new ArgumentException("El orden de las paradas debe ser consecutivo desde cero.", nameof(stops));
                }

                if (!seenIds.Add(copy[i].Id))
                {
                    throw new ArgumentException("Los identificadores de parada deben ser únicos.", nameof(stops));
                }
            }

            LineId = lineId;
            LineName = lineName;
            _stops = copy;
        }

        /// <summary>
        /// Devuelve la parada en el índice indicado.
        /// </summary>
        public StopDefinition GetStop(int index)
        {
            if (index < 0 || index >= _stops.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Índice de parada fuera de rango.");
            }

            return _stops[index];
        }

        /// <summary>
        /// Intenta obtener una parada por identificador.
        /// </summary>
        public bool TryGetStop(string id, out StopDefinition stop)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                stop = default;
                return false;
            }

            stop = _stops[index];
            return true;
        }

        /// <summary>
        /// Devuelve el índice de una parada por identificador, o -1 si no existe.
        /// </summary>
        public int IndexOf(string id)
        {
            if (id is null)
            {
                return -1;
            }

            for (int i = 0; i < _stops.Length; i++)
            {
                if (string.Equals(_stops[i].Id, id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Crea la Línea Campus con sus seis paradas en orden.
        /// </summary>
        public static RouteDefinition CreateLineaCampus()
        {
            var stops = new[]
            {
                new StopDefinition("LC-01", "Cánovas", 0),
                new StopDefinition("LC-02", "Hacienda", 1),
                new StopDefinition("LC-03", "Plaza de América", 2),
                new StopDefinition("LC-04", "Campus Universitario", 3),
                new StopDefinition("LC-05", "Ronda del Carmen", 4),
                new StopDefinition("LC-06", "San Blas", 5),
            };

            return new RouteDefinition("LC", "Línea Campus", stops);
        }
    }
}
