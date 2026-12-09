using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Lighting;

namespace CampusBusDriver.Runtime.Environment
{
    /// <summary>
    /// Gestiona un pool fijo de luces puntuales para farolas urbanas activando solo las más cercanas
    /// al autobús durante el atardecer/noche y modulando materiales emisivos y halos en el suelo.
    /// </summary>
    [DisallowMultipleComponent]
    public class StreetLightPoolController : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private const float FadeStartDistanceMeters = 45f;
        private const float EmissiveMultiplier = 2.8f;
        private const float GroundGlowMaxAlpha = 0.42f;

        [SerializeField] private Vector3[] _lampWorldPositions = Array.Empty<Vector3>();
        [SerializeField] private Transform _busTransform;
        [SerializeField] private Material _lampEmissiveMaterial;
        [SerializeField] private Material _groundGlowMaterial;
        [SerializeField] private GameObject _groundGlowContainer;
        [SerializeField, Min(1)] private int _poolSize = 5;
        [SerializeField, Min(1f)] private float _activationRadiusMeters = 65f;
        [SerializeField, Min(0.05f)] private float _updateIntervalSeconds = 0.35f;
        [SerializeField, Min(1f)] private float _pointLightRange = 17f;
        [SerializeField, Min(0f)] private float _maxPointLightIntensity = 24f;
        [SerializeField] private Color _lampWarmColor = new Color(1.0f, 0.84f, 0.56f);

        private readonly List<Light> _pooledLights = new List<Light>(5);
        private LampPositionXZ[] _lampPositionCache = Array.Empty<LampPositionXZ>();
        private int[] _selectedIndicesBuffer = Array.Empty<int>();
        private float _currentNightFactor;
        private float _elapsedSinceUpdate;
        private bool _initialized;

        private bool _hasSavedEmissive;
        private Color _originalEmissiveColor;
        private bool _hasSavedGroundGlow;
        private Color _originalGroundGlowColor;

        /// <summary>Tamaño configurado del pool de luces puntuales.</summary>
        public int PoolSize => _poolSize;

        /// <summary>Número total de farolas registradas.</summary>
        public int RegisteredLampCount => _lampWorldPositions != null ? _lampWorldPositions.Length : 0;

        /// <summary>Factor nocturno actual aplicado [0, 1].</summary>
        public float CurrentNightFactor01 => _currentNightFactor;

        /// <summary>Lista de luces puntuales del pool.</summary>
        public IReadOnlyList<Light> PooledLights => _pooledLights;

        private void Awake()
        {
            EnsurePoolCreated();
            RebuildLampPositionCache();
            _initialized = false;
            SetNightFactor(0f);
        }

        private void OnDestroy()
        {
            if (_hasSavedEmissive && _lampEmissiveMaterial != null && _lampEmissiveMaterial.HasProperty(EmissionColorId))
            {
                _lampEmissiveMaterial.SetColor(EmissionColorId, _originalEmissiveColor);
            }

            if (_hasSavedGroundGlow && _groundGlowMaterial != null && _groundGlowMaterial.HasProperty(BaseColorId))
            {
                _groundGlowMaterial.SetColor(BaseColorId, _originalGroundGlowColor);
            }

            _hasSavedEmissive = false;
            _hasSavedGroundGlow = false;
        }

        private void Update()
        {
            if (_currentNightFactor <= 0.01f ||
                _lampWorldPositions == null ||
                _lampWorldPositions.Length == 0 ||
                _busTransform == null)
            {
                return;
            }

            _elapsedSinceUpdate += Time.deltaTime;
            if (_elapsedSinceUpdate < _updateIntervalSeconds)
            {
                return;
            }

            _elapsedSinceUpdate = 0f;
            ForceRefreshNow();
        }

        /// <summary>
        /// Configura las referencias serializadas desde herramientas de editor.
        /// </summary>
        public void ConfigureSerializedForEditor(
            Vector3[] lampWorldPositions,
            Transform busTransform,
            Material lampEmissiveMaterial,
            Material groundGlowMaterial,
            GameObject groundGlowContainer)
        {
            _lampWorldPositions = lampWorldPositions ?? Array.Empty<Vector3>();
            _busTransform = busTransform;
            _lampEmissiveMaterial = lampEmissiveMaterial;
            _groundGlowMaterial = groundGlowMaterial;
            _groundGlowContainer = groundGlowContainer;
            RebuildLampPositionCache();
        }

        /// <summary>
        /// Inyecta posiciones de farolas para pruebas unitarias.
        /// </summary>
        public void SetLampPositionsForTest(Vector3[] lampWorldPositions, Transform busTransform = null)
        {
            _lampWorldPositions = lampWorldPositions ?? Array.Empty<Vector3>();
            if (busTransform != null)
            {
                _busTransform = busTransform;
            }

            RebuildLampPositionCache();
        }

        /// <summary>
        /// Pre-crea o reutiliza de forma idempotente las luces puntuales del pool.
        /// </summary>
        public void EnsurePoolCreated()
        {
            _pooledLights.Clear();
            int targetSize = Mathf.Max(1, _poolSize);

            for (int i = 0; i < targetSize; i++)
            {
                string childName = $"StreetLight_Pool_{i}";
                Transform child = transform.Find(childName);
                if (child == null)
                {
                    GameObject go = new GameObject(childName);
                    go.transform.SetParent(transform, false);
                    child = go.transform;
                }

                Light pointLight = child.GetComponent<Light>();
                if (pointLight == null)
                {
                    pointLight = child.gameObject.AddComponent<Light>();
                }

                pointLight.type = LightType.Point;
                pointLight.shadows = LightShadows.None;
                pointLight.renderMode = LightRenderMode.Auto;
                pointLight.range = _pointLightRange;
                pointLight.color = _lampWarmColor;
                pointLight.intensity = 0f;
                pointLight.enabled = false;

                _pooledLights.Add(pointLight);
            }

            if (_selectedIndicesBuffer.Length != targetSize)
            {
                _selectedIndicesBuffer = new int[targetSize];
            }
        }

        /// <summary>
        /// Actualiza el factor nocturno [0, 1] de materiales emisivos, halos y luces puntuales.
        /// </summary>
        public void SetNightFactor(float factor01)
        {
            float clamped = Mathf.Clamp01(factor01);
            if (_initialized && Mathf.Abs(clamped - _currentNightFactor) <= 0.005f)
            {
                return;
            }

            _initialized = true;
            _currentNightFactor = clamped;

            if (_pooledLights.Count == 0)
            {
                EnsurePoolCreated();
            }

            UpdateMaterialVisuals(clamped);

            if (_groundGlowContainer != null)
            {
                _groundGlowContainer.SetActive(clamped > 0.01f);
            }

            if (clamped <= 0.01f)
            {
                DisableAllPooledLights();
            }
            else
            {
                ForceRefreshNow();
            }
        }

        /// <summary>
        /// Recalcula inmediatamente qué farolas ocupan el pool de luces activas.
        /// </summary>
        public void ForceRefreshNow()
        {
            if (_pooledLights.Count == 0)
            {
                EnsurePoolCreated();
            }

            if (_currentNightFactor <= 0.01f ||
                _lampPositionCache.Length == 0 ||
                _busTransform == null)
            {
                DisableAllPooledLights();
                return;
            }

            Vector3 busPos = _busTransform.position;
            Vector3 busFwd = _busTransform.forward;

            int count = StreetLightSelector.SelectClosestLampIndices(
                _lampPositionCache,
                busPos.x,
                busPos.z,
                busFwd.x,
                busFwd.z,
                _activationRadiusMeters,
                _pooledLights.Count,
                _selectedIndicesBuffer);

            for (int i = 0; i < count; i++)
            {
                int lampIndex = _selectedIndicesBuffer[i];
                Vector3 lampPos = _lampWorldPositions[lampIndex];
                Light pointLight = _pooledLights[i];

                pointLight.transform.position = lampPos;
                pointLight.range = _pointLightRange;
                pointLight.color = _lampWarmColor;
                pointLight.shadows = LightShadows.None;

                float dx = lampPos.x - busPos.x;
                float dz = lampPos.z - busPos.z;
                float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
                float fade = 1f - Mathf.InverseLerp(FadeStartDistanceMeters, _activationRadiusMeters, dist);

                pointLight.intensity = _maxPointLightIntensity * _currentNightFactor * fade;
                pointLight.enabled = pointLight.intensity > 0.01f;
            }

            for (int i = count; i < _pooledLights.Count; i++)
            {
                Light pointLight = _pooledLights[i];
                if (pointLight != null)
                {
                    pointLight.enabled = false;
                    pointLight.intensity = 0f;
                }
            }
        }

        private void RebuildLampPositionCache()
        {
            int len = _lampWorldPositions != null ? _lampWorldPositions.Length : 0;
            if (_lampPositionCache.Length != len)
            {
                _lampPositionCache = len > 0 ? new LampPositionXZ[len] : Array.Empty<LampPositionXZ>();
            }

            for (int i = 0; i < len; i++)
            {
                Vector3 p = _lampWorldPositions[i];
                _lampPositionCache[i] = new LampPositionXZ(p.x, p.y, p.z);
            }
        }

        private void UpdateMaterialVisuals(float clampedFactor01)
        {
            if (_lampEmissiveMaterial != null && _lampEmissiveMaterial.HasProperty(EmissionColorId))
            {
                if (!_hasSavedEmissive)
                {
                    _originalEmissiveColor = _lampEmissiveMaterial.GetColor(EmissionColorId);
                    _hasSavedEmissive = true;
                }

                if (Application.isPlaying)
                {
                    _lampEmissiveMaterial.SetColor(EmissionColorId, _lampWarmColor * (clampedFactor01 * EmissiveMultiplier));
                }
            }

            if (_groundGlowMaterial != null && _groundGlowMaterial.HasProperty(BaseColorId))
            {
                if (!_hasSavedGroundGlow)
                {
                    _originalGroundGlowColor = _groundGlowMaterial.GetColor(BaseColorId);
                    _hasSavedGroundGlow = true;
                }

                if (Application.isPlaying)
                {
                    Color glowColor = _originalGroundGlowColor;
                    glowColor.a = clampedFactor01 * GroundGlowMaxAlpha;
                    _groundGlowMaterial.SetColor(BaseColorId, glowColor);
                }
            }
        }

        private void DisableAllPooledLights()
        {
            for (int i = 0; i < _pooledLights.Count; i++)
            {
                Light pointLight = _pooledLights[i];
                if (pointLight != null)
                {
                    pointLight.enabled = false;
                    pointLight.intensity = 0f;
                }
            }
        }
    }
}
