using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using NUnit.Framework;
using UnityEngine;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class BusRepositionAndStuckTests
    {
        private List<GameObject> _createdObjects;
        private GameObject _busGo;
        private Rigidbody _busRb;
        private BusController _busController;
        private BusInputReader _inputReader;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();

            _busGo = CreateGameObject("TestBus");
            _busGo.AddComponent<BoxCollider>();
            _busRb = _busGo.AddComponent<Rigidbody>();
            _busRb.useGravity = false;
            _inputReader = _busGo.AddComponent<BusInputReader>();
            _busController = _busGo.AddComponent<BusController>();
            _busController.InputReader = _inputReader;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private GameObject CreateGameObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private static void InvokeNonPublicMethod(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"No se encontró el método privado '{methodName}' en {target.GetType().Name}.");
            method.Invoke(target, null);
        }

        [Test]
        public void BusStuckDetector_DriveWheelsAirborne_LowSpeedWithoutPedal_BecomesStuckAfterThreshold()
        {
            var detector = new BusStuckDetector();

            StuckEvaluationResult beforeThreshold = detector.Evaluate(
                deltaTime: 1.1f,
                speedKmh: 5.0f,
                linearSpeedSqrMagnitude: 1.9f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 1f,
                groundedWheelCount: 2,
                driveWheelsGrounded: false);

            Assert.That(beforeThreshold.IsStuck, Is.False);
            Assert.That(beforeThreshold.Reason, Is.EqualTo(BusStuckReason.None));

            StuckEvaluationResult atThreshold = detector.Evaluate(
                deltaTime: 0.15f,
                speedKmh: 5.0f,
                linearSpeedSqrMagnitude: 1.9f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 1f,
                groundedWheelCount: 2,
                driveWheelsGrounded: false);

            Assert.That(atThreshold.IsStuck, Is.True);
            Assert.That(atThreshold.Reason, Is.EqualTo(BusStuckReason.DriveWheelsAirborne));
            Assert.That(detector.IsStuck, Is.True);
            Assert.That(detector.Reason, Is.EqualTo(BusStuckReason.DriveWheelsAirborne));
        }

        [Test]
        public void BusStuckDetector_DriveWheelsAirborne_HighSpeedJump_DoesNotTriggerStuck()
        {
            var detector = new BusStuckDetector();

            StuckEvaluationResult result = detector.Evaluate(
                deltaTime: 2.0f,
                speedKmh: 15.0f,
                linearSpeedSqrMagnitude: 17.36f,
                throttleInput: 0.8f,
                brakeInput: 0f,
                uprightDot: 1f,
                groundedWheelCount: 0,
                driveWheelsGrounded: false);

            Assert.That(result.IsStuck, Is.False);
            Assert.That(result.Reason, Is.EqualTo(BusStuckReason.None));
        }

        [Test]
        public void BusStuckDetector_ChassisBeached_LowSpeed_BecomesStuckAfterThreshold()
        {
            var detector = new BusStuckDetector();

            StuckEvaluationResult beforeThreshold = detector.Evaluate(
                deltaTime: 0.9f,
                speedKmh: 2.0f,
                linearSpeedSqrMagnitude: 0.3f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 1f,
                groundedWheelCount: 1,
                driveWheelsGrounded: true);

            Assert.That(beforeThreshold.IsStuck, Is.False);
            Assert.That(beforeThreshold.Reason, Is.EqualTo(BusStuckReason.None));

            StuckEvaluationResult atThreshold = detector.Evaluate(
                deltaTime: 0.15f,
                speedKmh: 2.0f,
                linearSpeedSqrMagnitude: 0.3f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 1f,
                groundedWheelCount: 1,
                driveWheelsGrounded: true);

            Assert.That(atThreshold.IsStuck, Is.True);
            Assert.That(atThreshold.Reason, Is.EqualTo(BusStuckReason.ChassisBeached));
        }

        [Test]
        public void BusStuckDetector_LeakyBucketIntermittentInputs_AccumulatesToThreshold()
        {
            var detector = new BusStuckDetector();

            detector.Evaluate(0.7f, 0.2f, 0.05f, throttleInput: 1f, brakeInput: 0f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);
            detector.Evaluate(0.2f, 0.0f, 0.00f, throttleInput: 0f, brakeInput: 0f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);
            detector.Evaluate(0.7f, 0.2f, 0.05f, throttleInput: 0f, brakeInput: 1f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);
            detector.Evaluate(0.2f, 0.0f, 0.00f, throttleInput: 0f, brakeInput: 0f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);

            StuckEvaluationResult beforeThreshold = detector.Evaluate(
                0.7f, 0.2f, 0.05f, throttleInput: 1f, brakeInput: 0f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);
            Assert.That(beforeThreshold.IsStuck, Is.False);

            detector.Evaluate(0.2f, 0.0f, 0.00f, throttleInput: 0f, brakeInput: 0f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);
            StuckEvaluationResult atThreshold = detector.Evaluate(
                0.4f, 0.2f, 0.05f, throttleInput: 0f, brakeInput: 1f, uprightDot: 1f, groundedWheelCount: 4, driveWheelsGrounded: true);

            Assert.That(atThreshold.IsStuck, Is.True);
            Assert.That(atThreshold.Reason, Is.EqualTo(BusStuckReason.ImmobilizedWithContact));
        }

        [Test]
        public void BusStuckDetector_ModerateTilt_BecomesStuckAfterThreshold()
        {
            var detector = new BusStuckDetector();

            StuckEvaluationResult beforeThreshold = detector.Evaluate(
                deltaTime: 1.4f,
                speedKmh: 0f,
                linearSpeedSqrMagnitude: 0f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 0.80f,
                groundedWheelCount: 4,
                driveWheelsGrounded: true);

            Assert.That(beforeThreshold.IsStuck, Is.False);

            StuckEvaluationResult atThreshold = detector.Evaluate(
                deltaTime: 0.15f,
                speedKmh: 0f,
                linearSpeedSqrMagnitude: 0f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 0.80f,
                groundedWheelCount: 4,
                driveWheelsGrounded: true);

            Assert.That(atThreshold.IsStuck, Is.True);
            Assert.That(atThreshold.Reason, Is.EqualTo(BusStuckReason.ExcessiveTilt));
            Assert.That(detector.CurrentState.StuckDurationSeconds, Is.GreaterThanOrEqualTo(1.5f));
        }

        [Test]
        public void BusStuckDetector_Reset_ClearsIsStuckAndReason()
        {
            var detector = new BusStuckDetector();
            detector.Evaluate(
                deltaTime: 2.0f,
                speedKmh: 0f,
                linearSpeedSqrMagnitude: 0f,
                throttleInput: 0f,
                brakeInput: 0f,
                uprightDot: 0.7f,
                groundedWheelCount: 4,
                driveWheelsGrounded: true);
            Assert.That(detector.IsStuck, Is.True);
            Assert.That(detector.CurrentState.IsStuck, Is.True);

            detector.Reset();

            Assert.That(detector.IsStuck, Is.False);
            Assert.That(detector.Reason, Is.EqualTo(BusStuckReason.None));
            Assert.That(detector.CurrentState.IsStuck, Is.False);
            Assert.That(detector.CurrentState.Reason, Is.EqualTo(BusStuckReason.None));
            Assert.That(detector.CurrentState.StuckDurationSeconds, Is.EqualTo(0f));
        }

        [Test]
        public void BusController_TeleportAndResetPhysics_ResetsPoseVelocitiesAndStuckState()
        {
            _busGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 100; i++)
            {
                InvokeNonPublicMethod(_busController, "FixedUpdate");
            }

            Assert.That(_busController.IsStuck, Is.True);

            _busRb.linearVelocity = new Vector3(10f, -2f, 5f);
            _busRb.angularVelocity = new Vector3(1f, 2f, 3f);

            Vector3 targetPos = new Vector3(12f, 1.5f, -8f);
            Quaternion targetRot = Quaternion.Euler(0f, 45f, 0f);

            _busController.TeleportAndResetPhysics(targetPos, targetRot);

            Assert.That(Vector3.Distance(_busGo.transform.position, targetPos), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(_busGo.transform.rotation, targetRot), Is.LessThan(0.1f));
            Assert.That(_busRb.linearVelocity, Is.EqualTo(Vector3.zero));
            Assert.That(_busRb.angularVelocity, Is.EqualTo(Vector3.zero));
            Assert.That(_busController.IsStuck, Is.False);
            Assert.That(_busController.StuckState.Reason, Is.EqualTo(BusStuckReason.None));
        }

        [Test]
        public void ShiftSessionController_RepositionBusToLastStop_WithoutPassedStops_ReturnsInitialSpawn()
        {
            Vector3 initialPos = new Vector3(4f, 0.5f, 10f);
            Quaternion initialRot = Quaternion.Euler(0f, 90f, 0f);
            _busGo.transform.SetPositionAndRotation(initialPos, initialRot);

            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            InvokeNonPublicMethod(session, "Start");

            _busGo.transform.SetPositionAndRotation(new Vector3(40f, 3f, -25f), Quaternion.Euler(90f, 0f, 0f));

            Assert.That(session.LastPassedStopIndex, Is.EqualTo(-1));

            RepositionTarget target = session.RepositionBusToLastStop();

            Assert.That(target.StopIndex, Is.EqualTo(-1));
            Assert.That(target.IsInitialSpawn, Is.True);
            Assert.That(Vector3.Distance(_busGo.transform.position, initialPos), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(_busGo.transform.rotation, initialRot), Is.LessThan(0.1f));
        }

        [Test]
        public void ShiftSessionController_RepositionBusToLastStop_WithPassedStop_RepositionsNextToStop()
        {
            _busGo.transform.SetPositionAndRotation(new Vector3(0f, 0.5f, 0f), Quaternion.identity);

            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            InvokeNonPublicMethod(session, "Start");

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = new Vector3(25f, 0f, 15f);

            var zoneGo = CreateGameObject("StopZone");
            zoneGo.transform.SetPositionAndRotation(new Vector3(25f, 0f, 12f), Quaternion.Euler(0f, 90f, 0f));
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, 2.0f);
            session.RegisterStopTrigger(trigger);

            trigger.SimulateEnter(_busController);
            trigger.SimulateExit(_busController);

            Assert.That(session.LastPassedStopIndex, Is.EqualTo(0));

            _busGo.transform.SetPositionAndRotation(new Vector3(-100f, 5f, -100f), Quaternion.Euler(0f, 180f, 0f));

            RepositionTarget target = session.RepositionBusToLastStop();

            Assert.That(target.StopIndex, Is.EqualTo(0));
            Assert.That(target.IsInitialSpawn, Is.False);

            Vector3 expectedOffsetPos = new Vector3(curbGo.transform.position.x, zoneGo.transform.position.y, curbGo.transform.position.z)
                                        - (zoneGo.transform.right * 2.5f);
            Assert.That(_busGo.transform.position.x, Is.EqualTo(expectedOffsetPos.x).Within(0.05f));
            Assert.That(_busGo.transform.position.z, Is.EqualTo(expectedOffsetPos.z).Within(0.05f));
            Assert.That(Quaternion.Angle(_busGo.transform.rotation, zoneGo.transform.rotation), Is.LessThan(0.1f));
        }

        [Test]
        public void ShiftSessionController_SkippingExpectedStop_DoesNotAdvanceNextExpectedStop()
        {
            var sessionGo = CreateGameObject("TestSession_Order");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetInputReader(_inputReader);
            InvokeNonPublicMethod(session, "Start");

            var stop0Go = CreateGameObject("Stop0");
            stop0Go.AddComponent<BoxCollider>();
            var trigger0 = stop0Go.AddComponent<StopZoneTrigger>();
            trigger0.Configure(0, "LC-01", "Cánovas", stop0Go.transform, 2.0f);
            session.RegisterStopTrigger(trigger0);

            var stop4Go = CreateGameObject("Stop4");
            stop4Go.AddComponent<BoxCollider>();
            var trigger4 = stop4Go.AddComponent<StopZoneTrigger>();
            trigger4.Configure(4, "LC-05", "Opuesta", stop4Go.transform, 2.0f);
            session.RegisterStopTrigger(trigger4);

            Assert.That(session.NextExpectedStopIndex, Is.EqualTo(0));

            // Saltar directamente a la parada 4 no debe actualizar ni LastPassedStopIndex ni NextExpectedStopIndex
            trigger4.SimulateEnter(_busController);
            trigger4.SimulateExit(_busController);
            Assert.That(session.LastPassedStopIndex, Is.EqualTo(-1));
            Assert.That(session.NextExpectedStopIndex, Is.EqualTo(0));
            Assert.That(session.IsReturnLegActive, Is.False);

            // Pasar por la parada esperada (0) sí avanza a la 1
            trigger0.SimulateEnter(_busController);
            trigger0.SimulateExit(_busController);
            Assert.That(session.LastPassedStopIndex, Is.EqualTo(0));
            Assert.That(session.NextExpectedStopIndex, Is.EqualTo(1));
        }

        [Test]
        public void ShiftSessionController_AntiAbuseGate_DoesNotRepositionWhenBusIsNotStuck()
        {
            Vector3 initialPos = new Vector3(0f, 0.5f, 0f);
            _busGo.transform.SetPositionAndRotation(initialPos, Quaternion.identity);

            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetInputReader(_inputReader);
            InvokeNonPublicMethod(session, "Start");

            Vector3 currentPos = new Vector3(18f, 0.5f, 22f);
            _busGo.transform.position = currentPos;

            Assert.That(_busController.IsStuck, Is.False);

            _inputReader.TriggerReposition();

            Assert.That(Vector3.Distance(_busGo.transform.position, currentPos), Is.LessThan(0.001f));
        }

        [Test]
        public void BusInputReader_TriggerReposition_EmitsOnRepositionTriggered()
        {
            int triggerCount = 0;
            _inputReader.OnRepositionTriggered += () => triggerCount++;

            _inputReader.TriggerReposition();

            Assert.That(triggerCount, Is.EqualTo(1));
        }
    }
}
