using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Events
{
    /// <summary>
    /// Verifica las definiciones de eventos diarios y la selección determinista del catálogo (JUG-09, JUG-10, REP-08).
    /// </summary>
    [TestFixture]
    public sealed class DailyEventCatalogTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void NoneDefinition_HasNeutralValuesAndNoGameplayModifiers()
        {
            DailyEventDefinition none = DailyEventDefinition.None;

            Assert.That(none.Id, Is.EqualTo("NONE"));
            Assert.That(none.Title, Is.Not.Empty);
            Assert.That(none.Description, Is.Not.Null);
            Assert.That(none.ReputationDelta, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(none.PassengerDemandMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(none.SpeedLimitOffsetKmh, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(none.PedestrianActivityMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(none.TrafficDensityMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(none.HasGameplayModifiers, Is.False);
        }

        [Test]
        public void Definition_SetsPropertiesAndHasGameplayModifiers()
        {
            var reputationOnly = new DailyEventDefinition(
                id: "PR_CAMPAIGN",
                title: "Campaña de Imagen",
                description: "Mejora la reputación sin alterar parámetros de conducción.",
                reputationDelta: 1.5);

            Assert.That(reputationOnly.Id, Is.EqualTo("PR_CAMPAIGN"));
            Assert.That(reputationOnly.Title, Is.EqualTo("Campaña de Imagen"));
            Assert.That(reputationOnly.ReputationDelta, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(reputationOnly.HasGameplayModifiers, Is.False);

            var demandModified = new DailyEventDefinition("DEMAND", "Demanda", "", passengerDemandMultiplier: 1.2);
            var speedModified = new DailyEventDefinition("SPEED", "Velocidad", "", speedLimitOffsetKmh: -10.0);
            var pedestrianModified = new DailyEventDefinition("PED", "Peatones", "", pedestrianActivityMultiplier: 1.3);

            Assert.That(demandModified.HasGameplayModifiers, Is.True);
            Assert.That(speedModified.HasGameplayModifiers, Is.True);
            Assert.That(pedestrianModified.HasGameplayModifiers, Is.True);
        }

        [Test]
        public void Definition_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentException>(() => new DailyEventDefinition("", "Título", "Desc"));
            Assert.Throws<ArgumentException>(() => new DailyEventDefinition("   ", "Título", "Desc"));
            Assert.Throws<ArgumentException>(() => new DailyEventDefinition(null, "Título", "Desc"));

            Assert.Throws<ArgumentException>(() => new DailyEventDefinition("ID", "", "Desc"));
            Assert.Throws<ArgumentException>(() => new DailyEventDefinition("ID", "   ", "Desc"));
            Assert.Throws<ArgumentException>(() => new DailyEventDefinition("ID", null, "Desc"));

            Assert.Throws<ArgumentNullException>(() => new DailyEventDefinition("ID", "Título", null));

            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", reputationDelta: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", reputationDelta: double.PositiveInfinity));

            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", passengerDemandMultiplier: 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", passengerDemandMultiplier: -0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", passengerDemandMultiplier: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", passengerDemandMultiplier: double.PositiveInfinity));

            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", speedLimitOffsetKmh: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", speedLimitOffsetKmh: double.NegativeInfinity));

            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", pedestrianActivityMultiplier: 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", pedestrianActivityMultiplier: -1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", pedestrianActivityMultiplier: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", pedestrianActivityMultiplier: double.PositiveInfinity));

            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", trafficDensityMultiplier: 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", trafficDensityMultiplier: -0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", trafficDensityMultiplier: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyEventDefinition("ID", "Título", "Desc", trafficDensityMultiplier: double.PositiveInfinity));
        }

        [Test]
        public void CreateDefault_ContainsExpectedCaceresEvents()
        {
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            Assert.That(catalog.Events.Count, Is.EqualTo(5));
            Assert.That(catalog.GetById("FREE_TRANSIT").ReputationDelta, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(catalog.GetById("FREE_TRANSIT").PassengerDemandMultiplier, Is.EqualTo(1.35).Within(Tolerance));
            Assert.That(catalog.GetById("CAMPUS_EXAMS").PassengerDemandMultiplier, Is.EqualTo(1.45).Within(Tolerance));
            Assert.That(catalog.GetById("ROAD_WORKS").SpeedLimitOffsetKmh, Is.EqualTo(-10.0).Within(Tolerance));
            Assert.That(catalog.GetById("UNIVERSITY_FESTIVAL").PedestrianActivityMultiplier, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(catalog.GetById("RAINY_DAY").SpeedLimitOffsetKmh, Is.EqualTo(-15.0).Within(Tolerance));
            Assert.That(catalog.GetById("RAINY_DAY").PedestrianActivityMultiplier, Is.EqualTo(0.85).Within(Tolerance));
            Assert.That(catalog.GetById("RAINY_DAY").TrafficDensityMultiplier, Is.EqualTo(1.30).Within(Tolerance));
            Assert.That(catalog.GetById("CAMPUS_EXAMS").TrafficDensityMultiplier, Is.EqualTo(1.25).Within(Tolerance));
            Assert.That(catalog.GetById("ROAD_WORKS").TrafficDensityMultiplier, Is.EqualTo(1.20).Within(Tolerance));
            Assert.That(catalog.GetById("UNIVERSITY_FESTIVAL").TrafficDensityMultiplier, Is.EqualTo(1.15).Within(Tolerance));
            Assert.That(catalog.GetById("FREE_TRANSIT").TrafficDensityMultiplier, Is.EqualTo(0.85).Within(Tolerance));
        }

        [Test]
        public void SelectForDay_SameSeed_IsDeterministic()
        {
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            for (int seed = -25; seed <= 25; seed++)
            {
                DailyEventDefinition first = catalog.SelectForDay(seed);
                DailyEventDefinition second = catalog.SelectForDay(seed);

                Assert.That(second, Is.SameAs(first));
            }
        }

        [Test]
        public void SelectForDay_EmptyCatalog_ReturnsNone()
        {
            var catalog = new DailyEventCatalog(Array.Empty<DailyEventDefinition>());

            Assert.That(catalog.SelectForDay(42), Is.SameAs(DailyEventDefinition.None));
        }

        [Test]
        public void SelectForDay_DistributesBetweenNoneAndSpecialEvents()
        {
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();
            const int sampleCount = 400;
            int noneCount = 0;
            int specialCount = 0;
            var seenSpecialIds = new HashSet<string>(StringComparer.Ordinal);

            for (int seed = 0; seed < sampleCount; seed++)
            {
                DailyEventDefinition selected = catalog.SelectForDay(seed);
                if (selected.Id == DailyEventDefinition.None.Id)
                {
                    noneCount++;
                }
                else
                {
                    specialCount++;
                    seenSpecialIds.Add(selected.Id);
                }
            }

            Assert.That(noneCount + specialCount, Is.EqualTo(sampleCount));
            Assert.That(noneCount, Is.InRange(140, 260));
            Assert.That(specialCount, Is.InRange(140, 260));
            Assert.That(seenSpecialIds.Count, Is.EqualTo(catalog.Events.Count));
        }

        [Test]
        public void GetById_And_TryGetById_ResolveEventsAndNone()
        {
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            Assert.That(catalog.GetById("NONE"), Is.SameAs(DailyEventDefinition.None));
            Assert.That(catalog.TryGetById("NONE", out DailyEventDefinition noneResult), Is.True);
            Assert.That(noneResult, Is.SameAs(DailyEventDefinition.None));

            Assert.That(catalog.TryGetById("CAMPUS_EXAMS", out DailyEventDefinition exams), Is.True);
            Assert.That(exams, Is.SameAs(catalog.GetById("CAMPUS_EXAMS")));

            Assert.That(catalog.TryGetById("UNKNOWN_EVENT", out DailyEventDefinition missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.That(catalog.TryGetById("   ", out DailyEventDefinition blank), Is.False);
            Assert.That(blank, Is.Null);
            Assert.That(catalog.TryGetById(null, out DailyEventDefinition nullResult), Is.False);
            Assert.That(nullResult, Is.Null);

            Assert.Throws<KeyNotFoundException>(() => catalog.GetById("UNKNOWN_EVENT"));
            Assert.Throws<ArgumentException>(() => catalog.GetById(""));
            Assert.Throws<ArgumentException>(() => catalog.GetById(null));
        }

        [Test]
        public void CatalogConstructor_NullOrDuplicateEntries_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new DailyEventCatalog(null));

            var valid = new DailyEventDefinition("EVT_1", "Evento 1", "Descripción");
            Assert.Throws<ArgumentException>(() => new DailyEventCatalog(new DailyEventDefinition[] { valid, null }));

            var duplicate = new DailyEventDefinition("EVT_1", "Evento 1 bis", "Otra descripción");
            Assert.Throws<ArgumentException>(() => new DailyEventCatalog(new[] { valid, duplicate }));
        }

        [Test]
        public void DailyEventStampMapper_MapsAllDefaultCatalogEventsAndNoneCorrectly()
        {
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            DailyEventStamp freeTransit = DailyEventStampMapper.Map(catalog.GetById("FREE_TRANSIT"));
            Assert.That(freeTransit.ShortLabel, Is.EqualTo("GRATIS"));
            Assert.That(freeTransit.IconKey, Is.EqualTo("megaphone"));
            Assert.That(freeTransit.Nature, Is.EqualTo(DailyEventNature.Bonus));
            Assert.That(freeTransit.HasEvent, Is.True);
            Assert.That(DailyEventStampMapper.ClassifyNature(catalog.GetById("FREE_TRANSIT")), Is.EqualTo(DailyEventNature.Bonus));

            DailyEventStamp campusExams = DailyEventStampMapper.Map(catalog.GetById("CAMPUS_EXAMS"));
            Assert.That(campusExams.ShortLabel, Is.EqualTo("EXÁMENES"));
            Assert.That(campusExams.IconKey, Is.EqualTo("graduation-cap"));
            Assert.That(campusExams.Nature, Is.EqualTo(DailyEventNature.Neutral));
            Assert.That(campusExams.HasEvent, Is.True);
            Assert.That(DailyEventStampMapper.ClassifyNature(catalog.GetById("CAMPUS_EXAMS")), Is.EqualTo(DailyEventNature.Neutral));

            DailyEventStamp roadWorks = DailyEventStampMapper.Map(catalog.GetById("ROAD_WORKS"));
            Assert.That(roadWorks.ShortLabel, Is.EqualTo("OBRAS"));
            Assert.That(roadWorks.IconKey, Is.EqualTo("traffic-cone"));
            Assert.That(roadWorks.Nature, Is.EqualTo(DailyEventNature.Adverse));
            Assert.That(roadWorks.HasEvent, Is.True);
            Assert.That(DailyEventStampMapper.ClassifyNature(catalog.GetById("ROAD_WORKS")), Is.EqualTo(DailyEventNature.Adverse));

            DailyEventStamp festival = DailyEventStampMapper.Map(catalog.GetById("UNIVERSITY_FESTIVAL"));
            Assert.That(festival.ShortLabel, Is.EqualTo("FIESTA"));
            Assert.That(festival.IconKey, Is.EqualTo("confetti"));
            Assert.That(festival.Nature, Is.EqualTo(DailyEventNature.Bonus));
            Assert.That(festival.HasEvent, Is.True);
            Assert.That(DailyEventStampMapper.ClassifyNature(catalog.GetById("UNIVERSITY_FESTIVAL")), Is.EqualTo(DailyEventNature.Bonus));

            DailyEventStamp rainyDay = DailyEventStampMapper.Map(catalog.GetById("RAINY_DAY"));
            Assert.That(rainyDay.ShortLabel, Is.EqualTo("LLUVIA"));
            Assert.That(rainyDay.IconKey, Is.EqualTo("cloud-rain"));
            Assert.That(rainyDay.Nature, Is.EqualTo(DailyEventNature.Adverse));
            Assert.That(rainyDay.HasEvent, Is.True);
            Assert.That(DailyEventStampMapper.ClassifyNature(catalog.GetById("RAINY_DAY")), Is.EqualTo(DailyEventNature.Adverse));

            DailyEventStamp noneStamp = DailyEventStampMapper.Map(DailyEventDefinition.None);
            Assert.That(noneStamp, Is.EqualTo(DailyEventStamp.None));
            Assert.That(noneStamp.ShortLabel, Is.Empty);
            Assert.That(noneStamp.IconKey, Is.Empty);
            Assert.That(noneStamp.Nature, Is.EqualTo(DailyEventNature.None));
            Assert.That(noneStamp.HasEvent, Is.False);
            Assert.That(DailyEventStampMapper.ClassifyNature(DailyEventDefinition.None), Is.EqualTo(DailyEventNature.None));

            Assert.That(DailyEventStampMapper.Map(null), Is.EqualTo(DailyEventStamp.None));
            Assert.That(DailyEventStampMapper.ClassifyNature(null), Is.EqualTo(DailyEventNature.None));
        }

        [Test]
        public void DailyEventStampMapper_ClassifyNature_HandlesCustomDefinitions()
        {
            var customAdverseSpeed = new DailyEventDefinition("CUSTOM_SLOW", "Retención", "Desc", speedLimitOffsetKmh: -5.0);
            var customAdverseRep = new DailyEventDefinition("CUSTOM_REP_DOWN", "Huelga", "Desc", reputationDelta: -1.0);
            var customBonus = new DailyEventDefinition("CUSTOM_BONUS", "Jornada Puertas Abiertas", "Desc", reputationDelta: 1.0);
            var customNeutral = new DailyEventDefinition("CUSTOM_NEUTRAL", "Simulacro", "Desc", passengerDemandMultiplier: 1.2);

            Assert.That(DailyEventStampMapper.ClassifyNature(customAdverseSpeed), Is.EqualTo(DailyEventNature.Adverse));
            Assert.That(DailyEventStampMapper.ClassifyNature(customAdverseRep), Is.EqualTo(DailyEventNature.Adverse));
            Assert.That(DailyEventStampMapper.ClassifyNature(customBonus), Is.EqualTo(DailyEventNature.Bonus));
            Assert.That(DailyEventStampMapper.ClassifyNature(customNeutral), Is.EqualTo(DailyEventNature.Neutral));

            DailyEventStamp customStamp = DailyEventStampMapper.Map(customBonus);
            Assert.That(customStamp.ShortLabel, Is.EqualTo("JORNADA PUERTAS ABIERTAS"));
            Assert.That(customStamp.Nature, Is.EqualTo(DailyEventNature.Bonus));
            Assert.That(customStamp.HasEvent, Is.True);
        }

        [Test]
        public void NextShiftPreview_FromCareer_ResolvesScheduleRouteAndEventStamps()
        {
            Assert.Throws<ArgumentNullException>(() => NextShiftPreview.FromCareer(null));

            CareerState career = CareerState.CreateNew("profile_test", "Lucía Cáceres");
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            NextShiftPreview preview = NextShiftPreview.FromCareer(career, catalog, route);
            NextShiftPreview careerPreview = career.PreviewNextShift(catalog, route);

            Assert.That(careerPreview.ShiftNumber, Is.EqualTo(preview.ShiftNumber));
            Assert.That(preview.ShiftNumber, Is.EqualTo(1));
            Assert.That(preview.TotalShifts, Is.EqualTo(260));
            Assert.That(preview.WeekIndex, Is.EqualTo(1));
            Assert.That(preview.DayOfWeekIndex, Is.EqualTo(1));
            Assert.That(preview.DayName, Is.EqualTo("Lunes"));
            Assert.That(preview.MonthIndex, Is.EqualTo(1));
            Assert.That(preview.MonthName, Is.EqualTo("Enero"));
            Assert.That(preview.PeriodLabel, Is.EqualTo("Enero · Año 1"));
            Assert.That(preview.IsSeasonCompleted, Is.False);
            Assert.That(preview.ShiftHoursLabel, Is.EqualTo("09:00 - 12:00"));
            Assert.That(preview.RouteName, Is.EqualTo(route.LineName));
            Assert.That(preview.StopCount, Is.EqualTo(route.StopCount));

            DailyEventDefinition expectedEvent = career.PreviewCurrentDailyEvent(catalog);
            DailyEventStamp expectedStamp = DailyEventStampMapper.Map(expectedEvent);
            Assert.That(preview.DailyEvent.Id, Is.EqualTo(expectedEvent.Id));
            Assert.That(preview.EventStamp, Is.EqualTo(expectedStamp));

            // Verificar coherencia con WeekDayPreview.EventStamp y AnnualDayCell.EventStamp
            IReadOnlyList<WeekDayPreview> week = SeasonSchedulePreview.BuildCurrentWeek(career.Calendar, career.BaseSeed, catalog);
            Assert.That(week[0].EventStamp, Is.EqualTo(expectedStamp));

            AnnualMonthView january = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, 1, catalog);
            Assert.That(january.Cells[0].EventStamp, Is.EqualTo(expectedStamp));
            Assert.That(january.Cells[5].IsWorkday, Is.False);
            Assert.That(january.Cells[5].EventStamp, Is.EqualTo(DailyEventStamp.None));

            // Al completar la temporada, el preview marca fin de temporada sin evento especial
            var completedCalendar = new CalendarPosition(career.Calendar.Config.TotalShifts, career.Calendar.Config);
            var completedCareer = new CareerState(
                "profile_done",
                "Lucía Cáceres",
                career.BaseSeed,
                completedCalendar,
                career.CurrentReputation,
                career.Economy,
                career.Stats);

            NextShiftPreview completedPreview = NextShiftPreview.FromCareer(completedCareer, catalog, route);
            Assert.That(completedPreview.IsSeasonCompleted, Is.True);
            Assert.That(completedPreview.DailyEvent, Is.SameAs(DailyEventDefinition.None));
            Assert.That(completedPreview.EventStamp, Is.EqualTo(DailyEventStamp.None));
        }

        [Test]
        public void PlayerUpgradeState_InstalledUpgradeCount_TracksTotalOutOfThirty()
        {
            var upgrades = new PlayerUpgradeState(GameplayTuning.Default);

            Assert.That(upgrades.InstalledUpgradeCount, Is.EqualTo(0));
            Assert.That(upgrades.MaxUpgradeLevels, Is.EqualTo(30));
            Assert.That($"{upgrades.InstalledUpgradeCount}/{upgrades.MaxUpgradeLevels}", Is.EqualTo("0/30"));

            upgrades.SetLevel(UpgradeCategory.Handling, 2);
            upgrades.SetLevel(UpgradeCategory.Speed, 1);
            upgrades.SetLevel(UpgradeCategory.Doors, 3);
            upgrades.SetLevel(UpgradeCategory.Comfort, 1);

            Assert.That(upgrades.InstalledUpgradeCount, Is.EqualTo(7));
            Assert.That(upgrades.MaxUpgradeLevels, Is.EqualTo(30));
            Assert.That($"{upgrades.InstalledUpgradeCount}/{upgrades.MaxUpgradeLevels}", Is.EqualTo("7/30"));

            upgrades.SetLevel(UpgradeCategory.Handling, 5);
            upgrades.SetLevel(UpgradeCategory.Speed, 5);
            upgrades.SetLevel(UpgradeCategory.Acceleration, 5);
            upgrades.SetLevel(UpgradeCategory.Doors, 5);
            upgrades.SetLevel(UpgradeCategory.Comfort, 5);
            upgrades.SetLevel(UpgradeCategory.Horn, 5);

            Assert.That(upgrades.InstalledUpgradeCount, Is.EqualTo(30));
            Assert.That($"{upgrades.InstalledUpgradeCount}/{upgrades.MaxUpgradeLevels}", Is.EqualTo("30/30"));
        }
    }
}
