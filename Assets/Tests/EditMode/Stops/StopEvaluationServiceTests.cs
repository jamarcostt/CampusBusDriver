using System;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Stops
{
    /// <summary>
    /// Cobertura exhaustiva de la máquina de estados de parada (JUG-17..JUG-21).
    /// </summary>
    [TestFixture]
    public sealed class StopEvaluationServiceTests
    {
        private StopTuning _tuning;
        private StopEvaluationService _service;

        [SetUp]
        public void SetUp()
        {
            _tuning = StopTuning.Default;
            _service = new StopEvaluationService(_tuning);
        }

        #region Estado Inicial y Transiciones

        [Test]
        public void InitialState_NotTrackingAndNoStopIndex()
        {
            Assert.That(_service.IsTracking, Is.False);
            Assert.That(_service.CurrentStopIndex, Is.EqualTo(-1));
        }

        [Test]
        public void EnterStop_SetsTrackingAndStopIndex()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);

            Assert.That(_service.IsTracking, Is.True);
            Assert.That(_service.CurrentStopIndex, Is.EqualTo(0));
        }

        [Test]
        public void EnterStop_WithNegativeIndex_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _service.EnterStop(-1, waitingPassengers: false, passengersForStop: false));
        }

        [Test]
        public void EnterStop_WhenAlreadyTracking_ThrowsInvalidOperationException()
        {
            _service.EnterStop(0, waitingPassengers: false, passengersForStop: false);

            Assert.Throws<InvalidOperationException>(() =>
                _service.EnterStop(1, waitingPassengers: false, passengersForStop: false));
        }

        [Test]
        public void UpdateInsideZone_WhenNotTracking_ThrowsInvalidOperationException()
        {
            Assert.Throws<InvalidOperationException>(() =>
                _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: false, passengersAlighting: false));
        }

        [TestCase(-0.1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void UpdateInsideZone_WithInvalidSpeed_ThrowsArgumentOutOfRangeException(double invalidSpeed)
        {
            _service.EnterStop(0, waitingPassengers: false, passengersForStop: false);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _service.UpdateInsideZone(invalidSpeed, nearCurb: true, doorsOpen: false, passengersAlighting: false));
        }

        [Test]
        public void ExitStop_WhenNotTracking_ThrowsInvalidOperationException()
        {
            Assert.Throws<InvalidOperationException>(() => _service.ExitStop());
        }

        [Test]
        public void ExitStop_ResetsTrackingState()
        {
            _service.EnterStop(2, waitingPassengers: false, passengersForStop: false);
            StopVisitResult result = _service.ExitStop();

            Assert.That(_service.IsTracking, Is.False);
            Assert.That(_service.CurrentStopIndex, Is.EqualTo(-1));
            Assert.That(result.StopIndex, Is.EqualTo(2));
        }

        #endregion

        #region JUG-18: Parada Bien Hecha

        [Test]
        public void CleanStop_WithWaitingDemand_YieldsGoodVerdict()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);

            // Se detiene dentro de la zona y cerca de la acera con puertas abiertas
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: true, passengersAlighting: false);

            StopVerdicts doorVerdicts = _service.DoorsOpened(insideZone: true, nearCurb: true);
            Assert.That(doorVerdicts, Is.EqualTo(StopVerdicts.None));

            StopVerdicts departureVerdicts = _service.Departure(doorsOpen: false, passengersAlighting: false);
            Assert.That(departureVerdicts, Is.EqualTo(StopVerdicts.None));

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.StopIndex, Is.EqualTo(0));
            Assert.That(result.Verdicts, Is.EqualTo(StopVerdicts.Good));
            Assert.That(result.IsGood, Is.True);
            Assert.That(result.Has(StopVerdicts.Good), Is.True);
            Assert.That(result.Has(StopVerdicts.Mispositioned), Is.False);
            Assert.That(result.Has(StopVerdicts.Skipped), Is.False);
            Assert.That(result.Has(StopVerdicts.ImproperDeparture), Is.False);
        }

        [Test]
        public void CleanStop_WithAlightingDemand_YieldsGoodVerdict()
        {
            _service.EnterStop(1, waitingPassengers: false, passengersForStop: true);

            _service.UpdateInsideZone(speedKmh: 0.8, nearCurb: true, doorsOpen: true, passengersAlighting: true);
            _service.DoorsOpened(insideZone: true, nearCurb: true);
            _service.Departure(doorsOpen: false, passengersAlighting: false);

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.IsGood, Is.True);
            Assert.That(result.Verdicts, Is.EqualTo(StopVerdicts.Good));
        }

        [Test]
        public void StoppedInsideZone_WithoutDoorsOpened_YieldsNoVerdict()
        {
            // El autobús se detiene correctamente pero no abre puertas ni sirve la parada
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: false, passengersAlighting: false);
            _service.Departure(doorsOpen: false, passengersAlighting: false);

            StopVisitResult result = _service.ExitStop();

            // No es saltada porque sí se detuvo, pero no es buena porque no hubo apertura de puertas
            Assert.That(result.Verdicts, Is.EqualTo(StopVerdicts.None));
            Assert.That(result.IsGood, Is.False);
        }

        #endregion

        #region JUG-19: Parada Mal Posicionada

        [Test]
        public void DoorsOpened_OutsideZone_ReturnsMispositionedAndIncludesInVisitResult()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: true, passengersAlighting: false);

            StopVerdicts verdict = _service.DoorsOpened(insideZone: false, nearCurb: true);

            Assert.That(verdict, Is.EqualTo(StopVerdicts.Mispositioned));

            _service.Departure(doorsOpen: false, passengersAlighting: false);
            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Mispositioned), Is.True);
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void DoorsOpened_AwayFromCurb_ReturnsMispositionedAndIncludesInVisitResult()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: false, doorsOpen: true, passengersAlighting: false);

            StopVerdicts verdict = _service.DoorsOpened(insideZone: true, nearCurb: false);

            Assert.That(verdict, Is.EqualTo(StopVerdicts.Mispositioned));

            _service.Departure(doorsOpen: false, passengersAlighting: false);
            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Mispositioned), Is.True);
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void DoorsOpened_WhenNotTracking_ReturnsMispositionedWithoutThrowing()
        {
            StopVerdicts verdict = _service.DoorsOpened(insideZone: false, nearCurb: false);
            Assert.That(verdict, Is.EqualTo(StopVerdicts.Mispositioned));
        }

        #endregion

        #region JUG-20: Parada Saltada

        [Test]
        public void SkippedStop_WhenWaitingPassengersPresent_YieldsSkippedVerdict()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);

            // El autobús pasa de largo por encima del umbral de velocidad detenida
            _service.UpdateInsideZone(speedKmh: 25.0, nearCurb: true, doorsOpen: false, passengersAlighting: false);

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Skipped), Is.True);
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void SkippedStop_WhenAlightingPassengersPresent_YieldsSkippedVerdict()
        {
            _service.EnterStop(1, waitingPassengers: false, passengersForStop: true);

            _service.UpdateInsideZone(speedKmh: 15.0, nearCurb: false, doorsOpen: false, passengersAlighting: false);

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Skipped), Is.True);
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void SkippedStop_WhenNoDemand_DoesNotYieldSkippedVerdict()
        {
            // Sin pasajeros esperando ni para bajar: pasar de largo es válido (no es parada saltada)
            _service.EnterStop(2, waitingPassengers: false, passengersForStop: false);

            _service.UpdateInsideZone(speedKmh: 30.0, nearCurb: false, doorsOpen: false, passengersAlighting: false);

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Skipped), Is.False);
            Assert.That(result.Verdicts, Is.EqualTo(StopVerdicts.None));
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void SkippedStop_NeverYieldsGoodEvenIfConditionsMetLater()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: true);
            // No se detuvo
            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Skipped), Is.True);
            Assert.That(result.Has(StopVerdicts.Good), Is.False);
        }

        #endregion

        #region JUG-21: Arranque Indebido

        [Test]
        public void Departure_WithDoorsOpen_ReturnsImproperDepartureAndIncludesInVisitResult()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: true, passengersAlighting: false);
            _service.DoorsOpened(insideZone: true, nearCurb: true);

            StopVerdicts verdict = _service.Departure(doorsOpen: true, passengersAlighting: false);

            Assert.That(verdict, Is.EqualTo(StopVerdicts.ImproperDeparture));

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.ImproperDeparture), Is.True);
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void Departure_WithPassengersAlighting_ReturnsImproperDepartureAndIncludesInVisitResult()
        {
            _service.EnterStop(0, waitingPassengers: false, passengersForStop: true);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: true, passengersAlighting: true);
            _service.DoorsOpened(insideZone: true, nearCurb: true);

            StopVerdicts verdict = _service.Departure(doorsOpen: false, passengersAlighting: true);

            Assert.That(verdict, Is.EqualTo(StopVerdicts.ImproperDeparture));

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.ImproperDeparture), Is.True);
            Assert.That(result.IsGood, Is.False);
        }

        [Test]
        public void Departure_WhenNotTracking_ReturnsImproperDepartureWithoutThrowing()
        {
            StopVerdicts verdict = _service.Departure(doorsOpen: true, passengersAlighting: false);
            Assert.That(verdict, Is.EqualTo(StopVerdicts.ImproperDeparture));
        }

        #endregion

        #region Combinaciones y Secuencias

        [Test]
        public void StopVisit_WithMultipleFaults_AccumulatesAllVerdicts()
        {
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: false, doorsOpen: true, passengersAlighting: true);

            _service.DoorsOpened(insideZone: true, nearCurb: false); // Mispositioned
            _service.Departure(doorsOpen: true, passengersAlighting: true); // ImproperDeparture

            StopVisitResult result = _service.ExitStop();

            Assert.That(result.Has(StopVerdicts.Mispositioned), Is.True);
            Assert.That(result.Has(StopVerdicts.ImproperDeparture), Is.True);
            Assert.That(result.Has(StopVerdicts.Good), Is.False);
            Assert.That(result.Verdicts, Is.EqualTo(StopVerdicts.Mispositioned | StopVerdicts.ImproperDeparture));
        }

        [Test]
        public void SequentialStops_CanBeEvaluatedIndependently()
        {
            // Primera parada: saltada
            _service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            StopVisitResult first = _service.ExitStop();
            Assert.That(first.StopIndex, Is.EqualTo(0));
            Assert.That(first.Has(StopVerdicts.Skipped), Is.True);

            // Segunda parada: limpia
            _service.EnterStop(1, waitingPassengers: true, passengersForStop: false);
            _service.UpdateInsideZone(speedKmh: 0.0, nearCurb: true, doorsOpen: true, passengersAlighting: false);
            _service.DoorsOpened(insideZone: true, nearCurb: true);
            _service.Departure(doorsOpen: false, passengersAlighting: false);
            StopVisitResult second = _service.ExitStop();

            Assert.That(second.StopIndex, Is.EqualTo(1));
            Assert.That(second.IsGood, Is.True);
        }

        #endregion
    }
}
