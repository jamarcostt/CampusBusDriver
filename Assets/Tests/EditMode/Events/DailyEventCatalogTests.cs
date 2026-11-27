using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Events;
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
    }
}
