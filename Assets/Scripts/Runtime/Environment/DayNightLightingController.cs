using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CampusBusDriver.Core.Lighting;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.Environment
{
    /// <summary>
    /// Sincroniza la iluminación solar, ambiente, skybox procedural, niebla, exposición URP
    /// y faros del autobús con la hora del reloj de jornada (<see cref="ShiftSessionController"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class DayNightLightingController : MonoBehaviour
    {
        private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
        private static readonly int NadirColorId = Shader.PropertyToID("_NadirColor");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunIntensityId = Shader.PropertyToID("_SunIntensity");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");

        [SerializeField] private ShiftSessionController _sessionController;
        [SerializeField] private Light _sunLight;
        [SerializeField] private Material _skyboxTemplateMaterial;
        [SerializeField] private Volume _globalVolume;
        [SerializeField] private BusHeadlightsController _busHeadlights;
        [SerializeField] private StreetLightPoolController _streetLightPool;
        [SerializeField, Min(0.05f)] private float _updateIntervalSeconds = 0.5f;

        private Material _originalSkyboxMaterial;
        private Material _runtimeSkyboxMaterial;
        private VolumeProfile _runtimeVolumeProfile;
        private ColorAdjustments _colorAdjustments;
        private float _elapsedSinceUpdate;
        private double _lastAppliedHour = double.NaN;
        private float _lastAppliedPostExposure = float.NaN;
        private bool _lastAppliedRainy;

        /// <summary>Última instantánea de iluminación aplicada.</summary>
        public DayTimeLightingSnapshot CurrentSnapshot { get; private set; }

        /// <summary>
        /// Inyecta referencias explícitamente para pruebas unitarias o configuración programática.
        /// </summary>
        public void ConfigureForTest(
            ShiftSessionController sessionController,
            Light sunLight,
            Material skyboxTemplateMaterial,
            Volume globalVolume,
            BusHeadlightsController busHeadlights,
            StreetLightPoolController streetLightPool = null)
        {
            _sessionController = sessionController;
            _sunLight = sunLight;
            _skyboxTemplateMaterial = skyboxTemplateMaterial;
            _globalVolume = globalVolume;
            _busHeadlights = busHeadlights;
            _streetLightPool = streetLightPool;
            _colorAdjustments = null;
            _lastAppliedPostExposure = float.NaN;
        }

        private void Start()
        {
            ResolveMissingReferences();

            if (Application.isPlaying)
            {
                _originalSkyboxMaterial = RenderSettings.skybox;

                if (_skyboxTemplateMaterial != null)
                {
                    _runtimeSkyboxMaterial = new Material(_skyboxTemplateMaterial)
                    {
                        name = _skyboxTemplateMaterial.name + "_Runtime"
                    };
                    RenderSettings.skybox = _runtimeSkyboxMaterial;
                }

                if (_globalVolume != null && _globalVolume.sharedProfile != null)
                {
                    _runtimeVolumeProfile = Instantiate(_globalVolume.sharedProfile);
                    _globalVolume.profile = _runtimeVolumeProfile;
                }
            }

            double initialHour = 12.0;
            if (_sessionController != null)
            {
                GameTime start = _sessionController.ActiveSchedule.Start;
                initialHour = start.Hours + start.Minutes / 60.0;
            }

            ApplyForHour(initialHour, IsRainyDayActive());
        }

        private void OnDestroy()
        {
            if (_runtimeSkyboxMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_runtimeSkyboxMaterial);
                }
                else
                {
                    DestroyImmediate(_runtimeSkyboxMaterial);
                }

                _runtimeSkyboxMaterial = null;
            }

            if (_originalSkyboxMaterial != null)
            {
                RenderSettings.skybox = _originalSkyboxMaterial;
                _originalSkyboxMaterial = null;
            }

            if (_runtimeVolumeProfile != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_runtimeVolumeProfile);
                }
                else
                {
                    DestroyImmediate(_runtimeVolumeProfile);
                }

                _runtimeVolumeProfile = null;
            }

            _colorAdjustments = null;
        }

        private void Update()
        {
            if (_sessionController == null || _sessionController.Clock == null)
            {
                return;
            }

            _elapsedSinceUpdate += Time.deltaTime;
            if (_elapsedSinceUpdate < _updateIntervalSeconds)
            {
                return;
            }

            _elapsedSinceUpdate = 0f;

            ShiftClock clock = _sessionController.Clock;
            GameTime start = clock.Schedule.Start;
            double hour = start.Hours + (start.Minutes + clock.ElapsedGameMinutes) / 60.0;
            bool isRainy = IsRainyDayActive();

            if (double.IsNaN(_lastAppliedHour) ||
                Math.Abs(hour - _lastAppliedHour) >= 0.002 ||
                isRainy != _lastAppliedRainy)
            {
                ApplyForHour(hour, isRainy);
            }
        }

        /// <summary>
        /// Evalúa y aplica toda la iluminación de la escena para la hora del día indicada.
        /// </summary>
        public void ApplyForHour(double hourOfDay, bool isRainyDay = false)
        {
            DayTimeLightingSnapshot snap = DayTimeLightingEvaluator.Evaluate(hourOfDay, isRainyDay);
            CurrentSnapshot = snap;
            _lastAppliedHour = hourOfDay;
            _lastAppliedRainy = isRainyDay;

            if (_sunLight != null)
            {
                _sunLight.transform.rotation = Quaternion.Euler(snap.SunPitchDegrees, snap.SunYawDegrees, 0f);
                _sunLight.color = ToColor(snap.SunColor);
                _sunLight.intensity = snap.SunIntensity;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ToColor(snap.AmbientSkyColor);
            RenderSettings.ambientEquatorColor = ToColor(snap.AmbientEquatorColor);
            RenderSettings.ambientGroundColor = ToColor(snap.AmbientGroundColor);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = ToColor(snap.FogColor);
            RenderSettings.fogStartDistance = snap.FogStartDistance;
            RenderSettings.fogEndDistance = snap.FogEndDistance;

            Material activeSkybox = _runtimeSkyboxMaterial != null ? _runtimeSkyboxMaterial : _skyboxTemplateMaterial;
            if (activeSkybox != null)
            {
                if (activeSkybox.HasProperty(ZenithColorId))
                {
                    activeSkybox.SetColor(ZenithColorId, ToColor(snap.SkyboxZenithColor));
                }

                if (activeSkybox.HasProperty(HorizonColorId))
                {
                    activeSkybox.SetColor(HorizonColorId, ToColor(snap.SkyboxHorizonColor));
                }

                if (activeSkybox.HasProperty(NadirColorId))
                {
                    activeSkybox.SetColor(NadirColorId, ToColor(snap.SkyboxNadirColor));
                }

                if (activeSkybox.HasProperty(SunColorId))
                {
                    activeSkybox.SetColor(SunColorId, ToColor(snap.SkyboxSunColor));
                }

                if (activeSkybox.HasProperty(SunIntensityId))
                {
                    activeSkybox.SetFloat(SunIntensityId, snap.SkyboxSunIntensity);
                }

                if (_sunLight != null && activeSkybox.HasProperty(SunDirId))
                {
                    activeSkybox.SetVector(SunDirId, -_sunLight.transform.forward);
                }
            }

            ApplyPostExposure(snap.PostExposure);
            _busHeadlights?.SetNightFactor(snap.HeadlightsIntensity01);
            _streetLightPool?.SetNightFactor(snap.HeadlightsIntensity01);
        }

        private void ResolveMissingReferences()
        {
            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_busHeadlights == null)
            {
                _busHeadlights = FindAnyObjectByType<BusHeadlightsController>();
            }

            if (_streetLightPool == null)
            {
                _streetLightPool = FindAnyObjectByType<StreetLightPoolController>();
            }

            if (_globalVolume == null)
            {
                _globalVolume = FindAnyObjectByType<Volume>();
            }

            if (_sunLight == null)
            {
                _sunLight = ResolveDirectionalLight();
            }

            if (_skyboxTemplateMaterial == null)
            {
                _skyboxTemplateMaterial = RenderSettings.skybox;
            }
        }

        private static Light ResolveDirectionalLight()
        {
            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            {
                return RenderSettings.sun;
            }

            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    return lights[i];
                }
            }

            return null;
        }

        private void ApplyPostExposure(float postExposure)
        {
            if (_colorAdjustments == null)
            {
                VolumeProfile activeProfile = _runtimeVolumeProfile != null
                    ? _runtimeVolumeProfile
                    : (_globalVolume != null
                        ? (Application.isPlaying ? _globalVolume.profile : _globalVolume.sharedProfile)
                        : null);

                if (activeProfile != null)
                {
                    activeProfile.TryGet(out _colorAdjustments);
                }
            }

            if (_colorAdjustments != null &&
                (float.IsNaN(_lastAppliedPostExposure) || Mathf.Abs(postExposure - _lastAppliedPostExposure) >= 0.01f))
            {
                _colorAdjustments.postExposure.Override(postExposure);
                _lastAppliedPostExposure = postExposure;
            }
        }

        private bool IsRainyDayActive()
        {
            return _sessionController != null &&
                   _sessionController.ActiveDailyEvent != null &&
                   string.Equals(_sessionController.ActiveDailyEvent.Id, "RAINY_DAY", StringComparison.OrdinalIgnoreCase);
        }

        private static Color ToColor(LightingRgb rgb)
        {
            return new Color(rgb.R, rgb.G, rgb.B, 1f);
        }
    }
}
