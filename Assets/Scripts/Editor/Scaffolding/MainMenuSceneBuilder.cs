using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Tuning;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Generador procedural de la escena 3D de garaje y menú principal (UI 2.0: TMP SDF,
    /// skins 9-Slice, iconos Phosphor Bold, CampusUiThemeAsset, Hub compacto y Calendario Anual INT-08).
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string GarageMaterialsDir = "Assets/Materials/Garage";

        private sealed class GarageMaterialSet
        {
            public Material Asphalt;
            public Material FloorMarking;
            public Material Platform;
            public Material PlatformTrim;
            public Material Wall;
            public Material WallDado;
            public Material Beam;
            public Material WindowGlow;
            public Material LightEmissive;
            public Material Wood;
            public Material Metal;
            public Material ToolRed;
            public Material ConeOrange;
        }

        private const float LeftColumnX = 28f;
        private const float LeftColumnWidth = 840f;
        private const float HeaderHeight = 76f;
        private const float ModalTopOffset = -92f;
        private const float ModalBottomMargin = 28f;

        private const float CustomizeCardWidth = 464f;
        private const float CustomizeCardHeight = 126f;
        private const float CustomizeCardGapX = 16f;
        private const float CustomizeCardGapY = 14f;
        private const float CustomizeCardInsetX = 18f;
        private const float CustomizeSectionHeadingHeight = 30f;
        private const float CustomizeSectionHeadingGap = 10f;
        private const float CustomizeSectionBottomPadding = 8f;

        private const float UpgradeRowWidth = 982f;
        private const float UpgradeRowHeight = 126f;
        private const float UpgradePipWidth = 34f;
        private const float UpgradePipHeight = 12f;
        private const float UpgradePipGap = 6f;
        private const float UpgradePipsEndX = 314f;

        private const float StatsKpiCardWidth = 484f;
        private const float StatsKpiCardHeight = 193f;
        private const float StatsKpiColumnGap = 16f;
        private const float StatsKpiRowGap = 16f;
        private const float StatsKpiLeftX = 28f;
        private const float StatsKpiTopY = -126f;

        private static readonly string[] UpgradeDisplayTitles =
        {
            "Manejo",
            "Velocidad",
            "Aceleración",
            "Puertas",
            "Comodidad",
            "Claxon"
        };

        private static readonly string[] UpgradeSubtitles =
        {
            "Giro y estabilidad en curvas",
            "Velocidad punta en recta",
            "Par motor y salida en parada",
            "Apertura y cierre rápido",
            "Confort y tolerancia del pasaje",
            "Alcance y recarga del claxon"
        };

        private static readonly string[] DayCodes =
        {
            "LUN", "MAR", "MIÉ", "JUE", "VIE", "SÁB", "DOM"
        };

        private static readonly string[] ShortMonthNames =
        {
            "ENE", "FEB", "MAR", "ABR", "MAY", "JUN",
            "JUL", "AGO", "SEP", "OCT", "NOV", "DIC"
        };

        [MenuItem("CampusBusDriver/Build Main Menu Scene")]
        public static string BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CampusUiThemeAsset theme = LoadOrCreateThemeAsset();

            // 1. Materiales estilizados de cocheras municipales y autobús detallado
            GarageMaterialSet garageMats = EnsureGarageMaterials();
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials = CampusVisualEnvironmentFactory.EnsureBusMaterials();

            // 2. Iluminación cálida de cochera + VolumeProfile (sin SSAO en Volume)
            SetupLighting();

            // 3. Escenario 3D de las cocheras municipales, plataforma y props de taller
            CreateGarageEnvironment(garageMats, busMaterials);

            // 4. Autobús 3D de exhibición compartido con interiores, cristales y luces emisivas
            GarageBusShowcaseController showcaseController = CreateShowcaseBus(busMaterials);

            // 5. Cámara 3/4 enfocada encuadrando íntegramente el autobús en el área derecha visible
            CreateShowcaseCamera(theme);

            // 6. CareerManager enlazado a TuningProfile si existe
            CareerManager careerManager = CreateCareerManager();

            // 7. EventSystem + Canvas UI con CampusUiThemeAsset, TMP SDF, skins 9-Slice e iconos Phosphor Bold
            CreateEventSystem();
            BuildMainMenuCanvas(careerManager, showcaseController, theme);

            // 8. Guardar escena y registrar en EditorBuildSettings
            EnsureDirectoryExists("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureBuildSettingsScenes();

            string resultJson = $"{{\"status\":\"success\",\"scene\":\"{ScenePath}\",\"buildIndex\":0}}";
            Debug.Log($"[MainMenuSceneBuilder] Escena de Menú Principal y Garaje UI 2.0 construida en {ScenePath}");
            return resultJson;
        }

        /// <summary>
        /// Captura las pantallas de la Fase 4a (Inicio, Partidas, Garaje y Calendario anual) en 1080p y 720p.
        /// Es defensivo: si una pantalla aún no existe, registra un aviso y continúa con el resto.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4a Menu Screenshots")]
        public static string CapturePhase4aMenuScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4a] No se pudo abrir '{ScenePath}': {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            MainMenuUIController menuController = UnityEngine.Object.FindAnyObjectByType<MainMenuUIController>();
            CareerManager careerManager = UnityEngine.Object.FindAnyObjectByType<CareerManager>();

            const string tempProfileId = "__phase4a_capture_profile";
            try
            {
                try
                {
                    if (careerManager != null)
                    {
                        careerManager.Initialize();

                        // Neutraliza cualquier residuo de ejecuciones anteriores antes de reutilizar el id.
                        PurgeCaptureProfile(careerManager, tempProfileId);
                        careerManager.CreateProfile(tempProfileId, "Conductor de prueba");
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4a] No se pudo preparar el perfil de prueba: {exception.Message}");
                }

                CapturePhase4aSection(
                    menuController,
                    "Inicio",
                    "Panel_StartScreen",
                    "_Capturas/Fase4a_Inicio",
                    () => menuController?.ShowSection(MainMenuSection.Start));

                CapturePhase4aSection(
                    menuController,
                    "Partidas",
                    "Panel_ProfilesScreen",
                    "_Capturas/Fase4a_Partidas",
                    () => menuController?.ShowSection(MainMenuSection.Profiles));

                CapturePhase4aSection(
                    menuController,
                    "Garaje",
                    "Panel_GameHub",
                    "_Capturas/Fase4a_Garaje",
                    () => menuController?.ShowSection(MainMenuSection.Hub));

                CapturePhase4aSection(
                    menuController,
                    "Calendario anual",
                    "Panel_AnnualCalendarModal",
                    "_Capturas/Fase4a_CalendarioAnual",
                    () => menuController?.ShowSection(MainMenuSection.Calendar));
            }
            finally
            {
                if (careerManager != null)
                {
                    try
                    {
                        PurgeCaptureProfile(careerManager, tempProfileId);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[CapturePhase4a] No se pudo eliminar el perfil temporal: {exception.Message}");
                    }
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }

        /// <summary>
        /// Elimina un perfil de captura del repositorio si existe, sin tocar archivos a mano.
        /// </summary>
        private static void PurgeCaptureProfile(CareerManager careerManager, string profileId)
        {
            if (careerManager == null || string.IsNullOrWhiteSpace(profileId))
            {
                return;
            }

            var profiles = careerManager.ListProfiles();
            for (int i = 0; i < profiles.Count; i++)
            {
                if (string.Equals(profiles[i].ProfileId, profileId, StringComparison.Ordinal))
                {
                    careerManager.DeleteProfile(profileId);
                    return;
                }
            }
        }

        private static void CapturePhase4aSection(
            MainMenuUIController menuController,
            string displayName,
            string panelName,
            string filePrefix,
            Action showSection)
        {
            GameObject panel = FindSceneGameObject(panelName);
            if (panel == null)
            {
                Debug.LogWarning($"[CapturePhase4a] La pantalla '{displayName}' ('{panelName}') todavía no existe; se omite su captura.");
                return;
            }

            if (menuController == null)
            {
                Debug.LogWarning("[CapturePhase4a] No se encontró MainMenuUIController; se activa el panel directamente.");
                panel.SetActive(true);
            }
            else
            {
                showSection?.Invoke();
            }

            Canvas.ForceUpdateCanvases();
            EditorCaptureUtility.CaptureGameView($"{filePrefix}_1080.png", 1920, 1080);
            EditorCaptureUtility.CaptureGameView($"{filePrefix}_720.png", 1280, 720);
        }

        /// <summary>
        /// Captura la pantalla Personalizar de la Fase 4b en 1080p y 720p sobre el Garaje.
        /// Crea y elimina un perfil temporal para que los datos y estados sean reales.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4b Personalizar Screenshots")]
        public static string CapturePhase4bPersonalizarScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4b] No se pudo abrir '{ScenePath}': {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            MainMenuUIController menuController = UnityEngine.Object.FindAnyObjectByType<MainMenuUIController>();
            CareerManager careerManager = UnityEngine.Object.FindAnyObjectByType<CareerManager>();

            const string tempProfileId = "__phase4b_customize_capture_profile";
            try
            {
                try
                {
                    if (careerManager != null)
                    {
                        careerManager.Initialize();

                        // Neutraliza cualquier residuo de ejecuciones anteriores antes de reutilizar el id.
                        PurgeCaptureProfile(careerManager, tempProfileId);
                        CareerState career = careerManager.CreateProfile(tempProfileId, "Conductor de prueba");
                        career?.Economy?.Wallet?.Credit(250.0);
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4b] No se pudo preparar el perfil de prueba: {exception.Message}");
                }

                GameObject customizePanel = FindSceneGameObject("Panel_CustomizeModal");
                if (customizePanel == null)
                {
                    Debug.LogWarning("[CapturePhase4b] No existe 'Panel_CustomizeModal'; se omite la captura.");
                    return "{\"status\":\"error\",\"reason\":\"customize_panel_missing\"}";
                }

                if (menuController != null)
                {
                    menuController.ShowSection(MainMenuSection.Customize);
                }
                else
                {
                    Debug.LogWarning("[CapturePhase4b] No se encontró MainMenuUIController; se activa el panel directamente.");
                    customizePanel.SetActive(true);
                }

                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Personalizar_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Personalizar_720.png", 1280, 720);
            }
            finally
            {
                if (careerManager != null)
                {
                    try
                    {
                        PurgeCaptureProfile(careerManager, tempProfileId);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[CapturePhase4b] No se pudo eliminar el perfil temporal: {exception.Message}");
                    }
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }

        /// <summary>
        /// Captura la pantalla Mejoras de la Fase 4b en 1080p y 720p sobre el Garaje.
        /// Crea y elimina un perfil temporal con niveles y saldo variados para que los
        /// estados de precio, maximo y no asequible sean reales.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4b Mejoras Screenshots")]
        public static string CapturePhase4bMejorasScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4b] No se pudo abrir '{ScenePath}': {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            MainMenuUIController menuController = UnityEngine.Object.FindAnyObjectByType<MainMenuUIController>();
            CareerManager careerManager = UnityEngine.Object.FindAnyObjectByType<CareerManager>();

            const string tempProfileId = "__phase4b_upgrades_capture_profile";
            try
            {
                try
                {
                    if (careerManager != null)
                    {
                        careerManager.Initialize();

                        PurgeCaptureProfile(careerManager, tempProfileId);
                        CareerState career = careerManager.CreateProfile(tempProfileId, "Conductor de prueba");
                        if (career != null)
                        {
                            career.Economy.Upgrades.SetLevel(UpgradeCategory.Speed, 1);
                            career.Economy.Upgrades.SetLevel(UpgradeCategory.Acceleration, 2);
                            career.Economy.Upgrades.SetLevel(UpgradeCategory.Comfort, 5);
                            career.Economy.Wallet.Credit(250.0);
                        }
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4b] No se pudo preparar el perfil de prueba: {exception.Message}");
                }

                GameObject upgradesPanel = FindSceneGameObject("Panel_UpgradesModal");
                if (upgradesPanel == null)
                {
                    Debug.LogWarning("[CapturePhase4b] No existe 'Panel_UpgradesModal'; se omite la captura.");
                    return "{\"status\":\"error\",\"reason\":\"upgrades_panel_missing\"}";
                }

                if (menuController != null)
                {
                    menuController.ShowSection(MainMenuSection.Shop);
                }
                else
                {
                    Debug.LogWarning("[CapturePhase4b] No se encontró MainMenuUIController; se activa el panel directamente.");
                    upgradesPanel.SetActive(true);
                }

                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Mejoras_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Mejoras_720.png", 1280, 720);
            }
            finally
            {
                if (careerManager != null)
                {
                    try
                    {
                        PurgeCaptureProfile(careerManager, tempProfileId);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[CapturePhase4b] No se pudo eliminar el perfil temporal: {exception.Message}");
                    }
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }

        /// <summary>
        /// Captura la pantalla Estadísticas de la Fase 4b en 1080p y 720p sobre el Garaje.
        /// Crea un perfil temporal con jornadas, reputación e ingresos reales y lo elimina al terminar.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4b Estadisticas Screenshots")]
        public static string CapturePhase4bEstadisticasScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4b] No se pudo abrir '{ScenePath}': {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            MainMenuUIController menuController = UnityEngine.Object.FindAnyObjectByType<MainMenuUIController>();
            CareerManager careerManager = UnityEngine.Object.FindAnyObjectByType<CareerManager>();

            const string tempProfileId = "__phase4b_stats_capture_profile";
            try
            {
                try
                {
                    if (careerManager != null)
                    {
                        careerManager.Initialize();
                        PurgeCaptureProfile(careerManager, tempProfileId);
                        careerManager.CreateProfile(tempProfileId, "Javier");
                        SeedStatsCaptureData(careerManager);
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4b] No se pudo preparar el perfil de prueba: {exception.Message}");
                }

                GameObject statsPanel = FindSceneGameObject("Panel_StatsModal");
                if (statsPanel == null)
                {
                    Debug.LogWarning("[CapturePhase4b] No existe 'Panel_StatsModal'; se omite la captura.");
                    return "{\"status\":\"error\",\"reason\":\"stats_panel_missing\"}";
                }

                if (menuController != null)
                {
                    menuController.ShowSection(MainMenuSection.Stats);
                }
                else
                {
                    Debug.LogWarning("[CapturePhase4b] No se encontró MainMenuUIController; se activa el panel directamente.");
                    statsPanel.SetActive(true);
                }

                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Estadisticas_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Estadisticas_720.png", 1280, 720);
            }
            finally
            {
                if (careerManager != null)
                {
                    try
                    {
                        PurgeCaptureProfile(careerManager, tempProfileId);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[CapturePhase4b] No se pudo eliminar el perfil temporal: {exception.Message}");
                    }
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }

        /// <summary>
        /// Captura la pantalla Ajustes de la Fase 4b en 1080p y 720p sobre el Garaje.
        /// Crea un perfil temporal para que la cabecera y los valores reales estén activos.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4b Ajustes Screenshots")]
        public static string CapturePhase4bAjustesScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4b] No se pudo abrir '{ScenePath}': {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            MainMenuUIController menuController = UnityEngine.Object.FindAnyObjectByType<MainMenuUIController>();
            CareerManager careerManager = UnityEngine.Object.FindAnyObjectByType<CareerManager>();

            const string tempProfileId = "__phase4b_settings_capture_profile";
            try
            {
                try
                {
                    if (careerManager != null)
                    {
                        careerManager.Initialize();
                        PurgeCaptureProfile(careerManager, tempProfileId);
                        careerManager.CreateProfile(tempProfileId, "Conductor de prueba");
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4b] No se pudo preparar el perfil de prueba: {exception.Message}");
                }

                GameObject settingsPanel = FindSceneGameObject("Panel_SettingsModal");
                if (settingsPanel == null)
                {
                    Debug.LogWarning("[CapturePhase4b] No existe 'Panel_SettingsModal'; se omite la captura.");
                    return "{\"status\":\"error\",\"reason\":\"settings_panel_missing\"}";
                }

                if (menuController != null)
                {
                    menuController.ShowSection(MainMenuSection.Settings);
                }
                else
                {
                    Debug.LogWarning("[CapturePhase4b] No se encontró MainMenuUIController; se activa el panel directamente.");
                    settingsPanel.SetActive(true);
                }

                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Ajustes_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Ajustes_720.png", 1280, 720);
            }
            finally
            {
                if (careerManager != null)
                {
                    try
                    {
                        PurgeCaptureProfile(careerManager, tempProfileId);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[CapturePhase4b] No se pudo eliminar el perfil temporal: {exception.Message}");
                    }
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }

        /// <summary>
        /// Registra jornadas reales en la carrera activa para que la captura muestre
        /// progreso de temporada, objetivos, pasajeros, ingresos, reputación e incidentes.
        /// </summary>
        private static void SeedStatsCaptureData(CareerManager careerManager)
        {
            if (careerManager == null)
            {
                return;
            }

            double[] reputationCurve = { 32.0, 48.0, 50.0, 52.0, 47.0, 55.0, 61.0, 58.0, 54.0, 56.0, 50.0 };
            for (int i = 0; i < reputationCurve.Length; i++)
            {
                int passengers = (i == 4 || i == 8) ? 18 : 32;
                int incidents = i == 5 ? 1 : 0;
                double earnings = i == reputationCurve.Length - 1 ? 130.50 : 112.0;

                var reputation = new ReputationEvaluation(
                    passengerComponent: 1.0,
                    incidentComponent: incidents > 0 ? -0.5 : 0.0,
                    rawDelta: 1.0,
                    clampedDelta: 1.0,
                    previousReputation: 50.0,
                    newReputation: reputationCurve[i]);
                var shiftEarnings = new ShiftEarningsResult(
                    isAbandoned: false,
                    shiftHours: 3.0,
                    finalReputation: reputationCurve[i],
                    reputationMultiplier: 1.0,
                    baseHourlyPay: 30.0,
                    basePay: 90.0,
                    extraPassengers: 2,
                    passengerBonus: 22.0,
                    totalEarnings: earnings);

                careerManager.RecordAndSaveCompletedShift(
                    reputation,
                    shiftEarnings,
                    DailyEventDefinition.None,
                    passengersTransported: passengers,
                    passengerObjective: 30,
                    incidentsCount: incidents);
            }

            careerManager.RecordAndSaveAbandonedShift(
                newReputation: 50.0,
                dailyEvent: DailyEventDefinition.None,
                passengersTransported: 12,
                passengerObjective: 30,
                incidentsCount: 1);
        }

        private static GameObject FindSceneGameObject(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    if (string.Equals(transforms[j].name, name, StringComparison.Ordinal))
                    {
                        return transforms[j].gameObject;
                    }
                }
            }

            return null;
        }

        private static GarageMaterialSet EnsureGarageMaterials()
        {
            var asphaltCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x42, 0x3F, 0x3A, 255));
            asphaltCfg.ShadowTint = new Color(0.55f, 0.52f, 0.49f, 1f);
            asphaltCfg.FlatShading = 0.72f;
            asphaltCfg.SpecularStrength = 0.10f;
            asphaltCfg.Smoothness = 22f;
            asphaltCfg.RimStrength = 0.04f;

            var markingCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xE6, 0xA9, 0x28, 255));
            markingCfg.SpecularStrength = 0.04f;
            markingCfg.RimStrength = 0.02f;

            var platformCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x3D, 0x39, 0x34, 255));
            platformCfg.FlatShading = 0.78f;
            platformCfg.SpecularStrength = 0.14f;
            platformCfg.Smoothness = 30f;

            var platformTrimCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xC8, 0x8A, 0x36, 255));
            platformTrimCfg.EmissionColor = new Color(1.05f, 0.65f, 0.12f, 1f);
            platformTrimCfg.SpecularStrength = 0.25f;

            var wallCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x7D, 0x71, 0x60, 255));
            wallCfg.ShadowTint = new Color(0.46f, 0.41f, 0.37f, 1f);
            wallCfg.FlatShading = 0.90f;
            wallCfg.HeightGradStrength = 0.22f;
            wallCfg.UseObjectSpaceHeight = true;
            wallCfg.HeightMin = -0.5f;
            wallCfg.HeightMax = 0.5f;
            wallCfg.HeightBottomColor = new Color(0.76f, 0.70f, 0.62f, 1f);
            wallCfg.HeightTopColor = new Color(1.06f, 1.02f, 0.95f, 1f);

            var dadoCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x23, 0x6B, 0x43, 255));
            dadoCfg.ShadowTint = new Color(0.32f, 0.38f, 0.34f, 1f);
            dadoCfg.FlatShading = 0.85f;
            dadoCfg.SpecularStrength = 0.08f;

            var beamCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x2F, 0x2C, 0x28, 255));
            beamCfg.ShadowTint = new Color(0.34f, 0.32f, 0.31f, 1f);
            beamCfg.SpecularStrength = 0.12f;

            var windowGlowCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xFF, 0xE6, 0xB8, 255));
            windowGlowCfg.EmissionColor = new Color(1.30f, 1.10f, 0.82f, 1f);
            windowGlowCfg.SpecularStrength = 0.20f;

            var lightEmissiveCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xFF, 0xF2, 0xD0, 255));
            lightEmissiveCfg.EmissionColor = new Color(2.15f, 1.80f, 1.25f, 1f);

            var woodCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x8A, 0x5E, 0x3B, 255));
            woodCfg.ShadowTint = new Color(0.45f, 0.36f, 0.30f, 1f);
            woodCfg.SpecularStrength = 0.06f;

            var metalCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x6E, 0x73, 0x78, 255));
            metalCfg.FlatShading = 0.70f;
            metalCfg.SpecularStrength = 0.42f;
            metalCfg.Smoothness = 42f;

            var toolRedCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xC9, 0x3B, 0x3B, 255));
            toolRedCfg.ShadowTint = new Color(0.45f, 0.26f, 0.26f, 1f);
            toolRedCfg.SpecularStrength = 0.22f;

            var coneCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xE8, 0x6F, 0x24, 255));
            coneCfg.SpecularStrength = 0.12f;

            return new GarageMaterialSet
            {
                Asphalt = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Asphalt", asphaltCfg),
                FloorMarking = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_FloorMarking", markingCfg),
                Platform = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Platform", platformCfg),
                PlatformTrim = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_PlatformTrim", platformTrimCfg),
                Wall = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Wall", wallCfg),
                WallDado = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_WallDado", dadoCfg),
                Beam = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Beam", beamCfg),
                WindowGlow = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_WindowGlow", windowGlowCfg),
                LightEmissive = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_LightEmissive", lightEmissiveCfg),
                Wood = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Wood", woodCfg),
                Metal = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Metal", metalCfg),
                ToolRed = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_ToolRed", toolRedCfg),
                ConeOrange = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_ConeOrange", coneCfg)
            };
        }

        private static void SetupLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.44f, 0.38f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.36f, 0.31f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.18f, 1f);
            RenderSettings.fog = false;

            GameObject dirLightGo = new GameObject("Directional Light");
            Light dirLight = dirLightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.25f;
            dirLight.color = new Color(1.0f, 0.94f, 0.84f);
            dirLight.shadows = LightShadows.Soft;
            dirLightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            GameObject warmKeyGo = new GameObject("Garage_KeyLight");
            Light warmKey = warmKeyGo.AddComponent<Light>();
            warmKey.type = LightType.Point;
            warmKey.range = 28f;
            warmKey.intensity = 32f;
            warmKey.color = new Color(1.0f, 0.89f, 0.72f);
            warmKey.shadows = LightShadows.None;
            warmKeyGo.transform.position = new Vector3(4.5f, 6.5f, 4.5f);

            GameObject rimLightGo = new GameObject("Garage_RimLight");
            Light rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.range = 26f;
            rimLight.intensity = 18f;
            rimLight.color = new Color(0.74f, 0.86f, 1.0f);
            rimLight.shadows = LightShadows.None;
            rimLightGo.transform.position = new Vector3(-5.0f, 5.2f, -6.0f);

            GameObject fillLightGo = new GameObject("Garage_FillLight");
            Light fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.range = 24f;
            fillLight.intensity = 16f;
            fillLight.color = new Color(0.95f, 0.90f, 0.82f);
            fillLight.shadows = LightShadows.None;
            fillLightGo.transform.position = new Vector3(-5.5f, 3.8f, 6.5f);

            VolumeProfile garageProfile = CampusVisualEnvironmentFactory.GetOrCreateGarageVolumeProfile();
            CampusVisualEnvironmentFactory.CreatePostProcessVolume("Garage_PostProcessVolume", garageProfile);
        }

        private static void CreateGarageEnvironment(
            GarageMaterialSet mats,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject envRoot = new GameObject("Garage_Environment");

            // 1. Suelo de asfalto/hormigón + marcas viales amarillas de plaza de cochera
            CreateStaticPrimitive(envRoot.transform, "Garage_Floor_Asphalt", PrimitiveType.Cube,
                new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), mats.Asphalt);

            CreateFloorMarkings(envRoot.transform, mats.FloorMarking);

            // 2. Plataforma giratoria de granito con anillo ámbar emisivo sutil
            CreateStaticPrimitive(envRoot.transform, "Showcase_Platform", PrimitiveType.Cylinder,
                new Vector3(0f, 0.125f, 0f), new Vector3(11.5f, 0.125f, 11.5f), mats.Platform);

            GameObject trimGo = CreateStaticPrimitive(envRoot.transform, "Showcase_PlatformTrim", PrimitiveType.Cylinder,
                new Vector3(0f, 0.04f, 0f), new Vector3(12.0f, 0.04f, 12.0f), mats.PlatformTrim);
            DisableShadowCasting(trimGo);

            // 3. Paredes trasera y lateral en piedra cálida con zócalo verde municipal
            GameObject backWallDado = CreateStaticPrimitive(envRoot.transform, "Hangar_BackWall_Dado", PrimitiveType.Cube,
                new Vector3(0f, 0.9f, -14f), new Vector3(32f, 1.8f, 0.8f), mats.WallDado);
            GameObject backWallDivider = CreateStaticPrimitive(envRoot.transform, "Hangar_BackWall_Trim", PrimitiveType.Cube,
                new Vector3(0f, 1.84f, -13.94f), new Vector3(32f, 0.10f, 0.86f), mats.Beam);
            GameObject backWall = CreateStaticPrimitive(envRoot.transform, "Hangar_BackWall", PrimitiveType.Cube,
                new Vector3(0f, 5.45f, -14f), new Vector3(32f, 7.2f, 0.8f), mats.Wall);
            DisableShadowCasting(backWallDado);
            DisableShadowCasting(backWallDivider);
            DisableShadowCasting(backWall);

            GameObject leftWallDado = CreateStaticPrimitive(envRoot.transform, "Hangar_LeftWall_Dado", PrimitiveType.Cube,
                new Vector3(-16f, 0.9f, 0f), new Vector3(0.8f, 1.8f, 28f), mats.WallDado);
            GameObject leftWallDivider = CreateStaticPrimitive(envRoot.transform, "Hangar_LeftWall_Trim", PrimitiveType.Cube,
                new Vector3(-15.94f, 1.84f, 0f), new Vector3(0.86f, 0.10f, 28f), mats.Beam);
            GameObject leftWall = CreateStaticPrimitive(envRoot.transform, "Hangar_LeftWall", PrimitiveType.Cube,
                new Vector3(-16f, 5.45f, 0f), new Vector3(0.8f, 7.2f, 28f), mats.Wall);
            DisableShadowCasting(leftWallDado);
            DisableShadowCasting(leftWallDivider);
            DisableShadowCasting(leftWall);

            // 4. Ventanales altos translúcidos/emisivos de luz cálida en ambas paredes
            float[] backWindowX = { -9.5f, -3.2f, 3.2f, 9.5f };
            for (int i = 0; i < backWindowX.Length; i++)
            {
                CreateClerestoryWindow(
                    envRoot.transform, $"Hangar_BackWindow_{i + 1}",
                    new Vector3(backWindowX[i], 6.45f, -13.56f),
                    new Vector3(4.6f, 1.8f, 0.08f),
                    mats.WindowGlow, mats.Beam, isBackWall: true);
            }

            float[] leftWindowZ = { -9.5f, -3.2f, 3.2f, 9.5f };
            for (int i = 0; i < leftWindowZ.Length; i++)
            {
                CreateClerestoryWindow(
                    envRoot.transform, $"Hangar_LeftWindow_{i + 1}",
                    new Vector3(-15.56f, 6.45f, leftWindowZ[i]),
                    new Vector3(0.08f, 1.8f, 4.6f),
                    mats.WindowGlow, mats.Beam, isBackWall: false);
            }

            // 5. Pilares estructurales, cerchas de techo, correas y luminarias colgantes
            float[] archZPositions = { -10f, -2f, 6f };
            for (int i = 0; i < archZPositions.Length; i++)
            {
                float z = archZPositions[i];
                GameObject pLeft = CreateStaticPrimitive(envRoot.transform, $"Hangar_PillarLeft_{i + 1}", PrimitiveType.Cube,
                    new Vector3(-12.5f, 4.5f, z), new Vector3(0.85f, 9f, 0.85f), mats.Beam);
                GameObject pRight = CreateStaticPrimitive(envRoot.transform, $"Hangar_PillarRight_{i + 1}", PrimitiveType.Cube,
                    new Vector3(13.5f, 4.5f, z), new Vector3(0.85f, 9f, 0.85f), mats.Beam);
                GameObject roofBeam = CreateStaticPrimitive(envRoot.transform, $"Hangar_RoofBeam_{i + 1}", PrimitiveType.Cube,
                    new Vector3(0.5f, 8.75f, z), new Vector3(27f, 0.55f, 0.80f), mats.Beam);
                GameObject trussLowerChord = CreateStaticPrimitive(envRoot.transform, $"Hangar_TrussChord_{i + 1}", PrimitiveType.Cube,
                    new Vector3(0.5f, 7.95f, z), new Vector3(25.2f, 0.22f, 0.35f), mats.Beam);

                DisableShadowCasting(pLeft);
                DisableShadowCasting(pRight);
                DisableShadowCasting(roofBeam);
                DisableShadowCasting(trussLowerChord);

                float[] strutX = { -9f, -4.5f, 0f, 4.5f, 9f };
                for (int s = 0; s < strutX.Length; s++)
                {
                    GameObject strut = CreateStaticPrimitive(envRoot.transform, $"Hangar_TrussStrut_{i + 1}_{s + 1}", PrimitiveType.Cube,
                        new Vector3(strutX[s], 8.35f, z), new Vector3(0.18f, 0.72f, 0.24f), mats.Beam);
                    DisableShadowCasting(strut);
                }

                // Luminarias colgantes bajo las cerchas
                CreateOverheadLamp(envRoot.transform, $"Hangar_Lamp_{i + 1}_L", new Vector3(-4.2f, 7.55f, z), mats);
                CreateOverheadLamp(envRoot.transform, $"Hangar_Lamp_{i + 1}_R", new Vector3(4.2f, 7.55f, z), mats);
            }

            float[] purlinX = { -8f, 0f, 8f };
            for (int i = 0; i < purlinX.Length; i++)
            {
                GameObject purlin = CreateStaticPrimitive(envRoot.transform, $"Hangar_RoofPurlin_{i + 1}", PrimitiveType.Cube,
                    new Vector3(purlinX[i], 9.05f, -2f), new Vector3(0.32f, 0.28f, 26f), mats.Beam);
                DisableShadowCasting(purlin);
            }

            GameObject roofSlab = CreateStaticPrimitive(envRoot.transform, "Hangar_RoofSlab", PrimitiveType.Cube,
                new Vector3(0f, 9.35f, -1f), new Vector3(34f, 0.3f, 30f), mats.Beam);
            DisableShadowCasting(roofSlab);

            // 6. Props reales de cochera (visibles en el encuadre sin tapar el autobús ni proyectar sombras intrusivas)
            CreateWorkbench(envRoot.transform, new Vector3(-1.4f, 0f, -12.6f), mats);
            CreateToolCart(envRoot.transform, new Vector3(4.2f, 0f, -10.8f), Quaternion.Euler(0f, -24f, 0f), mats, busMaterials);
            CreateWorkshopShelving(envRoot.transform, new Vector3(8.2f, 0f, -11.4f), mats, busMaterials);

            Vector3[] conePositions =
            {
                new Vector3(-11.3f, 0f, -10.0f),
                new Vector3(-11.3f, 0f, -2.0f),
                new Vector3( 12.2f, 0f, -10.0f),
                new Vector3( 12.2f, 0f, -2.0f)
            };
            for (int i = 0; i < conePositions.Length; i++)
            {
                CreateSafetyBollard(envRoot.transform, $"Garage_Bollard_{i + 1}", conePositions[i], mats, busMaterials.Plate);
            }
        }

        private static void CreateFloorMarkings(Transform parent, Material markingMat)
        {
            GameObject markingsRoot = new GameObject("Garage_FloorMarkings");
            markingsRoot.transform.SetParent(parent, false);

            // Marco rectangular de la plaza principal alrededor de la plataforma
            CreateMarkingStrip(markingsRoot.transform, "BayLine_Left", new Vector3(-7.3f, 0.008f, 0f), new Vector3(0.18f, 0.015f, 17.5f), markingMat);
            CreateMarkingStrip(markingsRoot.transform, "BayLine_Right", new Vector3(7.3f, 0.008f, 0f), new Vector3(0.18f, 0.015f, 17.5f), markingMat);
            CreateMarkingStrip(markingsRoot.transform, "BayLine_Back", new Vector3(0f, 0.008f, -8.75f), new Vector3(14.78f, 0.015f, 0.18f), markingMat);

            // Líneas discontinuas de acceso frontal (+Z)
            for (int i = 0; i < 4; i++)
            {
                float z = 8.4f + i * 2.4f;
                CreateMarkingStrip(markingsRoot.transform, $"LaneDash_L_{i + 1}", new Vector3(-7.3f, 0.008f, z), new Vector3(0.16f, 0.015f, 1.3f), markingMat);
                CreateMarkingStrip(markingsRoot.transform, $"LaneDash_R_{i + 1}", new Vector3(7.3f, 0.008f, z), new Vector3(0.16f, 0.015f, 1.3f), markingMat);
            }

            // Marcas cardinales alrededor de la plataforma giratoria
            Vector3[] tickPositions =
            {
                new Vector3(-6.45f, 0.008f, 0f),
                new Vector3( 6.45f, 0.008f, 0f),
                new Vector3(0f, 0.008f, -6.45f),
                new Vector3(0f, 0.008f,  6.45f)
            };
            Vector3[] tickScales =
            {
                new Vector3(0.65f, 0.015f, 0.22f),
                new Vector3(0.65f, 0.015f, 0.22f),
                new Vector3(0.22f, 0.015f, 0.65f),
                new Vector3(0.22f, 0.015f, 0.65f)
            };
            for (int i = 0; i < tickPositions.Length; i++)
            {
                CreateMarkingStrip(markingsRoot.transform, $"PlatformTick_{i + 1}", tickPositions[i], tickScales[i], markingMat);
            }
        }

        private static void CreateMarkingStrip(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = CreateStaticPrimitive(parent, name, PrimitiveType.Cube, pos, scale, mat, keepCollider: false);
            DisableShadowCasting(go);
        }

        private static void CreateClerestoryWindow(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 scale,
            Material glowMat,
            Material frameMat,
            bool isBackWall)
        {
            GameObject win = CreateStaticPrimitive(parent, name, PrimitiveType.Cube, pos, scale, glowMat, keepCollider: false);
            DisableShadowCasting(win);

            Vector3 barScale = isBackWall
                ? new Vector3(0.10f, scale.y + 0.08f, scale.z + 0.04f)
                : new Vector3(scale.x + 0.04f, scale.y + 0.08f, 0.10f);
            GameObject mullion = CreateStaticPrimitive(parent, $"{name}_Mullion", PrimitiveType.Cube, pos, barScale, frameMat, keepCollider: false);
            DisableShadowCasting(mullion);
        }

        private static void CreateOverheadLamp(Transform parent, string name, Vector3 pos, GarageMaterialSet mats)
        {
            GameObject lampGo = new GameObject(name);
            lampGo.transform.SetParent(parent, false);
            lampGo.transform.localPosition = pos;

            GameObject rod = CreateStaticPrimitive(lampGo.transform, "SuspensionRod", PrimitiveType.Cube,
                new Vector3(0f, 0.35f, 0f), new Vector3(0.06f, 0.70f, 0.06f), mats.Beam, keepCollider: false);
            GameObject hood = CreateStaticPrimitive(lampGo.transform, "LampHood", PrimitiveType.Cube,
                Vector3.zero, new Vector3(1.45f, 0.14f, 0.42f), mats.Beam, keepCollider: false);
            GameObject bulb = CreateStaticPrimitive(lampGo.transform, "LampBulb", PrimitiveType.Cube,
                new Vector3(0f, -0.07f, 0f), new Vector3(1.25f, 0.05f, 0.28f), mats.LightEmissive, keepCollider: false);

            DisableShadowCasting(rod);
            DisableShadowCasting(hood);
            DisableShadowCasting(bulb);
        }

        private static void CreateWorkbench(Transform parent, Vector3 pos, GarageMaterialSet mats)
        {
            GameObject benchRoot = new GameObject("Garage_Workbench");
            benchRoot.transform.SetParent(parent, false);
            benchRoot.transform.localPosition = pos;

            GameObject top = CreateStaticPrimitive(benchRoot.transform, "BenchTop", PrimitiveType.Cube,
                new Vector3(0f, 0.92f, 0f), new Vector3(3.2f, 0.10f, 0.95f), mats.Wood, keepCollider: false);
            GameObject shelf = CreateStaticPrimitive(benchRoot.transform, "BenchLowerShelf", PrimitiveType.Cube,
                new Vector3(0f, 0.30f, 0f), new Vector3(3.0f, 0.06f, 0.85f), mats.Metal, keepCollider: false);
            GameObject pegboard = CreateStaticPrimitive(benchRoot.transform, "ToolPegboard", PrimitiveType.Cube,
                new Vector3(0f, 1.75f, -0.45f), new Vector3(3.0f, 1.10f, 0.06f), mats.Beam, keepCollider: false);
            GameObject vise = CreateStaticPrimitive(benchRoot.transform, "BenchVise", PrimitiveType.Cube,
                new Vector3(1.05f, 1.05f, 0.25f), new Vector3(0.24f, 0.18f, 0.30f), mats.ToolRed, keepCollider: false);

            DisableShadowCasting(top);
            DisableShadowCasting(shelf);
            DisableShadowCasting(pegboard);
            DisableShadowCasting(vise);

            float[] legX = { -1.42f, 1.42f };
            float[] legZ = { -0.38f, 0.38f };
            for (int ix = 0; ix < legX.Length; ix++)
            {
                for (int iz = 0; iz < legZ.Length; iz++)
                {
                    GameObject leg = CreateStaticPrimitive(benchRoot.transform, $"Leg_{ix}_{iz}", PrimitiveType.Cube,
                        new Vector3(legX[ix], 0.45f, legZ[iz]), new Vector3(0.10f, 0.90f, 0.10f), mats.Metal, keepCollider: false);
                    DisableShadowCasting(leg);
                }
            }

            // Siluetas de llaves/herramientas colgadas en el panel
            for (int t = 0; t < 5; t++)
            {
                float x = -1.0f + t * 0.50f;
                GameObject tool = CreateStaticPrimitive(benchRoot.transform, $"WallTool_{t + 1}", PrimitiveType.Cube,
                    new Vector3(x, 1.78f, -0.40f), new Vector3(0.08f, 0.48f - (t % 2) * 0.12f, 0.03f), mats.Metal, keepCollider: false);
                DisableShadowCasting(tool);
            }
        }

        private static void CreateToolCart(
            Transform parent,
            Vector3 pos,
            Quaternion rot,
            GarageMaterialSet mats,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject cartRoot = new GameObject("Garage_ToolCart");
            cartRoot.transform.SetParent(parent, false);
            cartRoot.transform.localPosition = pos;
            cartRoot.transform.localRotation = rot;

            GameObject body = CreateStaticPrimitive(cartRoot.transform, "CartBody", PrimitiveType.Cube,
                new Vector3(0f, 0.56f, 0f), new Vector3(1.05f, 0.82f, 0.60f), mats.ToolRed, keepCollider: false);
            GameObject topMat = CreateStaticPrimitive(cartRoot.transform, "CartTopMat", PrimitiveType.Cube,
                new Vector3(0f, 0.985f, 0f), new Vector3(1.02f, 0.03f, 0.58f), mats.Beam, keepCollider: false);
            GameObject handle = CreateStaticPrimitive(cartRoot.transform, "CartHandle", PrimitiveType.Cube,
                new Vector3(0.60f, 0.92f, 0f), new Vector3(0.16f, 0.06f, 0.54f), mats.Metal, keepCollider: false);
            DisableShadowCasting(body);
            DisableShadowCasting(topMat);
            DisableShadowCasting(handle);

            for (int d = 0; d < 4; d++)
            {
                float dy = 0.28f + d * 0.18f;
                GameObject drawer = CreateStaticPrimitive(cartRoot.transform, $"Drawer_{d + 1}", PrimitiveType.Cube,
                    new Vector3(0f, dy, 0.305f), new Vector3(0.90f, 0.12f, 0.02f), mats.Metal, keepCollider: false);
                DisableShadowCasting(drawer);
            }

            Vector3[] wheelOffsets =
            {
                new Vector3(-0.40f, 0.08f, -0.22f),
                new Vector3( 0.40f, 0.08f, -0.22f),
                new Vector3(-0.40f, 0.08f,  0.22f),
                new Vector3( 0.40f, 0.08f,  0.22f)
            };
            for (int w = 0; w < wheelOffsets.Length; w++)
            {
                GameObject caster = CreateStaticPrimitive(cartRoot.transform, $"CartWheel_{w + 1}", PrimitiveType.Cylinder,
                    wheelOffsets[w], new Vector3(0.16f, 0.05f, 0.16f), busMaterials.Tire, keepCollider: false);
                caster.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                DisableShadowCasting(caster);
            }
        }

        private static void CreateWorkshopShelving(
            Transform parent,
            Vector3 pos,
            GarageMaterialSet mats,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject shelfRoot = new GameObject("Garage_ShelvingUnit");
            shelfRoot.transform.SetParent(parent, false);
            shelfRoot.transform.localPosition = pos;

            float[] postX = { -0.45f, 0.45f };
            float[] postZ = { -1.65f, 1.65f };
            for (int ix = 0; ix < postX.Length; ix++)
            {
                for (int iz = 0; iz < postZ.Length; iz++)
                {
                    GameObject post = CreateStaticPrimitive(shelfRoot.transform, $"ShelfPost_{ix}_{iz}", PrimitiveType.Cube,
                        new Vector3(postX[ix], 1.35f, postZ[iz]), new Vector3(0.08f, 2.70f, 0.08f), mats.Metal, keepCollider: false);
                    DisableShadowCasting(post);
                }
            }

            float[] shelfY = { 0.25f, 1.30f, 2.35f };
            for (int s = 0; s < shelfY.Length; s++)
            {
                GameObject deck = CreateStaticPrimitive(shelfRoot.transform, $"ShelfDeck_{s + 1}", PrimitiveType.Cube,
                    new Vector3(0f, shelfY[s], 0f), new Vector3(0.95f, 0.06f, 3.35f), mats.Metal, keepCollider: false);
                DisableShadowCasting(deck);
            }

            // Bidones sobre el suelo y estantería
            GameObject drum1 = CreateStaticPrimitive(shelfRoot.transform, "OilDrum_Green", PrimitiveType.Cylinder,
                new Vector3(0.95f, 0.52f, -1.05f), new Vector3(0.64f, 0.52f, 0.64f), mats.WallDado, keepCollider: false);
            GameObject drum2 = CreateStaticPrimitive(shelfRoot.transform, "OilDrum_Amber", PrimitiveType.Cylinder,
                new Vector3(0.95f, 0.52f, -0.25f), new Vector3(0.64f, 0.52f, 0.64f), mats.FloorMarking, keepCollider: false);
            DisableShadowCasting(drum1);
            DisableShadowCasting(drum2);

            // Neumáticos apilados junto a la estantería
            for (int t = 0; t < 3; t++)
            {
                float ty = 0.14f + t * 0.28f;
                GameObject spareTire = CreateStaticPrimitive(shelfRoot.transform, $"StackedTire_{t + 1}", PrimitiveType.Cylinder,
                    new Vector3(0.98f, ty, 0.85f), new Vector3(0.84f, 0.13f, 0.84f), busMaterials.Tire, keepCollider: false);
                GameObject spareRim = CreateStaticPrimitive(shelfRoot.transform, $"StackedRim_{t + 1}", PrimitiveType.Cylinder,
                    new Vector3(0.98f, ty, 0.85f), new Vector3(0.46f, 0.14f, 0.46f), busMaterials.Rim, keepCollider: false);
                DisableShadowCasting(spareTire);
                DisableShadowCasting(spareRim);
            }
        }

        private static void CreateSafetyBollard(Transform parent, string name, Vector3 pos, GarageMaterialSet mats, Material stripeMat)
        {
            GameObject bollardRoot = new GameObject(name);
            bollardRoot.transform.SetParent(parent, false);
            bollardRoot.transform.localPosition = pos;

            GameObject basePlate = CreateStaticPrimitive(bollardRoot.transform, "Base", PrimitiveType.Cylinder,
                new Vector3(0f, 0.03f, 0f), new Vector3(0.46f, 0.03f, 0.46f), mats.Beam, keepCollider: false);
            GameObject post = CreateStaticPrimitive(bollardRoot.transform, "Post", PrimitiveType.Cylinder,
                new Vector3(0f, 0.45f, 0f), new Vector3(0.20f, 0.42f, 0.20f), mats.ConeOrange, keepCollider: false);
            GameObject band = CreateStaticPrimitive(bollardRoot.transform, "ReflectiveBand", PrimitiveType.Cylinder,
                new Vector3(0f, 0.62f, 0f), new Vector3(0.21f, 0.08f, 0.21f), stripeMat, keepCollider: false);

            DisableShadowCasting(basePlate);
            DisableShadowCasting(post);
            DisableShadowCasting(band);
        }

        private static void DisableShadowCasting(GameObject go)
        {
            if (go != null && go.TryGetComponent(out Renderer rend))
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static GarageBusShowcaseController CreateShowcaseBus(CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject showcaseRoot = new GameObject("ShowcaseBusRoot");
            showcaseRoot.transform.position = new Vector3(0f, 0.25f, 0f);
            showcaseRoot.transform.rotation = Quaternion.Euler(0f, -15f, 0f);

            GameObject busGo = new GameObject("ShowcaseBus");
            busGo.transform.SetParent(showcaseRoot.transform, false);

            CampusVisualEnvironmentFactory.BusVisualBuildResult busVisuals =
                CampusVisualEnvironmentFactory.BuildBusVisualHierarchy(busGo.transform, busMaterials);

            BusCosmeticsVisualizer cosmeticsVisualizer = busGo.AddComponent<BusCosmeticsVisualizer>();
            cosmeticsVisualizer.ConfigureVisuals(
                busVisuals.PaintRenderers,
                busVisuals.AccessoryMount,
                busVisuals.SecondaryPaintRenderers);

            SerializedObject cosmeticsSo = new SerializedObject(cosmeticsVisualizer);
            AssignObjectArray(cosmeticsSo.FindProperty("_paintRenderers"), busVisuals.PaintRenderers);
            AssignObjectArray(cosmeticsSo.FindProperty("_secondaryPaintRenderers"), busVisuals.SecondaryPaintRenderers);
            cosmeticsSo.FindProperty("_accessoryMount").objectReferenceValue = busVisuals.AccessoryMount;
            cosmeticsSo.ApplyModifiedPropertiesWithoutUndo();

            GarageBusShowcaseController showcaseController = showcaseRoot.AddComponent<GarageBusShowcaseController>();
            showcaseController.Configure(cosmeticsVisualizer, showcaseRoot.transform, 18f);
            SerializedObject showcaseSo = new SerializedObject(showcaseController);
            showcaseSo.FindProperty("_cosmeticsVisualizer").objectReferenceValue = cosmeticsVisualizer;
            showcaseSo.FindProperty("_showcaseRoot").objectReferenceValue = showcaseRoot.transform;
            showcaseSo.FindProperty("_rotateSpeedDegreesPerSecond").floatValue = 18f;
            showcaseSo.FindProperty("_rotateInPlayMode").boolValue = true;
            showcaseSo.ApplyModifiedPropertiesWithoutUndo();

            return showcaseController;
        }

        private static void CreateShowcaseCamera(CampusUiThemeAsset theme)
        {
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.SurfaceBase;
            cameraGo.AddComponent<AudioListener>();
            CampusVisualEnvironmentFactory.EnableCameraPostProcessing(cam);

            // Encuadre 3/4 completo en el área derecha visible (53%..91% horizontal) sin recorte
            cameraGo.transform.position = new Vector3(11.2f, 4.8f, 12.2f);
            cameraGo.transform.LookAt(new Vector3(3.74f, 1.65f, -3.43f));
        }

        private static CareerManager CreateCareerManager()
        {
            GameObject managerGo = new GameObject("CareerManager");
            CareerManager careerManager = managerGo.AddComponent<CareerManager>();

            string[] tuningGuids = AssetDatabase.FindAssets("t:TuningProfile");
            if (tuningGuids != null && tuningGuids.Length > 0)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(tuningGuids[0]);
                TuningProfile profile = AssetDatabase.LoadAssetAtPath<TuningProfile>(assetPath);
                if (profile != null)
                {
                    SerializedObject so = new SerializedObject(careerManager);
                    so.FindProperty("_tuningProfile").objectReferenceValue = profile;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            return careerManager;
        }

        private static void CreateEventSystem()
        {
            GameObject eventSystemGo = new GameObject("EventSystem", typeof(EventSystem));
            Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null)
            {
                eventSystemGo.AddComponent(inputModuleType);
            }
            else
            {
                eventSystemGo.AddComponent<StandaloneInputModule>();
            }
        }

        private static void BuildMainMenuCanvas(
            CareerManager careerManager,
            GarageBusShowcaseController showcaseController,
            CampusUiThemeAsset theme)
        {
            GameObject canvasGo = new GameObject(
                "Canvas_MainMenu",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Sprite panelSkin = theme.PanelSkin;
            Sprite cardSkin = theme.CardSkin;
            Sprite paperSkin = theme.PaperSkin;
            Sprite dashedSkin = theme.DashedOutlineSkin;
            Sprite buttonSkin = theme.ButtonSkin;
            Sprite pillSkin = theme.PillSkin;
            Sprite progressSkin = theme.LedHousingSkin != null ? theme.LedHousingSkin : theme.PillSkin;
            Sprite swatchSkin = theme.PillSkin;

            Sprite iconUser = LoadIconSprite("user.png");
            Sprite iconStar = LoadIconSprite("star.png");
            Sprite iconCoin = LoadIconSprite("currency-eur.png");
            Sprite iconChart = LoadIconSprite("chart-bar.png");
            Sprite iconGear = LoadIconSprite("gear.png");
            Sprite iconExit = LoadIconSprite("sign-out.png");
            Sprite iconBus = LoadIconSprite("bus.png");
            Sprite iconPlay = LoadIconSprite("play.png");
            Sprite iconTrash = LoadIconSprite("trash.png");
            Sprite iconCalendar = LoadIconSprite("calendar-blank.png");
            Sprite iconClock = LoadIconSprite("clock.png");
            Sprite iconWrench = LoadIconSprite("wrench.png");
            Sprite iconCustomize = LoadIconSprite("storefront.png");
            Sprite iconBack = LoadIconSprite("arrow-left.png");
            Sprite iconWarning = LoadIconSprite("warning.png");
            Sprite iconLock = LoadIconSprite("lock.png");
            Sprite iconCheck = LoadIconSprite("star.png");
            Sprite iconUsers = LoadIconSprite("users.png") ?? iconUser;
            Sprite iconGauge = LoadIconSprite("gauge.png") ?? iconClock;

            // =========================================================
            // ZONA DE ARRASTRE DEL AUTOBÚS 3D (capa inferior, mitad derecha)
            // Se crea antes que los paneles para que no bloquee la UI interactiva;
            // C3 podrá reajustar su encuadre a la composición del Garaje.
            // =========================================================
            GameObject busDragZoneGo = CreatePanel(
                canvasGo.transform,
                "BusShowcaseDragZone",
                new Color(0f, 0f, 0f, 0f),
                new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            busDragZoneGo.GetComponent<Image>().raycastTarget = true;
            BusShowcaseDragZone busDragZone = busDragZoneGo.AddComponent<BusShowcaseDragZone>();
            busDragZone.Configure(showcaseController, 0.20f);

            // =========================================================
            // BARRA SUPERIOR ESTANDARIZADA (76 px, columna izq x=28..868)
            // =========================================================
            GameObject headerPanel = CreateSkinnedBorderedPanel(
                canvasGo.transform,
                "Panel_Header",
                panelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, HeaderHeight),
                1.4f);

            // El header global sigue activo para la navegación y los tests, pero se oculta
            // visualmente en las pantallas que muestran su propia cabecera de panel derecho.
            CanvasGroup headerCanvasGroup = headerPanel.AddComponent<CanvasGroup>();

            // Bloque Conductor (x = 28, ancho 260 -> 28..288)
            CreateIconImage(
                headerPanel.transform,
                "Icon_HeaderUser",
                iconUser,
                theme.OchreAccent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(36f, 36f));

            TextMeshProUGUI headerDriverNameText = CreateText(
                headerPanel.transform,
                "Text_HeaderDriverName",
                "Conductor",
                21f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(74f, 12f), new Vector2(260f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI headerScheduleText = CreateText(
                headerPanel.transform,
                "Text_HeaderSchedule",
                "Sem 1/52 · Lunes · Jor 1/260",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(74f, -13f), new Vector2(260f, 24f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // Pill Reputación (x = 352, ancho 190 -> 352..542)
            GameObject repBadge = CreateSkinnedBorderedPanel(
                headerPanel.transform,
                "Badge_HeaderReputation",
                pillSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(352f, 0f), new Vector2(190f, 44f), 1.2f);
            CreateIconImage(
                repBadge.transform,
                "Icon_RepStar",
                iconStar,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(22f, 22f));
            TextMeshProUGUI headerRepText = CreateText(
                repBadge.transform,
                "Text_HeaderReputation",
                "50.0",
                20f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(-60f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // Pill Saldo (x = 556, ancho 270 -> 556..826 alineado al bloque izquierdo del Hub)
            GameObject balanceBadge = CreateSkinnedBorderedPanel(
                headerPanel.transform,
                "Badge_HeaderBalance",
                pillSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(556f, 0f), new Vector2(270f, 44f), 1.2f);
            CreateIconImage(
                balanceBadge.transform,
                "Icon_BalanceCoin",
                iconCoin,
                theme.BusGreenSoft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(22f, 22f));
            TextMeshProUGUI headerBalanceText = CreateText(
                balanceBadge.transform,
                "Text_HeaderBalance",
                "0.00 €",
                20f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.BusGreenSoft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(-60f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // Bloque derecho Header (margen -28 px)
            Button navStatsBtn = CreateIconButton(
                headerPanel.transform, "Btn_NavStats", "Estadísticas", iconChart,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-342f, 0f), new Vector2(182f, 46f), ButtonRole.Neutral, 18f);

            Button navSettingsBtn = CreateIconButton(
                headerPanel.transform, "Btn_NavSettings", "Ajustes", iconGear,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-176f, 0f), new Vector2(152f, 46f), ButtonRole.Neutral, 18f);

            Button exitToProfilesBtn = CreateIconButton(
                headerPanel.transform, "Btn_ExitToProfiles", "Salir", iconExit,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(134f, 46f), ButtonRole.Danger, 18f);
            UiButtonHoverAnimator exitHoverAnim = exitToProfilesBtn.GetComponent<UiButtonHoverAnimator>()
                ?? exitToProfilesBtn.gameObject.AddComponent<UiButtonHoverAnimator>();
            exitHoverAnim.Configure(theme);

            // =========================================================
            // PANTALLA PARTIDAS: gestión de conductores a pantalla completa
            // =========================================================
            GameObject profilesPanel = CreateSkinnedBorderedPanel(
                canvasGo.transform,
                "Panel_ProfilesScreen",
                panelSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                1.5f);
            SetStretchOffsets(profilesPanel, 0f, 0f, 0f, 0f);

            // Cabecera full-screen: atrás (izquierda), título PARTIDAS y Ajustes (derecha)
            Button profilesBackBtn = CreateProfilesHeaderIconButton(
                profilesPanel.transform,
                "Btn_ProfilesBack",
                iconBack,
                theme.SealRingSprite,
                buttonSkin,
                theme,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(56f, -48f), new Vector2(72f, 72f),
                30f);
            profilesBackBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            CreateText(
                profilesPanel.transform,
                "Text_ProfilesTitle",
                "PARTIDAS",
                52f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(148f, -48f), new Vector2(720f, 88f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Button profilesSettingsBtn = CreateProfilesHeaderIconButton(
                profilesPanel.transform,
                "Btn_ProfilesSettings",
                iconGear,
                theme.SealRingSprite,
                buttonSkin,
                theme,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-56f, -48f), new Vector2(72f, 72f),
                30f);

            // Contenedor central de la lista (columna centrada, no columna izquierda)
            GameObject profilesBody = new GameObject("ProfilesBody", typeof(RectTransform));
            profilesBody.transform.SetParent(profilesPanel.transform, false);
            RectTransform profilesBodyRt = profilesBody.GetComponent<RectTransform>();
            profilesBodyRt.anchorMin = Vector2.zero;
            profilesBodyRt.anchorMax = Vector2.one;
            profilesBodyRt.offsetMin = new Vector2(300f, 40f);
            profilesBodyRt.offsetMax = new Vector2(-300f, -190f);

            // Lista de carnés de conductor con scroll vertical
            RectTransform profilesListContent = CreateVerticalScrollList(
                profilesBody.transform,
                "Scroll_Profiles",
                new Color(theme.SurfaceElevated.r, theme.SurfaceElevated.g, theme.SurfaceElevated.b, 0f),
                Vector2.zero,
                Vector2.one,
                new Vector2(0f, 36f),
                new Vector2(0f, 0f));

            TextMeshProUGUI profilesFeedbackText = CreateText(
                profilesBody.transform,
                "Text_ProfilesFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(4f, 2f), new Vector2(0f, 26f),
                theme,
                FontStyles.Italic,
                TextWrappingModes.NoWrap);

            const int maxProfileSlots = 10;
            GameObject[] profileCardContainers = new GameObject[maxProfileSlots];
            Button[] profileSelectButtons = new Button[maxProfileSlots];
            Button[] profileDeleteButtons = new Button[maxProfileSlots];
            TextMeshProUGUI[] profileCardNameTexts = new TextMeshProUGUI[maxProfileSlots];
            TextMeshProUGUI[] profileCardSubtitleTexts = new TextMeshProUGUI[maxProfileSlots];
            TextMeshProUGUI[] profileCardRepTexts = new TextMeshProUGUI[maxProfileSlots];
            TextMeshProUGUI[] profileCardBalanceTexts = new TextMeshProUGUI[maxProfileSlots];

            for (int i = 0; i < maxProfileSlots; i++)
            {
                GameObject card = CreateSkinnedBorderedPanel(
                    profilesListContent,
                    $"Card_ProfileSlot_{i}",
                    paperSkin,
                    theme.PaperSurface,
                    theme.PaperBorder,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 132f), 2f);
                LayoutElement cardLayout = card.AddComponent<LayoutElement>();
                cardLayout.preferredHeight = 132f;
                cardLayout.minHeight = 132f;

                // Retrato cuadrado oscuro con silueta de usuario
                GameObject avatarBox = CreatePanel(
                    card.transform,
                    "Icon_ProfileUserBox",
                    theme.InkDark,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f), new Vector2(100f, 100f));
                avatarBox.GetComponent<Image>().raycastTarget = false;
                CreateIconImage(
                    avatarBox.transform,
                    "Icon_ProfileUser",
                    iconUser,
                    theme.PaperSurface,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(64f, 64f));

                profileCardNameTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileName_{i}",
                    $"Conductor {i + 1}",
                    theme.TitleSize,
                    TextRole.Title,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(136f, -12f), new Vector2(620f, 44f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Truncate);

                profileCardSubtitleTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileSubtitle_{i}",
                    "Sem 1 · Jor 0/260",
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkMuted,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(136f, -50f), new Vector2(420f, 26f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Truncate);

                CreateIconImage(
                    card.transform,
                    "Icon_ProfileRep",
                    iconStar,
                    theme.OchreAccent,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(140f, 16f), new Vector2(18f, 18f));
                profileCardRepTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileRep_{i}",
                    "50.0",
                    theme.MinTextSize,
                    TextRole.Data,
                    TextAlignmentOptions.MidlineLeft,
                    theme.OchreAccent,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(162f, 13f), new Vector2(90f, 26f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                CreateIconImage(
                    card.transform,
                    "Icon_ProfileCoin",
                    iconCoin,
                    theme.BusGreen,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(270f, 16f), new Vector2(18f, 18f));
                profileCardBalanceTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileBalance_{i}",
                    "0 €",
                    theme.MinTextSize,
                    TextRole.Data,
                    TextAlignmentOptions.MidlineLeft,
                    theme.BusGreen,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(292f, 13f), new Vector2(150f, 26f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                Button loadBtn = CreateIconOnlyButton(
                    card.transform,
                    $"Btn_ProfileSlot_{i}",
                    iconPlay,
                    buttonSkin, theme,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-124f, 0f), new Vector2(96f, 84f),
                    ButtonRole.Primary,
                    40f);

                Button deleteBtn = CreateIconOnlyButton(
                    card.transform,
                    $"Btn_DeleteProfile_{i}",
                    iconTrash,
                    buttonSkin, theme,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-24f, 0f), new Vector2(60f, 60f),
                    ButtonRole.Danger,
                    28f);
                Image deleteIcon = deleteBtn.transform.Find("Icon")?.GetComponent<Image>();
                if (deleteIcon != null)
                {
                    deleteIcon.color = theme.InkDark;
                }

                profileCardContainers[i] = card;
                profileSelectButtons[i] = loadBtn;
                profileDeleteButtons[i] = deleteBtn;
            }

            // Tarjeta "NUEVO CONDUCTOR" tras las tarjetas, dentro del scroll,
            // con fondo transparente y borde discontinuo atenuado.
            GameObject newProfileCard = CreatePanel(
                profilesListContent,
                "Card_NewProfile",
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 152f));
            Image newProfileBg = newProfileCard.GetComponent<Image>();
            if (dashedSkin != null)
            {
                newProfileBg.sprite = dashedSkin;
                newProfileBg.type = Image.Type.Sliced;
                newProfileBg.color = theme.TextMutedOnDark;
            }
            else
            {
                newProfileBg.color = new Color(theme.SurfaceBase.r, theme.SurfaceBase.g, theme.SurfaceBase.b, 0f);
            }

            LayoutElement newProfileLayout = newProfileCard.AddComponent<LayoutElement>();
            newProfileLayout.preferredHeight = 152f;
            newProfileLayout.minHeight = 152f;

            CreateText(
                newProfileCard.transform,
                "Text_NewProfileLabel",
                "NUEVO CONDUCTOR",
                28f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), new Vector2(260f, 56f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TMP_InputField profileInput = CreateInputField(
                newProfileCard.transform,
                "Input_ProfileName",
                "Nombre...",
                cardSkin,
                theme,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(90f, 0f), new Vector2(-460f, 72f));
            if (profileInput.GetComponent<GamepadFriendlyInputField>() == null)
            {
                profileInput.gameObject.AddComponent<GamepadFriendlyInputField>();
            }

            UiSelectableFocusRing profileInputFocusRing = profileInput.GetComponent<UiSelectableFocusRing>()
                ?? profileInput.gameObject.AddComponent<UiSelectableFocusRing>();
            profileInputFocusRing.Configure(theme);

            // Subrayado sin caja: fondo transparente y línea inferior en papel.
            Image inputBackground = profileInput.GetComponent<Image>();
            if (inputBackground != null)
            {
                inputBackground.sprite = null;
                inputBackground.color = new Color(theme.SurfaceBase.r, theme.SurfaceBase.g, theme.SurfaceBase.b, 0f);
            }

            Outline inputOutline = profileInput.GetComponent<Outline>();
            if (inputOutline != null)
            {
                UnityEngine.Object.DestroyImmediate(inputOutline);
            }

            GameObject inputUnderline = CreatePanel(
                newProfileCard.transform,
                "Input_ProfileNameUnderline",
                theme.PaperBorder,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(90f, -37f), new Vector2(-460f, 2f));
            inputUnderline.GetComponent<Image>().raycastTarget = false;

            Button createProfileBtn = CreateIconOnlyButton(
                newProfileCard.transform,
                "Btn_CreateProfile",
                LoadIconSprite("plus.png"),
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(84f, 84f),
                ButtonRole.Primary,
                36f);

            // =========================================================
            // PANTALLA INICIO (Panel_StartScreen, mockup 01)
            // =========================================================
            GameObject startPanel = new GameObject("Panel_StartScreen", typeof(RectTransform));
            startPanel.transform.SetParent(canvasGo.transform, false);
            RectTransform startPanelRt = startPanel.GetComponent<RectTransform>();
            startPanelRt.anchorMin = Vector2.zero;
            startPanelRt.anchorMax = Vector2.one;
            startPanelRt.offsetMin = Vector2.zero;
            startPanelRt.offsetMax = Vector2.zero;

            // Velo global sutil y velo de lectura a la izquierda para dejar ver el autobús
            GameObject startOverlay = CreatePanel(
                startPanel.transform,
                "Panel_StartOverlay",
                theme.ModalHeaderOverlay,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            startOverlay.GetComponent<Image>().raycastTarget = false;

            // Degradado cálido por bandas solapadas: opaco a la izquierda y transparente
            // hacia el 60-65%, sin costura vertical. Todo el color sale de SurfaceElevated.
            const int startVeilBandCount = 24;
            const float startVeilReach = 0.70f;
            float startVeilStep = startVeilReach / (startVeilBandCount - 1);
            for (int i = 0; i < startVeilBandCount; i++)
            {
                float t = i / (float)(startVeilBandCount - 1);
                float start = i * startVeilStep;
                float width = startVeilStep;
                float fall = Mathf.InverseLerp(0.38f, 0.85f, t);
                float alpha = 1f - (fall * fall);
                if (alpha <= 0.001f)
                {
                    continue;
                }

                GameObject startVeilBand = CreatePanel(
                    startPanel.transform,
                    $"Panel_StartVeilBand_{i}",
                    new Color(
                        theme.SurfaceElevated.r,
                        theme.SurfaceElevated.g,
                        theme.SurfaceElevated.b,
                        alpha),
                    new Vector2(start, 0f),
                    new Vector2(start + width, 1f),
                    new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero);
                startVeilBand.GetComponent<Image>().raycastTarget = false;
            }

            // Título hero en dos líneas
            CreateText(
                startPanel.transform,
                "Text_StartTitle",
                "CAMPUS BUS",
                136f,
                TextRole.Title,
                TextAlignmentOptions.TopLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(120f, -100f), new Vector2(1200f, 190f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateText(
                startPanel.transform,
                "Text_StartTitleSecond",
                "DRIVER",
                136f,
                TextRole.Title,
                TextAlignmentOptions.TopLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(120f, -270f), new Vector2(1200f, 190f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // Cartel LED de línea (carcasa + rejilla + fuente Doto ámbar)
            GameObject startLed = CreatePanel(
                startPanel.transform,
                "Panel_StartLed",
                theme.LedHousingDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(120f, -525f), new Vector2(760f, 120f));
            startLed.GetComponent<Image>().raycastTarget = false;

            GameObject startLedGrid = CreatePanel(
                startLed.transform,
                "DotGridOverlay",
                theme.LedHousingDark,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            RectTransform startLedGridRt = startLedGrid.GetComponent<RectTransform>();
            startLedGridRt.offsetMin = new Vector2(3f, 3f);
            startLedGridRt.offsetMax = new Vector2(-3f, -3f);
            Image startLedGridImage = startLedGrid.GetComponent<Image>();
            startLedGridImage.raycastTarget = false;

            TextMeshProUGUI startLedText = CreateText(
                startLed.transform,
                "Text_StartLed",
                "LC-01 CÁNOVAS > CAMPUS",
                theme.LedSize,
                TextRole.Led,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(-56f, 40f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            LedDotMatrixDisplay startLedDisplay = startLed.AddComponent<LedDotMatrixDisplay>();
            startLedDisplay.ConfigureReferences(theme, startLedText, null, startLedGridImage, 42f);
            startLedDisplay.SetDisplayText("LC-01 CÁNOVAS > CAMPUS");
            CampusUiTheme.ApplyHardShadow(startLed, theme.HardShadowColor, theme.HardShadowOffset);

            // CTA diegético de papel: PULSA PARA CONDUCIR
            GameObject startCta = CreateSkinnedBorderedPanel(
                startPanel.transform,
                "Card_StartCta",
                paperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(120f, -705f), new Vector2(600f, 120f),
                2f);

            Button startCtaButton = startCta.AddComponent<Button>();
            Image startCtaBackground = startCta.GetComponent<Image>();
            startCtaButton.targetGraphic = startCtaBackground;
            startCtaButton.transition = Selectable.Transition.ColorTint;
            ColorBlock startCtaColors = startCtaButton.colors;
            startCtaColors.normalColor = Color.white;
            startCtaColors.highlightedColor = Color.Lerp(Color.white, theme.BusGreenSoft, 0.16f);
            startCtaColors.pressedColor = Color.Lerp(Color.white, theme.BorderGranite, 0.22f);
            startCtaColors.selectedColor = Color.white;
            startCtaColors.disabledColor = theme.ButtonDisabledBackground;
            startCtaColors.colorMultiplier = 1f;
            startCtaColors.fadeDuration = theme.HoverTransitionSeconds;
            startCtaButton.colors = startCtaColors;

            UiButtonHoverAnimator startCtaHoverAnim = startCta.GetComponent<UiButtonHoverAnimator>()
                ?? startCta.AddComponent<UiButtonHoverAnimator>();
            startCtaHoverAnim.Configure(theme);

            CreateIconImage(
                startCta.transform,
                "Icon_StartCtaPlay",
                iconPlay,
                theme.BusGreen,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(42f, 0f), new Vector2(46f, 46f));

            CreateText(
                startCta.transform,
                "Text_StartCtaLabel",
                "PULSA PARA CONDUCIR",
                28f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(112f, 0f), new Vector2(450f, 54f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CampusUiTheme.ApplyHardShadow(startCta, theme.HardShadowColor, theme.HardShadowOffset);

            // Línea discontinua ámbar de calzada en la parte inferior
            for (int i = 0; i < 12; i++)
            {
                GameObject roadDash = CreatePanel(
                    startPanel.transform,
                    $"Dash_Road_{i}",
                    theme.SignalAmber,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(30f + (i * 160f), 78f), new Vector2(110f, 4f));
                roadDash.GetComponent<Image>().raycastTarget = false;
            }

            CreateText(
                startPanel.transform,
                "Text_StartVersion",
                "v0.1",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopRight,
                theme.TextMutedOnDark,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-48f, -28f), new Vector2(120f, 28f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // =========================================================
            // PANTALLA 2: GARAJE / HUB A PANTALLA COMPLETA (mockup 03)
            // =========================================================
            GameObject hubPanel = new GameObject("Panel_GameHub", typeof(RectTransform));
            hubPanel.transform.SetParent(canvasGo.transform, false);
            RectTransform hubPanelRt = hubPanel.GetComponent<RectTransform>();
            hubPanelRt.anchorMin = Vector2.zero;
            hubPanelRt.anchorMax = Vector2.one;
            hubPanelRt.offsetMin = Vector2.zero;
            hubPanelRt.offsetMax = Vector2.zero;

            // Fondo cálido bajo la barra superior, con velo progresivo hacia la derecha.
            GameObject hubBackdrop = new GameObject("Panel_HubBackdrop", typeof(RectTransform));
            hubBackdrop.transform.SetParent(hubPanel.transform, false);
            RectTransform hubBackdropRt = hubBackdrop.GetComponent<RectTransform>();
            hubBackdropRt.anchorMin = Vector2.zero;
            hubBackdropRt.anchorMax = Vector2.one;
            hubBackdropRt.offsetMin = Vector2.zero;
            hubBackdropRt.offsetMax = new Vector2(0f, -HeaderHeight);

            GameObject hubShade = CreatePanel(
                hubBackdrop.transform,
                "Panel_HubShade",
                theme.ModalHeaderOverlay,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            hubShade.GetComponent<Image>().raycastTarget = false;

            const int hubGradientBandCount = 20;
            const float hubGradientStart = 0.36f;
            float hubGradientStep = (1f - hubGradientStart) / hubGradientBandCount;
            for (int i = 0; i < hubGradientBandCount; i++)
            {
                float t = i / (float)(hubGradientBandCount - 1);
                float bandStart = hubGradientStart + (i * hubGradientStep);
                float bandAlpha = Mathf.Lerp(0f, 0.88f, t * t);
                GameObject hubGradientBand = CreatePanel(
                    hubBackdrop.transform,
                    $"Panel_HubGradientBand_{i}",
                    new Color(
                        theme.SurfaceElevated.r,
                        theme.SurfaceElevated.g,
                        theme.SurfaceElevated.b,
                        bandAlpha),
                    new Vector2(bandStart, 0f), new Vector2(bandStart + hubGradientStep, 1f),
                    new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                hubGradientBand.GetComponent<Image>().raycastTarget = false;
            }

            GameObject hubBottomShade = CreatePanel(
                hubBackdrop.transform,
                "Panel_HubBottomShade",
                new Color(
                    theme.SurfaceBase.r,
                    theme.SurfaceBase.g,
                    theme.SurfaceBase.b,
                    0.62f),
                new Vector2(0f, 0f), new Vector2(0f, 0.32f), new Vector2(0f, 0f),
                Vector2.zero, new Vector2(960f, 0f));
            Image hubBottomShadeImage = hubBottomShade.GetComponent<Image>();
            hubBottomShadeImage.sprite = EnsureHubBottomShadeFadeSprite();
            hubBottomShadeImage.type = Image.Type.Simple;
            hubBottomShadeImage.preserveAspect = false;
            hubBottomShadeImage.raycastTarget = false;

            // Textos heredados del hub: se mantienen cableados pero fuera de la composición.
            TextMeshProUGUI hubHeaderText = CreateText(
                hubPanel.transform,
                "Text_HubHeader",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(-4000f, -4000f), new Vector2(10f, 10f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
            hubHeaderText.gameObject.SetActive(false);

            TextMeshProUGUI hubDetailsText = CreateText(
                hubPanel.transform,
                "Text_HubDetails",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(-4000f, -4000f), new Vector2(10f, 10f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal);
            hubDetailsText.gameObject.SetActive(false);

            // Elipse ámbar bajo el autobús y pista de arrastre.
            Image busEllipse = CreateIconImage(
                hubPanel.transform,
                "Ellipse_BusShowcase",
                theme.SealRingSprite,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(110f, -590f), new Vector2(660f, 132f));
            busEllipse.preserveAspect = false;
            busEllipse.gameObject.SetActive(false);

            TextMeshProUGUI dragHintText = CreateText(
                hubPanel.transform,
                "Text_DragHint",
                "ARRASTRA PARA GIRAR",
                18f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(150f, -720f), new Vector2(560f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            dragHintText.gameObject.SetActive(false);

            // Información del autobús equipado y barra de mejoras.
            GameObject hubSwatchGo = CreateSkinnedBorderedPanel(
                hubPanel.transform,
                "Img_HubPaintSwatch",
                swatchSkin,
                theme.BusGreen,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -748f), new Vector2(24f, 24f), 1f);
            Image hubPaintSwatchImage = hubSwatchGo.GetComponent<Image>();
            hubPaintSwatchImage.raycastTarget = false;

            GameObject hubSwatchSecGo = CreateSkinnedPanel(
                hubSwatchGo.transform,
                "Img_HubPaintSwatchSecondary",
                swatchSkin,
                theme.SignalAmber,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(12f, 12f), Image.Type.Sliced);
            Image hubPaintSwatchSecondaryImage = hubSwatchSecGo.GetComponent<Image>();
            hubPaintSwatchSecondaryImage.raycastTarget = false;
            hubSwatchGo.SetActive(false);
            hubSwatchSecGo.SetActive(false);

            TextMeshProUGUI equippedBusSummaryText = CreateText(
                hubPanel.transform,
                "Text_EquippedBusSummary",
                "Verde Campus Cáceres · Sin Accesorio",
                26f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(76f, -748f), new Vector2(860f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Truncate);
            equippedBusSummaryText.gameObject.SetActive(false);

            TextMeshProUGUI hubUpgradeTotalText = CreateText(
                hubPanel.transform,
                "Text_HubUpgradeTotal",
                "MEJORAS 0 / 30",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -790f), new Vector2(300f, 26f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            hubUpgradeTotalText.gameObject.SetActive(false);

            GameObject hubUpgradeBar = CreateSkinnedBorderedPanel(
                hubPanel.transform,
                "Bar_SeasonProgress",
                pillSkin,
                theme.ProgressTrackBackground,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(100f, -806f), new Vector2(760f, 16f),
                1f);
            hubUpgradeBar.GetComponent<Image>().raycastTarget = false;

            GameObject hubSeasonFillGo = CreatePanel(
                hubUpgradeBar.transform,
                "Img_HubSeasonProgressFill",
                theme.SignalAmber,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f));
            Image hubSeasonProgressFill = hubSeasonFillGo.GetComponent<Image>();
            hubSeasonProgressFill.raycastTarget = false;
            hubSeasonProgressFill.sprite = pillSkin;
            hubSeasonProgressFill.type = Image.Type.Filled;
            hubSeasonProgressFill.fillMethod = Image.FillMethod.Horizontal;
            hubSeasonProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            hubSeasonProgressFill.fillAmount = 0f;

            // Cuadro de la semana actual con 7 celdas.
            GameObject calendarCard = new GameObject("Card_WeeklyCalendar", typeof(RectTransform));
            calendarCard.transform.SetParent(hubPanel.transform, false);
            RectTransform calendarCardRt = calendarCard.GetComponent<RectTransform>();
            calendarCardRt.anchorMin = new Vector2(0f, 1f);
            calendarCardRt.anchorMax = new Vector2(0f, 1f);
            calendarCardRt.pivot = new Vector2(0f, 1f);
            calendarCardRt.anchoredPosition = new Vector2(100f, -840f);
            calendarCardRt.sizeDelta = new Vector2(900f, 210f);

            TextMeshProUGUI calendarHeaderTitleText = CreateText(
                calendarCard.transform,
                "Text_CalendarHeaderTitle",
                "Enero · SEMANA 1/52",
                22f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(650f, 32f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI calendarSeasonProgressText = CreateText(
                calendarCard.transform,
                "Text_CalendarSeasonProgress",
                "Jor 1 / 260",
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.OchreAccent,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-140f, 0f), new Vector2(220f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI hubPeriodPillText = calendarHeaderTitleText;

            Button[] calendarDayButtons = new Button[DayCodes.Length];
            Image[] calendarDayBgs = new Image[DayCodes.Length];
            Outline[] calendarDayOutlines = new Outline[DayCodes.Length];
            TextMeshProUGUI[] calendarDayCodeTexts = new TextMeshProUGUI[DayCodes.Length];
            TextMeshProUGUI[] calendarDayShiftTexts = new TextMeshProUGUI[DayCodes.Length];
            TextMeshProUGUI[] calendarDayHoursTexts = new TextMeshProUGUI[DayCodes.Length];
            Image[] calendarDayStatusIcons = new Image[DayCodes.Length];
            GameObject[] calendarDayTodayBadges = new GameObject[DayCodes.Length];

            const float hubTileWidth = 100f;
            const float hubTileGap = 10f;
            for (int i = 0; i < DayCodes.Length; i++)
            {
                float x = i * (hubTileWidth + hubTileGap);
                GameObject tileGo = new GameObject($"DayTile_{DayCodes[i]}", typeof(RectTransform), typeof(Image), typeof(Button));
                tileGo.transform.SetParent(calendarCard.transform, false);

                RectTransform tileRt = tileGo.GetComponent<RectTransform>();
                tileRt.anchorMin = new Vector2(0f, 1f);
                tileRt.anchorMax = new Vector2(0f, 1f);
                tileRt.pivot = new Vector2(0f, 1f);
                tileRt.anchoredPosition = new Vector2(x, -44f);
                tileRt.sizeDelta = new Vector2(hubTileWidth, 150f);

                Image tileImg = tileGo.GetComponent<Image>();
                CampusUiTheme.ApplyImageSkin(tileImg, cardSkin, theme.SurfaceElevated);
                tileImg.raycastTarget = true;

                Outline tileOutline = CampusUiTheme.ApplyBorder(tileGo, theme.BorderGranite, 1.4f);

                Button tileBtn = tileGo.GetComponent<Button>();
                tileBtn.transition = Selectable.Transition.None;

                TextMeshProUGUI codeText = CreateText(
                    tileGo.transform,
                    "Text_DayCode",
                    DayCodes[i],
                    18f,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -8f), new Vector2(-8f, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                CreateText(
                    tileGo.transform,
                    "Text_DayNumber",
                    (i + 1).ToString(),
                    38f,
                    TextRole.Title,
                    TextAlignmentOptions.Center,
                    theme.TextOnDark,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -4f), new Vector2(-8f, 56f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                TextMeshProUGUI shiftText = CreateText(
                    tileGo.transform,
                    "Text_DayShift",
                    i < 5 ? $"J.{i + 1}" : "DESC",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 36f), new Vector2(-8f, 20f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
                shiftText.gameObject.SetActive(false);

                TextMeshProUGUI hoursText = CreateText(
                    tileGo.transform,
                    "Text_DayHours",
                    i < 5 ? "09-12" : "DESC",
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.Center,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 14f), new Vector2(-8f, 20f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap);
                hoursText.gameObject.SetActive(false);

                GameObject todayBadge = CreateSkinnedPanel(
                    tileGo.transform,
                    "Badge_Today",
                    pillSkin,
                    theme.CalendarCurrentAccent,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-4f, 4f), new Vector2(40f, 18f));
                todayBadge.GetComponent<Image>().raycastTarget = false;
                CreateText(
                    todayBadge.transform,
                    "Text_Today",
                    "HOY",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.InkDark,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero,
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
                todayBadge.SetActive(false);

                Image statusIcon = CreateIconImage(
                    tileGo.transform,
                    "Icon_DayStatus",
                    iconCheck,
                    theme.CalendarCompletedText,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 22f), new Vector2(20f, 20f));
                statusIcon.enabled = false;

                calendarDayButtons[i] = tileBtn;
                calendarDayBgs[i] = tileImg;
                calendarDayOutlines[i] = tileOutline;
                calendarDayCodeTexts[i] = codeText;
                calendarDayShiftTexts[i] = shiftText;
                calendarDayHoursTexts[i] = hoursText;
                calendarDayStatusIcons[i] = statusIcon;
                calendarDayTodayBadges[i] = todayBadge;
            }

            // Franja de detalle usada por el controller; oculta para respetar el mockup.
            GameObject detailStrip = CreateSkinnedBorderedPanel(
                calendarCard.transform,
                "Panel_CalendarDetailStrip",
                cardSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(0f, 80f), 1.2f);

            Image calendarDetailIcon = CreateIconImage(
                detailStrip.transform,
                "Icon_CalendarDetail",
                iconCalendar,
                theme.CalendarCurrentAccent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(28f, 28f));

            TextMeshProUGUI calendarDetailTitleText = CreateText(
                detailStrip.transform,
                "Text_CalendarDetailTitle",
                "Lunes (Jornada 1) · Jornada Normal [HOY]",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -14f), new Vector2(-74f, 26f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI calendarDetailChipsText = CreateText(
                detailStrip.transform,
                "Text_CalendarDetailChips",
                "Servicio estándar · Sin modificadores especiales",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(58f, 14f), new Vector2(-74f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            detailStrip.SetActive(false);

            // Tarjetas centrales de acción.
            GameObject customizeCard = CreateSkinnedBorderedPanel(
                hubPanel.transform,
                "Card_ActionCustomize",
                paperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(960f, -130f), new Vector2(400f, 340f),
                2f);

            Button customizeActionBtn = customizeCard.AddComponent<Button>();
            Image customizeCardBg = customizeCard.GetComponent<Image>();
            customizeActionBtn.targetGraphic = customizeCardBg;
            customizeActionBtn.transition = Selectable.Transition.ColorTint;
            ColorBlock customizeColors = customizeActionBtn.colors;
            customizeColors.normalColor = Color.white;
            customizeColors.highlightedColor = Color.Lerp(Color.white, theme.BusGreenSoft, 0.14f);
            customizeColors.pressedColor = Color.Lerp(Color.white, theme.PaperBorder, 0.22f);
            customizeColors.selectedColor = Color.white;
            customizeColors.disabledColor = theme.ButtonDisabledBackground;
            customizeColors.colorMultiplier = 1f;
            customizeColors.fadeDuration = theme.HoverTransitionSeconds;
            customizeActionBtn.colors = customizeColors;

            UiButtonHoverAnimator customizeHoverAnim = customizeCard.GetComponent<UiButtonHoverAnimator>()
                ?? customizeCard.AddComponent<UiButtonHoverAnimator>();
            customizeHoverAnim.Configure(theme);

            CreateIconImage(
                customizeCard.transform,
                "Icon_ActionCustomize",
                LoadIconSprite("paint-brush.png"),
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(32f, -34f), new Vector2(56f, 56f));

            CreateText(
                customizeCard.transform,
                "Text_ActionCustomizeTitle",
                "PERSONALIZAR\nAUTOBÚS",
                32f,
                TextRole.Title,
                TextAlignmentOptions.TopLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(32f, -118f), new Vector2(-48f, 110f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.Normal);

            CreateText(
                customizeCard.transform,
                "Text_ActionCustomizeSubtitle",
                "Color y accesorios",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.InkMuted,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(32f, 26f), new Vector2(-48f, 28f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            CampusUiTheme.ApplyHardShadow(customizeCard, theme.HardShadowColor, theme.HardShadowOffset);

            GameObject upgradesCard = CreateSkinnedBorderedPanel(
                hubPanel.transform,
                "Card_ActionUpgrades",
                paperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(960f, -500f), new Vector2(400f, 340f),
                2f);

            Button upgradesActionBtn = upgradesCard.AddComponent<Button>();
            Image upgradesCardBg = upgradesCard.GetComponent<Image>();
            upgradesActionBtn.targetGraphic = upgradesCardBg;
            upgradesActionBtn.transition = Selectable.Transition.ColorTint;
            ColorBlock upgradesColors = upgradesActionBtn.colors;
            upgradesColors.normalColor = Color.white;
            upgradesColors.highlightedColor = Color.Lerp(Color.white, theme.BusGreenSoft, 0.14f);
            upgradesColors.pressedColor = Color.Lerp(Color.white, theme.PaperBorder, 0.22f);
            upgradesColors.selectedColor = Color.white;
            upgradesColors.disabledColor = theme.ButtonDisabledBackground;
            upgradesColors.colorMultiplier = 1f;
            upgradesColors.fadeDuration = theme.HoverTransitionSeconds;
            upgradesActionBtn.colors = upgradesColors;

            UiButtonHoverAnimator upgradesHoverAnim = upgradesCard.GetComponent<UiButtonHoverAnimator>()
                ?? upgradesCard.AddComponent<UiButtonHoverAnimator>();
            upgradesHoverAnim.Configure(theme);

            CreateIconImage(
                upgradesCard.transform,
                "Icon_ActionUpgrades",
                iconWrench,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(32f, -34f), new Vector2(56f, 56f));

            CreateText(
                upgradesCard.transform,
                "Text_ActionUpgradesTitle",
                "MEJORAS",
                32f,
                TextRole.Title,
                TextAlignmentOptions.TopLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(32f, -150f), new Vector2(-48f, 48f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI hubUpgradeCardSubtitleText = CreateText(
                upgradesCard.transform,
                "Text_ActionUpgradesSubtitle",
                "Tienda · 0/30 instaladas",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.InkMuted,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(32f, 26f), new Vector2(-48f, 28f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            CampusUiTheme.ApplyHardShadow(upgradesCard, theme.HardShadowColor, theme.HardShadowOffset);

            // Tarjeta de próximo turno.
            GameObject nextShiftCard = CreateSkinnedBorderedPanel(
                hubPanel.transform,
                "Card_NextShiftBrief",
                paperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1400f, -130f), new Vector2(460f, 340f),
                2f);

            Button nextShiftCardBtn = nextShiftCard.GetComponent<Button>() ?? nextShiftCard.AddComponent<Button>();
            Image nextShiftCardBg = nextShiftCard.GetComponent<Image>();
            if (nextShiftCardBg != null)
            {
                nextShiftCardBg.raycastTarget = true;
            }

            nextShiftCardBtn.targetGraphic = nextShiftCardBg;
            nextShiftCardBtn.transition = Selectable.Transition.ColorTint;
            ColorBlock nextShiftColors = nextShiftCardBtn.colors;
            nextShiftColors.normalColor = Color.white;
            nextShiftColors.highlightedColor = Color.Lerp(Color.white, theme.BusGreenSoft, 0.14f);
            nextShiftColors.pressedColor = Color.Lerp(Color.white, theme.PaperBorder, 0.22f);
            nextShiftColors.selectedColor = Color.white;
            nextShiftColors.disabledColor = theme.ButtonDisabledBackground;
            nextShiftColors.colorMultiplier = 1f;
            nextShiftColors.fadeDuration = theme.HoverTransitionSeconds;
            nextShiftCardBtn.colors = nextShiftColors;

            UiButtonHoverAnimator nextShiftHoverAnim = nextShiftCard.GetComponent<UiButtonHoverAnimator>()
                ?? nextShiftCard.AddComponent<UiButtonHoverAnimator>();
            nextShiftHoverAnim.Configure(theme);

            CreateText(
                nextShiftCard.transform,
                "Text_NextShiftHeading",
                "PRÓXIMO TURNO",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -28f), new Vector2(-48f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI nextShiftEventText = CreateText(
                nextShiftCard.transform,
                "Text_NextShiftEvent",
                "LUNES · JORNADA 1",
                24f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -62f), new Vector2(-48f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI nextShiftSummaryText = CreateText(
                nextShiftCard.transform,
                "Text_NextShiftSummary",
                "09:00 - 12:00",
                44f,
                TextRole.Title,
                TextAlignmentOptions.TopLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -104f), new Vector2(-48f, 54f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            nextShiftSummaryText.enableAutoSizing = true;
            nextShiftSummaryText.fontSizeMin = 24f;
            nextShiftSummaryText.fontSizeMax = 44f;

            GameObject nextShiftModifiersContainerGo = new GameObject("Container_NextShiftModifiers", typeof(RectTransform));
            nextShiftModifiersContainerGo.transform.SetParent(nextShiftCard.transform, false);
            RectTransform nextShiftModifiersContainerRt = nextShiftModifiersContainerGo.GetComponent<RectTransform>();
            nextShiftModifiersContainerRt.anchorMin = new Vector2(0f, 1f);
            nextShiftModifiersContainerRt.anchorMax = new Vector2(1f, 1f);
            nextShiftModifiersContainerRt.pivot = new Vector2(0f, 1f);
            nextShiftModifiersContainerRt.anchoredPosition = new Vector2(24f, -168f);
            nextShiftModifiersContainerRt.sizeDelta = new Vector2(-48f, 152f);

            const int nextShiftModifierRowCount = 4;
            GameObject[] nextShiftModifierRows = new GameObject[nextShiftModifierRowCount];
            Image[] nextShiftModifierIcons = new Image[nextShiftModifierRowCount];
            TMP_Text[] nextShiftModifierLabels = new TMP_Text[nextShiftModifierRowCount];

            for (int i = 0; i < nextShiftModifierRowCount; i++)
            {
                GameObject rowGo = new GameObject($"Row_NextShiftModifier_{i}", typeof(RectTransform));
                rowGo.transform.SetParent(nextShiftModifiersContainerRt, false);
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.anchorMin = new Vector2(0f, 1f);
                rowRt.anchorMax = new Vector2(1f, 1f);
                rowRt.pivot = new Vector2(0f, 1f);
                rowRt.anchoredPosition = new Vector2(0f, -i * 36f);
                rowRt.sizeDelta = new Vector2(0f, 32f);

                nextShiftModifierRows[i] = rowGo;
                nextShiftModifierIcons[i] = CreateIconImage(
                    rowGo.transform,
                    "Icon_Modifier",
                    iconStar,
                    theme.InkMuted,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(22f, 22f));

                nextShiftModifierLabels[i] = CreateText(
                    rowGo.transform,
                    "Text_ModifierTitle",
                    string.Empty,
                    18f,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkDark,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(34f, 0f), new Vector2(-34f, 32f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Ellipsis);
            }

            Graphic[] nextShiftGraphics = nextShiftCard.GetComponentsInChildren<Graphic>(true);
            for (int g = 0; g < nextShiftGraphics.Length; g++)
            {
                if (nextShiftGraphics[g] != null && nextShiftGraphics[g].gameObject != nextShiftCard)
                {
                    nextShiftGraphics[g].raycastTarget = false;
                }
            }

            CampusUiTheme.ApplyHardShadow(nextShiftCard, theme.HardShadowColor, theme.HardShadowOffset);

            // Botón protagonista de comenzar jornada.
            GameObject playShiftGo = CreatePanel(
                hubPanel.transform,
                "Btn_PlayShift",
                theme.BusGreen,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1400f, -500f), new Vector2(460f, 162f));
            Image playShiftBg = playShiftGo.GetComponent<Image>();
            playShiftBg.raycastTarget = true;

            Button playShiftBtn = playShiftGo.AddComponent<Button>();
            playShiftBtn.targetGraphic = playShiftBg;
            CampusUiTheme.ApplyButtonRole(playShiftBtn, ButtonRole.Primary, theme);

            UiButtonHoverAnimator playShiftHoverAnim = playShiftGo.GetComponent<UiButtonHoverAnimator>()
                ?? playShiftGo.AddComponent<UiButtonHoverAnimator>();
            playShiftHoverAnim.Configure(theme);

            CreateIconImage(
                playShiftGo.transform,
                "Icon_PlayShift",
                iconPlay,
                theme.TextOnDark,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-38f, 0f), new Vector2(48f, 48f));

            TextMeshProUGUI playShiftTitleText = CreateText(
                playShiftGo.transform,
                "Text_PlayShiftTitle",
                "COMENZAR\nJORNADA",
                36f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(34f, 0f), new Vector2(310f, 110f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.Normal);

            // Selector del modo de jornada: alterna individual y cooperativa.
            HudIconGenerator.EnsureCoopSwitchIconGenerated();
            Sprite coopSwitchSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                HudIconGenerator.GetAssetPath(HudIconGenerator.CoopSwitchFile));

            GameObject toggleCoopGo = CreatePanel(
                hubPanel.transform,
                "Btn_ToggleCoopMode",
                theme.BusGreen,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1400f, -674f), new Vector2(460f, 56f));
            Image toggleCoopBg = toggleCoopGo.GetComponent<Image>();
            toggleCoopBg.raycastTarget = true;

            Button toggleCoopBtn = toggleCoopGo.AddComponent<Button>();
            toggleCoopBtn.targetGraphic = toggleCoopBg;
            CampusUiTheme.ApplyButtonRole(toggleCoopBtn, ButtonRole.Primary, theme);
            ApplyCoopButtonNeutralTint(toggleCoopBtn);
            toggleCoopBg.color = theme.BusGreen;

            Outline toggleCoopOutline = toggleCoopGo.AddComponent<Outline>();
            toggleCoopOutline.effectColor = Color.white;
            toggleCoopOutline.effectDistance = new Vector2(2.5f, -2.5f);
            toggleCoopOutline.enabled = false;

            Image toggleCoopIcon = CreateIconImage(
                toggleCoopGo.transform,
                "Icon_ToggleCoopMode",
                coopSwitchSprite,
                theme.TextOnDark,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(34f, 34f));

            UiButtonHoverAnimator toggleCoopHoverAnim = toggleCoopGo.GetComponent<UiButtonHoverAnimator>()
                ?? toggleCoopGo.AddComponent<UiButtonHoverAnimator>();
            toggleCoopHoverAnim.Configure(theme);

            playShiftHoverAnim.SetLinkedHoverPartner(toggleCoopHoverAnim);
            toggleCoopHoverAnim.SetLinkedHoverPartner(playShiftHoverAnim);

            // Botón de calendario anual con borde gris neutro.
            GameObject annualButtonGo = CreatePanel(
                hubPanel.transform,
                "Btn_OpenAnnualCalendar",
                theme.SurfaceElevated,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1400f, -760f), new Vector2(460f, 90f));
            Image annualButtonBg = annualButtonGo.GetComponent<Image>();
            annualButtonBg.raycastTarget = true;
            CampusUiTheme.ApplyBorder(annualButtonGo, theme.OffDutyGrey, 2f);

            Button openAnnualCalendarBtn = annualButtonGo.AddComponent<Button>();
            openAnnualCalendarBtn.targetGraphic = annualButtonBg;
            openAnnualCalendarBtn.transition = Selectable.Transition.ColorTint;
            ColorBlock annualColors = openAnnualCalendarBtn.colors;
            annualColors.normalColor = Color.white;
            annualColors.highlightedColor = Color.Lerp(Color.white, theme.SignalAmber, 0.16f);
            annualColors.pressedColor = Color.Lerp(Color.white, theme.BorderGranite, 0.22f);
            annualColors.selectedColor = Color.white;
            annualColors.disabledColor = theme.ButtonDisabledBackground;
            annualColors.colorMultiplier = 1f;
            annualColors.fadeDuration = theme.HoverTransitionSeconds;
            openAnnualCalendarBtn.colors = annualColors;
            UiButtonHoverAnimator annualHoverAnim = annualButtonGo.GetComponent<UiButtonHoverAnimator>()
                ?? annualButtonGo.AddComponent<UiButtonHoverAnimator>();
            annualHoverAnim.Configure(theme);

            CreateIconImage(
                annualButtonGo.transform,
                "Icon_OpenAnnualCalendar",
                iconCalendar,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), new Vector2(34f, 34f));

            CreateText(
                annualButtonGo.transform,
                "Text_OpenAnnualCalendar",
                "VER AÑO COMPLETO",
                24f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(72f, 0f), new Vector2(-96f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            // =========================================================
            // SUBVENTANA 1: TIENDA DE MEJORAS (Panel_UpgradesModal)
            // Panel de granito a la derecha sobre el garaje 3D.
            // =========================================================
            GameObject shopPanel = CampusUiScaffoldKit.CreateRightGaragePanel(
                canvasGo.transform,
                "Panel_UpgradesModal",
                panelSkin,
                theme);

            Button shopBackBtn = CampusUiScaffoldKit.CreatePanelHeader(
                shopPanel.transform,
                "TIENDA DE MEJORAS",
                iconWrench,
                theme.OchreAccent,
                iconBack,
                iconCoin,
                theme,
                out TMP_Text upgradesBalanceText);

            TextMeshProUGUI upgradesFeedbackText = CreateText(
                shopPanel.transform,
                "Text_UpgradesFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(-44f, 26f),
                theme,
                FontStyles.Italic,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            // Resumen textual de la tienda (oculto). Conserva el contrato de datos con los tests.
            TextMeshProUGUI upgradesSummaryText = CreateText(
                shopPanel.transform,
                "Text_ShopSummary",
                string.Empty,
                theme.BodySize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(-44f, 80f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);
            upgradesSummaryText.gameObject.SetActive(false);

            GameObject upgradesScroll = CampusUiScaffoldKit.CreateVerticalScrollContent(
                shopPanel.transform,
                "Scroll_Upgrades",
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 20f),
                new Vector2(-20f, -112f),
                theme,
                out RectTransform upgradesContent);

            ScrollRect upgradesScrollRect = upgradesScroll.GetComponent<ScrollRect>();
            if (upgradesScrollRect != null)
            {
                upgradesScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }

            Button[] upgradeButtons = new Button[UpgradeDisplayTitles.Length];
            TextMeshProUGUI[] upgradeButtonLabels = new TextMeshProUGUI[UpgradeDisplayTitles.Length];
            TextMeshProUGUI[] upgradeCardLevelTexts = new TextMeshProUGUI[UpgradeDisplayTitles.Length];
            Image[] upgradeLevelBlockImages = new Image[UpgradeDisplayTitles.Length * 5];

            for (int i = 0; i < UpgradeDisplayTitles.Length; i++)
            {
                GameObject card = CampusUiScaffoldKit.CreatePaperAccentCard(
                    upgradesContent,
                    $"Card_Upgrade_{i}",
                    Vector2.zero,
                    new Vector2(UpgradeRowWidth, UpgradeRowHeight),
                    theme,
                    out Image accentStripe);
                if (accentStripe != null)
                {
                    accentStripe.gameObject.SetActive(false);
                }

                LayoutElement rowLayout = card.AddComponent<LayoutElement>();
                rowLayout.preferredHeight = UpgradeRowHeight;
                rowLayout.minHeight = UpgradeRowHeight;
                rowLayout.flexibleWidth = 1f;

                GameObject iconBox = CreateSkinnedBorderedPanel(
                    card.transform,
                    "Icon_Upgrade",
                    pillSkin,
                    theme.SurfaceBase,
                    theme.BorderGranite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(24f, -25f), new Vector2(76f, 76f),
                    1.4f);

                CreateIconImage(
                    iconBox.transform,
                    "Glyph",
                    iconWrench,
                    theme.OchreAccent,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(38f, 38f));

                CreateText(
                    card.transform,
                    $"Text_UpgradeTitle_{i}",
                    UpgradeDisplayTitles[i].ToUpperInvariant(),
                    theme.SectionHeaderSize,
                    TextRole.SectionHeader,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(120f, -12f), new Vector2(-320f, 34f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Overflow);

                CreateText(
                    card.transform,
                    $"Text_UpgradeDesc_{i}",
                    UpgradeSubtitles[i],
                    theme.BodySize,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkMuted,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(120f, -48f), new Vector2(-320f, 24f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Overflow);

                CampusUiScaffoldKit.CreateLevelPips(
                    card.transform,
                    $"LevelPips_{i}",
                    5,
                    UpgradePipWidth,
                    UpgradePipHeight,
                    UpgradePipGap,
                    new Vector2(120f, -84f),
                    theme,
                    out Image[] levelPips);

                for (int b = 0; b < levelPips.Length; b++)
                {
                    upgradeLevelBlockImages[(i * 5) + b] = levelPips[b];
                }

                upgradeCardLevelTexts[i] = CreateText(
                    card.transform,
                    $"Text_UpgradeLevel_{i}",
                    "NV 0/5",
                    theme.LabelSize,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(UpgradePipsEndX + 12f, -76f), new Vector2(120f, 28f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Overflow);

                GameObject priceTagGo = CreateSkinnedBorderedPanel(
                    card.transform,
                    $"Btn_Upgrade_{i}",
                    pillSkin,
                    theme.SurfaceBase,
                    theme.BorderGranite,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-24f, 0f), new Vector2(148f, 48f),
                    1.5f);
                Image priceBackground = priceTagGo.GetComponent<Image>();
                priceBackground.raycastTarget = true;

                Button buyBtn = priceTagGo.AddComponent<Button>();
                buyBtn.targetGraphic = priceBackground;
                buyBtn.transition = Selectable.Transition.ColorTint;
                ColorBlock priceColors = buyBtn.colors;
                priceColors.normalColor = Color.white;
                priceColors.highlightedColor = Color.Lerp(Color.white, theme.SignalAmber, 0.18f);
                priceColors.pressedColor = Color.Lerp(Color.white, theme.SurfaceBase, 0.35f);
                priceColors.selectedColor = Color.white;
                priceColors.disabledColor = Color.white;
                priceColors.colorMultiplier = 1f;
                priceColors.fadeDuration = theme.HoverTransitionSeconds;
                buyBtn.colors = priceColors;

                UiButtonHoverAnimator buyHoverAnim = priceTagGo.GetComponent<UiButtonHoverAnimator>()
                    ?? priceTagGo.AddComponent<UiButtonHoverAnimator>();
                buyHoverAnim.Configure(theme);

                TextMeshProUGUI priceLabel = CreateText(
                    priceTagGo.transform,
                    "Label",
                    "200 €",
                    theme.LabelSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.SignalAmber,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-8f, -4f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Overflow);

                upgradeButtons[i] = buyBtn;
                upgradeButtonLabels[i] = priceLabel;
            }

            GarageShopUI garageShopUI = canvasGo.AddComponent<GarageShopUI>();
            SerializedObject shopUiSo = new SerializedObject(garageShopUI);
            shopUiSo.FindProperty("_theme").objectReferenceValue = theme;
            shopUiSo.FindProperty("_balanceText").objectReferenceValue = upgradesBalanceText;
            shopUiSo.FindProperty("_statusFeedbackText").objectReferenceValue = upgradesFeedbackText;
            shopUiSo.ApplyModifiedPropertiesWithoutUndo();

            // =========================================================
            // SUBVENTANA 2: PERSONALIZAR AUTOBÚS (Panel_CustomizeModal)
            // Panel de granito a la derecha sobre el garaje 3D.
            // =========================================================
            GameObject customizePanel = CampusUiScaffoldKit.CreateRightGaragePanel(
                canvasGo.transform,
                "Panel_CustomizeModal",
                panelSkin,
                theme);

            Button customizeBackBtn = CampusUiScaffoldKit.CreatePanelHeader(
                customizePanel.transform,
                "PERSONALIZAR AUTOBÚS",
                iconCustomize,
                theme.SignalAmber,
                iconBack,
                iconCoin,
                theme,
                out TMP_Text customizeBalanceText);

            TextMeshProUGUI customizeFeedbackText = CreateText(
                customizePanel.transform,
                "Text_CustomizeFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(-40f, 24f),
                theme,
                FontStyles.Italic);
            customizeFeedbackText.gameObject.SetActive(false);

            IReadOnlyList<CosmeticItemDefinition> catalogItems = CosmeticCatalog.CreateDefault().Items;
            var paints = new List<CosmeticItemDefinition>();
            var accessories = new List<CosmeticItemDefinition>();
            for (int i = 0; i < catalogItems.Count; i++)
            {
                if (catalogItems[i].Category == CosmeticCategory.BusPaint)
                {
                    paints.Add(catalogItems[i]);
                }
                else
                {
                    accessories.Add(catalogItems[i]);
                }
            }

            int totalCosmetics = paints.Count + accessories.Count;
            Button[] cosmeticButtons = new Button[totalCosmetics];
            TextMeshProUGUI[] cosmeticButtonLabels = new TextMeshProUGUI[totalCosmetics];
            TextMeshProUGUI[] cosmeticLabels = new TextMeshProUGUI[totalCosmetics];
            string[] cosmeticItemIds = new string[totalCosmetics];
            Image[] paintSwatchPrimary = new Image[totalCosmetics];
            Image[] paintSwatchSecondary = new Image[totalCosmetics];

            CampusUiScaffoldKit.CreateVerticalScrollContent(
                customizePanel.transform,
                "Scroll_Customize",
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 20f),
                new Vector2(-20f, -92f),
                theme,
                out RectTransform customizeContent);

            GameObject paintsSection = CreateCustomizeSectionContainer(
                customizeContent,
                "Section_Paints",
                "Text_PaintsSectionHeading",
                "PINTURAS DE CARROCERÍA",
                paints.Count,
                theme);

            int cosIdx = 0;
            for (int p = 0; p < paints.Count; p++)
            {
                CreateCustomizeCard(
                    paintsSection.transform,
                    paints[p],
                    cosIdx,
                    p,
                    swatchSkin,
                    buttonSkin,
                    theme,
                    cosmeticItemIds,
                    cosmeticButtons,
                    cosmeticButtonLabels,
                    cosmeticLabels,
                    paintSwatchPrimary,
                    paintSwatchSecondary);
                cosIdx++;
            }

            GameObject accessoriesSection = CreateCustomizeSectionContainer(
                customizeContent,
                "Section_Accessories",
                "Text_AccessoriesSectionHeading",
                "ACCESORIOS EXTERIORES",
                accessories.Count,
                theme);

            for (int a = 0; a < accessories.Count; a++)
            {
                CreateCustomizeCard(
                    accessoriesSection.transform,
                    accessories[a],
                    cosIdx,
                    a,
                    swatchSkin,
                    buttonSkin,
                    theme,
                    cosmeticItemIds,
                    cosmeticButtons,
                    cosmeticButtonLabels,
                    cosmeticLabels,
                    paintSwatchPrimary,
                    paintSwatchSecondary);
                cosIdx++;
            }

            // =========================================================
            // SUBVENTANA 3: ESTADÍSTICAS GLOBALES (Panel_StatsModal)
            // Panel de granito a la derecha sobre el garaje 3D: 8 tarjetas KPI
            // de papel en 2 columnas x 4 filas, sin scroll.
            // =========================================================
            GameObject statsPanel = CampusUiScaffoldKit.CreateRightGaragePanel(
                canvasGo.transform,
                "Panel_StatsModal",
                panelSkin,
                theme);

            Button statsBackBtn = CampusUiScaffoldKit.CreatePanelHeader(
                statsPanel.transform,
                "ESTADÍSTICAS GLOBALES",
                iconChart,
                theme.SignalAmber,
                iconBack,
                null,
                theme,
                out _);

            TextMeshProUGUI statsHeaderSubtitle = CreateText(
                statsPanel.transform,
                "Text_StatsHeaderSubtitle",
                "Conductor · Temporada 1",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -84f), new Vector2(640f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            // Resumen textual oculto: conserva el contrato de datos con los tests.
            TextMeshProUGUI statsSummaryText = CreateText(
                statsPanel.transform,
                "Text_StatsSummary",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -124f), new Vector2(-48f, 360f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);
            statsSummaryText.gameObject.SetActive(false);

            var statsKpiValues = new TextMeshProUGUI[8];
            var statsKpiSelectables = new Selectable[8];

            // KPI 0: Progreso de temporada (barra verde).
            GameObject kpiSeason = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_SeasonProgress",
                StatsKpiPosition(0, 0),
                "PROGRESO DE TEMPORADA",
                theme,
                out TextMeshProUGUI statProgressValueText);
            statsKpiValues[0] = statProgressValueText;
            statsKpiSelectables[0] = kpiSeason.GetComponent<Selectable>();
            RaiseStatsKpiValue(statProgressValueText, theme);

            GameObject progTrack = CreateSkinnedPanel(
                kpiSeason.transform,
                "ProgressBar_Track",
                progressSkin,
                theme.ProgressTrackBackground,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 42f), new Vector2(-48f, 14f));
            progTrack.GetComponent<Image>().raycastTarget = false;
            CampusUiTheme.ApplyBorder(progTrack, theme.PaperBorder, 1f);

            GameObject progFillGo = new GameObject("ProgressBar_Fill", typeof(RectTransform), typeof(Image));
            progFillGo.transform.SetParent(progTrack.transform, false);
            RectTransform progFillRt = progFillGo.GetComponent<RectTransform>();
            progFillRt.anchorMin = Vector2.zero;
            progFillRt.anchorMax = Vector2.one;
            progFillRt.offsetMin = Vector2.zero;
            progFillRt.offsetMax = Vector2.zero;
            Image statProgressBarFill = progFillGo.GetComponent<Image>();
            statProgressBarFill.sprite = progressSkin;
            statProgressBarFill.color = theme.BusGreen;
            statProgressBarFill.type = Image.Type.Filled;
            statProgressBarFill.fillMethod = Image.FillMethod.Horizontal;
            statProgressBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            statProgressBarFill.fillAmount = 0f;
            statProgressBarFill.raycastTarget = false;

            // KPI 1: Jornadas completadas.
            GameObject kpiCompleted = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_ShiftsCompleted",
                StatsKpiPosition(1, 0),
                "JORNADAS COMPLETADAS",
                theme,
                out TextMeshProUGUI statCompletedValueText);
            statsKpiValues[1] = statCompletedValueText;
            statsKpiSelectables[1] = kpiCompleted.GetComponent<Selectable>();

            // KPI 2: Objetivos cumplidos.
            GameObject kpiObjectives = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_ObjectivesMet",
                StatsKpiPosition(0, 1),
                "OBJETIVOS CUMPLIDOS",
                theme,
                out TextMeshProUGUI statObjectivesValueText);
            statsKpiValues[2] = statObjectivesValueText;
            statsKpiSelectables[2] = kpiObjectives.GetComponent<Selectable>();

            // KPI 3: Pasajeros transportados.
            GameObject kpiPassengers = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_Passengers",
                StatsKpiPosition(1, 1),
                "PASAJEROS TRANSPORTADOS",
                theme,
                out TextMeshProUGUI statPassengersValueText);
            statsKpiValues[3] = statPassengersValueText;
            statsKpiSelectables[3] = kpiPassengers.GetComponent<Selectable>();

            // KPI 4: Ingresos totales.
            GameObject kpiEarnings = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_Earnings",
                StatsKpiPosition(0, 2),
                "INGRESOS TOTALES",
                theme,
                out TextMeshProUGUI statEarningsValueText);
            statsKpiValues[4] = statEarningsValueText;
            statsKpiSelectables[4] = kpiEarnings.GetComponent<Selectable>();

            // KPI 5: Reputación con barra mín / actual / máx.
            GameObject kpiReputation = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_Reputation",
                StatsKpiPosition(1, 2),
                "REPUTACIÓN",
                theme,
                out TextMeshProUGUI statReputationValueText);
            statsKpiValues[5] = statReputationValueText;
            statsKpiSelectables[5] = kpiReputation.GetComponent<Selectable>();
            RaiseStatsKpiValue(statReputationValueText, theme);

            TextMeshProUGUI statReputationRangeText = CreateText(
                kpiReputation.transform,
                "Text_KPIRangeSummary",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                Vector2.zero, Vector2.zero,
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);
            statReputationRangeText.gameObject.SetActive(false);

            GameObject repTrack = CreateSkinnedPanel(
                kpiReputation.transform,
                "RepRangeBar_Track",
                progressSkin,
                theme.ProgressTrackBackground,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(-48f, 12f));
            repTrack.GetComponent<Image>().raycastTarget = false;
            CampusUiTheme.ApplyBorder(repTrack, theme.PaperBorder, 1f);

            GameObject repCurrentGo = new GameObject("RepRangeBar_Current", typeof(RectTransform), typeof(Image));
            repCurrentGo.transform.SetParent(repTrack.transform, false);
            RectTransform repCurrentRt = repCurrentGo.GetComponent<RectTransform>();
            repCurrentRt.anchorMin = Vector2.zero;
            repCurrentRt.anchorMax = Vector2.one;
            repCurrentRt.offsetMin = Vector2.zero;
            repCurrentRt.offsetMax = Vector2.zero;
            Image statsRepCurrentBar = repCurrentGo.GetComponent<Image>();
            statsRepCurrentBar.sprite = progressSkin;
            statsRepCurrentBar.color = theme.BusGreenSoft;
            statsRepCurrentBar.type = Image.Type.Filled;
            statsRepCurrentBar.fillMethod = Image.FillMethod.Horizontal;
            statsRepCurrentBar.fillOrigin = (int)Image.OriginHorizontal.Left;
            statsRepCurrentBar.fillAmount = 0.5f;
            statsRepCurrentBar.raycastTarget = false;

            RectTransform statsRepMinMarker = CreateRangeMarker(repTrack.transform, "Marker_RepMin", theme.AlertRed, 0.5f);
            RectTransform statsRepMaxMarker = CreateRangeMarker(repTrack.transform, "Marker_RepMax", theme.BusGreen, 0.5f);

            TextMeshProUGUI statReputationMinText = CreateText(
                kpiReputation.transform,
                "Text_ReputationMin",
                "mín 0",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 20f), new Vector2(140f, 24f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            TextMeshProUGUI statReputationMaxText = CreateText(
                kpiReputation.transform,
                "Text_ReputationMax",
                "máx 0",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineRight,
                theme.InkMuted,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 20f), new Vector2(140f, 24f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            // KPI 6: Incidentes.
            GameObject kpiIncidents = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_Incidents",
                StatsKpiPosition(0, 3),
                "INCIDENTES",
                theme,
                out TextMeshProUGUI statIncidentsValueText);
            statsKpiValues[6] = statIncidentsValueText;
            statsKpiSelectables[6] = kpiIncidents.GetComponent<Selectable>();

            // KPI 7: Jornadas abandonadas.
            GameObject kpiAbandoned = CreateStatsKpiTile(
                statsPanel.transform,
                "KPI_Abandoned",
                StatsKpiPosition(1, 3),
                "JORNADAS ABANDONADAS",
                theme,
                out TextMeshProUGUI statAbandonedValueText);
            statsKpiValues[7] = statAbandonedValueText;
            statsKpiSelectables[7] = kpiAbandoned.GetComponent<Selectable>();

            // =========================================================
            // SUBVENTANA 4: CALENDARIO ANUAL A PANTALLA COMPLETA (mockup 04)
            // =========================================================
            GameObject annualCalendarPanel = CreateSkinnedBorderedPanel(
                canvasGo.transform,
                "Panel_AnnualCalendarModal",
                panelSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                1.5f);
            SetStretchOffsets(annualCalendarPanel, 0f, 0f, 0f, 0f);

            GameObject annualShade = CreatePanel(
                annualCalendarPanel.transform,
                "Panel_AnnualShade",
                theme.ModalHeaderOverlay,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            annualShade.GetComponent<Image>().raycastTarget = false;

            Button annualCalendarBackBtn = CreateProfilesHeaderIconButton(
                annualCalendarPanel.transform,
                "Btn_AnnualCalendarBack",
                iconBack,
                theme.SealRingSprite,
                buttonSkin,
                theme,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(56f, -40f), new Vector2(68f, 68f),
                28f);
            annualCalendarBackBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            TextMeshProUGUI annualCalendarTitleText = CreateText(
                annualCalendarPanel.transform,
                "Text_AnnualCalendarTitle",
                "CALENDARIO ANUAL · AÑO 1",
                52f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(146f, -24f), new Vector2(1100f, 72f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI annualCalendarMonthSubtitleText = CreateText(
                annualCalendarPanel.transform,
                "Text_AnnualMonthSubtitle",
                "Enero · Semanas 1-5 · Mes en curso",
                22f,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(148f, -94f), new Vector2(1100f, 28f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // Selector de 12 meses en una sola fila.
            Button[] annualMonthButtons = new Button[AnnualCalendarSchedule.MonthCount];
            Image[] annualMonthBackgrounds = new Image[AnnualCalendarSchedule.MonthCount];
            Outline[] annualMonthOutlines = new Outline[AnnualCalendarSchedule.MonthCount];

            const float annualMonthWidth = 80f;
            const float annualMonthGap = 6f;
            const float annualMonthStartX = 64f;
            for (int m = 0; m < AnnualCalendarSchedule.MonthCount; m++)
            {
                float x = annualMonthStartX + m * (annualMonthWidth + annualMonthGap);
                Button monthBtn = CreateButton(
                    annualCalendarPanel.transform,
                    $"Btn_AnnualMonth_{m + 1}",
                    ShortMonthNames[m],
                    buttonSkin, theme,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, -148f), new Vector2(annualMonthWidth, 44f),
                    ButtonRole.Neutral,
                    18f);
                Outline monthOutline = CampusUiTheme.ApplyBorder(monthBtn.gameObject, theme.BorderGranite, 1.2f);
                annualMonthButtons[m] = monthBtn;
                annualMonthBackgrounds[m] = monthBtn.GetComponent<Image>();
                annualMonthOutlines[m] = monthOutline;
            }

            // Cabecera LUN..DOM y cuadrícula 5x7.
            const float annualCellWidth = 136f;
            const float annualCellHeight = 126f;
            const float annualCellGap = 8f;
            const float annualGridStartX = 64f;
            const float annualGridStartY = -230f;

            for (int d = 0; d < DayCodes.Length; d++)
            {
                float x = annualGridStartX + d * (annualCellWidth + annualCellGap);
                CreateText(
                    annualCalendarPanel.transform,
                    $"Text_AnnualWeekday_{DayCodes[d]}",
                    DayCodes[d],
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    d < 5 ? theme.TextMutedOnDark : theme.CalendarWeekendText,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, -200f), new Vector2(annualCellWidth, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
            }

            const int annualCellCount = 35;
            GameObject[] annualDayCellContainers = new GameObject[annualCellCount];
            Button[] annualDayCellButtons = new Button[annualCellCount];
            Image[] annualDayCellBgs = new Image[annualCellCount];
            Outline[] annualDayCellOutlines = new Outline[annualCellCount];
            TextMeshProUGUI[] annualDayNumberTexts = new TextMeshProUGUI[annualCellCount];
            TextMeshProUGUI[] annualDayHoursTexts = new TextMeshProUGUI[annualCellCount];
            TextMeshProUGUI[] annualDayEventTexts = new TextMeshProUGUI[annualCellCount];
            Image[] annualDayEventIcons = new Image[annualCellCount];
            Image[] annualDayLockIcons = new Image[annualCellCount];
            GameObject[] annualDayTodayBadges = new GameObject[annualCellCount];
            EventStampWidget[] annualStamps = new EventStampWidget[annualCellCount];

            for (int i = 0; i < annualCellCount; i++)
            {
                int col = i % 7;
                int row = i / 7;
                float x = annualGridStartX + col * (annualCellWidth + annualCellGap);
                float y = annualGridStartY - row * (annualCellHeight + annualCellGap);

                GameObject cellGo = new GameObject($"AnnualDayCell_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                cellGo.transform.SetParent(annualCalendarPanel.transform, false);

                RectTransform cellRt = cellGo.GetComponent<RectTransform>();
                cellRt.anchorMin = new Vector2(0f, 1f);
                cellRt.anchorMax = new Vector2(0f, 1f);
                cellRt.pivot = new Vector2(0f, 1f);
                cellRt.anchoredPosition = new Vector2(x, y);
                cellRt.sizeDelta = new Vector2(annualCellWidth, annualCellHeight);

                Image cellBg = cellGo.GetComponent<Image>();
                CampusUiTheme.ApplyImageSkin(cellBg, cardSkin, theme.SurfaceElevated);
                cellBg.raycastTarget = true;

                Outline cellOutline = CampusUiTheme.ApplyBorder(cellGo, theme.BorderGranite, 1.2f);
                Button cellBtn = cellGo.GetComponent<Button>();
                cellBtn.transition = Selectable.Transition.None;

                TextMeshProUGUI numText = CreateText(
                    cellGo.transform,
                    "Text_CellDayNumber",
                    (i + 1).ToString(),
                    32f,
                    TextRole.Title,
                    TextAlignmentOptions.TopLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(10f, -8f), new Vector2(64f, 38f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                Image lockIcon = CreateIconImage(
                    cellGo.transform,
                    "Icon_CellLock",
                    iconLock,
                    theme.TextMutedOnDark,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-8f, -10f), new Vector2(16f, 16f));
                lockIcon.enabled = false;

                Image eventIcon = CreateIconImage(
                    cellGo.transform,
                    "Icon_CellEvent",
                    iconWarning,
                    theme.OchreAccent,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-28f, -10f), new Vector2(16f, 16f));
                eventIcon.enabled = false;
                eventIcon.gameObject.SetActive(false);

                GameObject cellTodayBadge = CreateSkinnedPanel(
                    cellGo.transform,
                    "Badge_CellToday",
                    pillSkin,
                    theme.CalendarCurrentAccent,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-6f, -6f), new Vector2(46f, 20f));
                cellTodayBadge.GetComponent<Image>().raycastTarget = false;
                CreateText(
                    cellTodayBadge.transform,
                    "Text_Today",
                    "HOY",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.InkDark,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero,
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
                cellTodayBadge.SetActive(false);

                TextMeshProUGUI cellHoursText = CreateText(
                    cellGo.transform,
                    "Text_CellHours",
                    col < 5 ? "09-12" : "DESC",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(10f, -46f), new Vector2(116f, 22f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
                cellHoursText.enableAutoSizing = false;
                cellHoursText.fontSize = theme.MinTextSize;
                cellHoursText.fontSizeMin = theme.MinTextSize;
                cellHoursText.fontSizeMax = theme.MinTextSize;

                TextMeshProUGUI cellEventText = CreateText(
                    cellGo.transform,
                    "Text_CellEvent",
                    "Jornada Normal",
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.TopLeft,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(10f, 38f), new Vector2(-20f, 54f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.Normal,
                    TextOverflowModes.Truncate);
                cellEventText.gameObject.SetActive(false);

                // Sello de evento diario: exactamente uno por celda.
                GameObject stampGo = new GameObject(
                    $"EventStamp_{i}",
                    typeof(RectTransform),
                    typeof(Image),
                    typeof(EventStampWidget));
                stampGo.transform.SetParent(cellGo.transform, false);

                RectTransform stampRt = stampGo.GetComponent<RectTransform>();
                stampRt.anchorMin = new Vector2(1f, 0f);
                stampRt.anchorMax = new Vector2(1f, 0f);
                stampRt.pivot = new Vector2(1f, 0f);
                stampRt.anchoredPosition = new Vector2(-8f, 8f);
                stampRt.sizeDelta = new Vector2(108f, 30f);
                stampRt.localRotation = Quaternion.Euler(0f, 0f, -8f);

                Image stampBackground = stampGo.GetComponent<Image>();
                stampBackground.sprite = pillSkin;
                stampBackground.type = Image.Type.Sliced;
                stampBackground.color = theme.TextMutedOnDark;
                stampBackground.raycastTarget = false;

                Image stampIcon = CreateIconImage(
                    stampGo.transform,
                    "Icon_EventStamp",
                    null,
                    theme.InkDark,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(6f, 0f), new Vector2(16f, 16f));
                stampIcon.enabled = false;

                TextMeshProUGUI stampLabel = CreateText(
                    stampGo.transform,
                    "Text_EventStamp",
                    string.Empty,
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkDark,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(22f, 0f), new Vector2(-24f, 0f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Truncate);

                EventStampWidget stampWidget = stampGo.GetComponent<EventStampWidget>();
                stampWidget.ConfigureReferences(theme, stampBackground, stampIcon, stampLabel);
                stampWidget.ApplyStamp(DailyEventStamp.None, theme, null);
                annualStamps[i] = stampWidget;

                annualDayCellContainers[i] = cellGo;
                annualDayCellButtons[i] = cellBtn;
                annualDayCellBgs[i] = cellBg;
                annualDayCellOutlines[i] = cellOutline;
                annualDayNumberTexts[i] = numText;
                annualDayHoursTexts[i] = cellHoursText;
                annualDayEventTexts[i] = cellEventText;
                annualDayEventIcons[i] = eventIcon;
                annualDayLockIcons[i] = lockIcon;
                annualDayTodayBadges[i] = cellTodayBadge;
            }

            // Leyenda inferior izquierda con los tres tonos de naturaleza.
            GameObject annualLegend = new GameObject("Panel_AnnualLegend", typeof(RectTransform));
            annualLegend.transform.SetParent(annualCalendarPanel.transform, false);
            RectTransform annualLegendRt = annualLegend.GetComponent<RectTransform>();
            annualLegendRt.anchorMin = new Vector2(0f, 1f);
            annualLegendRt.anchorMax = new Vector2(0f, 1f);
            annualLegendRt.pivot = new Vector2(0f, 1f);
            annualLegendRt.anchoredPosition = new Vector2(64f, -940f);
            annualLegendRt.sizeDelta = new Vector2(900f, 28f);

            CreatePanel(
                annualLegend.transform,
                "Dot_Adverse",
                theme.AlertRed,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(12f, 12f));
            CreateText(
                annualLegend.transform,
                "Text_LegendAdverse",
                "Rojo: evento adverso",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), new Vector2(220f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            CreatePanel(
                annualLegend.transform,
                "Dot_Neutral",
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(250f, 0f), new Vector2(12f, 12f));
            CreateText(
                annualLegend.transform,
                "Text_LegendNeutral",
                "Ámbar: evento",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(270f, 0f), new Vector2(170f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            CreatePanel(
                annualLegend.transform,
                "Dot_Bonus",
                theme.BusGreenSoft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(450f, 0f), new Vector2(12f, 12f));
            CreateText(
                annualLegend.transform,
                "Text_LegendBonus",
                "Verde: bonificación",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(470f, 0f), new Vector2(200f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // Tarjeta de detalle alta a la derecha.
            GameObject annualDetailStrip = CreateSkinnedBorderedPanel(
                annualCalendarPanel.transform,
                "Panel_AnnualDetailStrip",
                paperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1140f, -150f), new Vector2(720f, 770f),
                2f);

            Image annualDetailIcon = CreateIconImage(
                annualDetailStrip.transform,
                "Icon_AnnualDetail",
                iconCalendar,
                theme.CalendarCurrentAccent,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -28f), new Vector2(32f, 32f));

            TextMeshProUGUI annualDetailDateText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailDate",
                "Enero · DÍA 1 (LUN) · HOY",
                24f,
                TextRole.Title,
                TextAlignmentOptions.TopLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -28f), new Vector2(-90f, 60f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.Normal);

            TextMeshProUGUI annualDetailJornadaText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailJornada",
                "JORNADA 1/260",
                36f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -90f), new Vector2(-90f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Image annualDetailScheduleIcon = CreateIconImage(
                annualDetailStrip.transform,
                "Icon_AnnualDetailSchedule",
                iconClock,
                theme.BusGreen,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -170f), new Vector2(30f, 30f));

            TextMeshProUGUI annualDetailScheduleText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailSchedule",
                "09:00 - 12:00",
                56f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(70f, -152f), new Vector2(-100f, 84f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            annualDetailScheduleText.enableAutoSizing = true;
            annualDetailScheduleText.fontSizeMin = 20f;
            annualDetailScheduleText.fontSizeMax = 56f;

            TextMeshProUGUI annualDetailEventText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailEvent",
                "Sin eventos especiales previstos en la línea durante la jornada.",
                theme.BodySize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -240f), new Vector2(-56f, 64f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);

            CreateText(
                annualDetailStrip.transform,
                "Text_AnnualModifiersHeading",
                "MODIFICACIONES DEL EVENTO",
                theme.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -314f), new Vector2(-56f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject annualModifiersContainer = new GameObject("Container_AnnualModifiers", typeof(RectTransform));
            annualModifiersContainer.transform.SetParent(annualDetailStrip.transform, false);
            RectTransform annualModifiersContainerRt = annualModifiersContainer.GetComponent<RectTransform>();
            annualModifiersContainerRt.anchorMin = new Vector2(0f, 1f);
            annualModifiersContainerRt.anchorMax = new Vector2(1f, 1f);
            annualModifiersContainerRt.pivot = new Vector2(0f, 1f);
            annualModifiersContainerRt.anchoredPosition = new Vector2(28f, -344f);
            annualModifiersContainerRt.sizeDelta = new Vector2(-56f, 380f);

            const int annualModifierRowCount = 4;
            GameObject[] annualModifierRows = new GameObject[annualModifierRowCount];
            Image[] annualModifierIcons = new Image[annualModifierRowCount];
            TMP_Text[] annualModifierLabels = new TMP_Text[annualModifierRowCount];
            TMP_Text[] annualModifierValues = new TMP_Text[annualModifierRowCount];

            for (int i = 0; i < annualModifierRowCount; i++)
            {
                GameObject rowGo = new GameObject($"Row_AnnualModifier_{i}", typeof(RectTransform));
                rowGo.transform.SetParent(annualModifiersContainer.transform, false);
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.anchorMin = new Vector2(0f, 1f);
                rowRt.anchorMax = new Vector2(1f, 1f);
                rowRt.pivot = new Vector2(0f, 1f);
                rowRt.anchoredPosition = new Vector2(0f, -i * 52f);
                rowRt.sizeDelta = new Vector2(0f, 44f);

                annualModifierRows[i] = rowGo;
                annualModifierIcons[i] = CreateIconImage(
                    rowGo.transform,
                    $"Icon_Modifier_{i}",
                    iconStar,
                    theme.InkMuted,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(28f, 28f));

                annualModifierLabels[i] = CreateText(
                    rowGo.transform,
                    $"Text_ModifierLabel_{i}",
                    "Modificador",
                    20f,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    theme.InkMuted,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(42f, 0f), new Vector2(380f, 44f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.Normal,
                    TextOverflowModes.Overflow);

                annualModifierValues[i] = CreateText(
                    rowGo.transform,
                    $"Text_ModifierValue_{i}",
                    string.Empty,
                    22f,
                    TextRole.Title,
                    TextAlignmentOptions.MidlineRight,
                    theme.InkDark,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    Vector2.zero, new Vector2(180f, 44f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Overflow);
            }
            // =========================================================
            // SUBVENTANA 5: CONFIGURACIÓN (Panel_SettingsModal)
            // Panel de granito a la derecha sobre el garaje 3D: dos bloques
            // de papel con acento verde (SONIDO y JUEGO) y botón de guardado.
            // La calidad gráfica queda como WIP: el slider y su valor siguen
            // existiendo pero ocultos para conservar el resumen y los tests.
            // =========================================================
            GameObject settingsPanel = CampusUiScaffoldKit.CreateRightGaragePanel(
                canvasGo.transform,
                "Panel_SettingsModal",
                panelSkin,
                theme);

            Button settingsBackBtn = CampusUiScaffoldKit.CreatePanelHeader(
                settingsPanel.transform,
                "CONFIGURACIÓN",
                iconGear,
                theme.OchreAccent,
                iconBack,
                null,
                theme,
                out _);

            GameObject settingsScroll = CampusUiScaffoldKit.CreateVerticalScrollContent(
                settingsPanel.transform,
                "Scroll_Settings",
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 114f),
                new Vector2(-20f, -84f),
                theme,
                out RectTransform settingsContent);

            ScrollRect settingsScrollRect = settingsScroll.GetComponent<ScrollRect>();
            if (settingsScrollRect != null)
            {
                settingsScrollRect.horizontal = false;
            }

            GameObject soundCard = CampusUiScaffoldKit.CreatePaperAccentCard(
                settingsContent,
                "Card_SettingsSound",
                Vector2.zero,
                new Vector2(982f, 300f),
                theme,
                out Image soundAccentStripe);
            if (soundAccentStripe != null)
            {
                soundAccentStripe.gameObject.SetActive(false);
            }
            ConfigureSettingsCardLayout(soundCard, 300f);

            CreateText(
                soundCard.transform,
                "Text_SoundSection",
                "SONIDO",
                theme.SectionHeaderSize,
                TextRole.SectionHeader,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(440f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            Slider masterSlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                soundCard.transform,
                "Slider_MasterVolume",
                "Volumen Maestro",
                0f, 1f, false,
                new Vector2(20f, -58f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text masterValText);

            Slider musicSlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                soundCard.transform,
                "Slider_MusicVolume",
                "Volumen Música",
                0f, 1f, false,
                new Vector2(20f, -126f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text musicValText);

            Slider sfxSlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                soundCard.transform,
                "Slider_SfxVolume",
                "Volumen Efectos",
                0f, 1f, false,
                new Vector2(20f, -194f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text sfxValText);

            GameObject gameCard = CampusUiScaffoldKit.CreatePaperAccentCard(
                settingsContent,
                "Card_SettingsGame",
                Vector2.zero,
                new Vector2(982f, 428f),
                theme,
                out Image gameAccentStripe);
            if (gameAccentStripe != null)
            {
                gameAccentStripe.gameObject.SetActive(false);
            }
            ConfigureSettingsCardLayout(gameCard, 428f);

            CreateText(
                gameCard.transform,
                "Text_GameSection",
                "JUEGO",
                theme.SectionHeaderSize,
                TextRole.SectionHeader,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(440f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            Slider sensSlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                gameCard.transform,
                "Slider_CameraSensitivity",
                "Sensibilidad Cámara (Ratón)",
                0.25f, 3.0f, false,
                new Vector2(20f, -58f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text sensValText);

            Slider gamepadSensSlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                gameCard.transform,
                "Slider_GamepadCameraSensitivity",
                "Sensibilidad Cámara (Mando)",
                0.25f, 3.0f, false,
                new Vector2(20f, -126f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text gamepadSensValText);

            int maxQuality = QualitySettings.names != null ? Mathf.Max(0, QualitySettings.names.Length - 1) : 5;
            Slider qualitySlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                gameCard.transform,
                "Slider_QualityLevel",
                "Calidad Gráfica",
                0f, maxQuality, true,
                new Vector2(20f, -194f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text qualityValText);

            // Calidad gráfica WIP: sin funcionalidad real todavía. Se ocultan el
            // slider y su valor, pero se conserva el control interno y su campo.
            qualitySlider.gameObject.SetActive(false);
            qualityValText.gameObject.SetActive(false);
            GameObject qualityRow = qualitySlider.transform.parent.gameObject;
            CampusUiScaffoldKit.CreateStateTag(
                qualityRow.transform,
                "Tag_QualityWip",
                "WIP",
                StateTagStyle.Wip,
                new Vector2(824f, -12f),
                new Vector2(96f, 40f),
                theme);

            Toggle invertToggle = CampusUiScaffoldKit.CreateSettingToggleRow(
                gameCard.transform,
                "Toggle_InvertSteering",
                "Invertir Dirección",
                new Vector2(20f, -262f),
                new Vector2(944f, 64f),
                theme,
                out _);

            Toggle fullScreenToggle = CampusUiScaffoldKit.CreateSettingToggleRow(
                gameCard.transform,
                "Toggle_FullScreen",
                "Pantalla Completa",
                new Vector2(20f, -330f),
                new Vector2(944f, 64f),
                theme,
                out _);

            GameObject controlsCard = CampusUiScaffoldKit.CreatePaperAccentCard(
                settingsContent,
                "Card_SettingsControls",
                Vector2.zero,
                new Vector2(982f, 440f),
                theme,
                out Image controlsAccentStripe);
            if (controlsAccentStripe != null)
            {
                controlsAccentStripe.gameObject.SetActive(false);
            }
            ConfigureSettingsCardLayout(controlsCard, 440f);

            CreateText(
                controlsCard.transform,
                "Text_ControlsSection",
                "CONTROLES",
                theme.SectionHeaderSize,
                TextRole.SectionHeader,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(440f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            Sprite keycapSkin = theme.CardSkin != null ? theme.CardSkin : theme.PillSkin;
            Sprite gamepadSilhouette = AssetDatabase.LoadAssetAtPath<Sprite>(CampusUiAssetPipeline.GamepadSilhouettePath)
                ?? CampusUiAssetPipeline.GenerateAndImportGamepadSilhouetteSprite();
            CampusUiScaffoldKit.AttachControlsTabsAndDiagrams(controlsCard, theme, keycapSkin, gamepadSilhouette);

            // Resumen textual oculto: conserva el contrato de datos con el controller.
            TextMeshProUGUI settingsSummaryText = CreateText(
                settingsPanel.transform,
                "Text_SettingsSummary",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -92f), new Vector2(-48f, 320f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);
            settingsSummaryText.gameObject.SetActive(false);

            TextMeshProUGUI settingsSavedFeedbackText = CreateText(
                settingsPanel.transform,
                "Text_SettingsSavedFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.BusGreenSoft,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 116f), new Vector2(560f, 30f),
                theme,
                FontStyles.Bold);

            Button saveSettingsBtn = CreateButton(
                settingsPanel.transform,
                "Btn_SaveSettings",
                "GUARDAR AJUSTES",
                buttonSkin, theme,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(984f, 72f),
                ButtonRole.Primary,
                24f);

            TextMeshProUGUI saveSettingsLabel = saveSettingsBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (saveSettingsLabel != null)
            {
                saveSettingsLabel.overflowMode = TextOverflowModes.Overflow;
            }

            // =========================================================
            // MODAL DE CONFIRMACIÓN DE BORRADO (inactivo, sobre el Canvas)
            // =========================================================
            GameObject deleteConfirmModal = CreatePanel(
                canvasGo.transform,
                "Modal_DeleteConfirm",
                theme.ModalOverlay,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            GameObject deleteConfirmCard = CreateSkinnedBorderedPanel(
                deleteConfirmModal.transform,
                "Card_DeleteConfirm",
                paperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(760f, 340f), 2f);

            CreateText(
                deleteConfirmCard.transform,
                "Text_DeleteConfirmTitle",
                "ELIMINAR CONDUCTOR",
                30f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(32f, -28f), new Vector2(-64f, 48f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateText(
                deleteConfirmCard.transform,
                "Text_DeleteConfirmWarning",
                "Se eliminará el perfil seleccionado y su progreso guardado. Esta acción no se puede deshacer.",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.InkMuted,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(32f, -92f), new Vector2(-64f, 96f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal);

            Button cancelDeleteBtn = CreateButton(
                deleteConfirmCard.transform,
                "Btn_CancelDelete",
                "Cancelar",
                buttonSkin, theme,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-220f, 32f), new Vector2(180f, 60f),
                ButtonRole.Secondary,
                20f);

            Button confirmDeleteBtn = CreateButton(
                deleteConfirmCard.transform,
                "Btn_ConfirmDelete",
                "Confirmar",
                buttonSkin, theme,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-32f, 32f), new Vector2(180f, 60f),
                ButtonRole.Danger,
                20f);

            TextMeshProUGUI cancelDeleteLabel = cancelDeleteBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (cancelDeleteLabel != null)
            {
                cancelDeleteLabel.color = theme.InkDark;
            }

            TextMeshProUGUI confirmDeleteLabel = confirmDeleteBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (confirmDeleteLabel != null)
            {
                confirmDeleteLabel.color = theme.AlertRed;
            }

            // =========================================================
            // CABLEADO COMPLETO HACIA MainMenuUIController
            // =========================================================
            MainMenuUIController menuController = canvasGo.AddComponent<MainMenuUIController>();
            SerializedObject menuSo = new SerializedObject(menuController);
            menuSo.FindProperty("_theme").objectReferenceValue = theme;
            menuSo.FindProperty("_careerManager").objectReferenceValue = careerManager;
            menuSo.FindProperty("_garageShopUI").objectReferenceValue = garageShopUI;
            menuSo.FindProperty("_showcaseController").objectReferenceValue = showcaseController;
            menuSo.FindProperty("_gameplaySceneName").stringValue = "CaceresCampusIntegrated";

            menuSo.FindProperty("_headerPanel").objectReferenceValue = headerPanel;
            menuSo.FindProperty("_headerCanvasGroup").objectReferenceValue = headerCanvasGroup;
            menuSo.FindProperty("_navStatsButton").objectReferenceValue = navStatsBtn;
            menuSo.FindProperty("_navSettingsButton").objectReferenceValue = navSettingsBtn;
            AssignObjectProperty(menuSo, "_customizeActionButton", customizeActionBtn);
            AssignObjectProperty(menuSo, "_upgradesActionButton", upgradesActionBtn);
            menuSo.FindProperty("_openAnnualCalendarButton").objectReferenceValue = openAnnualCalendarBtn;
            AssignObjectProperty(menuSo, "_nextShiftCardButton", nextShiftCardBtn);
            menuSo.FindProperty("_profilesSettingsButton").objectReferenceValue = profilesSettingsBtn;
            AssignObjectProperty(menuSo, "_profilesBackButton", profilesBackBtn);
            AssignObjectProperty(menuSo, "_deleteConfirmModal", deleteConfirmModal);
            AssignObjectProperty(menuSo, "_confirmDeleteButton", confirmDeleteBtn);
            AssignObjectProperty(menuSo, "_cancelDeleteButton", cancelDeleteBtn);
            menuSo.FindProperty("_exitToProfilesButton").objectReferenceValue = exitToProfilesBtn;
            menuSo.FindProperty("_playShiftButton").objectReferenceValue = playShiftBtn;
            menuSo.FindProperty("_playShiftTitleText").objectReferenceValue = playShiftTitleText;
            menuSo.FindProperty("_toggleCoopModeButton").objectReferenceValue = toggleCoopBtn;
            menuSo.FindProperty("_toggleCoopModeBackground").objectReferenceValue = toggleCoopBg;
            menuSo.FindProperty("_toggleCoopModeOutline").objectReferenceValue = toggleCoopOutline;
            menuSo.FindProperty("_toggleCoopModeIcon").objectReferenceValue = toggleCoopIcon;
            AssignObjectArray(
                menuSo.FindProperty("_backToHubButtons"),
                new[] { shopBackBtn, customizeBackBtn, statsBackBtn, annualCalendarBackBtn });
            menuSo.FindProperty("_settingsBackButton").objectReferenceValue = settingsBackBtn;

            AssignObjectProperty(menuSo, "_startPanel", startPanel);
            AssignObjectProperty(menuSo, "_startCtaButton", startCtaButton);
            menuSo.FindProperty("_profilesPanel").objectReferenceValue = profilesPanel;
            menuSo.FindProperty("_hubPanel").objectReferenceValue = hubPanel;
            menuSo.FindProperty("_shopPanel").objectReferenceValue = shopPanel;
            menuSo.FindProperty("_customizePanel").objectReferenceValue = customizePanel;
            menuSo.FindProperty("_statsPanel").objectReferenceValue = statsPanel;
            menuSo.FindProperty("_calendarPanel").objectReferenceValue = annualCalendarPanel;
            menuSo.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;

            // Header Badges
            menuSo.FindProperty("_headerDriverNameText").objectReferenceValue = headerDriverNameText;
            menuSo.FindProperty("_headerScheduleText").objectReferenceValue = headerScheduleText;
            menuSo.FindProperty("_headerReputationText").objectReferenceValue = headerRepText;
            menuSo.FindProperty("_headerBalanceText").objectReferenceValue = headerBalanceText;

            // Hub Compact & Next Shift Brief
            AssignObjectProperty(menuSo, "_hubHeaderText", hubHeaderText);
            AssignObjectProperty(menuSo, "_hubDetailsText", hubDetailsText);
            menuSo.FindProperty("_hubPeriodPillText").objectReferenceValue = hubPeriodPillText;
            menuSo.FindProperty("_nextShiftSummaryText").objectReferenceValue = nextShiftSummaryText;
            menuSo.FindProperty("_nextShiftEventText").objectReferenceValue = nextShiftEventText;
            AssignObjectProperty(menuSo, "_nextShiftModifiersContainer", nextShiftModifiersContainerRt);
            AssignObjectArray(menuSo.FindProperty("_nextShiftModifierRows"), nextShiftModifierRows);
            AssignObjectArray(menuSo.FindProperty("_nextShiftModifierIcons"), nextShiftModifierIcons);
            AssignObjectArray(menuSo.FindProperty("_nextShiftModifierLabels"), nextShiftModifierLabels);
            menuSo.FindProperty("_equippedBusSummaryText").objectReferenceValue = equippedBusSummaryText;
            menuSo.FindProperty("_hubPaintSwatchImage").objectReferenceValue = hubPaintSwatchImage;
            menuSo.FindProperty("_hubPaintSwatchSecondaryImage").objectReferenceValue = hubPaintSwatchSecondaryImage;
            menuSo.FindProperty("_hubUpgradeTotalText").objectReferenceValue = hubUpgradeTotalText;
            AssignObjectProperty(menuSo, "_hubUpgradeCardSubtitleText", hubUpgradeCardSubtitleText);
            AssignObjectProperty(menuSo, "_hubSeasonProgressFill", hubSeasonProgressFill);

            // Profiles
            menuSo.FindProperty("_newProfileNameInput").objectReferenceValue = profileInput;
            menuSo.FindProperty("_createProfileButton").objectReferenceValue = createProfileBtn;
            menuSo.FindProperty("_profilesFeedbackText").objectReferenceValue = profilesFeedbackText;
            AssignObjectArray(menuSo.FindProperty("_profileCardContainers"), profileCardContainers);
            AssignObjectArray(menuSo.FindProperty("_profileSelectButtons"), profileSelectButtons);
            AssignObjectArray(menuSo.FindProperty("_profileDeleteButtons"), profileDeleteButtons);
            AssignObjectArray(menuSo.FindProperty("_profileCardNameTexts"), profileCardNameTexts);
            AssignObjectArray(menuSo.FindProperty("_profileCardSubtitleTexts"), profileCardSubtitleTexts);
            AssignObjectArray(menuSo.FindProperty("_profileCardReputationTexts"), profileCardRepTexts);
            AssignObjectArray(menuSo.FindProperty("_profileCardBalanceTexts"), profileCardBalanceTexts);

            // Digital Calendar in Hub
            menuSo.FindProperty("_calendarHeaderTitleText").objectReferenceValue = calendarHeaderTitleText;
            menuSo.FindProperty("_calendarSeasonProgressText").objectReferenceValue = calendarSeasonProgressText;
            AssignObjectArray(menuSo.FindProperty("_calendarDayButtons"), calendarDayButtons);
            AssignObjectArray(menuSo.FindProperty("_calendarDayBackgrounds"), calendarDayBgs);
            AssignObjectArray(menuSo.FindProperty("_calendarDayOutlines"), calendarDayOutlines);
            AssignObjectArray(menuSo.FindProperty("_calendarDayCodeTexts"), calendarDayCodeTexts);
            AssignObjectArray(menuSo.FindProperty("_calendarDayShiftTexts"), calendarDayShiftTexts);
            AssignObjectArray(menuSo.FindProperty("_calendarDayHoursTexts"), calendarDayHoursTexts);
            AssignObjectArray(menuSo.FindProperty("_calendarDayStatusIcons"), calendarDayStatusIcons);
            AssignObjectArray(menuSo.FindProperty("_calendarDayTodayBadges"), calendarDayTodayBadges);
            menuSo.FindProperty("_calendarDetailIcon").objectReferenceValue = calendarDetailIcon;
            menuSo.FindProperty("_calendarDetailTitleText").objectReferenceValue = calendarDetailTitleText;
            menuSo.FindProperty("_calendarDetailChipsText").objectReferenceValue = calendarDetailChipsText;
            menuSo.FindProperty("_iconCheckSprite").objectReferenceValue = iconCheck;
            menuSo.FindProperty("_iconWarningSprite").objectReferenceValue = iconWarning;
            menuSo.FindProperty("_iconCalendarSprite").objectReferenceValue = iconCalendar;
            menuSo.FindProperty("_iconLockSprite").objectReferenceValue = iconLock;
            menuSo.FindProperty("_iconClockSprite").objectReferenceValue = iconClock;

            // Annual Calendar Modal (INT-08)
            menuSo.FindProperty("_annualCalendarTitleText").objectReferenceValue = annualCalendarTitleText;
            menuSo.FindProperty("_annualCalendarMonthSubtitleText").objectReferenceValue = annualCalendarMonthSubtitleText;
            AssignObjectArray(menuSo.FindProperty("_annualMonthButtons"), annualMonthButtons);
            AssignObjectArray(menuSo.FindProperty("_annualMonthButtonBackgrounds"), annualMonthBackgrounds);
            AssignObjectArray(menuSo.FindProperty("_annualMonthButtonOutlines"), annualMonthOutlines);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellContainers"), annualDayCellContainers);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellButtons"), annualDayCellButtons);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellBackgrounds"), annualDayCellBgs);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellOutlines"), annualDayCellOutlines);
            AssignObjectArray(menuSo.FindProperty("_annualDayNumberTexts"), annualDayNumberTexts);
            AssignObjectArray(menuSo.FindProperty("_annualDayHoursTexts"), annualDayHoursTexts);
            AssignObjectArray(menuSo.FindProperty("_annualDayEventTexts"), annualDayEventTexts);
            AssignObjectArray(menuSo.FindProperty("_annualDayEventIcons"), annualDayEventIcons);
            AssignObjectArray(menuSo.FindProperty("_annualDayLockIcons"), annualDayLockIcons);
            AssignObjectArray(menuSo.FindProperty("_annualDayTodayBadges"), annualDayTodayBadges);
            menuSo.FindProperty("_annualDetailIcon").objectReferenceValue = annualDetailIcon;
            menuSo.FindProperty("_annualDetailDateTitleText").objectReferenceValue = annualDetailDateText;
            menuSo.FindProperty("_annualDetailJornadaText").objectReferenceValue = annualDetailJornadaText;
            menuSo.FindProperty("_annualDetailScheduleIcon").objectReferenceValue = annualDetailScheduleIcon;
            menuSo.FindProperty("_annualDetailScheduleText").objectReferenceValue = annualDetailScheduleText;
            menuSo.FindProperty("_annualDetailEventText").objectReferenceValue = annualDetailEventText;
            menuSo.FindProperty("_annualModifiersContainer").objectReferenceValue = annualModifiersContainer;
            AssignObjectArray(menuSo.FindProperty("_annualModifierRows"), annualModifierRows);
            AssignObjectArray(menuSo.FindProperty("_annualModifierIcons"), annualModifierIcons);
            AssignObjectArray(menuSo.FindProperty("_annualModifierLabels"), annualModifierLabels);
            AssignObjectArray(menuSo.FindProperty("_annualModifierValues"), annualModifierValues);
            menuSo.FindProperty("_iconStarSprite").objectReferenceValue = iconStar;
            menuSo.FindProperty("_iconUsersSprite").objectReferenceValue = iconUsers;
            menuSo.FindProperty("_iconSpeedGaugeSprite").objectReferenceValue = iconGauge;
            menuSo.FindProperty("_iconPedestrianSprite").objectReferenceValue = iconUser;
            AssignObjectArray(menuSo.FindProperty("_annualEventStamps"), annualStamps);
            menuSo.FindProperty("_eventIconMegaphone").objectReferenceValue = LoadIconSprite("Events/megaphone.png");
            menuSo.FindProperty("_eventIconGraduationCap").objectReferenceValue = LoadIconSprite("Events/graduation-cap.png");
            menuSo.FindProperty("_eventIconTrafficCone").objectReferenceValue = LoadIconSprite("Events/traffic-cone.png");
            menuSo.FindProperty("_eventIconConfetti").objectReferenceValue = LoadIconSprite("Events/confetti.png");
            menuSo.FindProperty("_eventIconCloudRain").objectReferenceValue = LoadIconSprite("Events/cloud-rain.png");

            // Shop & Customize
            menuSo.FindProperty("_shopText").objectReferenceValue = upgradesSummaryText;
            menuSo.FindProperty("_upgradesBalanceText").objectReferenceValue = upgradesBalanceText;
            menuSo.FindProperty("_upgradesFeedbackText").objectReferenceValue = upgradesFeedbackText;
            AssignObjectArray(menuSo.FindProperty("_upgradeButtonLabels"), upgradeButtonLabels);
            AssignObjectArray(menuSo.FindProperty("_upgradeButtons"), upgradeButtons);
            AssignObjectArray(menuSo.FindProperty("_upgradeCardLevelTexts"), upgradeCardLevelTexts);
            AssignObjectArray(menuSo.FindProperty("_upgradeLevelBlockImages"), upgradeLevelBlockImages);

            menuSo.FindProperty("_customizeBalanceText").objectReferenceValue = customizeBalanceText;
            menuSo.FindProperty("_customizeFeedbackText").objectReferenceValue = customizeFeedbackText;
            AssignObjectArray(menuSo.FindProperty("_cosmeticLabels"), cosmeticLabels);
            AssignObjectArray(menuSo.FindProperty("_cosmeticButtonLabels"), cosmeticButtonLabels);
            AssignObjectArray(menuSo.FindProperty("_cosmeticButtons"), cosmeticButtons);
            AssignStringArray(menuSo.FindProperty("_cosmeticItemIds"), cosmeticItemIds);
            AssignObjectArray(menuSo.FindProperty("_paintSwatchPrimaryImages"), paintSwatchPrimary);
            AssignObjectArray(menuSo.FindProperty("_paintSwatchSecondaryImages"), paintSwatchSecondary);

            // Stats KPI Cards & Visual Bars
            menuSo.FindProperty("_statsText").objectReferenceValue = statsSummaryText;
            menuSo.FindProperty("_statsHeaderSubtitleText").objectReferenceValue = statsHeaderSubtitle;
            menuSo.FindProperty("_statProgressValueText").objectReferenceValue = statProgressValueText;
            menuSo.FindProperty("_statProgressBarFill").objectReferenceValue = statProgressBarFill;
            menuSo.FindProperty("_statsSeasonFillImage").objectReferenceValue = statProgressBarFill;
            menuSo.FindProperty("_statCompletedValueText").objectReferenceValue = statCompletedValueText;
            menuSo.FindProperty("_statObjectivesValueText").objectReferenceValue = statObjectivesValueText;
            menuSo.FindProperty("_statPassengersValueText").objectReferenceValue = statPassengersValueText;
            menuSo.FindProperty("_statEarningsValueText").objectReferenceValue = statEarningsValueText;
            menuSo.FindProperty("_statReputationValueText").objectReferenceValue = statReputationValueText;
            menuSo.FindProperty("_statReputationRangeText").objectReferenceValue = statReputationRangeText;
            menuSo.FindProperty("_statReputationMinText").objectReferenceValue = statReputationMinText;
            menuSo.FindProperty("_statReputationMaxText").objectReferenceValue = statReputationMaxText;
            menuSo.FindProperty("_statsRepMinMarker").objectReferenceValue = statsRepMinMarker;
            menuSo.FindProperty("_statsRepCurrentBar").objectReferenceValue = statsRepCurrentBar;
            menuSo.FindProperty("_statsRepMaxMarker").objectReferenceValue = statsRepMaxMarker;
            menuSo.FindProperty("_statIncidentsValueText").objectReferenceValue = statIncidentsValueText;
            menuSo.FindProperty("_statAbandonedValueText").objectReferenceValue = statAbandonedValueText;
            AssignObjectArray(menuSo.FindProperty("_statsKpiValues"), statsKpiValues);
            AssignObjectArray(menuSo.FindProperty("_statsKpiSelectables"), statsKpiSelectables);

            // Settings
            menuSo.FindProperty("_masterVolumeSlider").objectReferenceValue = masterSlider;
            menuSo.FindProperty("_musicVolumeSlider").objectReferenceValue = musicSlider;
            menuSo.FindProperty("_sfxVolumeSlider").objectReferenceValue = sfxSlider;
            menuSo.FindProperty("_cameraSensitivitySlider").objectReferenceValue = sensSlider;
            menuSo.FindProperty("_gamepadCameraSensitivitySlider").objectReferenceValue = gamepadSensSlider;
            menuSo.FindProperty("_qualityLevelSlider").objectReferenceValue = qualitySlider;
            menuSo.FindProperty("_invertSteeringToggle").objectReferenceValue = invertToggle;
            menuSo.FindProperty("_fullScreenToggle").objectReferenceValue = fullScreenToggle;
            menuSo.FindProperty("_saveSettingsButton").objectReferenceValue = saveSettingsBtn;
            menuSo.FindProperty("_masterVolumeValueText").objectReferenceValue = masterValText;
            menuSo.FindProperty("_musicVolumeValueText").objectReferenceValue = musicValText;
            menuSo.FindProperty("_sfxVolumeValueText").objectReferenceValue = sfxValText;
            menuSo.FindProperty("_cameraSensitivityValueText").objectReferenceValue = sensValText;
            menuSo.FindProperty("_gamepadCameraSensitivityValueText").objectReferenceValue = gamepadSensValText;
            menuSo.FindProperty("_qualityLevelValueText").objectReferenceValue = qualityValText;
            menuSo.FindProperty("_settingsSummaryText").objectReferenceValue = settingsSummaryText;
            menuSo.FindProperty("_settingsSavedFeedbackText").objectReferenceValue = settingsSavedFeedbackText;
            menuSo.ApplyModifiedPropertiesWithoutUndo();
            menuController.SetStartPanel(startPanel);
            menuController.SetAnnualEventStamps(annualStamps);

            // Pose de cámara: Inicio (autobús a la derecha) y Garaje (autobús a la izquierda).
            // Se mueve/rota solo la cámara, nunca el autobús, para no interferir con RotateManual.
            Camera showcaseCamera = Camera.main;
            if (showcaseCamera != null)
            {
                Transform cameraTransform = showcaseCamera.transform;
                Vector3 startPosition = cameraTransform.position;
                Quaternion startRotation = cameraTransform.rotation;
                Vector3 currentTarget = startPosition + (cameraTransform.forward * 17.6f);
                Vector3 hubTarget = currentTarget + (cameraTransform.right * 12.2f) + (Vector3.up * -1.2f);
                Quaternion hubRotation = Quaternion.LookRotation(hubTarget - startPosition, Vector3.up);

                GarageShowcasePose cameraPose = canvasGo.AddComponent<GarageShowcasePose>();
                cameraPose.Configure(
                    menuController,
                    cameraTransform,
                    startPosition,
                    startRotation,
                    startPosition,
                    hubRotation);
                cameraTransform.SetPositionAndRotation(startPosition, startRotation);
            }

            // Estado inicial limpio en edición: Inicio es la pantalla de entrada.
            headerPanel.SetActive(false);
            startPanel.SetActive(true);
            profilesPanel.SetActive(false);
            hubPanel.SetActive(false);
            shopPanel.SetActive(false);
            customizePanel.SetActive(false);
            statsPanel.SetActive(false);
            annualCalendarPanel.SetActive(false);
            settingsPanel.SetActive(false);
            deleteConfirmModal.SetActive(false);
        }

        private static CampusUiThemeAsset LoadOrCreateThemeAsset()
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            if (theme == null)
            {
                CampusUiAssetPipeline.RunPhase1AssetPipeline();
                theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            }

            return CampusUiThemeAsset.Resolve(theme);
        }

        private static Sprite LoadIconSprite(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            string directPath = $"{CampusUiAssetPipeline.IconsRootDir}/{fileName}";
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(directPath);
            if (direct != null)
            {
                return direct;
            }

            string eventPath = $"{CampusUiAssetPipeline.IconsRootDir}/Events/{fileName}";
            return AssetDatabase.LoadAssetAtPath<Sprite>(eventPath);
        }

        private static GameObject CreateLeftModalPanel(Transform parent, string name, Sprite panelSkin, CampusUiThemeAsset theme)
        {
            GameObject panelGo = CreateSkinnedBorderedPanel(
                parent,
                name,
                panelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                1.5f);
            SetStretchOffsets(panelGo, LeftColumnX, ModalBottomMargin, LeftColumnX + LeftColumnWidth, ModalTopOffset);
            return panelGo;
        }

        /// <summary>
        /// Crea una seccion de la pantalla Personalizar dentro del contenido con scroll.
        /// La altura se calcula a partir de las filas reales de tarjetas para que el
        /// ContentSizeFitter del ScrollRect mida correctamente.
        /// </summary>
        private static GameObject CreateCustomizeSectionContainer(
            Transform content,
            string name,
            string headingName,
            string headingText,
            int itemCount,
            CampusUiThemeAsset theme)
        {
            int rows = Mathf.Max(1, Mathf.CeilToInt(itemCount / 2f));
            float height = CustomizeSectionHeadingHeight +
                           CustomizeSectionHeadingGap +
                           (rows * CustomizeCardHeight) +
                           (Mathf.Max(0, rows - 1) * CustomizeCardGapY) +
                           CustomizeSectionBottomPadding;

            GameObject section = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            section.transform.SetParent(content, false);
            RectTransform rt = section.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);

            LayoutElement layoutElement = section.GetComponent<LayoutElement>();
            layoutElement.preferredHeight = height;
            layoutElement.minHeight = height;
            layoutElement.flexibleWidth = 1f;

            CreateText(
                section.transform,
                headingName,
                headingText,
                theme.SectionHeaderSize,
                TextRole.SectionHeader,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(4f, -1f), new Vector2(-8f, CustomizeSectionHeadingHeight),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return section;
        }

        /// <summary>
        /// Crea una tarjeta de papel con acento verde, muestras de color, nombre y estado
        /// para un cosmetico real del catalogo (pintura o accesorio).
        /// </summary>
        private static void CreateCustomizeCard(
            Transform section,
            CosmeticItemDefinition item,
            int index,
            int positionInSection,
            Sprite swatchSkin,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            string[] cosmeticItemIds,
            Button[] cosmeticButtons,
            TextMeshProUGUI[] cosmeticButtonLabels,
            TextMeshProUGUI[] cosmeticLabels,
            Image[] paintSwatchPrimary,
            Image[] paintSwatchSecondary)
        {
            int column = positionInSection % 2;
            int row = positionInSection / 2;
            float x = CustomizeCardInsetX + (column * (CustomizeCardWidth + CustomizeCardGapX));
            float y = -(CustomizeSectionHeadingHeight + CustomizeSectionHeadingGap) -
                      (row * (CustomizeCardHeight + CustomizeCardGapY));

            string cardPrefix = item.Category == CosmeticCategory.BusPaint ? "Card_Paint_" : "Card_Accessory_";
            GameObject card = CampusUiScaffoldKit.CreatePaperAccentCard(
                section,
                $"{cardPrefix}{item.Id}",
                new Vector2(x, y),
                new Vector2(CustomizeCardWidth, CustomizeCardHeight),
                theme,
                out Image accentStripe);

            // Personalizar: sin franja verde lateral, manteniendo el resto de la tarjeta.
            if (accentStripe != null)
            {
                accentStripe.gameObject.SetActive(false);
            }

            GameObject swatchPrimaryGo = CreateSkinnedBorderedPanel(
                card.transform,
                "Swatch_Primary",
                swatchSkin,
                ToUnityColor(item.PrimaryColor),
                theme.PaperBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(36f, 36f), 1.4f, Image.Type.Sliced);
            Image primarySwatch = swatchPrimaryGo.GetComponent<Image>();
            primarySwatch.raycastTarget = false;

            GameObject swatchSecondaryGo = CreateSkinnedPanel(
                swatchPrimaryGo.transform,
                "Swatch_Secondary",
                swatchSkin,
                ToUnityColor(item.SecondaryColor),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(2f, -2f), new Vector2(16f, 16f), Image.Type.Sliced);
            Image secondarySwatch = swatchSecondaryGo.GetComponent<Image>();
            secondarySwatch.raycastTarget = false;

            TextMeshProUGUI titleText = CreateText(
                card.transform,
                $"Text_CosmeticTitle_{item.Id}",
                item.DisplayName,
                21f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -70f), new Vector2(-184f, 42f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            Button actionBtn = CreateButton(
                card.transform,
                $"Btn_Cosmetic_{item.Id}",
                "EQUIPAR",
                buttonSkin,
                theme,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -18f), new Vector2(136f, 38f),
                ButtonRole.Secondary,
                18f);

            TextMeshProUGUI actionLabel = actionBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (actionLabel != null)
            {
                actionLabel.overflowMode = TextOverflowModes.Overflow;
            }

            cosmeticItemIds[index] = item.Id;
            cosmeticButtons[index] = actionBtn;
            cosmeticButtonLabels[index] = actionLabel;
            cosmeticLabels[index] = titleText;
            paintSwatchPrimary[index] = primarySwatch;
            paintSwatchSecondary[index] = secondarySwatch;
        }

        private static Color ToUnityColor(CosmeticColorRgba rgba)
        {
            return new Color(rgba.R, rgba.G, rgba.B, rgba.A);
        }

        private static void SetStretchOffsets(GameObject go, float left, float bottom, float right, float top)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        /// <summary>
        /// Crea una vista de lista vertical con ScrollRect, RectMask2D, VerticalLayoutGroup y ContentSizeFitter.
        /// Devuelve el RectTransform de contenido donde deben añadirse las tarjetas.
        /// </summary>
        private static RectTransform CreateVerticalScrollList(
            Transform parent,
            string name,
            Color background,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject scrollGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(parent, false);

            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = anchorMin;
            scrollRt.anchorMax = anchorMax;
            scrollRt.pivot = new Vector2(0.5f, 0.5f);
            scrollRt.offsetMin = offsetMin;
            scrollRt.offsetMax = offsetMax;

            Image scrollBackground = scrollGo.GetComponent<Image>();
            scrollBackground.color = background;
            scrollBackground.raycastTarget = true;

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;

            Image viewportBackground = viewportGo.GetComponent<Image>();
            viewportBackground.color = background;
            viewportBackground.raycastTarget = true;

            GameObject contentGo = new GameObject(
                "Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentGo.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportRt;
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            return contentRt;
        }

        private static Button CreateModalHeader(
            Transform parent,
            string title,
            Sprite sectionIcon,
            Color sectionIconColor,
            Sprite backIcon,
            Sprite coinIcon,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI balanceText)
        {
            return CreateModalHeader(parent, title, sectionIcon, sectionIconColor, backIcon, coinIcon, theme, out balanceText, out _);
        }

        private static Button CreateModalHeader(
            Transform parent,
            string title,
            Sprite sectionIcon,
            Color sectionIconColor,
            Sprite backIcon,
            Sprite coinIcon,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI balanceText,
            out TextMeshProUGUI titleText)
        {
            GameObject headerBar = CreatePanel(
                parent,
                "ModalHeader",
                theme.ModalHeaderOverlay,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 72f));
            headerBar.GetComponent<Image>().raycastTarget = false;

            Button backBtn = CreateIconButton(
                headerBar.transform,
                "Btn_Back",
                "Atrás",
                backIcon,
                theme.ButtonSkin, theme,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(22f, 0f), new Vector2(130f, 44f),
                ButtonRole.Neutral,
                18f);
            backBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            CreateIconImage(
                headerBar.transform,
                "Icon_ModalSection",
                sectionIcon,
                sectionIconColor,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(168f, 0f), new Vector2(28f, 28f));

            titleText = CreateText(
                headerBar.transform,
                "Text_ModalTitle",
                title,
                22f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(206f, 0f), new Vector2(396f, 36f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            balanceText = null;
            if (coinIcon != null)
            {
                GameObject balChip = CreateSkinnedBorderedPanel(
                    headerBar.transform,
                    "Badge_ModalBalance",
                    theme.PillSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-22f, 0f), new Vector2(196f, 44f), 1.2f);

                CreateIconImage(
                    balChip.transform,
                    "Icon_ModalBalance",
                    coinIcon,
                    theme.BusGreenSoft,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f), new Vector2(22f, 22f));

                balanceText = CreateText(
                    balChip.transform,
                    "Text_ModalBalance",
                    "0.00 €",
                    theme.MinTextSize,
                    TextRole.Title,
                    TextAlignmentOptions.MidlineLeft,
                    theme.BusGreenSoft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(46f, 0f), new Vector2(-58f, 34f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
            }

            return backBtn;
        }

        private static Vector2 StatsKpiPosition(int column, int row)
        {
            float x = StatsKpiLeftX + (column * (StatsKpiCardWidth + StatsKpiColumnGap));
            float y = StatsKpiTopY - (row * (StatsKpiCardHeight + StatsKpiRowGap));
            return new Vector2(x, y);
        }

        private static GameObject CreateStatsKpiTile(
            Transform parent,
            string name,
            Vector2 anchoredPosition,
            string label,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI valueText)
        {
            GameObject card = CampusUiScaffoldKit.CreateKpiTile(
                parent,
                name,
                anchoredPosition,
                new Vector2(StatsKpiCardWidth, StatsKpiCardHeight),
                label,
                theme,
                out TMP_Text tileValue,
                includeAccentStripe: false);
            valueText = tileValue as TextMeshProUGUI;

            Selectable kpiSelectable = card.GetComponent<Selectable>() ?? card.AddComponent<Selectable>();
            kpiSelectable.transition = Selectable.Transition.None;
            kpiSelectable.interactable = true;
            Navigation kpiNav = kpiSelectable.navigation;
            kpiNav.mode = Navigation.Mode.Automatic;
            kpiSelectable.navigation = kpiNav;

            UiSelectableFocusRing kpiFocusRing = card.GetComponent<UiSelectableFocusRing>()
                ?? card.AddComponent<UiSelectableFocusRing>();
            kpiFocusRing.Configure(theme);

            return card;
        }

        private static void RaiseStatsKpiValue(TextMeshProUGUI valueText, CampusUiThemeAsset theme)
        {
            if (valueText == null)
            {
                return;
            }

            float padding = theme.CardPadding;
            RectTransform rt = valueText.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(padding + 8f, -54f);
            rt.sizeDelta = new Vector2(-(padding * 2f + 8f), 58f);
        }

        private static RectTransform CreateRangeMarker(Transform parent, string name, Color color, float initialNormalized)
        {
            GameObject markerGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            markerGo.transform.SetParent(parent, false);

            RectTransform rt = markerGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(initialNormalized, 0f);
            rt.anchorMax = new Vector2(initialNormalized, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(4f, 6f);

            Image img = markerGo.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static Image CreateIconImage(
            Transform parent,
            string name,
            Sprite sprite,
            Color tint,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Neutraliza el ColorTint del selector de modo cooperativo para que el color
        /// del fondo lo controle directamente el runtime (sin doble oscurecimiento).
        /// </summary>
        private static void ApplyCoopButtonNeutralTint(Button button)
        {
            if (button == null)
            {
                return;
            }

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            button.colors = colors;
        }

        private static GameObject CreateSkinnedBorderedPanel(
            Transform parent,
            string name,
            Sprite skin,
            Color backgroundColor,
            Color borderColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float borderThickness = 1.5f,
            Image.Type imageType = Image.Type.Sliced)
        {
            GameObject panelGo = CreateSkinnedPanel(
                parent,
                name,
                skin,
                backgroundColor,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta,
                imageType);
            CampusUiTheme.ApplyBorder(panelGo, borderColor, borderThickness);
            return panelGo;
        }

        private static GameObject CreateSkinnedPanel(
            Transform parent,
            string name,
            Sprite skin,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Image.Type imageType = Image.Type.Sliced)
        {
            GameObject panelGo = CreatePanel(
                parent,
                name,
                color,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta);
            Image img = panelGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, skin, color, imageType);
            return panelGo;
        }

        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject panelGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(parent, false);

            RectTransform rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = panelGo.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = true;

            return panelGo;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string initialText,
            float fontSize,
            TextRole role,
            TextAlignmentOptions alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            CampusUiThemeAsset theme,
            FontStyles fontStyle = FontStyles.Normal,
            TextWrappingModes wrapping = TextWrappingModes.Normal,
            TextOverflowModes overflow = TextOverflowModes.Overflow)
        {
            GameObject textGo = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(parent, false);

            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI uiText = textGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = theme.GetFont(role);
            if (font != null)
            {
                uiText.font = font;
            }

            uiText.text = initialText;
            uiText.fontSize = Mathf.Max(theme.MinTextSize, fontSize);
            uiText.fontStyle = fontStyle;
            uiText.alignment = alignment;
            uiText.color = color;
            uiText.textWrappingMode = wrapping;
            uiText.overflowMode = overflow;
            uiText.raycastTarget = false;

            return uiText;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            float fontSize = 18f)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, buttonSkin, Color.white);
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            CreateText(
                btnGo.transform,
                "Label",
                label,
                fontSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.GetButtonForegroundColor(role),
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -4f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Ellipsis);

            return btn;
        }

        private static Button CreateIconButton(
            Transform parent,
            string name,
            string label,
            Sprite icon,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            float fontSize = 18f)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, buttonSkin, Color.white);
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            float iconSize = Mathf.Clamp(sizeDelta.y * 0.44f, 16f, 30f);
            Color fg = theme.GetButtonForegroundColor(role);
            CreateIconImage(
                btnGo.transform,
                "Icon",
                icon,
                fg,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(14f, 0f), new Vector2(iconSize, iconSize));

            CreateText(
                btnGo.transform,
                "Label",
                label,
                fontSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                fg,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                new Vector2(iconSize * 0.45f, 0f),
                new Vector2(-(iconSize + 24f), -4f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Ellipsis);

            UiButtonHoverAnimator hoverAnim = btnGo.GetComponent<UiButtonHoverAnimator>()
                ?? btnGo.AddComponent<UiButtonHoverAnimator>();
            hoverAnim.Configure(theme);

            return btn;
        }

        private static Button CreateIconOnlyButton(
            Transform parent,
            string name,
            Sprite icon,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            float iconSize)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, buttonSkin, Color.white);
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            CreateIconImage(
                btnGo.transform,
                "Icon",
                icon,
                theme.GetButtonForegroundColor(role),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(iconSize, iconSize));

            UiButtonHoverAnimator hoverAnim = btnGo.GetComponent<UiButtonHoverAnimator>()
                ?? btnGo.AddComponent<UiButtonHoverAnimator>();
            hoverAnim.Configure(theme);

            return btn;
        }

        /// <summary>
        /// Botón de cabecera circular basado en el anillo del tema; si no existe, cae al botón cuadrado neutral.
        /// </summary>
        private static Button CreateProfilesHeaderIconButton(
            Transform parent,
            string name,
            Sprite icon,
            Sprite ringSprite,
            Sprite fallbackSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float iconSize)
        {
            if (ringSprite == null)
            {
                return CreateIconOnlyButton(
                    parent,
                    name,
                    icon,
                    fallbackSkin,
                    theme,
                    anchorMin,
                    anchorMax,
                    pivot,
                    anchoredPosition,
                    sizeDelta,
                    ButtonRole.Neutral,
                    iconSize);
            }

            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image ring = btnGo.GetComponent<Image>();
            ring.sprite = ringSprite;
            ring.type = Image.Type.Simple;
            ring.preserveAspect = true;
            ring.color = theme.BorderGranite;
            ring.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = ring;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.Lerp(Color.white, theme.TextOnDark, 0.25f);
            colors.pressedColor = Color.Lerp(Color.white, theme.SurfaceBase, 0.35f);
            colors.selectedColor = Color.white;
            colors.disabledColor = theme.ButtonDisabledBackground;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = theme.HoverTransitionSeconds;
            btn.colors = colors;

            CreateIconImage(
                btnGo.transform,
                "Icon",
                icon,
                theme.TextMutedOnDark,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(iconSize, iconSize));

            UiButtonHoverAnimator hoverAnim = btnGo.GetComponent<UiButtonHoverAnimator>()
                ?? btnGo.AddComponent<UiButtonHoverAnimator>();
            hoverAnim.Configure(theme);

            return btn;
        }

        private static TMP_InputField CreateInputField(
            Transform parent,
            string name,
            string placeholderText,
            Sprite cardSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject inputGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGo.transform.SetParent(parent, false);

            RectTransform rt = inputGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image bg = inputGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(bg, cardSkin, theme.InputBackground);
            CampusUiTheme.ApplyBorder(inputGo, theme.BorderGranite, 1.2f);

            GameObject textAreaGo = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textAreaGo.transform.SetParent(inputGo.transform, false);
            RectTransform textAreaRt = textAreaGo.GetComponent<RectTransform>();
            textAreaRt.anchorMin = Vector2.zero;
            textAreaRt.anchorMax = Vector2.one;
            textAreaRt.offsetMin = new Vector2(12f, 6f);
            textAreaRt.offsetMax = new Vector2(-12f, -6f);

            TextMeshProUGUI placeholder = CreateText(
                textAreaGo.transform,
                "Placeholder",
                placeholderText,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Italic,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI textComponent = CreateText(
                textAreaGo.transform,
                "Text",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
            textComponent.richText = false;

            TMP_InputField inputField = inputGo.GetComponent<TMP_InputField>();
            inputField.targetGraphic = bg;
            inputField.textViewport = textAreaRt;
            inputField.textComponent = textComponent;
            inputField.placeholder = placeholder;
            TMP_FontAsset bodyFont = theme.GetFont(TextRole.Body);
            if (bodyFont != null)
            {
                inputField.fontAsset = bodyFont;
            }

            inputField.pointSize = Mathf.Max(theme.MinTextSize, theme.BodySize);
            inputField.richText = false;

            return inputField;
        }

        private static Slider CreateLabeledSlider(
            Transform parent,
            string name,
            string label,
            float min,
            float max,
            bool wholeNumbers,
            float yOffset,
            Sprite cardSkin,
            Sprite progressSkin,
            Sprite swatchSkin,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI valueLabel)
        {
            GameObject rowCard = CreateSkinnedBorderedPanel(
                parent,
                $"Row_{name}",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yOffset), new Vector2(-44f, 70f), 1.2f);

            CreateText(
                rowCard.transform,
                $"{name}_Label",
                label,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), new Vector2(236f, 36f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject sliderGo = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(rowCard.transform, false);

            RectTransform sliderRt = sliderGo.GetComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0f, 0.5f);
            sliderRt.anchorMax = new Vector2(1f, 0.5f);
            sliderRt.pivot = new Vector2(0.5f, 0.5f);
            sliderRt.anchoredPosition = new Vector2(56f, 0f);
            sliderRt.sizeDelta = new Vector2(-412f, 28f);

            GameObject bgGo = CreateSkinnedPanel(sliderGo.transform, "Background", progressSkin, theme.ProgressTrackBackground,
                new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CampusUiTheme.ApplyBorder(bgGo, theme.BorderGranite, 1f);

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(5f, 0f);
            fillAreaRt.offsetMax = new Vector2(-5f, 0f);

            GameObject fillGo = CreateSkinnedPanel(fillArea.transform, "Fill", progressSkin, theme.OchreAccent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handleGo = CreateSkinnedPanel(handleArea.transform, "Handle", swatchSkin, theme.TextOnDark,
                Vector2.zero, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 0f), Image.Type.Sliced);
            Image handleImg = handleGo.GetComponent<Image>();

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = min;

            valueLabel = CreateText(
                rowCard.transform,
                $"{name}_Value",
                string.Empty,
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.OchreAccent,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-20f, 0f), new Vector2(130f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            return slider;
        }

        private static Toggle CreateToggleCard(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Sprite cardSkin,
            Sprite checkIcon,
            CampusUiThemeAsset theme)
        {
            GameObject cardGo = CreateSkinnedBorderedPanel(
                parent,
                $"Card_{name}",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                anchoredPosition, sizeDelta, 1.2f);

            GameObject toggleGo = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            toggleGo.transform.SetParent(cardGo.transform, false);

            RectTransform rt = toggleGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(18f, 8f);
            rt.offsetMax = new Vector2(-18f, -8f);

            GameObject bgGo = CreateSkinnedBorderedPanel(toggleGo.transform, "Background", cardSkin, theme.InputBackground, theme.BorderGranite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(32f, 32f), 1.2f);
            Image bgImg = bgGo.GetComponent<Image>();

            GameObject checkGo = CreatePanel(bgGo.transform, "Checkmark", theme.BusGreenSoft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f));
            Image checkImg = checkGo.GetComponent<Image>();
            checkImg.sprite = checkIcon;
            checkImg.preserveAspect = true;

            CreateText(
                toggleGo.transform,
                "Label",
                label,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(-46f, 0f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Toggle toggle = toggleGo.GetComponent<Toggle>();
            toggle.targetGraphic = bgImg;
            toggle.graphic = checkImg;
            toggle.isOn = false;

            return toggle;
        }

        private static void EnsureBuildSettingsScenes()
        {
            var orderedScenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(CaceresSceneBuilder.ScenePath, true)
            };

            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    EditorBuildSettingsScene scene = existing[i];
                    if (scene == null || string.IsNullOrWhiteSpace(scene.path))
                    {
                        continue;
                    }

                    if (string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(scene.path, CaceresSceneBuilder.ScenePath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    orderedScenes.Add(scene);
                }
            }

            EditorBuildSettings.scenes = orderedScenes.ToArray();
        }

        private static GameObject CreateStaticPrimitive(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            bool keepCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
            }

            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }

            return go;
        }

        /// <summary>
        /// Construye de forma idempotente el popover cooperativo y el lobby LAN del menú
        /// principal, y enlaza sus referencias serializadas en los controladores.
        /// </summary>
        public static string ApplyTask078LanMenuUi(Scene scene)
        {
            if (!scene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"invalid scene\"}";
            }

            CampusUiThemeAsset theme = LoadOrCreateThemeAsset();
            MainMenuUIController controller = FindFirstComponentInScene<MainMenuUIController>(scene);
            Transform hubPanel = FindTransformInScene(scene, "Panel_GameHub");
            if (controller == null)
            {
                return "{\"ok\":false,\"error\":\"MainMenuUIController not found\"}";
            }

            if (hubPanel == null)
            {
                return "{\"ok\":false,\"error\":\"Panel_GameHub not found\"}";
            }

            Transform canvasRoot = hubPanel.parent;
            if (canvasRoot == null)
            {
                return "{\"ok\":false,\"error\":\"Canvas root not found\"}";
            }

            Sprite splitSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                HudIconGenerator.GetAssetPath(HudIconGenerator.CoopSplitScreenFile));
            Sprite lanSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                HudIconGenerator.GetAssetPath(HudIconGenerator.CoopLanFile));
            Sprite chevronSprite = LoadIconSprite("arrow-left.png");
            Sprite circleSprite = LoadIconSprite("hud-circle.png");
            Sprite userSprite = LoadIconSprite("user.png");
            Sprite usersSprite = LoadIconSprite("users.png") ?? userSprite;
            Sprite warningSprite = LoadIconSprite("warning.png");

            Transform previousPopover = hubPanel.Find("Panel_CoopModePopover");
            if (previousPopover != null)
            {
                UnityEngine.Object.DestroyImmediate(previousPopover.gameObject);
            }

            Transform previousLobby = canvasRoot.Find("Panel_LanLobbyModal");
            if (previousLobby != null)
            {
                UnityEngine.Object.DestroyImmediate(previousLobby.gameObject);
            }

            Vector2 topLeft = new Vector2(0f, 1f);
            Vector2 center = new Vector2(0.5f, 0.5f);

            // Popover de seleccion cooperativa.
            GameObject popover = CreateSkinnedBorderedPanel(
                hubPanel,
                "Panel_CoopModePopover",
                theme.PanelSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(928f, -486f),
                new Vector2(456f, 204f),
                1.5f);

            popover.transform.SetAsLastSibling();
            popover.SetActive(false);

            Sprite tipSprite = LoadIconSprite("hud-trend-triangle.png");
            if (tipSprite != null)
            {
                Image tip = CreateIconImage(
                    popover.transform,
                    "Tip_CoopPopover",
                    tipSprite,
                    theme.SurfaceElevated,
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    center,
                    new Vector2(10f, 0f),
                    new Vector2(20f, 22f));
                tip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }

            Button primaryButton = CreateCoopPopoverCard(
                popover.transform,
                "Btn_CoopOptionPrimary",
                "Primary",
                "PANTALLA DIVIDIDA",
                "2 jugadores en el mismo equipo",
                splitSprite,
                chevronSprite,
                theme,
                new Vector2(16f, -16f),
                out Image primaryBg,
                out Outline primaryOutline,
                out Image primaryIcon,
                out TextMeshProUGUI primaryTitle,
                out TextMeshProUGUI primarySubtitle);

            Button secondaryButton = CreateCoopPopoverCard(
                popover.transform,
                "Btn_CoopOptionSecondary",
                "Secondary",
                "LAN",
                "2 jugadores en red local",
                lanSprite,
                chevronSprite,
                theme,
                new Vector2(16f, -106f),
                out Image secondaryBg,
                out Outline secondaryOutline,
                out Image secondaryIcon,
                out TextMeshProUGUI secondaryTitle,
                out TextMeshProUGUI secondarySubtitle);

            // Modal del lobby LAN.
            GameObject lobbyModal = CreatePanel(
                canvasRoot,
                "Panel_LanLobbyModal",
                theme.ModalOverlay,
                Vector2.zero,
                Vector2.one,
                center,
                Vector2.zero,
                Vector2.zero);
            lobbyModal.transform.SetAsLastSibling();
            lobbyModal.SetActive(false);

            GameObject lobbyCard = CreateSkinnedBorderedPanel(
                lobbyModal.transform,
                "Card_LanLobby",
                theme.PanelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                center,
                center,
                center,
                Vector2.zero,
                new Vector2(920f, 660f),
                1.8f);

            CreateText(
                lobbyCard.transform,
                "Text_LanLobbyTitle",
                "PARTIDA COOPERATIVA",
                34f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(32f, -18f),
                new Vector2(620f, 42f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            CreateText(
                lobbyCard.transform,
                "Text_LanLobbySubtitle",
                "DOS CONDUCTORES EN RED LOCAL",
                18f,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(32f, -58f),
                new Vector2(620f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            GameObject hostView = CreateLobbyViewRoot(lobbyCard.transform, "View_LanHost");
            GameObject joinView = CreateLobbyViewRoot(lobbyCard.transform, "View_LanJoin");

            // Vista HOST.
            GameObject ipCard = CreateLobbyValueCard(
                hostView.transform,
                "Card_LanHostIp",
                "DIRECCIÓN IP",
                "0.0.0.0",
                theme,
                new Vector2(0f, 0f),
                new Vector2(416f, 112f),
                out TextMeshProUGUI hostIpValue);

            GameObject pinCard = CreateLobbyValueCard(
                hostView.transform,
                "Card_LanHostPin",
                "PIN DE LA SALA",
                "0000",
                theme,
                new Vector2(440f, 0f),
                new Vector2(416f, 112f),
                out TextMeshProUGUI hostPinValue);

            GameObject p1Card = CreateLobbyPlayerCard(
                hostView.transform,
                "Card_LanHostP1",
                "Icon_LanPlayer1",
                userSprite,
                "JUGADOR 1",
                "Anfitrión",
                "LISTO",
                theme,
                new Vector2(0f, -136f),
                new Vector2(416f, 160f),
                out Image p1Icon,
                out TextMeshProUGUI p1Name,
                out TextMeshProUGUI p1Subtitle,
                out TextMeshProUGUI p1Status);

            GameObject p2Card = CreateLobbyPlayerCard(
                hostView.transform,
                "Card_LanHostP2",
                "Icon_LanPlayer2",
                usersSprite,
                "ESPERANDO JUGADOR 2",
                "Comparte la IP y el PIN",
                "ESPERANDO",
                theme,
                new Vector2(440f, -136f),
                new Vector2(416f, 160f),
                out Image p2Icon,
                out TextMeshProUGUI p2Title,
                out TextMeshProUGUI p2Subtitle,
                out TextMeshProUGUI p2Status);
            Outline p2Outline = p2Card.GetComponent<Outline>();
            EditorUtility.SetDirty(ipCard);
            EditorUtility.SetDirty(pinCard);
            EditorUtility.SetDirty(p1Card);
            EditorUtility.SetDirty(p1Icon);
            EditorUtility.SetDirty(p1Subtitle);
            EditorUtility.SetDirty(p1Status);
            EditorUtility.SetDirty(p2Card);

            Button hostBack = CreateLobbyButton(
                hostView.transform,
                "Btn_LanHostBack",
                "ATRÁS",
                theme.ButtonSkin,
                theme,
                new Vector2(0f, -468f),
                new Vector2(220f, 56f),
                ButtonRole.Secondary,
                Navigation.Mode.None);

            Button hostStart = CreateLobbyButton(
                hostView.transform,
                "Btn_LanHostStartShift",
                "COMENZAR JORNADA",
                theme.ButtonSkin,
                theme,
                new Vector2(636f, -468f),
                new Vector2(220f, 56f),
                ButtonRole.Primary,
                Navigation.Mode.Automatic);
            hostStart.interactable = false;

            // Vista JOIN.
            CreateText(
                joinView.transform,
                "Text_LanJoinIpLabel",
                "DIRECCIÓN IP DEL HOST",
                18f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                topLeft,
                topLeft,
                topLeft,
                Vector2.zero,
                new Vector2(416f, 24f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            TMP_InputField ipInput = CreateInputField(
                joinView.transform,
                "Input_LanHostIp",
                "192.168.1.10",
                theme.CardSkin,
                theme,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(0f, -26f),
                new Vector2(416f, 60f));
            ConfigureLobbyInput(ipInput, theme, characterLimit: 15, integerOnly: false);

            CreateText(
                joinView.transform,
                "Text_LanJoinPinLabel",
                "PIN DE CUATRO DÍGITOS",
                18f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(440f, 0f),
                new Vector2(416f, 24f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            TMP_InputField pinInput = CreateInputField(
                joinView.transform,
                "Input_LanPin",
                "1234",
                theme.CardSkin,
                theme,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(440f, -26f),
                new Vector2(416f, 60f));
            ConfigureLobbyInput(pinInput, theme, characterLimit: 4, integerOnly: true);

            Button discoveredButton = CreateLobbyButton(
                joinView.transform,
                "Btn_LanDiscoveredRoom",
                "Sala encontrada · Rellenar IP",
                theme.ButtonSkin,
                theme,
                new Vector2(0f, -102f),
                new Vector2(856f, 56f),
                ButtonRole.Neutral,
                Navigation.Mode.Automatic);
            Transform discoveredLabelTransform = discoveredButton.transform.Find("Label");
            TextMeshProUGUI discoveredLabel = discoveredLabelTransform != null
                ? discoveredLabelTransform.GetComponent<TextMeshProUGUI>()
                : null;
            if (discoveredLabel != null)
            {
                discoveredLabel.name = "Text_LanDiscoveredRoomLabel";
                discoveredLabel.overflowMode = TextOverflowModes.Overflow;
                discoveredLabel.fontSize = 18f;
            }

            discoveredButton.gameObject.SetActive(false);

            Image statusDot = circleSprite != null
                ? CreateIconImage(
                    joinView.transform,
                    "Img_LanJoinStatusDot",
                    circleSprite,
                    theme.OffDutyGrey,
                    topLeft,
                    topLeft,
                    center,
                    new Vector2(8f, -194f),
                    new Vector2(16f, 16f))
                : CreateIconImage(
                    joinView.transform,
                    "Img_LanJoinStatusDot",
                    null,
                    theme.OffDutyGrey,
                    topLeft,
                    topLeft,
                    center,
                    new Vector2(8f, -194f),
                    new Vector2(16f, 16f));

            CreateText(
                joinView.transform,
                "Text_LanJoinStatus",
                "SIN CONECTAR",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(28f, -180f),
                new Vector2(400f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            CreateText(
                joinView.transform,
                "Text_LanJoinHelp",
                "Introduce la dirección IP del host y el PIN de la sala.",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(0f, -212f),
                new Vector2(856f, 40f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);

            GameObject joinInfoCard = CreateSkinnedBorderedPanel(
                joinView.transform,
                "Card_LanJoinInfo",
                theme.PaperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(0f, -264f),
                new Vector2(856f, 156f),
                1.4f);

            CreateIconImage(
                joinInfoCard.transform,
                "Icon_LanJoinInfo",
                lanSprite ?? warningSprite,
                theme.InkMuted,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(20f, -20f),
                new Vector2(44f, 44f));

            CreateText(
                joinInfoCard.transform,
                "Text_LanJoinInfo",
                "El host debe compartir su dirección IP y el PIN de cuatro dígitos. Si ambos equipos están en la misma red local, la sala aparecerá automáticamente.",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.InkMuted,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(80f, -18f),
                new Vector2(748f, 116f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);

            Button joinBack = CreateLobbyButton(
                joinView.transform,
                "Btn_LanJoinBack",
                "ATRÁS",
                theme.ButtonSkin,
                theme,
                new Vector2(0f, -468f),
                new Vector2(220f, 56f),
                ButtonRole.Secondary,
                Navigation.Mode.None);

            Button joinConnect = CreateLobbyButton(
                joinView.transform,
                "Btn_LanJoinConnect",
                "UNIRSE",
                theme.ButtonSkin,
                theme,
                new Vector2(636f, -468f),
                new Vector2(220f, 56f),
                ButtonRole.Primary,
                Navigation.Mode.Automatic);

            // Controlador del lobby LAN.
            LanLobbyMenuController lanController = FindFirstComponentInScene<LanLobbyMenuController>(scene);
            if (lanController == null)
            {
                lanController = controller.gameObject.AddComponent<LanLobbyMenuController>();
            }

            var lanSo = new SerializedObject(lanController);
            AssignObjectProperty(lanSo, "_popoverPanel", popover);
            AssignObjectProperty(lanSo, "_optionPrimaryButton", primaryButton);
            AssignObjectProperty(lanSo, "_optionPrimaryBg", primaryBg);
            AssignObjectProperty(lanSo, "_optionPrimaryOutline", primaryOutline);
            AssignObjectProperty(lanSo, "_optionPrimaryIcon", primaryIcon);
            AssignObjectProperty(lanSo, "_optionPrimaryTitle", primaryTitle);
            AssignObjectProperty(lanSo, "_optionPrimarySubtitle", primarySubtitle);
            AssignObjectProperty(lanSo, "_optionSecondaryButton", secondaryButton);
            AssignObjectProperty(lanSo, "_optionSecondaryBg", secondaryBg);
            AssignObjectProperty(lanSo, "_optionSecondaryOutline", secondaryOutline);
            AssignObjectProperty(lanSo, "_optionSecondaryIcon", secondaryIcon);
            AssignObjectProperty(lanSo, "_optionSecondaryTitle", secondaryTitle);
            AssignObjectProperty(lanSo, "_optionSecondarySubtitle", secondarySubtitle);
            AssignObjectProperty(lanSo, "_splitScreenSprite", splitSprite);
            AssignObjectProperty(lanSo, "_lanSprite", lanSprite);
            AssignObjectProperty(lanSo, "_lobbyPanel", lobbyModal);
            AssignObjectProperty(lanSo, "_hostViewRoot", hostView);
            AssignObjectProperty(lanSo, "_joinViewRoot", joinView);
            AssignObjectProperty(lanSo, "_hostIpValueText", hostIpValue);
            AssignObjectProperty(lanSo, "_hostPinValueText", hostPinValue);
            AssignObjectProperty(lanSo, "_hostP1NameText", p1Name);
            AssignObjectProperty(lanSo, "_hostP2CardOutline", p2Outline);
            AssignObjectProperty(lanSo, "_hostP2Icon", p2Icon);
            AssignObjectProperty(lanSo, "_hostP2TitleText", p2Title);
            AssignObjectProperty(lanSo, "_hostP2SubtitleText", p2Subtitle);
            AssignObjectProperty(lanSo, "_hostP2StatusText", p2Status);
            AssignObjectProperty(lanSo, "_hostBackButton", hostBack);
            AssignObjectProperty(lanSo, "_hostStartShiftButton", hostStart);
            AssignObjectProperty(lanSo, "_joinIpInput", ipInput);
            AssignObjectProperty(lanSo, "_joinPinInput", pinInput);
            AssignObjectProperty(lanSo, "_joinStatusDot", statusDot);
            AssignObjectProperty(lanSo, "_joinStatusText", joinView.transform.Find("Text_LanJoinStatus")?.GetComponent<TMP_Text>());
            AssignObjectProperty(lanSo, "_joinHelpText", joinView.transform.Find("Text_LanJoinHelp")?.GetComponent<TMP_Text>());
            AssignObjectProperty(lanSo, "_joinDiscoveredRoomButton", discoveredButton);
            AssignObjectProperty(lanSo, "_joinDiscoveredRoomLabel", discoveredLabel);
            AssignObjectProperty(lanSo, "_joinBackButton", joinBack);
            AssignObjectProperty(lanSo, "_joinConnectButton", joinConnect);
            lanSo.ApplyModifiedPropertiesWithoutUndo();

            var menuSo = new SerializedObject(controller);
            AssignObjectProperty(menuSo, "_coopModePopoverPanel", popover);
            AssignObjectProperty(menuSo, "_lanLobbyPanel", lobbyModal);
            AssignObjectProperty(menuSo, "_lanLobbyController", lanController);
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(lanController);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(popover);
            EditorUtility.SetDirty(lobbyModal);

            return "{\"ok\":true,\"popover\":\"Panel_CoopModePopover\",\"lobby\":\"Panel_LanLobbyModal\",\"primary\":\"Btn_CoopOptionPrimary\",\"secondary\":\"Btn_CoopOptionSecondary\",\"hostStart\":\"Btn_LanHostStartShift\",\"joinConnect\":\"Btn_LanJoinConnect\",\"discovered\":\"Btn_LanDiscoveredRoom\"}";
        }

        private static GameObject CreateLobbyViewRoot(Transform parent, string name)
        {
            GameObject view = new GameObject(name, typeof(RectTransform));
            view.transform.SetParent(parent, false);

            RectTransform rt = view.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(32f, 32f);
            rt.offsetMax = new Vector2(-32f, -104f);
            return view;
        }

        private static Button CreateCoopPopoverCard(
            Transform parent,
            string name,
            string optionId,
            string title,
            string subtitle,
            Sprite icon,
            Sprite chevron,
            CampusUiThemeAsset theme,
            Vector2 anchoredPosition,
            out Image background,
            out Outline outline,
            out Image iconImage,
            out TextMeshProUGUI titleText,
            out TextMeshProUGUI subtitleText)
        {
            Vector2 topLeft = new Vector2(0f, 1f);

            GameObject cardGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(parent, false);

            RectTransform rt = cardGo.GetComponent<RectTransform>();
            rt.anchorMin = topLeft;
            rt.anchorMax = topLeft;
            rt.pivot = topLeft;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = new Vector2(424f, 82f);

            background = cardGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(background, theme.CardSkin, theme.PaperSurface);
            background.raycastTarget = true;

            Button button = cardGo.GetComponent<Button>();
            button.targetGraphic = background;
            CampusUiTheme.ApplyButtonRole(button, ButtonRole.Neutral, theme);
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.94f, 0.94f, 0.94f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            button.colors = colors;

            outline = CampusUiTheme.ApplyBorder(cardGo, theme.SignalAmber, 1.5f);
            outline.effectColor = theme.SignalAmber;
            outline.effectDistance = new Vector2(2f, -2f);
            outline.enabled = false;

            iconImage = CreateIconImage(
                cardGo.transform,
                $"Icon_CoopOption{optionId}",
                icon,
                theme.InkMuted,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(20f, -19f),
                new Vector2(44f, 44f));

            titleText = CreateText(
                cardGo.transform,
                $"Text_CoopOption{optionId}Title",
                title,
                24f,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.InkDark,
                new Vector2(0f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 0f),
                new Vector2(-124f, 44f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            subtitleText = null;

            if (chevron != null)
            {
                Image chevronImage = CreateIconImage(
                    cardGo.transform,
                    $"Icon_CoopOption{optionId}Chevron",
                    chevron,
                    theme.InkMuted,
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(-18f, 0f),
                    new Vector2(18f, 18f));
                chevronImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }

            EnsureLobbyHoverAnimator(button, theme);
            return button;
        }

        private static GameObject CreateLobbyValueCard(
            Transform parent,
            string name,
            string label,
            string value,
            CampusUiThemeAsset theme,
            Vector2 anchoredPosition,
            Vector2 size,
            out TextMeshProUGUI valueText)
        {
            Vector2 topLeft = new Vector2(0f, 1f);

            GameObject card = CreateSkinnedBorderedPanel(
                parent,
                name,
                theme.PaperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                topLeft,
                topLeft,
                topLeft,
                anchoredPosition,
                size,
                1.5f);

            CreateText(
                card.transform,
                $"{name}_Label",
                label,
                18f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(20f, -12f),
                new Vector2(size.x - 40f, 24f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            valueText = CreateText(
                card.transform,
                name == "Card_LanHostIp"
                    ? "Text_LanHostIpValue"
                    : (name == "Card_LanHostPin" ? "Text_LanHostPinValue" : $"{name}_Value"),
                value,
                30f,
                TextRole.Data,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(20f, -42f),
                new Vector2(size.x - 40f, 58f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return card;
        }

        private static GameObject CreateLobbyPlayerCard(
            Transform parent,
            string name,
            string iconName,
            Sprite icon,
            string title,
            string subtitle,
            string status,
            CampusUiThemeAsset theme,
            Vector2 anchoredPosition,
            Vector2 size,
            out Image iconImage,
            out TextMeshProUGUI titleText)
        {
            return CreateLobbyPlayerCard(
                parent,
                name,
                iconName,
                icon,
                title,
                subtitle,
                status,
                theme,
                anchoredPosition,
                size,
                out iconImage,
                out titleText,
                out _,
                out _);
        }

        private static GameObject CreateLobbyPlayerCard(
            Transform parent,
            string name,
            string iconName,
            Sprite icon,
            string title,
            string subtitle,
            string status,
            CampusUiThemeAsset theme,
            Vector2 anchoredPosition,
            Vector2 size,
            out Image iconImage,
            out TextMeshProUGUI titleText,
            out TextMeshProUGUI subtitleText,
            out TextMeshProUGUI statusText)
        {
            Vector2 topLeft = new Vector2(0f, 1f);

            GameObject card = CreateSkinnedBorderedPanel(
                parent,
                name,
                theme.PaperSkin,
                theme.PaperSurface,
                theme.PaperBorder,
                topLeft,
                topLeft,
                topLeft,
                anchoredPosition,
                size,
                1.5f);

            iconImage = CreateIconImage(
                card.transform,
                iconName,
                icon,
                theme.BusGreen,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(20f, -24f),
                new Vector2(48f, 48f));

            titleText = CreateText(
                card.transform,
                ResolveLobbyPlayerTextName(name, "Title"),
                title,
                22f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(84f, -20f),
                new Vector2(size.x - 104f, 32f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            subtitleText = CreateText(
                card.transform,
                ResolveLobbyPlayerTextName(name, "Subtitle"),
                subtitle,
                18f,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(84f, -54f),
                new Vector2(size.x - 104f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            statusText = CreateText(
                card.transform,
                ResolveLobbyPlayerTextName(name, "Status"),
                status,
                18f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                topLeft,
                topLeft,
                topLeft,
                new Vector2(20f, -112f),
                new Vector2(size.x - 40f, 26f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return card;
        }

        private static string ResolveLobbyPlayerTextName(string cardName, string suffix)
        {
            if (cardName == "Card_LanHostP1")
            {
                switch (suffix)
                {
                    case "Title":
                        return "Text_LanHostP1Name";
                    case "Subtitle":
                        return "Text_LanHostP1Subtitle";
                    case "Status":
                        return "Text_LanHostP1Status";
                }
            }
            else if (cardName == "Card_LanHostP2")
            {
                switch (suffix)
                {
                    case "Title":
                        return "Text_LanHostP2Title";
                    case "Subtitle":
                        return "Text_LanHostP2Subtitle";
                    case "Status":
                        return "Text_LanHostP2Status";
                }
            }

            return $"{cardName}_{suffix}";
        }

        private static Button CreateLobbyButton(
            Transform parent,
            string name,
            string label,
            Sprite skin,
            CampusUiThemeAsset theme,
            Vector2 anchoredPosition,
            Vector2 size,
            ButtonRole role,
            Navigation.Mode navigationMode)
        {
            Vector2 topLeft = new Vector2(0f, 1f);

            Button button = CreateButton(
                parent,
                name,
                label,
                skin,
                theme,
                topLeft,
                topLeft,
                topLeft,
                anchoredPosition,
                size,
                role,
                20f);

            Transform labelTransform = button.transform.Find("Label");
            TextMeshProUGUI labelText = labelTransform != null
                ? labelTransform.GetComponent<TextMeshProUGUI>()
                : null;
            if (labelText != null)
            {
                labelText.overflowMode = TextOverflowModes.Overflow;
                labelText.fontSize = Mathf.Max(theme.MinTextSize, 20f);
            }

            Navigation navigation = button.navigation;
            navigation.mode = navigationMode;
            button.navigation = navigation;

            EnsureLobbyHoverAnimator(button, theme);
            return button;
        }

        private static void ConfigureLobbyInput(
            TMP_InputField input,
            CampusUiThemeAsset theme,
            int characterLimit,
            bool integerOnly)
        {
            if (input == null)
            {
                return;
            }

            input.characterLimit = characterLimit;
            if (integerOnly)
            {
                input.contentType = TMP_InputField.ContentType.IntegerNumber;
            }

            Image background = input.GetComponent<Image>();
            if (background != null)
            {
                CampusUiTheme.ApplyImageSkin(background, theme.CardSkin, theme.PaperSurface);
                background.color = theme.PaperSurface;
            }

            Outline outline = input.GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectColor = theme.PaperBorder;
                outline.effectDistance = new Vector2(1.2f, -1.2f);
            }

            if (input.textComponent != null)
            {
                input.textComponent.color = theme.InkDark;
                input.textComponent.fontSize = Mathf.Max(theme.MinTextSize, 20f);
            }

            if (input.placeholder is TMP_Text placeholderText)
            {
                placeholderText.color = theme.InkMuted;
                placeholderText.fontSize = Mathf.Max(theme.MinTextSize, 18f);
            }

            input.caretColor = theme.InkDark;
            input.selectionColor = new Color(theme.BusGreen.r, theme.BusGreen.g, theme.BusGreen.b, 0.35f);

            if (input.GetComponent<GamepadFriendlyInputField>() == null)
            {
                input.gameObject.AddComponent<GamepadFriendlyInputField>();
            }

            UiSelectableFocusRing focusRing = input.GetComponent<UiSelectableFocusRing>()
                ?? input.gameObject.AddComponent<UiSelectableFocusRing>();
            focusRing.Configure(theme);
        }

        private static void EnsureLobbyHoverAnimator(Button button, CampusUiThemeAsset theme)
        {
            if (button == null)
            {
                return;
            }

            UiButtonHoverAnimator hoverAnimator = button.GetComponent<UiButtonHoverAnimator>()
                ?? button.gameObject.AddComponent<UiButtonHoverAnimator>();
            hoverAnimator.Configure(theme);
        }

        private static T FindFirstComponentInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindTransformInScene(Scene scene, string targetName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (string.Equals(root.name, targetName, StringComparison.Ordinal))
                {
                    return root.transform;
                }

                Transform[] children = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    if (string.Equals(children[i].name, targetName, StringComparison.Ordinal))
                    {
                        return children[i];
                    }
                }
            }

            return null;
        }

        private static void AssignObjectProperty(SerializedObject so, string propertyName, UnityEngine.Object value)
        {
            if (so == null || string.IsNullOrWhiteSpace(propertyName))
            {
                return;
            }

            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
        }

        private static void AssignObjectArray<T>(SerializedProperty prop, T[] items) where T : UnityEngine.Object
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void AssignStringArray(SerializedProperty prop, string[] items)
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).stringValue = items[i];
            }
        }

        private static void ConfigureSettingsCardLayout(GameObject card, float height)
        {
            LayoutElement layout = card.AddComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.minHeight = height;
            layout.flexibleWidth = 1f;
        }

        private static void EnsureDirectoryExists(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
        }

        public static Sprite EnsureHubBottomShadeFadeSprite(bool forceRegenerate = false)
        {
            const string assetPath = "Assets/UI/Generated/hub-bottom-shade-fade.png";
            if (!forceRegenerate)
            {
                Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (existing != null)
                {
                    return existing;
                }
            }

            EnsureDirectoryExists("Assets/UI/Generated");

            const int width = 256;
            const int height = 64;
            const float fadeLeftEndU = 84f / 960f;
            const float fadeRightStartU = 876f / 960f;
            const float fadeBottomEndV = 0.14f;
            const float fadeTopStartV = 0.86f;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Color[] pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                {
                    float v = y / (float)(height - 1);
                    float alphaY = 1f;
                    if (v < fadeBottomEndV)
                    {
                        float t = Mathf.Clamp01(v / fadeBottomEndV);
                        alphaY = t * t * (3f - 2f * t);
                    }
                    else if (v > fadeTopStartV)
                    {
                        float t = Mathf.Clamp01((v - fadeTopStartV) / (1f - fadeTopStartV));
                        alphaY = 1f - (t * t * (3f - 2f * t));
                    }

                    for (int x = 0; x < width; x++)
                    {
                        float u = x / (float)(width - 1);
                        float alphaX = 1f;
                        if (u < fadeLeftEndU)
                        {
                            float t = Mathf.Clamp01(u / fadeLeftEndU);
                            alphaX = t * t * (3f - 2f * t);
                        }
                        else if (u > fadeRightStartU)
                        {
                            float t = Mathf.Clamp01((u - fadeRightStartU) / (1f - fadeRightStartU));
                            alphaX = 1f - (t * t * (3f - 2f * t));
                        }

                        pixels[y * width + x] = new Color(1f, 1f, 1f, alphaX * alphaY);
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
