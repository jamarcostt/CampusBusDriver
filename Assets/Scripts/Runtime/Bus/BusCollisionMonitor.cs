using System;
using UnityEngine;
using CampusBusDriver.Runtime.Progression;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Monitor de colisiones físicas del autobús contra obstáculos reales (EST-05, REP-06).
    /// Filtra triggers, autocontactos y superficies de suelo o calzada, aplicando umbral de
    /// velocidad relativa y debounce temporal antes de notificar un choque.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class BusCollisionMonitor : MonoBehaviour
    {
        private static readonly string[] IgnoredSurfacePrefixes =
        {
            "Ways:highway",
            "Base-",
            "EXPORT_GOOGLE_SAT_WM",
            "Ground",
            "Road_"
        };

        [Header("Collision Filtering")]
        [Tooltip("Velocidad relativa mínima en m/s para considerar un impacto como colisión.")]
        [SerializeField] private float _minImpactSpeedMs = 1.2f;

        [Tooltip("Tiempo mínimo en segundos reales entre colisiones consecutivas registradas.")]
        [SerializeField] private float _collisionCooldownSeconds = 1.5f;

        [Header("Audio")]
        [Tooltip("Sonido de colisión a menos de 85 km/h.")]
        [SerializeField] private AudioClip _crashSlowClip;

        [Tooltip("Sonido de colisión a 85 km/h o más.")]
        [SerializeField] private AudioClip _crashFastClip;

        [Tooltip("Umbral de velocidad de impacto en km/h para reproducir el choque fuerte.")]
        [SerializeField] private float _fastCrashSpeedKmh = 85f;

        [Tooltip("Volumen base del sonido de colisión fuerte (>= 85 km/h).")]
        [SerializeField] [Range(0f, 1f)] private float _crashVolume = 0.72f;

        [Tooltip("Volumen base del sonido de colisión leve (< 85 km/h).")]
        [SerializeField] [Range(0f, 1f)] private float _crashSlowVolume = 0.28f;

        private float _lastCollisionTime = float.NegativeInfinity;
        private AudioSource _crashAudioSource;
        private float _audioStereoPan;
        private bool _useNonSpatialCoopAudio;
        private bool _isRemoteProxy;
        private bool _isLanRemoteProximityAudio;
        private float _lastImpactSpeedKmh;
        private float _lanMinDistance = 5f;
        private float _lanMaxDistance = 60f;

        /// <summary>Pan estéreo aplicado al audio de colisiones en cooperativo.</summary>
        public float AudioStereoPan => _audioStereoPan;

        /// <summary>Indica si el audio cooperativo se reproduce sin espacialización.</summary>
        public bool UseNonSpatialCoopAudio => _useNonSpatialCoopAudio;

        /// <summary>Indica si el monitor pertenece a un autobus proxy remoto.</summary>
        public bool IsRemoteProxy => _isRemoteProxy;

        /// <summary>Indica si el monitor usa audio 3D de proximidad para un proxy remoto LAN.</summary>
        public bool IsLanRemoteProximityAudio => _isLanRemoteProximityAudio;

        /// <summary>Ultima velocidad de impacto valida registrada en km/h.</summary>
        public float LastImpactSpeedKmh => _lastImpactSpeedKmh;

        /// <summary>Activa o desactiva el modo proxy remoto (ignora colisiones locales).</summary>
        public void SetRemoteProxyMode(bool isRemoteProxy)
        {
            _isRemoteProxy = isRemoteProxy;
        }

        /// <summary>Configura el audio 3D de proximidad para un autobus remoto LAN.</summary>
        public void ConfigureLanRemoteProximityAudio(float minDistance = 5f, float maxDistance = 60f)
        {
            _isLanRemoteProximityAudio = true;
            _useNonSpatialCoopAudio = false;
            _audioStereoPan = 0f;
            _lanMinDistance = Mathf.Max(0f, minDistance);
            _lanMaxDistance = Mathf.Max(_lanMinDistance, maxDistance);
            ApplyAudioSettings(_crashAudioSource);
        }

        /// <summary>
        /// Configura el audio cooperativo de colisiones con pan estéreo y mezcla sin espacialización.
        /// </summary>
        public void ConfigureCoopAudio(float stereoPan, bool useNonSpatialCoopMix)
        {
            _isLanRemoteProximityAudio = false;
            _audioStereoPan = Mathf.Clamp(stereoPan, -1f, 1f);
            _useNonSpatialCoopAudio = useNonSpatialCoopMix;
            ApplyAudioSettings(_crashAudioSource);
        }

        private void ApplyAudioSettings(AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            if (_isLanRemoteProximityAudio)
            {
                source.panStereo = 0f;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = _lanMinDistance;
                source.maxDistance = _lanMaxDistance;
                return;
            }

            source.panStereo = _audioStereoPan;
            source.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.35f;
        }

        /// <summary>Velocidad relativa mínima de impacto en m/s.</summary>
        public float MinImpactSpeedMs
        {
            get => _minImpactSpeedMs;
            set => _minImpactSpeedMs = Mathf.Max(0f, value);
        }

        /// <summary>Cooldown de debounce entre colisiones en segundos reales.</summary>
        public float CollisionCooldownSeconds
        {
            get => _collisionCooldownSeconds;
            set => _collisionCooldownSeconds = Mathf.Max(0f, value);
        }

        /// <summary>Evento emitido al detectar una colisión válida contra un obstáculo, con descripción legible.</summary>
        public event Action<string> OnObstacleCollision;

        private void OnCollisionEnter(Collision collision)
        {
            if (_isRemoteProxy)
            {
                return;
            }

            if (collision == null || collision.collider == null || collision.collider.isTrigger)
            {
                return;
            }

            if (collision.gameObject == gameObject || collision.transform.IsChildOf(transform))
            {
                return;
            }

            string obstacleName = collision.gameObject.name;
            if (IsIgnoredGroundOrRoadSurface(obstacleName) || IsUpwardSupportContact(collision))
            {
                return;
            }

            if (collision.relativeVelocity.magnitude < _minImpactSpeedMs)
            {
                return;
            }

            float currentTime = Time.unscaledTime;
            if (currentTime - _lastCollisionTime < _collisionCooldownSeconds)
            {
                return;
            }

            _lastCollisionTime = currentTime;
            float impactSpeedKmh = collision.relativeVelocity.magnitude * 3.6f;
            _lastImpactSpeedKmh = impactSpeedKmh;
            PlayCrashAudio(impactSpeedKmh);
            OnObstacleCollision?.Invoke(FormatObstacleDescription(obstacleName));
        }

        /// <summary>Reproduce el audio de choque remoto con la velocidad de impacto indicada.</summary>
        public void PlayRemoteCrashAudio(float impactSpeedKmh)
        {
            PlayCrashAudio(impactSpeedKmh);
        }

        private void PlayCrashAudio(float impactSpeedKmh)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            bool isFast = impactSpeedKmh >= _fastCrashSpeedKmh;
            AudioClip clip = isFast ? _crashFastClip : _crashSlowClip;
            if (clip == null)
            {
                return;
            }

            if (_crashAudioSource == null)
            {
                _crashAudioSource = gameObject.AddComponent<AudioSource>();
                _crashAudioSource.playOnAwake = false;
                _crashAudioSource.loop = false;
                ApplyAudioSettings(_crashAudioSource);
            }

            float baseVol = isFast ? _crashVolume : _crashSlowVolume;
            _crashAudioSource.PlayOneShot(clip, baseVol * CareerManager.ActiveSfxVolume);
        }

        /// <summary>
        /// Simula una colisión contra un obstáculo para pruebas unitarias de EditMode.
        /// </summary>
        public void SimulateCollisionForTest(string obstacleName = "Obstacle")
        {
            OnObstacleCollision?.Invoke(FormatObstacleDescription(obstacleName));
        }

        private static bool IsIgnoredGroundOrRoadSurface(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return false;
            }

            for (int i = 0; i < IgnoredSurfacePrefixes.Length; i++)
            {
                if (objectName.StartsWith(IgnoredSurfacePrefixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsUpwardSupportContact(Collision collision)
        {
            int contactCount = collision.contactCount;
            if (contactCount <= 0)
            {
                return false;
            }

            Vector3 averageNormal = Vector3.zero;
            for (int i = 0; i < contactCount; i++)
            {
                averageNormal += collision.GetContact(i).normal;
            }

            averageNormal /= contactCount;
            if (averageNormal.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            averageNormal.Normalize();
            float lateralMagnitude = new Vector2(averageNormal.x, averageNormal.z).magnitude;
            return averageNormal.y > 0.65f && lateralMagnitude < 0.60f;
        }

        private static string FormatObstacleDescription(string obstacleName)
        {
            string label = string.IsNullOrWhiteSpace(obstacleName) ? "Obstáculo" : obstacleName;
            return $"Colisión con {label}";
        }
    }
}
