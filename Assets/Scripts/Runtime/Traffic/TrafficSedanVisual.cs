using System;
using CampusBusDriver.Core.Traffic.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Controlador visual de un sedán de tráfico: aplica color de carrocería sin instanciar
    /// materiales, anima rodadura/dirección de ruedas, luces de freno/intermitentes y sombras por LOD.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrafficSedanVisual : MonoBehaviour
    {
        public const float WheelRadiusMeters = 0.32f;
        public const float ShadowDisableDistanceMeters = 90f;
        public const float TurnSignalBlinkIntervalSeconds = 0.45f;

        /// <summary>
        /// Paleta urbana de 8 tonos discretos para la carrocería de los vehículos de tráfico.
        /// </summary>
        public static readonly Color[] UrbanColorPalette =
        {
            new Color32(0xED, 0xEA, 0xE2, 255), // #EDEAE2 Blanco cálido
            new Color32(0xB7, 0xBD, 0xC2, 255), // #B7BDC2 Plata urbano
            new Color32(0x46, 0x4B, 0x52, 255), // #464B52 Grafito
            new Color32(0x2B, 0x4C, 0x73, 255), // #2B4C73 Azul pizarra
            new Color32(0x9E, 0x2F, 0x34, 255), // #9E2F34 Rojo granate
            new Color32(0x2F, 0x69, 0x4B, 255), // #2F694B Verde bosque
            new Color32(0xC9, 0x9A, 0x3A, 255), // #C99A3A Ocre
            new Color32(0x5C, 0x95, 0xB8, 255)  // #5C95B8 Azul claro
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color BrakeIdleBaseColor = new Color(0.42f, 0.02f, 0.02f, 1f);
        private static readonly Color BrakeIdleEmission = new Color(0.30f, 0.005f, 0.005f, 1f);
        private static readonly Color BrakeActiveBaseColor = new Color(1.0f, 0.03f, 0.03f, 1f);
        private static readonly Color BrakeActiveEmission = new Color(2.2f, 0.01f, 0.01f, 1f);
        private static readonly Color SignalIdleBaseColor = new Color(0.42f, 0.24f, 0.03f, 1f);
        private static readonly Color SignalIdleEmission = new Color(0.08f, 0.04f, 0.005f, 1f);
        private static readonly Color SignalActiveBaseColor = new Color(1.0f, 0.68f, 0.05f, 1f);
        private static readonly Color SignalActiveEmission = new Color(2.4f, 1.35f, 0.05f, 1f);

        [Header("Renderers")]
        [SerializeField] private Renderer[] _bodyPaintRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] _shadowCasterRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] _brakeLightRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] _leftTurnSignalRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] _rightTurnSignalRenderers = Array.Empty<Renderer>();

        [Header("Shared Materials (SRP Batcher)")]
        [SerializeField] private Material[] _bodyPaletteMaterials = Array.Empty<Material>();
        [SerializeField] private Material _brakeIdleMaterial;
        [SerializeField] private Material _brakeActiveMaterial;
        [SerializeField] private Material _signalIdleMaterial;
        [SerializeField] private Material _signalActiveMaterial;

        [Header("Wheels & Steering Pivots")]
        [SerializeField] private Transform _wheelFL;
        [SerializeField] private Transform _wheelFR;
        [SerializeField] private Transform _wheelRL;
        [SerializeField] private Transform _wheelRR;
        [SerializeField] private Transform _steerPivotFL;
        [SerializeField] private Transform _steerPivotFR;

        private MaterialPropertyBlock _propertyBlock;
        private float _wheelRollDegrees;
        private float _blinkTimer;
        private bool _blinkPhaseOn;
        private bool? _shadowsEnabled;
        private bool _hasBrakeStateCache;
        private bool _lastBrakeOn;
        private bool _hasLeftSignalCache;
        private bool _lastLeftSignalOn;
        private bool _hasRightSignalCache;
        private bool _lastRightSignalOn;
        private int _appliedColorIndex = -1;

        public int AppliedColorIndex => _appliedColorIndex;
        public bool ShadowsEnabled => _shadowsEnabled ?? true;
        public Material[] BodyPaletteMaterials => _bodyPaletteMaterials;
        public Material BrakeIdleMaterial => _brakeIdleMaterial;
        public Material BrakeActiveMaterial => _brakeActiveMaterial;
        public Material SignalIdleMaterial => _signalIdleMaterial;
        public Material SignalActiveMaterial => _signalActiveMaterial;

        private MaterialPropertyBlock GetPropertyBlock()
        {
            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            return _propertyBlock;
        }

        /// <summary>
        /// Reinicia temporizadores y cachés visuales al reutilizar el sedán desde el pool.
        /// </summary>
        public void ResetVisualState()
        {
            _blinkTimer = 0f;
            _blinkPhaseOn = false;
            _hasBrakeStateCache = false;
            _lastBrakeOn = false;
            _hasLeftSignalCache = false;
            _lastLeftSignalOn = false;
            _hasRightSignalCache = false;
            _lastRightSignalOn = false;
            _wheelRollDegrees = 0f;
            _shadowsEnabled = null;
        }

        /// <summary>
        /// Aplica un color de paleta mediante materiales compartidos compatibles con SRP Batcher
        /// o mediante <see cref="MaterialPropertyBlock"/> como fallback si no hay materiales asignados.
        /// </summary>
        public void ApplyColorIndex(int colorIndex)
        {
            int validMaterialCount = 0;
            if (_bodyPaletteMaterials != null)
            {
                for (int i = 0; i < _bodyPaletteMaterials.Length; i++)
                {
                    if (_bodyPaletteMaterials[i] != null)
                    {
                        validMaterialCount++;
                    }
                }
            }

            if (validMaterialCount > 0)
            {
                int normalizedPaletteIndex = ((colorIndex % validMaterialCount) + validMaterialCount) % validMaterialCount;
                _appliedColorIndex = normalizedPaletteIndex;

                Material sharedMat = null;
                int seen = 0;
                for (int i = 0; i < _bodyPaletteMaterials.Length; i++)
                {
                    Material candidate = _bodyPaletteMaterials[i];
                    if (candidate == null) continue;
                    if (seen == normalizedPaletteIndex)
                    {
                        sharedMat = candidate;
                        break;
                    }

                    seen++;
                }

                ApplySharedMaterial(_bodyPaintRenderers, sharedMat);
                return;
            }

            int count = UrbanColorPalette.Length;
            int normalizedIndex = ((colorIndex % count) + count) % count;
            _appliedColorIndex = normalizedIndex;

            Color bodyColor = UrbanColorPalette[normalizedIndex];
            if (_bodyPaintRenderers == null || _bodyPaintRenderers.Length == 0)
            {
                return;
            }

            MaterialPropertyBlock block = GetPropertyBlock();
            for (int i = 0; i < _bodyPaintRenderers.Length; i++)
            {
                Renderer rend = _bodyPaintRenderers[i];
                if (rend == null) continue;

                block.Clear();
                block.SetColor(BaseColorId, bodyColor);
                block.SetColor(ColorId, bodyColor);
                rend.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Actualiza luces, intermitentes, rodadura/dirección de ruedas y proyección de sombras según LOD.
        /// </summary>
        public void UpdateVisuals(
            float speedMps,
            float steerAngleDegrees,
            bool brakeLightsOn,
            TrafficTurnSignal turnSignal,
            TrafficLodTier lodTier,
            float deltaTime,
            float distanceToBusMeters)
        {
            UpdateBrakeLights(brakeLightsOn);
            UpdateTurnSignals(turnSignal, deltaTime);
            UpdateWheels(speedMps, steerAngleDegrees, lodTier, deltaTime);
            UpdateShadows(distanceToBusMeters);
        }

        /// <summary>
        /// Enlaza las referencias serializadas desde el generador de prefab en Editor.
        /// </summary>
        public void ConfigureSerializedReferences(
            Renderer[] bodyPaintRenderers,
            Renderer[] shadowCasterRenderers,
            Renderer[] brakeLightRenderers,
            Renderer[] leftTurnSignalRenderers,
            Renderer[] rightTurnSignalRenderers,
            Transform wheelFL,
            Transform wheelFR,
            Transform wheelRL,
            Transform wheelRR,
            Transform steerPivotFL,
            Transform steerPivotFR,
            Material[] bodyPaletteMaterials = null,
            Material brakeIdleMaterial = null,
            Material brakeActiveMaterial = null,
            Material signalIdleMaterial = null,
            Material signalActiveMaterial = null)
        {
            _bodyPaintRenderers = bodyPaintRenderers ?? Array.Empty<Renderer>();
            _shadowCasterRenderers = shadowCasterRenderers ?? Array.Empty<Renderer>();
            _brakeLightRenderers = brakeLightRenderers ?? Array.Empty<Renderer>();
            _leftTurnSignalRenderers = leftTurnSignalRenderers ?? Array.Empty<Renderer>();
            _rightTurnSignalRenderers = rightTurnSignalRenderers ?? Array.Empty<Renderer>();
            _wheelFL = wheelFL;
            _wheelFR = wheelFR;
            _wheelRL = wheelRL;
            _wheelRR = wheelRR;
            _steerPivotFL = steerPivotFL;
            _steerPivotFR = steerPivotFR;

            if (bodyPaletteMaterials != null)
            {
                _bodyPaletteMaterials = bodyPaletteMaterials;
            }

            if (brakeIdleMaterial != null)
            {
                _brakeIdleMaterial = brakeIdleMaterial;
            }

            if (brakeActiveMaterial != null)
            {
                _brakeActiveMaterial = brakeActiveMaterial;
            }

            if (signalIdleMaterial != null)
            {
                _signalIdleMaterial = signalIdleMaterial;
            }

            if (signalActiveMaterial != null)
            {
                _signalActiveMaterial = signalActiveMaterial;
            }

            _hasBrakeStateCache = false;
            _lastBrakeOn = false;
            _hasLeftSignalCache = false;
            _lastLeftSignalOn = false;
            _hasRightSignalCache = false;
            _lastRightSignalOn = false;
        }

        private void UpdateBrakeLights(bool brakeLightsOn)
        {
            if (_hasBrakeStateCache && _lastBrakeOn == brakeLightsOn)
            {
                return;
            }

            _hasBrakeStateCache = true;
            _lastBrakeOn = brakeLightsOn;

            if (_brakeIdleMaterial != null && _brakeActiveMaterial != null)
            {
                Material target = brakeLightsOn ? _brakeActiveMaterial : _brakeIdleMaterial;
                ApplySharedMaterial(_brakeLightRenderers, target);
                return;
            }

            Color baseColor = brakeLightsOn ? BrakeActiveBaseColor : BrakeIdleBaseColor;
            Color emission = brakeLightsOn ? BrakeActiveEmission : BrakeIdleEmission;
            ApplyLightColors(_brakeLightRenderers, baseColor, emission);
        }

        private void UpdateTurnSignals(TrafficTurnSignal turnSignal, float deltaTime)
        {
            if (turnSignal == TrafficTurnSignal.None)
            {
                _blinkTimer = 0f;
                _blinkPhaseOn = false;
            }
            else
            {
                if (deltaTime > 0f)
                {
                    _blinkTimer += deltaTime;
                    while (_blinkTimer >= TurnSignalBlinkIntervalSeconds)
                    {
                        _blinkTimer -= TurnSignalBlinkIntervalSeconds;
                        _blinkPhaseOn = !_blinkPhaseOn;
                    }
                }
                else if (!(_hasLeftSignalCache && _lastLeftSignalOn) && !(_hasRightSignalCache && _lastRightSignalOn))
                {
                    _blinkPhaseOn = true;
                }
            }

            bool leftOn = _blinkPhaseOn && (turnSignal == TrafficTurnSignal.Left || turnSignal == TrafficTurnSignal.Hazard);
            bool rightOn = _blinkPhaseOn && (turnSignal == TrafficTurnSignal.Right || turnSignal == TrafficTurnSignal.Hazard);

            ApplyTurnSignalSide(_leftTurnSignalRenderers, leftOn, ref _hasLeftSignalCache, ref _lastLeftSignalOn);
            ApplyTurnSignalSide(_rightTurnSignalRenderers, rightOn, ref _hasRightSignalCache, ref _lastRightSignalOn);
        }

        private void ApplyTurnSignalSide(Renderer[] renderers, bool isOn, ref bool hasCache, ref bool lastState)
        {
            if (hasCache && lastState == isOn)
            {
                return;
            }

            hasCache = true;
            lastState = isOn;

            if (_signalIdleMaterial != null && _signalActiveMaterial != null)
            {
                Material target = isOn ? _signalActiveMaterial : _signalIdleMaterial;
                ApplySharedMaterial(renderers, target);
                return;
            }

            ApplyLightColors(
                renderers,
                isOn ? SignalActiveBaseColor : SignalIdleBaseColor,
                isOn ? SignalActiveEmission : SignalIdleEmission);
        }

        private static void ApplySharedMaterial(Renderer[] renderers, Material sharedMat)
        {
            if (renderers == null || renderers.Length == 0 || sharedMat == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null) continue;

                rend.sharedMaterial = sharedMat;
                rend.SetPropertyBlock(null);
            }
        }

        private void UpdateWheels(float speedMps, float steerAngleDegrees, TrafficLodTier lodTier, float deltaTime)
        {
            if (lodTier == TrafficLodTier.Far)
            {
                return;
            }

            if (deltaTime > 0f && Mathf.Abs(speedMps) > 0.001f)
            {
                float angularSpeedDeg = (speedMps / WheelRadiusMeters) * Mathf.Rad2Deg;
                _wheelRollDegrees = (_wheelRollDegrees + angularSpeedDeg * deltaTime) % 360f;
            }

            Quaternion rollRotation = Quaternion.Euler(_wheelRollDegrees, 0f, 0f);
            if (_wheelFL != null) _wheelFL.localRotation = rollRotation;
            if (_wheelFR != null) _wheelFR.localRotation = rollRotation;
            if (_wheelRL != null) _wheelRL.localRotation = rollRotation;
            if (_wheelRR != null) _wheelRR.localRotation = rollRotation;

            Quaternion steerRotation = Quaternion.Euler(0f, steerAngleDegrees, 0f);
            if (_steerPivotFL != null) _steerPivotFL.localRotation = steerRotation;
            if (_steerPivotFR != null) _steerPivotFR.localRotation = steerRotation;
        }

        private void UpdateShadows(float distanceToBusMeters)
        {
            bool wantShadows = distanceToBusMeters <= ShadowDisableDistanceMeters;
            if (_shadowsEnabled.HasValue && _shadowsEnabled.Value == wantShadows)
            {
                return;
            }

            _shadowsEnabled = wantShadows;
            if (_shadowCasterRenderers == null || _shadowCasterRenderers.Length == 0)
            {
                return;
            }

            ShadowCastingMode mode = wantShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            for (int i = 0; i < _shadowCasterRenderers.Length; i++)
            {
                Renderer rend = _shadowCasterRenderers[i];
                if (rend != null)
                {
                    rend.shadowCastingMode = mode;
                }
            }
        }

        private void ApplyLightColors(Renderer[] renderers, Color baseColor, Color emissionColor)
        {
            if (renderers == null || renderers.Length == 0)
            {
                return;
            }

            MaterialPropertyBlock block = GetPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null) continue;

                block.Clear();
                block.SetColor(BaseColorId, baseColor);
                block.SetColor(ColorId, baseColor);
                block.SetColor(EmissionColorId, emissionColor);
                rend.SetPropertyBlock(block);
            }
        }
    }
}
