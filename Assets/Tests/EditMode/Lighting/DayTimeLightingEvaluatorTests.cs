using System;
using NUnit.Framework;
using CampusBusDriver.Core.Lighting;
using CampusBusDriver.Core.Shift;

namespace CampusBusDriver.Tests.EditMode.Lighting
{
    /// <summary>
    /// Pruebas unitarias de evaluación de iluminación diurna/nocturna en Core.
    /// </summary>
    [TestFixture]
    public sealed class DayTimeLightingEvaluatorTests
    {
        [Test]
        public void Evaluate_SamplesEvery15MinutesFrom0900To2200_AreFiniteAndContinuous()
        {
            Assert15MinuteSweep(isRainyDay: false);
            Assert15MinuteSweep(isRainyDay: true);
        }

        [Test]
        public void Evaluate_NaNAndInfinityInputs_FallbackSafelyWithoutNaN()
        {
            DayTimeLightingSnapshot noon = DayTimeLightingEvaluator.Evaluate(12.0, false);

            double[] invalidHours =
            {
                double.NaN,
                double.PositiveInfinity,
                double.NegativeInfinity
            };

            for (int i = 0; i < invalidHours.Length; i++)
            {
                DayTimeLightingSnapshot snap = DayTimeLightingEvaluator.Evaluate(invalidHours[i], false);
                AssertSnapshotIsFinite(snap, $"InvalidHour[{i}]");
                Assert.That(snap.HourOfDay, Is.EqualTo(noon.HourOfDay).Within(0.0001));
                Assert.That(snap.SunPitchDegrees, Is.EqualTo(noon.SunPitchDegrees).Within(0.0001f));
                Assert.That(snap.SunIntensity, Is.EqualTo(noon.SunIntensity).Within(0.0001f));
            }

            DayTimeLightingSnapshot fromGameTime = DayTimeLightingEvaluator.Evaluate(new GameTime(12, 30), false);
            DayTimeLightingSnapshot fromDecimal = DayTimeLightingEvaluator.Evaluate(12.5, false);
            AssertSnapshotIsFinite(fromGameTime, "GameTime(12,30)");
            Assert.That(fromGameTime.SunPitchDegrees, Is.EqualTo(fromDecimal.SunPitchDegrees).Within(0.0001f));
            Assert.That(fromGameTime.SunIntensity, Is.EqualTo(fromDecimal.SunIntensity).Within(0.0001f));
        }

        [Test]
        public void Evaluate_MiddayHasHigherSunPitchAndIntensityThanDuskAndNight()
        {
            DayTimeLightingSnapshot midday = DayTimeLightingEvaluator.Evaluate(12.5, false);
            DayTimeLightingSnapshot dusk = DayTimeLightingEvaluator.Evaluate(19.75, false);
            DayTimeLightingSnapshot night = DayTimeLightingEvaluator.Evaluate(21.5, false);

            Assert.That(midday.SunPitchDegrees, Is.GreaterThan(dusk.SunPitchDegrees));
            Assert.That(midday.SunPitchDegrees, Is.GreaterThan(night.SunPitchDegrees));
            Assert.That(midday.SunIntensity, Is.GreaterThan(dusk.SunIntensity));
            Assert.That(midday.SunIntensity, Is.GreaterThan(night.SunIntensity));
        }

        [Test]
        public void Evaluate_HeadlightsIntensity_MatchesDayDuskAndNightSchedule()
        {
            Assert.That(DayTimeLightingEvaluator.Evaluate(9.0, false).HeadlightsIntensity01, Is.EqualTo(0f));
            Assert.That(DayTimeLightingEvaluator.Evaluate(12.5, false).HeadlightsIntensity01, Is.EqualTo(0f));
            Assert.That(DayTimeLightingEvaluator.Evaluate(19.75, false).HeadlightsIntensity01, Is.GreaterThan(0f));

            for (double hour = 21.0; hour <= 22.0001; hour += 0.25)
            {
                DayTimeLightingSnapshot nightSnap = DayTimeLightingEvaluator.Evaluate(hour, false);
                Assert.That(
                    nightSnap.HeadlightsIntensity01,
                    Is.EqualTo(1.0f).Within(0.0001f),
                    $"A las {hour:F2}h los faros deben estar al 100% (1.0f).");
            }
        }

        [Test]
        public void Evaluate_RainyDay_ReducesSunIntensityBringsFogCloserAndAdvancesHeadlightsFrom1800()
        {
            DayTimeLightingSnapshot clearMidday = DayTimeLightingEvaluator.Evaluate(12.5, false);
            DayTimeLightingSnapshot rainyMidday = DayTimeLightingEvaluator.Evaluate(12.5, true);

            Assert.That(rainyMidday.SunIntensity, Is.LessThan(clearMidday.SunIntensity));
            Assert.That(rainyMidday.FogEndDistance, Is.LessThan(clearMidday.FogEndDistance));

            DayTimeLightingSnapshot clear1800 = DayTimeLightingEvaluator.Evaluate(18.0, false);
            DayTimeLightingSnapshot rainy1800 = DayTimeLightingEvaluator.Evaluate(18.0, true);
            Assert.That(rainy1800.HeadlightsIntensity01, Is.GreaterThan(clear1800.HeadlightsIntensity01));

            DayTimeLightingSnapshot clear1830 = DayTimeLightingEvaluator.Evaluate(18.5, false);
            DayTimeLightingSnapshot rainy1830 = DayTimeLightingEvaluator.Evaluate(18.5, true);
            Assert.That(rainy1830.HeadlightsIntensity01, Is.GreaterThan(clear1830.HeadlightsIntensity01));
            Assert.That(rainy1830.SunIntensity, Is.LessThan(clear1830.SunIntensity));
            Assert.That(rainy1830.FogEndDistance, Is.LessThan(clear1830.FogEndDistance));
        }

        [Test]
        public void Evaluate_MorningAndMidday_PreventBloomWashoutAndOverexposure()
        {
            double[] dayHours = { 9.0, 12.5 };
            for (int i = 0; i < dayHours.Length; i++)
            {
                double hour = dayHours[i];
                DayTimeLightingSnapshot snap = DayTimeLightingEvaluator.Evaluate(hour, false);

                Assert.That(snap.SunIntensity, Is.LessThanOrEqualTo(1.20f),
                    $"A las {hour:F2}h SunIntensity debe ser <= 1.20f.");
                Assert.That(snap.PostExposure, Is.LessThanOrEqualTo(0.0f),
                    $"A las {hour:F2}h PostExposure debe ser <= 0.0f.");
                Assert.That(snap.SkyboxSunIntensity, Is.LessThanOrEqualTo(0.55f),
                    $"A las {hour:F2}h SkyboxSunIntensity debe ser <= 0.55f.");
                Assert.That(snap.AmbientEquatorColor.R, Is.LessThanOrEqualTo(0.55f),
                    $"A las {hour:F2}h AmbientEquatorColor.R debe ser <= 0.55f.");
                Assert.That(snap.AmbientEquatorColor.G, Is.LessThanOrEqualTo(0.55f),
                    $"A las {hour:F2}h AmbientEquatorColor.G debe ser <= 0.55f.");
                Assert.That(snap.AmbientEquatorColor.B, Is.LessThanOrEqualTo(0.55f),
                    $"A las {hour:F2}h AmbientEquatorColor.B debe ser <= 0.55f.");
            }
        }

        [Test]
        public void Evaluate_GoldenHourAndDusk_HaveWarmPaletteWithoutVioletOrMagenta()
        {
            double[] duskHours = { 18.5, 19.75 };
            for (int i = 0; i < duskHours.Length; i++)
            {
                double hour = duskHours[i];
                DayTimeLightingSnapshot snap = DayTimeLightingEvaluator.Evaluate(hour, false);

                AssertWarmPalette(snap.SkyboxHorizonColor, $"Hour={hour:F2} SkyboxHorizonColor");
                AssertWarmPalette(snap.FogColor, $"Hour={hour:F2} FogColor");
                AssertWarmPalette(snap.AmbientEquatorColor, $"Hour={hour:F2} AmbientEquatorColor");
            }
        }

        [Test]
        public void Evaluate_BlueHourAndNight_HaveDeepBluePaletteWithoutPurpleTint()
        {
            double[] nightHours = { 20.25, 21.0, 22.0 };
            for (int i = 0; i < nightHours.Length; i++)
            {
                double hour = nightHours[i];
                DayTimeLightingSnapshot snap = DayTimeLightingEvaluator.Evaluate(hour, false);

                AssertBluePalette(snap.SkyboxZenithColor, $"Hour={hour:F2} SkyboxZenithColor");
                AssertBluePalette(snap.SkyboxHorizonColor, $"Hour={hour:F2} SkyboxHorizonColor");
                AssertBluePalette(snap.FogColor, $"Hour={hour:F2} FogColor");
                AssertBluePalette(snap.AmbientSkyColor, $"Hour={hour:F2} AmbientSkyColor");
            }
        }

        private static void AssertWarmPalette(LightingRgb rgb, string context)
        {
            Assert.That(rgb.R, Is.GreaterThan(rgb.G), $"{context}: se esperaba R > G.");
            Assert.That(rgb.G, Is.GreaterThanOrEqualTo(rgb.B), $"{context}: se esperaba G >= B.");
        }

        private static void AssertBluePalette(LightingRgb rgb, string context)
        {
            Assert.That(rgb.B, Is.GreaterThan(rgb.G), $"{context}: se esperaba B > G.");
            Assert.That(rgb.G, Is.GreaterThan(rgb.R), $"{context}: se esperaba G > R.");
        }

        private static void Assert15MinuteSweep(bool isRainyDay)
        {
            DayTimeLightingSnapshot? previous = null;

            for (int step = 0; step <= 52; step++)
            {
                double hour = 9.0 + (step * 0.25);
                DayTimeLightingSnapshot current = DayTimeLightingEvaluator.Evaluate(hour, isRainyDay);
                AssertSnapshotIsFinite(current, $"Hour={hour:F2}, Rainy={isRainyDay}");
                Assert.That(current.HourOfDay, Is.EqualTo(hour).Within(0.0001));
                Assert.That(current.HeadlightsIntensity01, Is.InRange(0f, 1f));
                Assert.That(current.FogStartDistance, Is.GreaterThan(0f));
                Assert.That(current.FogEndDistance, Is.GreaterThan(current.FogStartDistance));

                if (previous.HasValue)
                {
                    DayTimeLightingSnapshot prev = previous.Value;
                    Assert.That(Math.Abs(current.SunIntensity - prev.SunIntensity), Is.LessThan(0.35f),
                        $"Salto brusco de SunIntensity entre {prev.HourOfDay:F2} y {current.HourOfDay:F2}.");
                    Assert.That(Math.Abs(current.FogEndDistance - prev.FogEndDistance), Is.LessThan(65f),
                        $"Salto brusco de FogEndDistance entre {prev.HourOfDay:F2} y {current.HourOfDay:F2}.");
                    Assert.That(Math.Abs(current.HeadlightsIntensity01 - prev.HeadlightsIntensity01), Is.LessThanOrEqualTo(0.35f),
                        $"Salto brusco de HeadlightsIntensity01 entre {prev.HourOfDay:F2} y {current.HourOfDay:F2}.");
                }

                previous = current;
            }
        }

        private static void AssertSnapshotIsFinite(DayTimeLightingSnapshot snap, string context)
        {
            Assert.That(double.IsNaN(snap.HourOfDay) || double.IsInfinity(snap.HourOfDay), Is.False, $"{context}: HourOfDay");
            AssertFinite(snap.SunPitchDegrees, $"{context}: SunPitchDegrees");
            AssertFinite(snap.SunYawDegrees, $"{context}: SunYawDegrees");
            AssertFinite(snap.SunIntensity, $"{context}: SunIntensity");
            AssertRgbFinite(snap.SunColor, $"{context}: SunColor");
            AssertRgbFinite(snap.AmbientSkyColor, $"{context}: AmbientSkyColor");
            AssertRgbFinite(snap.AmbientEquatorColor, $"{context}: AmbientEquatorColor");
            AssertRgbFinite(snap.AmbientGroundColor, $"{context}: AmbientGroundColor");
            AssertRgbFinite(snap.SkyboxZenithColor, $"{context}: SkyboxZenithColor");
            AssertRgbFinite(snap.SkyboxHorizonColor, $"{context}: SkyboxHorizonColor");
            AssertRgbFinite(snap.SkyboxNadirColor, $"{context}: SkyboxNadirColor");
            AssertRgbFinite(snap.SkyboxSunColor, $"{context}: SkyboxSunColor");
            AssertFinite(snap.SkyboxSunIntensity, $"{context}: SkyboxSunIntensity");
            AssertRgbFinite(snap.FogColor, $"{context}: FogColor");
            AssertFinite(snap.FogStartDistance, $"{context}: FogStartDistance");
            AssertFinite(snap.FogEndDistance, $"{context}: FogEndDistance");
            AssertFinite(snap.PostExposure, $"{context}: PostExposure");
            AssertFinite(snap.HeadlightsIntensity01, $"{context}: HeadlightsIntensity01");
        }

        private static void AssertRgbFinite(LightingRgb rgb, string context)
        {
            AssertFinite(rgb.R, $"{context}.R");
            AssertFinite(rgb.G, $"{context}.G");
            AssertFinite(rgb.B, $"{context}.B");
        }

        private static void AssertFinite(float value, string label)
        {
            Assert.That(float.IsNaN(value) || float.IsInfinity(value), Is.False, $"Valor no finito en {label}: {value}");
        }
    }
}
