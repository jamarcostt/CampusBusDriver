using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Generador determinista de pasajeros para una línea (JUG-11/JUG-12).
    /// </summary>
    public static class PassengerSpawnPlanner
    {
        /// <summary>
        /// Calcula el objetivo como el techo del total generado por el ratio (JUG-12).
        /// </summary>
        public static int CalculateObjective(int totalGenerated, double objectiveRatio)
        {
            if (totalGenerated < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalGenerated), "El total generado no puede ser negativo.");
            }

            if (double.IsNaN(objectiveRatio) ||
                double.IsInfinity(objectiveRatio) ||
                objectiveRatio <= 0.0 ||
                objectiveRatio > 1.0)
            {
                throw new ArgumentException("El ratio objetivo debe ser finito y estar en (0, 1].", nameof(objectiveRatio));
            }

            return (int)Math.Ceiling(totalGenerated * objectiveRatio);
        }

        /// <summary>
        /// Crea un plan determinista para el mismo <paramref name="seed"/>, ruta y configuración.
        /// </summary>
        public static PassengerSpawnPlan Create(RouteDefinition route, PassengerTuning tuning, int seed) =>
            Create(route, tuning, seed, 1.0);

        /// <summary>
        /// Crea un plan determinista escalando la demanda por parada mediante <paramref name="demandMultiplier"/> (JUG-10).
        /// </summary>
        public static PassengerSpawnPlan Create(
            RouteDefinition route,
            PassengerTuning tuning,
            int seed,
            double demandMultiplier) =>
            Create(route, tuning, seed, demandMultiplier, outboundEndStopIndex: null);

        /// <summary>
        /// Crea un plan determinista escalando la demanda y respetando el punto de giro Ida/Vuelta.
        /// </summary>
        public static PassengerSpawnPlan Create(
            RouteDefinition route,
            PassengerTuning tuning,
            int seed,
            double demandMultiplier,
            int? outboundEndStopIndex)
        {
            if (route is null)
            {
                throw new ArgumentNullException(nameof(route));
            }

            if (double.IsNaN(demandMultiplier) ||
                double.IsInfinity(demandMultiplier) ||
                demandMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(demandMultiplier),
                    "El multiplicador de demanda debe ser finito y mayor que cero.");
            }

            int outboundEndIndex = outboundEndStopIndex ?? (route.StopCount == 22 ? 12 : route.StopCount / 2);
            var rng = new Random(seed);
            var passengers = new List<PassengerDestination>();

            for (int i = 0; i < route.StopCount; i++)
            {
                int baseCount = rng.Next(tuning.MinPassengersPerStop, tuning.MaxPassengersPerStop + 1);
                int count = Math.Max(0, (int)Math.Round(baseCount * demandMultiplier));
                int baseToKeep = Math.Min(count, baseCount);

                // Se consumen siempre baseCount destinos de rng para no desplazar la lectura de paradas posteriores.
                for (int passenger = 0; passenger < baseCount; passenger++)
                {
                    int destination = NextDestination(rng, i, route.StopCount, outboundEndIndex);
                    if (passenger < baseToKeep)
                    {
                        passengers.Add(new PassengerDestination(i, destination));
                    }
                }

                if (count > baseCount)
                {
                    var extraRng = new Random(unchecked((seed * 397) ^ ((i + 1) * 7919)));
                    for (int passenger = baseCount; passenger < count; passenger++)
                    {
                        int destination = NextDestination(extraRng, i, route.StopCount, outboundEndIndex);
                        passengers.Add(new PassengerDestination(i, destination));
                    }
                }
            }

            int objective = CalculateObjective(passengers.Count, tuning.ObjectiveRatio);
            return new PassengerSpawnPlan(seed, objective, passengers, route.StopCount);
        }

        private static int NextDestination(Random rng, int originStopIndex, int stopCount, int outboundEndIndex)
        {
            if (stopCount == 2)
            {
                return 1 - originStopIndex;
            }

            if (originStopIndex < outboundEndIndex)
            {
                return rng.Next(originStopIndex + 1, outboundEndIndex + 1);
            }

            if (originStopIndex < stopCount - 1)
            {
                int choiceCount = stopCount - originStopIndex;
                int pick = rng.Next(0, choiceCount);
                return pick == choiceCount - 1 ? 0 : originStopIndex + 1 + pick;
            }

            return 0;
        }
    }
}
