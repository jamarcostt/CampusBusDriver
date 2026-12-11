using System.Collections.Generic;

namespace CampusBusDriver.Core.Achievements
{
    /// <summary>
    /// Catálogo oficial de logros comunes y raros del perfil de jugador.
    /// </summary>
    public static class AchievementCatalog
    {
        public const string Passengers200Id = "PASSENGERS_200";
        public const string Passengers500Id = "PASSENGERS_500";
        public const string Passengers700Id = "PASSENGERS_700";
        public const string NoCrashFullLineId = "NO_CRASH_FULL_LINE";
        public const string NoRunOverFullLineId = "NO_RUN_OVER_FULL_LINE";
        public const string GoodStops100Id = "GOOD_STOPS_100";
        public const string ThreeStarsShiftId = "THREE_STARS_SHIFT";
        public const string TotalStars20Id = "TOTAL_STARS_20";
        public const string Passengers1000Id = "PASSENGERS_1000";
        public const string ZeroStressFullLineId = "ZERO_STRESS_FULL_LINE";
        public const string TotalStars60Id = "TOTAL_STARS_60";

        private static readonly AchievementDefinition[] OrderedAll =
        {
            new AchievementDefinition(
                Passengers200Id,
                "Transporta a 200 pasajeros",
                "Lleva a 200 pasajeros hasta su destino entre todas tus jornadas.",
                AchievementRarity.Common,
                requiredPassengers: 200),
            new AchievementDefinition(
                Passengers500Id,
                "Transporta a 500 pasajeros",
                "Lleva a 500 pasajeros hasta su destino entre todas tus jornadas.",
                AchievementRarity.Common,
                requiredPassengers: 500),
            new AchievementDefinition(
                Passengers700Id,
                "Transporta a 700 pasajeros",
                "Lleva a 700 pasajeros hasta su destino entre todas tus jornadas.",
                AchievementRarity.Common,
                requiredPassengers: 700),
            new AchievementDefinition(
                NoCrashFullLineId,
                "Realiza una jornada entera sin chocarte",
                "Completa una jornada sin sufrir ninguna colisión.",
                AchievementRarity.Common),
            new AchievementDefinition(
                NoRunOverFullLineId,
                "Realiza una jornada entera sin atropellos",
                "Completa una jornada sin atropellar a ningún peatón.",
                AchievementRarity.Common),
            new AchievementDefinition(
                GoodStops100Id,
                "Realiza 100 paradas exitosas",
                "Completa 100 paradas correctas entre todas tus jornadas.",
                AchievementRarity.Common,
                requiredGoodStops: 100),
            new AchievementDefinition(
                ThreeStarsShiftId,
                "Alcanza las 3 estrellas en una jornada",
                "Completa una jornada logrando las 3 estrellas.",
                AchievementRarity.Common),
            new AchievementDefinition(
                TotalStars20Id,
                "Obtén 20 estrellas totales",
                "Consigue 20 estrellas acumuladas entre tus jornadas.",
                AchievementRarity.Common,
                requiredTotalStars: 20),
            new AchievementDefinition(
                Passengers1000Id,
                "Transporta a 1000 pasajeros",
                "Lleva a 1000 pasajeros hasta su destino entre todas tus jornadas.",
                AchievementRarity.Rare,
                requiredPassengers: 1000),
            new AchievementDefinition(
                ZeroStressFullLineId,
                "Realiza una línea completa sin subir el estrés",
                "Completa el recorrido completo de la línea manteniendo el estrés intacto.",
                AchievementRarity.Rare),
            new AchievementDefinition(
                TotalStars60Id,
                "Obtén 60 estrellas totales",
                "Consigue 60 estrellas acumuladas entre tus jornadas.",
                AchievementRarity.Rare,
                requiredTotalStars: 60)
        };

        public static IReadOnlyList<AchievementDefinition> All => OrderedAll;
    }
}
