using System;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Fuente pseudoaleatoria determinista y desacoplada del motor para la simulación de tráfico.
    /// </summary>
    public interface ITrafficRandom
    {
        int NextInt(int minInclusive, int maxExclusive);
        float NextFloat();
        float Range(float minInclusive, float maxInclusive);
    }

    /// <summary>
    /// Implementación determinista de <see cref="ITrafficRandom"/> basada en <see cref="Random"/>.
    /// </summary>
    public sealed class SeededTrafficRandom : ITrafficRandom
    {
        private readonly Random _random;

        public SeededTrafficRandom()
        {
            _random = new Random();
        }

        public SeededTrafficRandom(int seed)
        {
            _random = new Random(seed);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                return minInclusive;
            }

            return _random.Next(minInclusive, maxExclusive);
        }

        public float NextFloat()
        {
            return (float)_random.NextDouble();
        }

        public float Range(float minInclusive, float maxInclusive)
        {
            if (maxInclusive <= minInclusive)
            {
                return minInclusive;
            }

            return minInclusive + (maxInclusive - minInclusive) * NextFloat();
        }
    }
}
