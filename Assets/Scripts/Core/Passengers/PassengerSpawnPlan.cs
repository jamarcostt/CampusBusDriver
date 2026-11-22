using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Plan inmutable de pasajeros generados para una jornada.
    /// </summary>
    public sealed class PassengerSpawnPlan
    {
        private readonly PassengerDestination[] _passengers;
        private readonly int[] _waitingAtStop;
        private readonly int[] _destinedForStop;

        /// <summary>Semilla usada para generar el plan.</summary>
        public int Seed { get; }

        /// <summary>Objetivo de pasajeros transportados (JUG-12).</summary>
        public int Objective { get; }

        /// <summary>Total de pasajeros generados.</summary>
        public int TotalGenerated => _passengers.Length;

        /// <summary>Pasajeros generados en orden de generación.</summary>
        public IReadOnlyList<PassengerDestination> Passengers => _passengers;

        /// <summary>Número de pasajeros que esperan en cada parada.</summary>
        public IReadOnlyList<int> WaitingAtStop => _waitingAtStop;

        /// <summary>Número de pasajeros con destino a cada parada.</summary>
        public IReadOnlyList<int> DestinedForStop => _destinedForStop;

        /// <summary>
        /// Crea el plan validando el objetivo, el número de paradas y cada trayecto.
        /// </summary>
        public PassengerSpawnPlan(
            int seed,
            int objective,
            IReadOnlyList<PassengerDestination> passengers,
            int stopCount)
        {
            if (objective < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(objective), "El objetivo no puede ser negativo.");
            }

            if (stopCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(stopCount), "La línea debe tener al menos dos paradas.");
            }

            if (passengers is null)
            {
                throw new ArgumentNullException(nameof(passengers));
            }

            var copy = new PassengerDestination[passengers.Count];
            var waiting = new int[stopCount];
            var destined = new int[stopCount];

            for (int i = 0; i < copy.Length; i++)
            {
                PassengerDestination passenger = passengers[i];

                if (passenger.OriginStopIndex < 0 || passenger.OriginStopIndex >= stopCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(passengers), "El origen del pasajero está fuera de la línea.");
                }

                if (passenger.DestinationStopIndex < 0 || passenger.DestinationStopIndex >= stopCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(passengers), "El destino del pasajero está fuera de la línea.");
                }

                if (passenger.OriginStopIndex == passenger.DestinationStopIndex)
                {
                    throw new ArgumentException("El origen y el destino del pasajero deben ser distintos.", nameof(passengers));
                }

                copy[i] = passenger;
                waiting[passenger.OriginStopIndex]++;
                destined[passenger.DestinationStopIndex]++;
            }

            Seed = seed;
            Objective = objective;
            _passengers = copy;
            _waitingAtStop = waiting;
            _destinedForStop = destined;
        }

        /// <summary>Devuelve cuántos pasajeros esperan en la parada indicada.</summary>
        public int WaitingCountAt(int stopIndex)
        {
            ValidateStopIndex(stopIndex);
            return _waitingAtStop[stopIndex];
        }

        /// <summary>Devuelve cuántos pasajeros tienen como destino la parada indicada.</summary>
        public int DestinedCountFor(int stopIndex)
        {
            ValidateStopIndex(stopIndex);
            return _destinedForStop[stopIndex];
        }

        private void ValidateStopIndex(int stopIndex)
        {
            if (stopIndex < 0 || stopIndex >= _waitingAtStop.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(stopIndex), "Índice de parada fuera de rango.");
            }
        }
    }
}
