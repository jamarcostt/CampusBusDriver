namespace CampusBusDriver.Core.Lighting
{
    /// <summary>
    /// Instantánea inmutable de los parámetros de iluminación, cielo, niebla y faros para una hora del día.
    /// </summary>
    public readonly struct DayTimeLightingSnapshot
    {
        /// <summary>Hora del día en formato decimal [0.0, 24.0].</summary>
        public double HourOfDay { get; }

        /// <summary>Elevación solar o lunar en grados.</summary>
        public float SunPitchDegrees { get; }

        /// <summary>Azimut solar o lunar en grados.</summary>
        public float SunYawDegrees { get; }

        /// <summary>Intensidad de la luz direccional principal.</summary>
        public float SunIntensity { get; }

        /// <summary>Color de la luz direccional principal.</summary>
        public LightingRgb SunColor { get; }

        /// <summary>Color ambiente superior (cielo).</summary>
        public LightingRgb AmbientSkyColor { get; }

        /// <summary>Color ambiente ecuatorial (horizonte).</summary>
        public LightingRgb AmbientEquatorColor { get; }

        /// <summary>Color ambiente inferior (suelo).</summary>
        public LightingRgb AmbientGroundColor { get; }

        /// <summary>Color del cenit en el skybox procedural.</summary>
        public LightingRgb SkyboxZenithColor { get; }

        /// <summary>Color del horizonte en el skybox procedural.</summary>
        public LightingRgb SkyboxHorizonColor { get; }

        /// <summary>Color del nadir en el skybox procedural.</summary>
        public LightingRgb SkyboxNadirColor { get; }

        /// <summary>Color del disco solar o halo en el skybox.</summary>
        public LightingRgb SkyboxSunColor { get; }

        /// <summary>Intensidad del disco solar o halo en el skybox.</summary>
        public float SkyboxSunIntensity { get; }

        /// <summary>Color de la niebla atmosférica.</summary>
        public LightingRgb FogColor { get; }

        /// <summary>Distancia de inicio de la niebla lineal.</summary>
        public float FogStartDistance { get; }

        /// <summary>Distancia de fin de la niebla lineal.</summary>
        public float FogEndDistance { get; }

        /// <summary>Compensación de exposición en postprocesado.</summary>
        public float PostExposure { get; }

        /// <summary>Intensidad normalizada [0, 1] de los faros del autobús.</summary>
        public float HeadlightsIntensity01 { get; }

        /// <summary>Indica si la iluminación corresponde a crepúsculo o noche.</summary>
        public bool IsNightOrDusk => HeadlightsIntensity01 >= 0.25f || HourOfDay >= 19.25;

        /// <summary>
        /// Crea una instantánea inmutable de iluminación diurna/nocturna.
        /// </summary>
        public DayTimeLightingSnapshot(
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
}
