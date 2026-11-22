using System;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Stops;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Incidents
{
    /// <summary>
    /// Registro y agregación determinista de incidentes hacia IncidentTally (REP-06 / JUG-17..21).
    /// </summary>
    [TestFixture]
    public sealed class IncidentLogTests
    {
        private IncidentLog _log;

        [SetUp]
        public void SetUp()
        {
            _log = new IncidentLog();
        }

        #region Estado Inicial

        [Test]
        public void InitialState_IsEmpty()
        {
            Assert.That(_log.Count, Is.EqualTo(0));
            Assert.That(_log.Records, Is.Empty);
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(0));
            Assert.That(_log.Snapshot().TotalIncidents, Is.EqualTo(0));
        }

        #endregion

        #region Registro Individual por IncidentKind

        [Test]
        public void Record_MispositionedStop_UpdatesLogAndTally()
        {
            IncidentRecord record = _log.Record(IncidentKind.MispositionedStop, stopIndex: 1, detail: "Lejos de acera");

            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(record.Kind, Is.EqualTo(IncidentKind.MispositionedStop));
            Assert.That(record.StopIndex, Is.EqualTo(1));
            Assert.That(record.Detail, Is.EqualTo("Lejos de acera"));

            Assert.That(_log.Tally.MispositionedStops, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(1));
        }

        [Test]
        public void Record_ImproperDeparture_UpdatesLogAndTally()
        {
            IncidentRecord record = _log.Record(IncidentKind.ImproperDeparture, stopIndex: 2);

            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(record.Kind, Is.EqualTo(IncidentKind.ImproperDeparture));
            Assert.That(record.StopIndex, Is.EqualTo(2));
            Assert.That(record.Detail, Is.Null);

            Assert.That(_log.Tally.ImproperDepartures, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(1));
        }

        [Test]
        public void Record_SkippedStop_UpdatesLogAndTally()
        {
            IncidentRecord record = _log.Record(IncidentKind.SkippedStop, stopIndex: 3);

            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(record.Kind, Is.EqualTo(IncidentKind.SkippedStop));
            Assert.That(record.StopIndex, Is.EqualTo(3));

            Assert.That(_log.Tally.SkippedStops, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(1));
        }

        [Test]
        public void Record_Collision_UpdatesLogAndTally()
        {
            IncidentRecord record = _log.Record(IncidentKind.Collision, detail: "Golpe contra farola");

            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(record.Kind, Is.EqualTo(IncidentKind.Collision));
            Assert.That(record.StopIndex, Is.EqualTo(-1));

            Assert.That(_log.Tally.Collisions, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(1));
        }

        [Test]
        public void Record_PedestrianRunOver_UpdatesLogAndTally()
        {
            IncidentRecord record = _log.Record(IncidentKind.PedestrianRunOver, detail: "Paso de cebra");

            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(record.Kind, Is.EqualTo(IncidentKind.PedestrianRunOver));

            Assert.That(_log.Tally.PedestrianRunOvers, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(1));
        }

        [Test]
        public void Record_SpeedingEpisode_UpdatesLogAndTally()
        {
            IncidentRecord record = _log.Record(IncidentKind.SpeedingEpisode);

            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(record.Kind, Is.EqualTo(IncidentKind.SpeedingEpisode));

            Assert.That(_log.Tally.SpeedingEpisodes, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(1));
        }

        [Test]
        public void Record_UnknownKind_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _log.Record((IncidentKind)999));
        }

        #endregion

        #region Registro de Visitas a Parada (RecordStopVisit)

        [Test]
        public void RecordStopVisit_GoodStop_AddsNothing()
        {
            var result = new StopVisitResult(0, StopVerdicts.Good);

            int added = _log.RecordStopVisit(result);

            Assert.That(added, Is.EqualTo(0));
            Assert.That(_log.Count, Is.EqualTo(0));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(0));
        }

        [Test]
        public void RecordStopVisit_Mispositioned_AddsOneIncident()
        {
            var result = new StopVisitResult(1, StopVerdicts.Mispositioned);

            int added = _log.RecordStopVisit(result);

            Assert.That(added, Is.EqualTo(1));
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log.Records[0].Kind, Is.EqualTo(IncidentKind.MispositionedStop));
            Assert.That(_log.Records[0].StopIndex, Is.EqualTo(1));
            Assert.That(_log.Tally.MispositionedStops, Is.EqualTo(1));
        }

        [Test]
        public void RecordStopVisit_Skipped_AddsOneIncident()
        {
            var result = new StopVisitResult(2, StopVerdicts.Skipped);

            int added = _log.RecordStopVisit(result);

            Assert.That(added, Is.EqualTo(1));
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log.Records[0].Kind, Is.EqualTo(IncidentKind.SkippedStop));
            Assert.That(_log.Records[0].StopIndex, Is.EqualTo(2));
            Assert.That(_log.Tally.SkippedStops, Is.EqualTo(1));
        }

        [Test]
        public void RecordStopVisit_ImproperDeparture_AddsOneIncident()
        {
            var result = new StopVisitResult(3, StopVerdicts.ImproperDeparture);

            int added = _log.RecordStopVisit(result);

            Assert.That(added, Is.EqualTo(1));
            Assert.That(_log.Count, Is.EqualTo(1));
            Assert.That(_log.Records[0].Kind, Is.EqualTo(IncidentKind.ImproperDeparture));
            Assert.That(_log.Records[0].StopIndex, Is.EqualTo(3));
            Assert.That(_log.Tally.ImproperDepartures, Is.EqualTo(1));
        }

        [Test]
        public void RecordStopVisit_MultipleFaults_AddsAllInDeterministicOrder()
        {
            var verdicts = StopVerdicts.Mispositioned | StopVerdicts.Skipped | StopVerdicts.ImproperDeparture;
            var result = new StopVisitResult(4, verdicts);

            int added = _log.RecordStopVisit(result);

            Assert.That(added, Is.EqualTo(3));
            Assert.That(_log.Count, Is.EqualTo(3));

            // Orden determinista especificado: Mispositioned -> Skipped -> ImproperDeparture
            Assert.That(_log.Records[0].Kind, Is.EqualTo(IncidentKind.MispositionedStop));
            Assert.That(_log.Records[1].Kind, Is.EqualTo(IncidentKind.SkippedStop));
            Assert.That(_log.Records[2].Kind, Is.EqualTo(IncidentKind.ImproperDeparture));

            Assert.That(_log.Tally.MispositionedStops, Is.EqualTo(1));
            Assert.That(_log.Tally.SkippedStops, Is.EqualTo(1));
            Assert.That(_log.Tally.ImproperDepartures, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(3));
        }

        #endregion

        #region Acumulación, Limpieza e Inmutabilidad

        [Test]
        public void MultipleIncidents_AccumulateDeterministicallyIntoTally()
        {
            _log.Record(IncidentKind.Collision);
            _log.Record(IncidentKind.Collision);
            _log.Record(IncidentKind.SpeedingEpisode);
            _log.Record(IncidentKind.PedestrianRunOver);
            _log.Record(IncidentKind.MispositionedStop, stopIndex: 0);

            Assert.That(_log.Count, Is.EqualTo(5));
            Assert.That(_log.Tally.Collisions, Is.EqualTo(2));
            Assert.That(_log.Tally.SpeedingEpisodes, Is.EqualTo(1));
            Assert.That(_log.Tally.PedestrianRunOvers, Is.EqualTo(1));
            Assert.That(_log.Tally.MispositionedStops, Is.EqualTo(1));
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(5));

            IncidentTally snapshot = _log.Snapshot();
            Assert.That(snapshot, Is.EqualTo(_log.Tally));
        }

        [Test]
        public void Clear_ResetsRecordsAndTally()
        {
            _log.Record(IncidentKind.Collision);
            _log.Record(IncidentKind.SpeedingEpisode);

            _log.Clear();

            Assert.That(_log.Count, Is.EqualTo(0));
            Assert.That(_log.Records, Is.Empty);
            Assert.That(_log.Tally.TotalIncidents, Is.EqualTo(0));
            Assert.That(_log.Tally, Is.EqualTo(IncidentTally.Empty));
        }

        [Test]
        public void Records_ReturnsDefensiveCopy()
        {
            _log.Record(IncidentKind.Collision);
            var copy1 = _log.Records;

            _log.Record(IncidentKind.SpeedingEpisode);
            var copy2 = _log.Records;

            Assert.That(copy1.Count, Is.EqualTo(1));
            Assert.That(copy2.Count, Is.EqualTo(2));
        }

        #endregion
    }
}
