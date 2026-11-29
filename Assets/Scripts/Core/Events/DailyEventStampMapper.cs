using System;

namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Mapeador puro y determinista de <see cref="DailyEventDefinition"/> a <see cref="DailyEventStamp"/> (INT-07, INT-08).
    /// </summary>
    public static class DailyEventStampMapper
    {
        /// <summary>
        /// Convierte una definición de evento diario en su sello compacto, clave de icono y naturaleza semántica.
        /// </summary>
        public static DailyEventStamp Map(DailyEventDefinition dailyEvent)
        {
            if (dailyEvent is null ||
                string.Equals(dailyEvent.Id, DailyEventDefinition.None.Id, StringComparison.Ordinal))
            {
                return DailyEventStamp.None;
            }

            switch (dailyEvent.Id)
            {
                case "FREE_TRANSIT":
                    return new DailyEventStamp("GRATIS", "megaphone", DailyEventNature.Bonus);
                case "CAMPUS_EXAMS":
                    return new DailyEventStamp("EXÁMENES", "graduation-cap", DailyEventNature.Neutral);
                case "ROAD_WORKS":
                    return new DailyEventStamp("OBRAS", "traffic-cone", DailyEventNature.Adverse);
                case "UNIVERSITY_FESTIVAL":
                    return new DailyEventStamp("FIESTA", "confetti", DailyEventNature.Bonus);
                case "RAINY_DAY":
                    return new DailyEventStamp("LLUVIA", "cloud-rain", DailyEventNature.Adverse);
                default:
                    return new DailyEventStamp(
                        dailyEvent.Title.Trim().ToUpperInvariant(),
                        string.Empty,
                        ClassifyNature(dailyEvent));
            }
        }

        /// <summary>
        /// Clasifica la naturaleza de un evento diario según su impacto en reputación y velocidad límite.
        /// </summary>
        public static DailyEventNature ClassifyNature(DailyEventDefinition dailyEvent)
        {
            if (dailyEvent is null ||
                string.Equals(dailyEvent.Id, DailyEventDefinition.None.Id, StringComparison.Ordinal))
            {
                return DailyEventNature.None;
            }

            switch (dailyEvent.Id)
            {
                case "FREE_TRANSIT":
                case "UNIVERSITY_FESTIVAL":
                    return DailyEventNature.Bonus;
                case "CAMPUS_EXAMS":
                    return DailyEventNature.Neutral;
                case "ROAD_WORKS":
                case "RAINY_DAY":
                    return DailyEventNature.Adverse;
                default:
                    if (dailyEvent.ReputationDelta < 0.0 || dailyEvent.SpeedLimitOffsetKmh < 0.0)
                    {
                        return DailyEventNature.Adverse;
                    }

                    if (dailyEvent.ReputationDelta > 0.0)
                    {
                        return DailyEventNature.Bonus;
                    }

                    return DailyEventNature.Neutral;
            }
        }
    }
}
