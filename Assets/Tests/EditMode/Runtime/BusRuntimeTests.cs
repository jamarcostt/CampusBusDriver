using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using NUnit.Framework;
using UnityEngine;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class BusRuntimeTests
    {
        private GameObject _busGo;

        [SetUp]
        public void SetUp()
        {
            _busGo = new GameObject("TestBus");
            _busGo.AddComponent<BoxCollider>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_busGo != null)
            {
                Object.DestroyImmediate(_busGo);
            }
        }

        [Test]
        public void BusInputReader_DirectInputs_SetsAndClampsValues()
        {
            var reader = _busGo.AddComponent<BusInputReader>();
            reader.ReadHardwareInput = false;

            reader.SetDirectInputs(1.5f, -0.5f, 2.0f, true);

            Assert.That(reader.ThrottleInput, Is.EqualTo(1.0f));
            Assert.That(reader.BrakeInput, Is.EqualTo(0.0f));
            Assert.That(reader.SteerInput, Is.EqualTo(1.0f));
            Assert.That(reader.HandbrakeInput, Is.True);

            bool doorToggled = false;
            reader.OnToggleDoorsTriggered += () => doorToggled = true;
            reader.TriggerToggleDoors();

            Assert.That(doorToggled, Is.True);
        }

        [Test]
        public void BusController_InitializesRigidbodyAndSpeed()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var controller = _busGo.AddComponent<BusController>();

            Assert.That(controller.Rigidbody, Is.EqualTo(rb));
            Assert.That(controller.CurrentSpeedKmh, Is.EqualTo(0.0f).Within(0.001f));
            Assert.That(controller.IsStopped, Is.True);
            Assert.That(controller.MotorTorque, Is.EqualTo(8500f));
            Assert.That(controller.BrakeTorque, Is.EqualTo(20000f));
            Assert.That(controller.HandbrakeTorque, Is.EqualTo(30000f));
            Assert.That(controller.CurrentGearName, Is.EqualTo("N").Or.EqualTo("D1"));
            Assert.That(controller.CurrentRpm, Is.EqualTo(800f));
            Assert.That(controller.MaxRpm, Is.EqualTo(2500f));
            Assert.That(controller.Transmission, Is.Not.Null);
        }

        [Test]
        public void BusController_EnforcesRigidbodyInterpolation_OnInitAndTeleport()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var controller = _busGo.AddComponent<BusController>();

            Assert.That(controller.Rigidbody, Is.EqualTo(rb));
            Assert.That(controller.Rigidbody.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));

            controller.Rigidbody.interpolation = RigidbodyInterpolation.None;
            Assert.That(controller.Rigidbody.interpolation, Is.EqualTo(RigidbodyInterpolation.None));

            controller.TeleportAndResetPhysics(new Vector3(10f, 0f, 20f), Quaternion.Euler(0f, 90f, 0f));

            Assert.That(controller.Rigidbody.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));
        }

        [Test]
        public void BusDoorController_InstantOpenAndClose_UpdatesStateAndEmitsEvents()
        {
            var doorController = _busGo.AddComponent<BusDoorController>();
            doorController.DoorTransitionDuration = 0f;

            Assert.That(doorController.AreDoorsOpen, Is.False);
            Assert.That(doorController.IsTransitioning, Is.False);

            bool openStateChanged = false;
            bool openedInvoked = false;
            doorController.OnDoorsStateChanged += state => openStateChanged = state;
            doorController.OnDoorsOpened += () => openedInvoked = true;

            doorController.OpenDoors();

            Assert.That(doorController.AreDoorsOpen, Is.True);
            Assert.That(doorController.IsTransitioning, Is.False);
            Assert.That(doorController.DoorOpenRatio, Is.EqualTo(1.0f));
            Assert.That(openStateChanged, Is.True);
            Assert.That(openedInvoked, Is.True);

            bool closedInvoked = false;
            doorController.OnDoorsClosed += () => closedInvoked = true;

            doorController.CloseDoors();

            Assert.That(doorController.AreDoorsOpen, Is.False);
            Assert.That(doorController.DoorOpenRatio, Is.EqualTo(0.0f));
            Assert.That(openStateChanged, Is.False);
            Assert.That(closedInvoked, Is.True);

            doorController.ToggleDoors();
            Assert.That(doorController.AreDoorsOpen, Is.True);
        }

        [Test]
        public void BusDoorController_RespondsToInputReaderToggle()
        {
            var inputReader = _busGo.AddComponent<BusInputReader>();
            inputReader.ReadHardwareInput = false;

            var doorController = _busGo.AddComponent<BusDoorController>();
            doorController.DoorTransitionDuration = 0f;
            doorController.SetInputReader(inputReader);

            Assert.That(doorController.AreDoorsOpen, Is.False);

            inputReader.TriggerToggleDoors();

            Assert.That(doorController.AreDoorsOpen, Is.True);

            inputReader.TriggerToggleDoors();

            Assert.That(doorController.AreDoorsOpen, Is.False);
        }

        [Test]
        public void BusOccupancyDynamics_UpdatesMassAndCenterOfMass()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var dynamics = _busGo.AddComponent<BusOccupancyDynamics>();

            // 0 pasajeros: masa base (9000 kg)
            dynamics.SetPassengerCount(0);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(0));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(9000f));
            Assert.That(rb.mass, Is.EqualTo(9000f));
            Assert.That(rb.centerOfMass.y, Is.EqualTo(-0.5f).Within(0.01f));

            // 20 pasajeros: 9000 + 20 * 75 = 10500 kg
            dynamics.SetPassengerCount(20);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(20));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(10500f));
            Assert.That(rb.mass, Is.EqualTo(10500f));

            // 40 pasajeros (plena carga): 9000 + 40 * 75 = 12000 kg
            dynamics.SetPassengerCount(40);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(40));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(12000f));
            Assert.That(rb.mass, Is.EqualTo(12000f));
            Assert.That(rb.centerOfMass.y, Is.EqualTo(0.2f).Within(0.01f));

            // Negativo se clampa a 0
            dynamics.SetPassengerCount(-5);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(0));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(9000f));
        }
    }
}
