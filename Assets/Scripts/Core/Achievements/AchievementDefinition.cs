using System;

namespace CampusBusDriver.Core.Achievements
{
    /// <summary>
    /// Definición inmutable de un logro o trofeo global del perfil.
    /// </summary>
    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public AchievementRarity Rarity { get; }
        public int RequiredPassengers { get; }
        public int RequiredGoodStops { get; }
        public int RequiredTotalStars { get; }

        public AchievementDefinition(
            string id,
            string title,
            string description,
            AchievementRarity rarity,
            int requiredPassengers = 0,
            int requiredGoodStops = 0,
            int requiredTotalStars = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("El identificador del logro no puede estar vacío.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("El título del logro no puede estar vacío.", nameof(title));
            }

            Id = id;
            Title = title;
            Description = description ?? string.Empty;
            Rarity = rarity;
            RequiredPassengers = requiredPassengers < 0 ? 0 : requiredPassengers;
            RequiredGoodStops = requiredGoodStops < 0 ? 0 : requiredGoodStops;
            RequiredTotalStars = requiredTotalStars < 0 ? 0 : requiredTotalStars;
        }
    }
}
