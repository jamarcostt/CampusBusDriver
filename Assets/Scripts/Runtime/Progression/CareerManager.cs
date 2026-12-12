using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Tuning;

namespace CampusBusDriver.Runtime.Progression
{
    /// <summary>
    /// Gestor de ciclo de vida de la carrera activa, perfiles guardados y ajustes globales (JUG-05, JUG-08, GUA-01..GUA-03).
    /// Conecta <see cref="CareerState"/> y <see cref="ISaveGameRepository"/> con las escenas de Unity.
    /// </summary>
    [DisallowMultipleComponent]
    public class CareerManager : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Perfil ScriptableObject con las constantes de juego. Si es nulo se usan los valores por defecto.")]
        [SerializeField] private TuningProfile _tuningProfile;

        [Tooltip("Si es verdadero, persiste entre cargas de escena durante el juego.")]
        [SerializeField] private bool _dontDestroyOnLoad = true;

        private static CareerManager _runtimeInstance;
        private ISaveGameRepository _repository;
        private GameplayTuning _gameplayTuning;
        private CareerState _activeCareer;
        private SaveSettingsData _settings = SaveSettingsData.CreateDefault();
        private bool _isInitialized;

        /// <summary>Carrera activa actualmente cargada en memoria.</summary>
        public CareerState ActiveCareer => _activeCareer;

        /// <summary>Ajustes globales vigentes de la aplicación.</summary>
        public SaveSettingsData Settings => _settings;

        /// <summary>Multiplicador efectivo de volumen SFX vigente en tiempo de ejecución.</summary>
        public static float ActiveSfxVolume => _runtimeInstance != null && _runtimeInstance._settings != null
            ? Mathf.Clamp01(_runtimeInstance._settings.SfxVolume)
            : 1f;

        /// <summary>Multiplicador efectivo de volumen de música vigente en tiempo de ejecución.</summary>
        public static float ActiveMusicVolume => _runtimeInstance != null && _runtimeInstance._settings != null
            ? Mathf.Clamp01(_runtimeInstance._settings.MusicVolume)
            : 0.8f;

        /// <summary>Repositorio de persistencia activo.</summary>
        public ISaveGameRepository Repository => _repository;

        /// <summary>Indica si existe una carrera activa cargada.</summary>
        public bool HasActiveCareer => _activeCareer != null;

        /// <summary>Perfil de tuning asignado al gestor.</summary>
        public TuningProfile TuningProfile => _tuningProfile;

        /// <summary>Modo de juego solicitado para la próxima jornada (individual o cooperativa).</summary>
        public SessionPlayMode PendingPlayMode { get; private set; } = SessionPlayMode.SinglePlayer;

        /// <summary>Variante cooperativa solicitada para la próxima jornada.</summary>
        public CoopPlayVariant PendingCoopVariant { get; private set; } = CoopPlayVariant.None;

        /// <summary>
        /// Fija el modo de juego con el que se lanzará la próxima jornada, sin alterar
        /// la persistencia ni los eventos de carrera existentes.
        /// </summary>
        public void SetPendingPlayMode(SessionPlayMode mode)
        {
            PendingPlayMode = mode;

            if (mode == SessionPlayMode.SinglePlayer)
            {
                PendingCoopVariant = CoopPlayVariant.None;
            }
            else if (mode == SessionPlayMode.Cooperative && PendingCoopVariant == CoopPlayVariant.None)
            {
                PendingCoopVariant = CoopPlayVariant.SplitScreen;
            }
        }

        /// <summary>
        /// Fija la variante cooperativa (pantalla dividida o red local) y sincroniza el modo de juego.
        /// </summary>
        public void SetPendingCoopVariant(CoopPlayVariant variant)
        {
            PendingCoopVariant = variant;
            PendingPlayMode = variant == CoopPlayVariant.None
                ? SessionPlayMode.SinglePlayer
                : SessionPlayMode.Cooperative;
        }

        /// <summary>Evento emitido al cambiar la carrera activa.</summary>
        public event Action<CareerState> OnCareerChanged;

        /// <summary>Evento emitido al persistirse la carrera activa en el repositorio.</summary>
        public event Action<SaveGameData> OnCareerSaved;

        /// <summary>Evento emitido al aplicarse y guardarse nuevos ajustes globales.</summary>
        public event Action<SaveSettingsData> OnSettingsChanged;

        private void Awake()
        {
            if (Application.isPlaying && _runtimeInstance != null && _runtimeInstance != this)
            {
                // Desactivar antes de Destroy evita que el duplicado de la escena recién cargada
                // sea localizado por FindAnyObjectByType durante el resto del frame.
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _runtimeInstance = this;
            }

            if (_dontDestroyOnLoad && Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (!_isInitialized)
            {
                Initialize();
            }
        }

        private void OnDestroy()
        {
            if (_runtimeInstance == this)
            {
                _runtimeInstance = null;
            }
        }

        /// <summary>
        /// Inicializa el repositorio de persistencia, los parámetros de tuning y carga los ajustes guardados.
        /// </summary>
        public void Initialize(ISaveGameRepository repository = null, TuningProfile profile = null)
        {
            if (profile != null)
            {
                _tuningProfile = profile;
            }

            _gameplayTuning = TuningProfile.ResolveTuning(_tuningProfile);

            if (repository != null)
            {
                _repository = repository;
            }
            else if (_repository == null)
            {
                _repository = new JsonSaveGameRepository();
            }

            SaveSettingsData loadedSettings = _repository.LoadSettings();
            int maxQuality = QualitySettings.names != null ? Mathf.Max(0, QualitySettings.names.Length - 1) : 5;
            _settings = SaveSettingsValidator.Sanitize(loadedSettings, maxQuality);
            ApplyRuntimeSettings(_settings);

            _isInitialized = true;
        }

        /// <summary>
        /// Lista los resúmenes de todos los perfiles disponibles en el repositorio.
        /// </summary>
        public IReadOnlyList<ProfileSlotSummary> ListProfiles()
        {
            EnsureInitialized();
            return _repository.ListProfiles();
        }

        /// <summary>
        /// Crea un nuevo perfil de carrera, lo fija como activo y lo guarda inmediatamente.
        /// </summary>
        public CareerState CreateProfile(string profileId, string driverName, int? baseSeed = null)
        {
            EnsureInitialized();

            string safeId = SaveProfileNameValidator.IsValidProfileId(profileId)
                ? profileId
                : SaveProfileNameValidator.SanitizeOrThrow(profileId);

            int resolvedSeed = baseSeed ?? CareerCalendarConfig.DefaultBaseSeed;
            CareerState career = CareerState.CreateNew(safeId, driverName, _gameplayTuning, resolvedSeed);
            SetActiveCareer(career, saveImmediately: true);
            return career;
        }

        /// <summary>
        /// Intenta cargar un perfil existente por identificador y lo establece como carrera activa.
        /// </summary>
        public bool LoadProfile(string profileId)
        {
            EnsureInitialized();

            if (!_repository.TryLoadProfile(profileId, out SaveGameData data))
            {
                return false;
            }

            CareerState loaded = SaveGameMapper.FromSaveData(data, _gameplayTuning);
            SetActiveCareer(loaded, saveImmediately: false);
            return true;
        }

        /// <summary>
        /// Carga el perfil guardado más reciente cuando no hay una carrera activa.
        /// Permite arrancar directamente en una escena de conducción sin pasar por el menú.
        /// </summary>
        public bool LoadMostRecentProfile()
        {
            EnsureInitialized();

            if (_activeCareer != null)
            {
                return true;
            }

            IReadOnlyList<ProfileSlotSummary> profiles = _repository.ListProfiles();
            if (profiles == null || profiles.Count == 0)
            {
                return false;
            }

            ProfileSlotSummary mostRecent = profiles[0];
            for (int i = 1; i < profiles.Count; i++)
            {
                if (string.CompareOrdinal(profiles[i].LastSavedUtcIso, mostRecent.LastSavedUtcIso) > 0)
                {
                    mostRecent = profiles[i];
                }
            }

            return LoadProfile(mostRecent.ProfileId);
        }

        /// <summary>
        /// Elimina un perfil del repositorio y limpia la carrera activa si coincide con el eliminado.
        /// </summary>
        public bool DeleteProfile(string profileId)
        {
            EnsureInitialized();

            bool deleted = _repository.DeleteProfile(profileId);
            if (deleted &&
                _activeCareer != null &&
                string.Equals(_activeCareer.ProfileId, profileId, StringComparison.Ordinal))
            {
                SetActiveCareer(null, saveImmediately: false);
            }

            return deleted;
        }

        /// <summary>
        /// Establece la carrera activa en memoria y opcionalmente la persiste de inmediato.
        /// </summary>
        public void SetActiveCareer(CareerState career, bool saveImmediately = false)
        {
            EnsureInitialized();

            _activeCareer = career;
            OnCareerChanged?.Invoke(_activeCareer);

            if (saveImmediately && _activeCareer != null)
            {
                SaveActiveCareer();
            }
        }

        /// <summary>
        /// Serializa y guarda la carrera activa en el repositorio.
        /// </summary>
        public SaveGameData SaveActiveCareer()
        {
            EnsureInitialized();

            if (_activeCareer == null)
            {
                throw new InvalidOperationException("No hay ninguna carrera activa para guardar.");
            }

            SaveGameData data = SaveGameMapper.ToSaveData(_activeCareer);
            _repository.SaveProfile(data);
            OnCareerSaved?.Invoke(data);
            return data;
        }

        /// <summary>
        /// Aplica (en modo ejecución) y guarda los ajustes globales indicados.
        /// </summary>
        public void ApplyAndSaveSettings(SaveSettingsData settings)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            EnsureInitialized();

            int maxQuality = QualitySettings.names != null ? Mathf.Max(0, QualitySettings.names.Length - 1) : 5;
            _settings = SaveSettingsValidator.Sanitize(settings, maxQuality);
            ApplyRuntimeSettings(_settings);
            _repository.SaveSettings(_settings);
            OnSettingsChanged?.Invoke(_settings);
        }

        /// <summary>
        /// Aplica los ajustes globales vigentes a los controladores de entrada, cámara y motor de la escena actual.
        /// </summary>
        public void ApplySettingsToScene(BusInputReader inputReader, CameraFollow cameraFollow)
        {
            EnsureInitialized();

            SaveSettingsData current = _settings ?? SaveSettingsData.CreateDefault();
            ApplyRuntimeSettings(current);

            if (inputReader != null)
            {
                inputReader.InvertSteering = current.InverseSteering;
            }

            if (cameraFollow != null)
            {
                cameraFollow.ApplySensitivityMultiplier(current.CameraSensitivity);
                cameraFollow.ApplyGamepadSensitivityMultiplier(current.GamepadCameraSensitivity);
            }
        }

        /// <summary>
        /// Devuelve la semilla determinista de la jornada actual de la carrera activa o <paramref name="fallbackSeed"/> si no hay carrera.
        /// </summary>
        public int GetCurrentDaySeed(int fallbackSeed = 42)
        {
            return _activeCareer != null ? _activeCareer.GetCurrentDaySeed() : fallbackSeed;
        }

        /// <summary>
        /// Previsualiza el evento diario correspondiente a la jornada actual de la carrera activa.
        /// </summary>
        public DailyEventDefinition PreviewCurrentDailyEvent()
        {
            return _activeCareer != null ? _activeCareer.PreviewCurrentDailyEvent() : DailyEventDefinition.None;
        }

        /// <summary>
        /// Registra una jornada completada en la carrera activa y persiste el perfil inmediatamente (GUA-01, GUA-02).
        /// </summary>
        public CompletedShiftRecord RecordAndSaveCompletedShift(
            ReputationEvaluation repEval,
            ShiftEarningsResult earnings,
            DailyEventDefinition dailyEvent,
            int passengersTransported,
            int passengerObjective,
            int incidentsCount,
            bool applyEarningsToWallet = true)
        {
            EnsureInitialized();

            if (_activeCareer == null)
            {
                throw new InvalidOperationException("No hay ninguna carrera activa para registrar la jornada.");
            }

            CompletedShiftRecord record = _activeCareer.RecordCompletedShift(
                repEval,
                earnings,
                dailyEvent,
                passengersTransported,
                passengerObjective,
                incidentsCount,
                applyEarningsToWallet);

            SaveActiveCareer();
            return record;
        }

        /// <summary>
        /// Registra una jornada abandonada en la carrera activa y persiste la penalización de reputación (GUA-03).
        /// </summary>
        public CompletedShiftRecord RecordAndSaveAbandonedShift(
            double newReputation,
            DailyEventDefinition dailyEvent,
            int passengersTransported,
            int passengerObjective,
            int incidentsCount)
        {
            EnsureInitialized();

            if (_activeCareer == null)
            {
                throw new InvalidOperationException("No hay ninguna carrera activa para registrar el abandono.");
            }

            CompletedShiftRecord record = _activeCareer.RecordAbandonedShift(
                newReputation,
                dailyEvent,
                passengersTransported,
                passengerObjective,
                incidentsCount);

            SaveActiveCareer();
            return record;
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized || _repository == null)
            {
                Initialize();
            }
        }

        private static void ApplyRuntimeSettings(SaveSettingsData settings)
        {
            if (!Application.isPlaying || settings == null)
            {
                return;
            }

            Screen.fullScreen = settings.FullScreen;

            int qualityCount = QualitySettings.names != null ? QualitySettings.names.Length : 0;
            if (qualityCount > 0)
            {
                int clampedQuality = Mathf.Clamp(settings.QualityLevelIndex, 0, qualityCount - 1);
                QualitySettings.SetQualityLevel(clampedQuality, applyExpensiveChanges: true);
            }

            AudioListener.volume = Mathf.Clamp01(settings.MasterVolume);

            CameraFollow cameraFollow = FindFirstObjectByType<CameraFollow>();
            if (cameraFollow != null)
            {
                cameraFollow.ApplySensitivityMultiplier(settings.CameraSensitivity);
                cameraFollow.ApplyGamepadSensitivityMultiplier(settings.GamepadCameraSensitivity);
            }
        }
    }
}
