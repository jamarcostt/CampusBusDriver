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
        public static PassengerSpawnPlan Create(RouteDefinition route, PassengerTuning tuning, int seed)
        {
            if (route is null)
            {
                throw new ArgumentNullException(nameof(route));
            }

            var rng = new Random(seed);
            var passengers = new List<PassengerDestination>();

            for (int i = 0; i < route.StopCount; i++)
            {
                int count = rng.Next(tuning.MinPassengersPerStop, tuning.MaxPassengersPerStop + 1);

                for (int passenger = 0; passenger < count; passenger++)
                {
                    int destination = rng.Next(0, route.StopCount - 1);
                    if (destination >= i)
                    {
                        destination++;
                    }

                    passengers.Add(new PassengerDestination(i, destination));
                }
            }

            int objective = CalculateObjective(passengers.Count, tuning.ObjectiveRatio);
            return new PassengerSpawnPlan(seed, objective, passengers, route.StopCount);
        }
    }
}
