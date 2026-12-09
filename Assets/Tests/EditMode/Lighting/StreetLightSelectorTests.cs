using System;
using System.Collections.Generic;
using NUnit.Framework;
using CampusBusDriver.Core.Lighting;

namespace CampusBusDriver.Tests.EditMode.Lighting
{
    /// <summary>
    /// Pruebas unitarias del selector determinista de farolas (<see cref="StreetLightSelector"/>).
    /// </summary>
    [TestFixture]
    public sealed class StreetLightSelectorTests
    {
        [Test]
        public void SelectClosestLampIndices_SelectsUpTo5ClosestWithin65m_Deterministically()
        {
            var lamps = new List<LampPositionXZ>
            {
                new LampPositionXZ(0f, 5f, 50f),  // idx 0: dist 50 (front -> 42)
                new LampPositionXZ(0f, 5f, -12f), // idx 1: dist 12 (rear -> 12)
                new LampPositionXZ(0f, 5f, -30f), // idx 2: dist 30 (rear -> 30)
                new LampPositionXZ(18f, 5f, 0f),  // idx 3: dist 18 (side dot=0 -> 18)
                new LampPositionXZ(-25f, 5f, 0f), // idx 4: dist 25 (side dot=0 -> 25)
                new LampPositionXZ(0f, 5f, -45f), // idx 5: dist 45 (rear -> 45)
                new LampPositionXZ(0f, 5f, 5f),   // idx 6: dist 5 (front -> 0)
            };

            int[] output = new int[5];
            int count = StreetLightSelector.SelectClosestLampIndices(
                lamps,
                busX: 0f,
                busZ: 0f,
                busForwardX: 0f,
                busForwardZ: 1f,
                maxRadiusMeters: 65f,
                maxCount: 5,
                selectedIndicesOut: output);

            Assert.That(count, Is.EqualTo(5));
            // Orden esperado por distancia efectiva: idx 6 (0), idx 1 (12), idx 3 (18), idx 4 (25), idx 2 (30)
            Assert.That(output, Is.EqualTo(new[] { 6, 1, 3, 4, 2 }));
        }

        [Test]
        public void SelectClosestLampIndices_ExcludesLampsOutsideRadius()
        {
            var lamps = new List<LampPositionXZ>
            {
                new LampPositionXZ(0f, 5f, 65.1f),
                new LampPositionXZ(47f, 5f, 47f),  // sqrt(2209+2209) ~ 66.47 m
                new LampPositionXZ(0f, 5f, 64.9f), // dentro
                new LampPositionXZ(-65f, 5f, 0f),  // justo en el límite (65 m)
            };

            int[] output = new int[5];
            int count = StreetLightSelector.SelectClosestLampIndices(
                lamps,
                busX: 0f,
                busZ: 0f,
                busForwardX: 0f,
                busForwardZ: 1f,
                maxRadiusMeters: 65f,
                maxCount: 5,
                selectedIndicesOut: output);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(output[0], Is.EqualTo(2));
            Assert.That(output[1], Is.EqualTo(3));
        }

        [Test]
        public void SelectClosestLampIndices_AppliesForwardBias8mOnlyWhenDotExceeds02()
        {
            // Bus en origen mirando hacia +Z (0, 1).
            // Farola 0: delante (0, 24) -> dist 24, dot = 1.0 (> 0.2) -> efectiva 16.0
            // Farola 1: detrás (0, -20) -> dist 20, dot = -1.0 (<= 0.2) -> efectiva 20.0
            // Farola 2: lateral-ligero (19.6, 4.0) -> dist ~20.004, dot ~0.1999 (<= 0.2) -> sin sesgo (~20.004)
            var lamps = new List<LampPositionXZ>
            {
                new LampPositionXZ(0f, 5f, 24f),
                new LampPositionXZ(0f, 5f, -20f),
                new LampPositionXZ(19.6f, 5f, 4.0f),
            };

            int[] output = new int[5];
            int count = StreetLightSelector.SelectClosestLampIndices(
                lamps,
                busX: 0f,
                busZ: 0f,
                busForwardX: 0f,
                busForwardZ: 1f,
                maxRadiusMeters: 65f,
                maxCount: 5,
                selectedIndicesOut: output);

            Assert.That(count, Is.EqualTo(3));
            Assert.That(output[0], Is.EqualTo(0), "La farola frontal a 24m (efectiva 16m) debe ganar a la trasera a 20m.");
            Assert.That(output[1], Is.EqualTo(1), "La farola trasera a 20m debe ir antes que la lateral con dot <= 0.2.");
            Assert.That(output[2], Is.EqualTo(2));
        }

        [Test]
        public void SelectClosestLampIndices_HandlesEmptyNullAndFewerThan5LampsCleanly()
        {
            int[] output = new int[5];

            Assert.That(
                StreetLightSelector.SelectClosestLampIndices(null, 0f, 0f, 0f, 1f, 65f, 5, output),
                Is.EqualTo(0));
            Assert.That(
                StreetLightSelector.SelectClosestLampIndices(Array.Empty<LampPositionXZ>(), 0f, 0f, 0f, 1f, 65f, 5, output),
                Is.EqualTo(0));

            var twoLamps = new List<LampPositionXZ>
            {
                new LampPositionXZ(10f, 5f, 0f),
                new LampPositionXZ(5f, 5f, 0f),
            };

            Assert.That(
                StreetLightSelector.SelectClosestLampIndices(twoLamps, 0f, 0f, 0f, 1f, 65f, 5, null),
                Is.EqualTo(0));
            Assert.That(
                StreetLightSelector.SelectClosestLampIndices(twoLamps, 0f, 0f, 0f, 1f, 65f, 5, Array.Empty<int>()),
                Is.EqualTo(0));
            Assert.That(
                StreetLightSelector.SelectClosestLampIndices(twoLamps, 0f, 0f, 0f, 1f, 0f, 5, output),
                Is.EqualTo(0));
            Assert.That(
                StreetLightSelector.SelectClosestLampIndices(twoLamps, 0f, 0f, 0f, 1f, 65f, 0, output),
                Is.EqualTo(0));

            int count = StreetLightSelector.SelectClosestLampIndices(twoLamps, 0f, 0f, 0f, 1f, 65f, 5, output);
            Assert.That(count, Is.EqualTo(2));
            Assert.That(output[0], Is.EqualTo(1));
            Assert.That(output[1], Is.EqualTo(0));
        }
    }
}
