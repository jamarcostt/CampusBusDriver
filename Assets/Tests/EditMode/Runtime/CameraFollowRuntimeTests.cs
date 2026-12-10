using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Input;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Traffic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class CameraFollowRuntimeTests
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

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

        private (GameObject targetGo, GameObject camGo, CameraFollow cameraFollow) CreateCameraRig()
        {
            var targetGo = new GameObject("TestBusTarget");
            _createdObjects.Add(targetGo);

            var camGo = new GameObject("TestCamera");
            _createdObjects.Add(camGo);

            var cameraFollow = camGo.AddComponent<CameraFollow>();
            cameraFollow.Target = targetGo.transform;
            cameraFollow.SnapToTarget();

            return (targetGo, camGo, cameraFollow);
        }

        private static void SetTargetDistance(CameraFollow cameraFollow, float distance)
        {
            FieldInfo field = typeof(CameraFollow).GetField(
                "_targetDistance",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, "No se encontró el campo privado '_targetDistance' en CameraFollow.");
            field.SetValue(cameraFollow, distance);
        }

        [Test]
        public void UpdateTransform_MovingBusUnderLowAndIrregularFramerate_MaintainsExactOrbitalDistanceWithoutZoomPumping()
        {
            var (targetGo, camGo, cameraFollow) = CreateCameraRig();
            float[] deltas = { 0.016f, 0.033f, 0.080f, 0.110f, 0.020f, 0.075f };
            const float busSpeedMetersPerSecond = 20f;

            for (int i = 0; i < 60; i++)
            {
                float dt = deltas[i % deltas.Length];
                targetGo.transform.position += Vector3.forward * (busSpeedMetersPerSecond * dt);
                cameraFollow.UpdateTransform(dt);

                float actualDistance = Vector3.Distance(camGo.transform.position, cameraFollow.EffectivePivot);
                Assert.That(
                    actualDistance,
                    Is.EqualTo(cameraFollow.CurrentDistance).Within(0.001f),
                    $"Frame {i} (dt={dt}): la distancia real debe coincidir con CurrentDistance.");
                Assert.That(
                    actualDistance,
                    Is.EqualTo(cameraFollow.TargetDistance).Within(0.001f),
                    $"Frame {i} (dt={dt}): la distancia orbital debe mantenerse sin zoom pumping.");

                Vector3 toPivot = (cameraFollow.EffectivePivot - camGo.transform.position).normalized;
                float forwardDot = Vector3.Dot(camGo.transform.forward, toPivot);
                Assert.That(
                    forwardDot,
                    Is.GreaterThan(0.999f),
                    $"Frame {i} (dt={dt}): la cámara debe mirar directamente al pivote efectivo.");
            }
        }

        [Test]
        public void UpdateTransform_ZoomSmoothing_IsFramerateIndependentExponentialDecay()
        {
            var (_, _, cam60) = CreateCameraRig();
            var (_, _, cam10) = CreateCameraRig();

            const float startDistance = 8.0f;
            const float targetDistance = 16.0f;
            cam60.SmoothSpeed = 15f;
            cam10.SmoothSpeed = 15f;

            cam60.SetOrbit(0f, 15f, startDistance);
            cam10.SetOrbit(0f, 15f, startDistance);
            SetTargetDistance(cam60, targetDistance);
            SetTargetDistance(cam10, targetDistance);

            // Primer paso a 10 FPS (0.1 s): no debe saltar de golpe a TargetDistance (< 1.0 de interpolación)
            cam10.UpdateTransform(0.1f);
            float firstStepRatio = (cam10.CurrentDistance - startDistance) / (targetDistance - startDistance);
            Assert.That(firstStepRatio, Is.GreaterThan(0f).And.LessThan(1.0f),
                "Tras el primer paso de 0.1s con _smoothSpeed=15f, CurrentDistance no debe saltar de golpe a TargetDistance.");

            // Completamos 1.0 s en ambos (9 pasos más de 0.1s para cam10, 60 pasos de 1/60s para cam60)
            for (int i = 0; i < 9; i++)
            {
                cam10.UpdateTransform(0.1f);
            }

            const float dt60 = 1f / 60f;
            for (int i = 0; i < 60; i++)
            {
                cam60.UpdateTransform(dt60);
            }

            Assert.That(
                cam60.CurrentDistance,
                Is.EqualTo(cam10.CurrentDistance).Within(0.01f),
                "Tras 1.0s, el decaimiento exponencial a 60 FPS y 10 FPS debe converger al mismo valor.");
            Assert.That(cam60.CurrentDistance, Is.EqualTo(targetDistance).Within(0.01f));
            Assert.That(cam10.CurrentDistance, Is.EqualTo(targetDistance).Within(0.01f));
        }

        [Test]
        public void UpdateTransform_VerticalPivotSmoothing_DampsBumpsWithinClampAndSnapsOnTeleport()
        {
            var (targetGo, _, cameraFollow) = CreateCameraRig();
            const float dt = 0.016f;

            // Micro-oscilaciones verticales de +-0.12 m con avance horizontal
            for (int i = 0; i < 20; i++)
            {
                float bumpY = (i % 2 == 0) ? 0.12f : -0.12f;
                targetGo.transform.position = new Vector3(i * 0.4f, bumpY, i * 0.6f);
                cameraFollow.UpdateTransform(dt);

                Vector3 targetPivot = targetGo.transform.position + cameraFollow.LookOffset;
                Assert.That(cameraFollow.EffectivePivot.x, Is.EqualTo(targetPivot.x).Within(0.0001f),
                    "No debe existir lag horizontal en X.");
                Assert.That(cameraFollow.EffectivePivot.z, Is.EqualTo(targetPivot.z).Within(0.0001f),
                    "No debe existir lag horizontal en Z.");

                float verticalLag = Mathf.Abs(cameraFollow.EffectivePivot.y - targetPivot.y);
                Assert.That(verticalLag, Is.LessThanOrEqualTo(cameraFollow.MaxVerticalPivotLag + 0.0001f),
                    "El lag vertical debe quedar acotado a +-MaxVerticalPivotLag.");

                if (i == 0)
                {
                    Assert.That(verticalLag, Is.GreaterThan(0.01f),
                        "El primer bache de +0.12m debe amortiguarse suavemente en lugar de engancharse de forma rígida.");
                }
            }

            // Teletransporte vertical de +6.0 m: debe enganchar inmediatamente en el mismo tick
            targetGo.transform.position += new Vector3(0f, 6.0f, 0f);
            cameraFollow.UpdateTransform(dt);

            Vector3 postTeleportPivot = targetGo.transform.position + cameraFollow.LookOffset;
            Assert.That(
                Mathf.Abs(cameraFollow.EffectivePivot.y - postTeleportPivot.y),
                Is.LessThan(0.001f),
                "Un teletransporte vertical de +6.0m debe enganchar el pivote en el mismo tick.");
        }

        [Test]
        public void SnapToTarget_PlacesCameraAtExactOrbitDistanceAndResetsVerticalLag()
        {
            var (targetGo, camGo, cameraFollow) = CreateCameraRig();

            // Introducimos lag vertical previo
            targetGo.transform.position = new Vector3(0f, 0.15f, 0f);
            cameraFollow.UpdateTransform(0.016f);
            Vector3 laggedTargetPivot = targetGo.transform.position + cameraFollow.LookOffset;
            Assert.That(Mathf.Abs(cameraFollow.EffectivePivot.y - laggedTargetPivot.y), Is.GreaterThan(0.01f));

            // Desplazamos bruscamente el objetivo, cambiamos la distancia y hacemos SnapToTarget
            targetGo.transform.position = new Vector3(45f, 12.5f, -30f);
            cameraFollow.SetOrbit(45f, 22f, 14.5f);
            cameraFollow.SnapToTarget();

            Vector3 expectedPivot = targetGo.transform.position + cameraFollow.LookOffset;
            Assert.That(cameraFollow.EffectivePivot.x, Is.EqualTo(expectedPivot.x).Within(0.001f));
            Assert.That(cameraFollow.EffectivePivot.y, Is.EqualTo(expectedPivot.y).Within(0.001f));
            Assert.That(cameraFollow.EffectivePivot.z, Is.EqualTo(expectedPivot.z).Within(0.001f));
            Assert.That(cameraFollow.CurrentDistance, Is.EqualTo(14.5f).Within(0.001f));
            Assert.That(
                Vector3.Distance(camGo.transform.position, cameraFollow.EffectivePivot),
                Is.EqualTo(cameraFollow.CurrentDistance).Within(0.001f));
        }

        [Test]
        public void UpdateRecenter_IrregularUnscaledDeltaTime_ConvergesSmoothlyAndCompletes()
        {
            var (targetGo, _, cameraFollow) = CreateCameraRig();
            targetGo.transform.rotation = Quaternion.identity;

            cameraFollow.SetOrbit(95f, 42f, 18f);
            cameraFollow.RecenterSmooth(1.0f);
            Assert.That(cameraFollow.IsRecentering, Is.True);

            float[] irregularUnscaledDeltas = { 0.016f, 0.085f };
            int steps = 0;

            while (cameraFollow.IsRecentering && steps < 100)
            {
                float prevYawDiff = Mathf.Abs(Mathf.DeltaAngle(cameraFollow.Yaw, cameraFollow.DefaultYaw));
                float prevPitchDiff = Mathf.Abs(cameraFollow.Pitch - cameraFollow.DefaultPitch);
                float prevDistanceDiff = Mathf.Abs(cameraFollow.CurrentDistance - cameraFollow.DefaultDistance);

                float unscaledDt = irregularUnscaledDeltas[steps % irregularUnscaledDeltas.Length];
                cameraFollow.UpdateRecenter(unscaledDt);
                steps++;

                float nextYawDiff = Mathf.Abs(Mathf.DeltaAngle(cameraFollow.Yaw, cameraFollow.DefaultYaw));
                float nextPitchDiff = Mathf.Abs(cameraFollow.Pitch - cameraFollow.DefaultPitch);
                float nextDistanceDiff = Mathf.Abs(cameraFollow.CurrentDistance - cameraFollow.DefaultDistance);

                Assert.That(nextYawDiff, Is.LessThanOrEqualTo(prevYawDiff + 0.0001f),
                    $"Paso {steps}: Yaw debe converger monótonamente hacia DefaultYaw.");
                Assert.That(nextPitchDiff, Is.LessThanOrEqualTo(prevPitchDiff + 0.0001f),
                    $"Paso {steps}: Pitch debe converger monótonamente hacia DefaultPitch.");
                Assert.That(nextDistanceDiff, Is.LessThanOrEqualTo(prevDistanceDiff + 0.0001f),
                    $"Paso {steps}: CurrentDistance debe converger monótonamente hacia DefaultDistance.");
            }

            Assert.That(cameraFollow.IsRecentering, Is.False,
                "El recentrado debe finalizar limpiamente al completar la convergencia.");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(cameraFollow.Yaw, cameraFollow.DefaultYaw)), Is.LessThan(0.001f));
            Assert.That(cameraFollow.Pitch, Is.EqualTo(cameraFollow.DefaultPitch).Within(0.001f));
            Assert.That(cameraFollow.CurrentDistance, Is.EqualTo(cameraFollow.DefaultDistance).Within(0.001f));
            Assert.That(cameraFollow.TargetDistance, Is.EqualTo(cameraFollow.DefaultDistance).Within(0.001f));
        }

        [Test]
        public void CameraFollow_ApplyLayerCullDistances_SetsSphericalCullingAndExpectedLayerDistances()
        {
            var camGo = new GameObject("TestCameraLayerCull", typeof(Camera));
            _createdObjects.Add(camGo);

            Camera cam = camGo.GetComponent<Camera>();
            CameraFollow cameraFollow = camGo.AddComponent<CameraFollow>();

            cameraFollow.ApplyLayerCullDistances();

            Assert.That(cam.layerCullSpherical, Is.True, "ApplyLayerCullDistances debe activar layerCullSpherical.");
            float[] distances = cam.layerCullDistances;
            Assert.That(distances, Is.Not.Null.And.Length.EqualTo(32));

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.DecorSmall, out int decorSmallLayer))
            {
                Assert.That(distances[decorSmallLayer], Is.EqualTo(170f).Within(0.001f),
                    "DecorSmall debe tener cull distance de 170f.");
            }

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.Pedestrian, out int pedestrianLayer))
            {
                Assert.That(distances[pedestrianLayer], Is.EqualTo(150f).Within(0.001f),
                    "Pedestrian debe tener cull distance de 150f.");
            }

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int trafficDrivingLayer))
            {
                Assert.That(distances[trafficDrivingLayer], Is.EqualTo(260f).Within(0.001f),
                    "TrafficDriving debe tener cull distance de 260f.");
            }

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDisabled, out int trafficDisabledLayer))
            {
                Assert.That(distances[trafficDisabledLayer], Is.EqualTo(260f).Within(0.001f),
                    "TrafficDisabled debe tener cull distance de 260f.");
            }
        }

        [Test]
        public void HandleInput_GamepadRightStickOrbitSensitivityAndDpadDownZoomTicks()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                var gamepad = InputSystem.AddDevice<Gamepad>();
                var (_, _, cameraFollow) = CreateCameraRig();

                MethodInfo handleInputMethod = typeof(CameraFollow).GetMethod(
                    "HandleInput",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(handleInputMethod, Is.Not.Null, "No se encontró HandleInput() en CameraFollow.");

                // Validación de clamps y fallback de ApplyGamepadSensitivityMultiplier
                cameraFollow.ApplyGamepadSensitivityMultiplier(0.1f);
                Assert.That(cameraFollow.GamepadSensitivityMultiplier, Is.EqualTo(0.25f).Within(0.0001f));
                cameraFollow.ApplyGamepadSensitivityMultiplier(5.0f);
                Assert.That(cameraFollow.GamepadSensitivityMultiplier, Is.EqualTo(3.0f).Within(0.0001f));
                cameraFollow.ApplyGamepadSensitivityMultiplier(float.NaN);
                Assert.That(cameraFollow.GamepadSensitivityMultiplier, Is.EqualTo(1.0f).Within(0.0001f));

                // 1. Órbita con rightStick y escalado con GamepadSensitivityMultiplier
                cameraFollow.SetOrbit(0f, 20f, cameraFollow.DefaultDistance);
                InputSystem.QueueStateEvent(gamepad, new GamepadState
                {
                    rightStick = new Vector2(0.8f, 0.4f)
                });
                InputSystem.Update();

                float unscaledDt = Time.unscaledDeltaTime;
                cameraFollow.ApplyGamepadSensitivityMultiplier(1.0f);
                float yawBefore1x = cameraFollow.Yaw;
                float pitchBefore1x = cameraFollow.Pitch;
                handleInputMethod.Invoke(cameraFollow, null);
                float deltaYaw1x = cameraFollow.Yaw - yawBefore1x;
                float deltaPitch1x = cameraFollow.Pitch - pitchBefore1x;

                cameraFollow.ApplyGamepadSensitivityMultiplier(2.0f);
                float yawBefore2x = cameraFollow.Yaw;
                handleInputMethod.Invoke(cameraFollow, null);
                float deltaYaw2x = cameraFollow.Yaw - yawBefore2x;

                if (unscaledDt > 0f)
                {
                    Assert.That(deltaYaw1x, Is.GreaterThan(0f));
                    Assert.That(deltaPitch1x, Is.LessThan(0f));
                    Assert.That(deltaYaw2x, Is.EqualTo(deltaYaw1x * 2.0f).Within(0.001f));
                }

                // 2. Ciclo de 4 ticks de zoom con dpad.down (0 -> 1 -> 2 -> 3 -> 0) y transición suave
                Assert.That(cameraFollow.CurrentGamepadZoomTick, Is.EqualTo(0));
                int[] expectedTicks = { 1, 2, 3, 0 };
                for (int i = 0; i < expectedTicks.Length; i++)
                {
                    // Soltamos el botón primero para garantizar wasPressedThisFrame en la siguiente pulsación
                    InputSystem.QueueStateEvent(gamepad, new GamepadState());
                    InputSystem.Update();

                    InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.DpadDown, true));
                    InputSystem.Update();
                    handleInputMethod.Invoke(cameraFollow, null);

                    int expectedTick = expectedTicks[i];
                    Assert.That(cameraFollow.CurrentGamepadZoomTick, Is.EqualTo(expectedTick));

                    float expectedTargetDistance = GamepadInputConditioner.ComputeZoomTickDistance(
                        expectedTick,
                        cameraFollow.DefaultDistance,
                        cameraFollow.MaxDistance,
                        4);
                    Assert.That(cameraFollow.TargetDistance, Is.EqualTo(expectedTargetDistance).Within(0.001f));

                    float distanceBeforeStep = cameraFollow.CurrentDistance;
                    cameraFollow.UpdateTransform(0.05f);
                    if (Mathf.Abs(cameraFollow.TargetDistance - distanceBeforeStep) > 0.01f)
                    {
                        float minBound = Mathf.Min(distanceBeforeStep, cameraFollow.TargetDistance);
                        float maxBound = Mathf.Max(distanceBeforeStep, cameraFollow.TargetDistance);
                        Assert.That(cameraFollow.CurrentDistance, Is.GreaterThan(minBound).And.LessThan(maxBound));
                    }
                }
            }
            finally
            {
                inputFixture.TearDown();
            }
        }
    }
}
