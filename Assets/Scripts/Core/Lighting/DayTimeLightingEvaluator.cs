using System;
using CampusBusDriver.Core.Shift;

namespace CampusBusDriver.Core.Lighting
{
    /// <summary>
    /// Evalúa la iluminación atmosférica, solar, de niebla y faros en función de la hora del día
    /// mediante interpolación suave entre keyframes calibrados para la estética low-poly de Cáceres.
    /// </summary>
    public static class DayTimeLightingEvaluator
    {
        private readonly struct Keyframe
        {
            public readonly double HourOfDay;
            public readonly float SunPitchDegrees;
            public readonly float SunYawDegrees;
            public readonly float SunIntensity;
            public readonly LightingRgb SunColor;
            public readonly LightingRgb AmbientSkyColor;
            public readonly LightingRgb AmbientEquatorColor;
            public readonly LightingRgb AmbientGroundColor;
            public readonly LightingRgb SkyboxZenithColor;
            public readonly LightingRgb SkyboxHorizonColor;
            public readonly LightingRgb SkyboxNadirColor;
            public readonly LightingRgb SkyboxSunColor;
            public readonly float SkyboxSunIntensity;
            public readonly LightingRgb FogColor;
            public readonly float FogStartDistance;
            public readonly float FogEndDistance;
            public readonly float PostExposure;
            public readonly float HeadlightsIntensity01;

            public Keyframe(
                double hourOfDay,
                float sunPitchDegrees,
                float sunYawDegrees,
                float sunIntensity,
                LightingRgb sunColor,
                LightingRgb ambientSkyColor,
                LightingRgb ambientEquatorColor,
                LightingRgb ambientGroundColor,
                LightingRgb skyboxZenithColor,
                LightingRgb skyboxHorizonColor,
                LightingRgb skyboxNadirColor,
                LightingRgb skyboxSunColor,
                float skyboxSunIntensity,
                LightingRgb fogColor,
                float fogStartDistance,
                float fogEndDistance,
                float postExposure,
                float headlightsIntensity01)
            {
                HourOfDay = hourOfDay;
                SunPitchDegrees = sunPitchDegrees;
                SunYawDegrees = sunYawDegrees;
                SunIntensity = sunIntensity;
                SunColor = sunColor;
                AmbientSkyColor = ambientSkyColor;
                AmbientEquatorColor = ambientEquatorColor;
                AmbientGroundColor = ambientGroundColor;
                SkyboxZenithColor = skyboxZenithColor;
                SkyboxHorizonColor = skyboxHorizonColor;
                SkyboxNadirColor = skyboxNadirColor;
                SkyboxSunColor = skyboxSunColor;
                SkyboxSunIntensity = skyboxSunIntensity;
                FogColor = fogColor;
                FogStartDistance = fogStartDistance;
                FogEndDistance = fogEndDistance;
                PostExposure = postExposure;
                HeadlightsIntensity01 = headlightsIntensity01;
            }
        }

        private static readonly Keyframe[] Keyframes =
        {
            // 09:00 - Mañana fresca
            new Keyframe(
                hourOfDay: 9.0,
                sunPitchDegrees: 30f,
                sunYawDegrees: 95f,
                sunIntensity: 0.96f,
                sunColor: new LightingRgb(1.00f, 0.94f, 0.84f),
                ambientSkyColor: new LightingRgb(0.34f, 0.45f, 0.58f),
                ambientEquatorColor: new LightingRgb(0.42f, 0.44f, 0.46f),
                ambientGroundColor: new LightingRgb(0.20f, 0.19f, 0.17f),
                skyboxZenithColor: new LightingRgb(0.16f, 0.39f, 0.74f),
                skyboxHorizonColor: new LightingRgb(0.62f, 0.74f, 0.84f),
                skyboxNadirColor: new LightingRgb(0.24f, 0.27f, 0.31f),
                skyboxSunColor: new LightingRgb(1.00f, 0.93f, 0.78f),
                skyboxSunIntensity: 0.44f,
                fogColor: new LightingRgb(0.66f, 0.73f, 0.79f),
                fogStartDistance: 290f,
                fogEndDistance: 950f,
                postExposure: -0.12f,
                headlightsIntensity01: 0f),

            // 12:30 - Mediodía
            new Keyframe(
                hourOfDay: 12.5,
                sunPitchDegrees: 60f,
                sunYawDegrees: 165f,
                sunIntensity: 1.14f,
                sunColor: new LightingRgb(1.00f, 0.97f, 0.91f),
                ambientSkyColor: new LightingRgb(0.32f, 0.46f, 0.64f),
                ambientEquatorColor: new LightingRgb(0.43f, 0.46f, 0.50f),
                ambientGroundColor: new LightingRgb(0.21f, 0.20f, 0.18f),
                skyboxZenithColor: new LightingRgb(0.12f, 0.35f, 0.76f),
                skyboxHorizonColor: new LightingRgb(0.58f, 0.73f, 0.86f),
                skyboxNadirColor: new LightingRgb(0.25f, 0.28f, 0.32f),
                skyboxSunColor: new LightingRgb(1.00f, 0.96f, 0.86f),
                skyboxSunIntensity: 0.48f,
                fogColor: new LightingRgb(0.64f, 0.73f, 0.82f),
                fogStartDistance: 310f,
                fogEndDistance: 950f,
                postExposure: -0.08f,
                headlightsIntensity01: 0f),

            // 16:30 - Tarde clara
            new Keyframe(
                hourOfDay: 16.5,
                sunPitchDegrees: 34f,
                sunYawDegrees: 235f,
                sunIntensity: 1.02f,
                sunColor: new LightingRgb(1.00f, 0.90f, 0.74f),
                ambientSkyColor: new LightingRgb(0.33f, 0.42f, 0.54f),
                ambientEquatorColor: new LightingRgb(0.46f, 0.44f, 0.40f),
                ambientGroundColor: new LightingRgb(0.21f, 0.18f, 0.15f),
                skyboxZenithColor: new LightingRgb(0.16f, 0.35f, 0.66f),
                skyboxHorizonColor: new LightingRgb(0.72f, 0.70f, 0.64f),
                skyboxNadirColor: new LightingRgb(0.24f, 0.24f, 0.25f),
                skyboxSunColor: new LightingRgb(1.00f, 0.86f, 0.62f),
                skyboxSunIntensity: 0.48f,
                fogColor: new LightingRgb(0.68f, 0.67f, 0.63f),
                fogStartDistance: 280f,
                fogEndDistance: 920f,
                postExposure: -0.10f,
                headlightsIntensity01: 0f),

            // 18:30 - Hora dorada
            new Keyframe(
                hourOfDay: 18.5,
                sunPitchDegrees: 15f,
                sunYawDegrees: 262f,
                sunIntensity: 0.84f,
                sunColor: new LightingRgb(1.00f, 0.74f, 0.42f),
                ambientSkyColor: new LightingRgb(0.26f, 0.35f, 0.48f),
                ambientEquatorColor: new LightingRgb(0.48f, 0.37f, 0.26f),
                ambientGroundColor: new LightingRgb(0.19f, 0.15f, 0.12f),
                skyboxZenithColor: new LightingRgb(0.12f, 0.26f, 0.48f),
                skyboxHorizonColor: new LightingRgb(0.84f, 0.56f, 0.30f),
                skyboxNadirColor: new LightingRgb(0.20f, 0.17f, 0.15f),
                skyboxSunColor: new LightingRgb(1.00f, 0.72f, 0.36f),
                skyboxSunIntensity: 0.58f,
                fogColor: new LightingRgb(0.62f, 0.48f, 0.34f),
                fogStartDistance: 230f,
                fogEndDistance: 820f,
                postExposure: -0.12f,
                headlightsIntensity01: 0.20f),

            // 19:45 - Atardecer / Crepúsculo
            new Keyframe(
                hourOfDay: 19.75,
                sunPitchDegrees: 5f,
                sunYawDegrees: 276f,
                sunIntensity: 0.40f,
                sunColor: new LightingRgb(0.98f, 0.62f, 0.30f),
                ambientSkyColor: new LightingRgb(0.14f, 0.22f, 0.34f),
                ambientEquatorColor: new LightingRgb(0.36f, 0.27f, 0.20f),
                ambientGroundColor: new LightingRgb(0.13f, 0.12f, 0.11f),
                skyboxZenithColor: new LightingRgb(0.07f, 0.15f, 0.28f),
                skyboxHorizonColor: new LightingRgb(0.74f, 0.44f, 0.22f),
                skyboxNadirColor: new LightingRgb(0.12f, 0.12f, 0.14f),
                skyboxSunColor: new LightingRgb(1.00f, 0.58f, 0.24f),
                skyboxSunIntensity: 0.42f,
                fogColor: new LightingRgb(0.36f, 0.29f, 0.24f),
                fogStartDistance: 180f,
                fogEndDistance: 700f,
                postExposure: -0.14f,
                headlightsIntensity01: 0.70f),

            // 20:15 - Hora azul pizarra
            new Keyframe(
                hourOfDay: 20.25,
                sunPitchDegrees: 14f,
                sunYawDegrees: 210f,
                sunIntensity: 0.26f,
                sunColor: new LightingRgb(0.62f, 0.74f, 0.88f),
                ambientSkyColor: new LightingRgb(0.10f, 0.16f, 0.26f),
                ambientEquatorColor: new LightingRgb(0.15f, 0.21f, 0.29f),
                ambientGroundColor: new LightingRgb(0.09f, 0.11f, 0.14f),
                skyboxZenithColor: new LightingRgb(0.04f, 0.09f, 0.18f),
                skyboxHorizonColor: new LightingRgb(0.14f, 0.22f, 0.31f),
                skyboxNadirColor: new LightingRgb(0.06f, 0.09f, 0.13f),
                skyboxSunColor: new LightingRgb(0.60f, 0.72f, 0.86f),
                skyboxSunIntensity: 0.14f,
                fogColor: new LightingRgb(0.11f, 0.17f, 0.25f),
                fogStartDistance: 160f,
                fogEndDistance: 650f,
                postExposure: -0.14f,
                headlightsIntensity01: 0.90f),

            // 21:00 - Inicio noche (luna suave y ambiente nocturno legible)
            new Keyframe(
                hourOfDay: 21.0,
                sunPitchDegrees: 25f,
                sunYawDegrees: 140f,
                sunIntensity: 0.28f,
                sunColor: new LightingRgb(0.62f, 0.76f, 0.92f),
                ambientSkyColor: new LightingRgb(0.08f, 0.14f, 0.23f),
                ambientEquatorColor: new LightingRgb(0.11f, 0.17f, 0.25f),
                ambientGroundColor: new LightingRgb(0.08f, 0.11f, 0.15f),
                skyboxZenithColor: new LightingRgb(0.02f, 0.05f, 0.12f),
                skyboxHorizonColor: new LightingRgb(0.06f, 0.12f, 0.20f),
                skyboxNadirColor: new LightingRgb(0.04f, 0.07f, 0.11f),
                skyboxSunColor: new LightingRgb(0.64f, 0.78f, 0.94f),
                skyboxSunIntensity: 0.10f,
                fogColor: new LightingRgb(0.05f, 0.10f, 0.17f),
                fogStartDistance: 150f,
                fogEndDistance: 620f,
                postExposure: -0.12f,
                headlightsIntensity01: 1.0f),

            // 22:00 - Noche
            new Keyframe(
                hourOfDay: 22.0,
                sunPitchDegrees: 32f,
                sunYawDegrees: 155f,
                sunIntensity: 0.26f,
                sunColor: new LightingRgb(0.60f, 0.74f, 0.90f),
                ambientSkyColor: new LightingRgb(0.07f, 0.13f, 0.21f),
                ambientEquatorColor: new LightingRgb(0.10f, 0.16f, 0.23f),
                ambientGroundColor: new LightingRgb(0.08f, 0.11f, 0.14f),
                skyboxZenithColor: new LightingRgb(0.02f, 0.05f, 0.11f),
                skyboxHorizonColor: new LightingRgb(0.05f, 0.11f, 0.18f),
                skyboxNadirColor: new LightingRgb(0.04f, 0.06f, 0.10f),
                skyboxSunColor: new LightingRgb(0.62f, 0.76f, 0.92f),
                skyboxSunIntensity: 0.09f,
                fogColor: new LightingRgb(0.05f, 0.09f, 0.16f),
                fogStartDistance: 145f,
                fogEndDistance: 600f,
                postExposure: -0.14f,
                headlightsIntensity01: 1.0f)
        };

        /// <summary>
        /// Evalúa la iluminación para una hora decimal dada en [0.0, 24.0].
        /// Valores <c>NaN</c> o infinitos realizan fallback seguro a las 12:00.
        /// </summary>
        public static DayTimeLightingSnapshot Evaluate(double hourOfDay, bool isRainyDay = false)
        {
            double clampedHour = SanitizeHour(hourOfDay);
            DayTimeLightingSnapshot baseSnapshot = EvaluateKeyframes(clampedHour);
            return isRainyDay ? ApplyRainyModulator(baseSnapshot, clampedHour) : baseSnapshot;
        }

        /// <summary>
        /// Evalúa la iluminación a partir de un <see cref="GameTime"/> del turno.
        /// </summary>
        public static DayTimeLightingSnapshot Evaluate(GameTime gameTime, bool isRainyDay = false)
        {
            double hourOfDay = gameTime.Hours + (gameTime.Minutes / 60.0);
            return Evaluate(hourOfDay, isRainyDay);
        }

        private static double SanitizeHour(double hourOfDay)
        {
            if (double.IsNaN(hourOfDay) || double.IsInfinity(hourOfDay))
            {
                return 12.0;
            }

            if (hourOfDay < 0.0)
            {
                return 0.0;
            }

            if (hourOfDay > 24.0)
            {
                return 24.0;
            }

            return hourOfDay;
        }

        private static DayTimeLightingSnapshot EvaluateKeyframes(double hourOfDay)
        {
            if (hourOfDay <= Keyframes[0].HourOfDay)
            {
                return FromKeyframe(hourOfDay, Keyframes[0]);
            }

            int lastIndex = Keyframes.Length - 1;
            if (hourOfDay >= Keyframes[lastIndex].HourOfDay)
            {
                return FromKeyframe(hourOfDay, Keyframes[lastIndex]);
            }

            for (int i = 0; i < lastIndex; i++)
            {
                Keyframe a = Keyframes[i];
                Keyframe b = Keyframes[i + 1];
                if (hourOfDay <= b.HourOfDay)
                {
                    double span = b.HourOfDay - a.HourOfDay;
                    float linearT = span > 0.0 ? (float)((hourOfDay - a.HourOfDay) / span) : 0f;
                    float smoothT = SmoothStep01(linearT);
                    return Interpolate(hourOfDay, a, b, smoothT);
                }
            }

            return FromKeyframe(hourOfDay, Keyframes[lastIndex]);
        }

        private static DayTimeLightingSnapshot FromKeyframe(double hourOfDay, Keyframe k)
        {
            return new DayTimeLightingSnapshot(
                hourOfDay,
                k.SunPitchDegrees,
                k.SunYawDegrees,
                k.SunIntensity,
                k.SunColor,
                k.AmbientSkyColor,
                k.AmbientEquatorColor,
                k.AmbientGroundColor,
                k.SkyboxZenithColor,
                k.SkyboxHorizonColor,
                k.SkyboxNadirColor,
                k.SkyboxSunColor,
                k.SkyboxSunIntensity,
                k.FogColor,
                k.FogStartDistance,
                k.FogEndDistance,
                k.PostExposure,
                k.HeadlightsIntensity01);
        }

        private static DayTimeLightingSnapshot Interpolate(double hourOfDay, Keyframe a, Keyframe b, float t)
        {
            return new DayTimeLightingSnapshot(
                hourOfDay,
                LerpFloat(a.SunPitchDegrees, b.SunPitchDegrees, t),
                LerpFloat(a.SunYawDegrees, b.SunYawDegrees, t),
                LerpFloat(a.SunIntensity, b.SunIntensity, t),
                LightingRgb.Lerp(a.SunColor, b.SunColor, t),
                LightingRgb.Lerp(a.AmbientSkyColor, b.AmbientSkyColor, t),
                LightingRgb.Lerp(a.AmbientEquatorColor, b.AmbientEquatorColor, t),
                LightingRgb.Lerp(a.AmbientGroundColor, b.AmbientGroundColor, t),
                LightingRgb.Lerp(a.SkyboxZenithColor, b.SkyboxZenithColor, t),
                LightingRgb.Lerp(a.SkyboxHorizonColor, b.SkyboxHorizonColor, t),
                LightingRgb.Lerp(a.SkyboxNadirColor, b.SkyboxNadirColor, t),
                LightingRgb.Lerp(a.SkyboxSunColor, b.SkyboxSunColor, t),
                LerpFloat(a.SkyboxSunIntensity, b.SkyboxSunIntensity, t),
                LightingRgb.Lerp(a.FogColor, b.FogColor, t),
                LerpFloat(a.FogStartDistance, b.FogStartDistance, t),
                LerpFloat(a.FogEndDistance, b.FogEndDistance, t),
                LerpFloat(a.PostExposure, b.PostExposure, t),
                LerpFloat(a.HeadlightsIntensity01, b.HeadlightsIntensity01, t));
        }

        private static DayTimeLightingSnapshot ApplyRainyModulator(DayTimeLightingSnapshot snapshot, double hourOfDay)
        {
            float sunIntensity = snapshot.SunIntensity * 0.72f;
            float skyboxSunIntensity = snapshot.SkyboxSunIntensity * 0.72f;
            float fogEndDistance = Math.Max(420f, snapshot.FogEndDistance * 0.80f);

            float headlights = snapshot.HeadlightsIntensity01;
            if (hourOfDay >= 18.0)
            {
                headlights = Clamp01(headlights + 0.30f);
            }

            return new DayTimeLightingSnapshot(
                snapshot.HourOfDay,
                snapshot.SunPitchDegrees,
                snapshot.SunYawDegrees,
                sunIntensity,
                DesaturateToRainyBlueGrey(snapshot.SunColor, 0.25f),
                DesaturateToRainyBlueGrey(snapshot.AmbientSkyColor, 0.35f),
                DesaturateToRainyBlueGrey(snapshot.AmbientEquatorColor, 0.35f),
                snapshot.AmbientGroundColor,
                DesaturateToRainyBlueGrey(snapshot.SkyboxZenithColor, 0.45f),
                DesaturateToRainyBlueGrey(snapshot.SkyboxHorizonColor, 0.45f),
                DesaturateToRainyBlueGrey(snapshot.SkyboxNadirColor, 0.40f),
                DesaturateToRainyBlueGrey(snapshot.SkyboxSunColor, 0.30f),
                skyboxSunIntensity,
                DesaturateToRainyBlueGrey(snapshot.FogColor, 0.45f),
                snapshot.FogStartDistance,
                fogEndDistance,
                snapshot.PostExposure,
                headlights);
        }

        private static LightingRgb DesaturateToRainyBlueGrey(LightingRgb color, float amount)
        {
            float luminance = (color.R * 0.299f) + (color.G * 0.587f) + (color.B * 0.114f);
            var rainyBlueGrey = new LightingRgb(
                (luminance * 0.88f) + 0.04f,
                (luminance * 0.92f) + 0.05f,
                (luminance * 1.02f) + 0.07f);
            return LightingRgb.Lerp(color, rainyBlueGrey, amount);
        }

        private static float SmoothStep01(float t)
        {
            float clamped = Clamp01(t);
            return clamped * clamped * (3f - (2f * clamped));
        }

        private static float LerpFloat(float a, float b, float t) => a + ((b - a) * t);

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }
    }
}
