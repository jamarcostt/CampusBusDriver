using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas de integración en EditMode para el menú principal, gestión de perfiles,
    /// garaje 3D, ajustes globales, calendario anual y verificación de escena del Slice 12
    /// (INT-02, INT-04, INT-05, INT-06, INT-07, INT-08, INT-09).
    /// </summary>
    [TestFixture]
    public sealed class MainMenuAndGarageRuntimeTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string CaceresScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";
        private const string BusIconPath = "Assets/UI/Icons/bus.png";
        private const string CardRoundedSkinPath = "Assets/UI/Textures/Tex_Card_9Slice.png";
        private const string LockIconPath = "Assets/UI/Icons/lock.png";
        private const string ClockIconPath = "Assets/UI/Icons/clock.png";
        private const string PlusIconPath = "Assets/UI/Icons/plus.png";
        private const string EventIconFreeTransitPath = "Assets/UI/Icons/Events/megaphone.png";
        private const string EventIconCampusExamsPath = "Assets/UI/Icons/Events/graduation-cap.png";
        private const string EventIconRoadWorksPath = "Assets/UI/Icons/Events/traffic-cone.png";
        private const string EventIconFestivalPath = "Assets/UI/Icons/Events/confetti.png";
        private const string EventIconRainyDayPath = "Assets/UI/Icons/Events/cloud-rain.png";
        private const string BodyFontSdfPath = "Assets/UI/Fonts/SDF/Barlow-Regular SDF.asset";
        private const double Tolerance = 1e-6;
        private const float FloatTolerance = 1e-4f;

        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorShaderId = Shader.PropertyToID("_Color");

        private List<Object> _createdObjects;
        private List<Scene> _openedScenes;
        private Scene _previousActiveScene;
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<Object>();
            _openedScenes = new List<Scene>();
            _previousActiveScene = SceneManager.GetActiveScene();

            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "CampusBusDriver_MainMenuTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();

            if (_previousActiveScene.IsValid() && _previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(_previousActiveScene);
            }

            for (int i = _openedScenes.Count - 1; i >= 0; i--)
            {
                Scene opened = _openedScenes[i];
                if (opened.IsValid() && opened.isLoaded)
                {
                    EditorSceneManager.CloseScene(opened, true);
                }
            }

            _openedScenes.Clear();

            if (!string.IsNullOrEmpty(_tempDirectory) && Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }

        private CareerManager CreateCareerManager(string name = "TestCareerManager")
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            var manager = go.AddComponent<CareerManager>();
            manager.Initialize(new JsonSaveGameRepository(_tempDirectory));
            return manager;
        }

        private TMP_Text CreateTmpTextObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private GameObject CreatePanelObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go;
        }

        private Scene OpenSceneAdditiveForInspection(string scenePath)
        {
            Assert.That(File.Exists(scenePath), Is.True, $"Debe existir el archivo de escena '{scenePath}'.");

            Scene scene = SceneManager.GetSceneByPath(scenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                _openedScenes.Add(scene);
            }

            Assert.That(
                scene.IsValid() && scene.isLoaded,
                Is.True,
                $"La escena '{scenePath}' no pudo cargarse en EditMode.");
            return scene;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T component = roots[i].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject FindGameObjectInScene(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] children = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < children.Length; j++)
                {
                    if (string.Equals(children[j].name, name, StringComparison.Ordinal))
                    {
                        return children[j].gameObject;
                    }
                }
            }

            return null;
        }

        private static void AssertColorMatchesRgba(Color actual, CosmeticColorRgba expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.R).Within(FloatTolerance));
            Assert.That(actual.g, Is.EqualTo(expected.G).Within(FloatTolerance));
            Assert.That(actual.b, Is.EqualTo(expected.B).Within(FloatTolerance));
            Assert.That(actual.a, Is.EqualTo(expected.A).Within(FloatTolerance));
        }

        private static void AssertColorMatchesUnityColor(Color actual, Color expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(FloatTolerance));
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(FloatTolerance));
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(FloatTolerance));
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(FloatTolerance));
        }

        private Image CreateImageObject(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else
            {
                _createdObjects.Add(go);
            }

            return go.GetComponent<Image>();
        }

        private EventStampWidget CreateEventStampWidget(
            string name,
            CampusUiThemeAsset theme,
            out Image background,
            out Image iconImage,
            out TMP_Text labelText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(EventStampWidget));
            _createdObjects.Add(go);

            background = go.GetComponent<Image>();
            iconImage = CreateImageObject(name + "_Icon", go.transform);

            var labelGo = new GameObject(name + "_Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(go.transform, false);
            labelText = labelGo.GetComponent<TextMeshProUGUI>();

            var widget = go.GetComponent<EventStampWidget>();
            widget.ConfigureReferences(theme, background, iconImage, labelText);
            return widget;
        }

        private static Button FindButtonByTextInCanvas(Canvas canvas, string expectedLabel)
        {
            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                TMP_Text[] texts = buttons[i].GetComponentsInChildren<TMP_Text>(true);
                for (int j = 0; j < texts.Length; j++)
                {
                    if (string.Equals(texts[j].text?.Trim(), expectedLabel, StringComparison.OrdinalIgnoreCase))
                    {
                        return buttons[i];
                    }
                }
            }

            return null;
        }

        private MainMenuUIController CreateStartFlowMenuController(
            CareerManager careerManager,
            out GameObject startPanel,
            out GameObject headerPanel,
            out GameObject profilesPanel,
            out GameObject hubPanel,
            out GameObject shopPanel,
            out GameObject customizePanel,
            out GameObject statsPanel,
            out GameObject calendarPanel,
            out GameObject settingsPanel,
            out GameObject deleteConfirmModal)
        {
            var menuGo = new GameObject("MainMenuUIController");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            startPanel = CreatePanelObject("Panel_StartScreen");
            headerPanel = CreatePanelObject("Panel_Header");
            profilesPanel = CreatePanelObject("Panel_ProfilesScreen");
            hubPanel = CreatePanelObject("Panel_GameHub");
            shopPanel = CreatePanelObject("Panel_UpgradesModal");
            customizePanel = CreatePanelObject("Panel_CustomizeModal");
            statsPanel = CreatePanelObject("Panel_StatsModal");
            calendarPanel = CreatePanelObject("Panel_AnnualCalendarModal");
            settingsPanel = CreatePanelObject("Panel_SettingsModal");
            deleteConfirmModal = CreatePanelObject("Modal_DeleteConfirm");
            deleteConfirmModal.SetActive(false);

            var serialized = new SerializedObject(mainMenu);
            serialized.FindProperty("_headerPanel").objectReferenceValue = headerPanel;
            SerializedProperty deleteModalProp = serialized.FindProperty("_deleteConfirmModal");
            if (deleteModalProp != null)
            {
                deleteModalProp.objectReferenceValue = deleteConfirmModal;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            mainMenu.SetReferences(careerManager);
            mainMenu.SetSectionPanels(
                profilesPanel,
                hubPanel,
                shopPanel,
                statsPanel,
                calendarPanel,
                settingsPanel);
            mainMenu.SetCustomizePanel(customizePanel);
            mainMenu.SetStartPanel(startPanel);

            return mainMenu;
        }

        [Test]
        public void MainMenuUIController_ProfileManagement_CreateSelectAndDeleteUpdatesSections()
        {
            CareerManager careerManager = CreateCareerManager();

            var menuGo = new GameObject("MainMenuUIController");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            GameObject profilesPanel = CreatePanelObject("ProfilesPanel");
            GameObject hubPanel = CreatePanelObject("HubPanel");
            GameObject shopPanel = CreatePanelObject("ShopPanel");
            GameObject statsPanel = CreatePanelObject("StatsPanel");
            GameObject calendarPanel = CreatePanelObject("CalendarPanel");
            GameObject settingsPanel = CreatePanelObject("SettingsPanel");

            TMP_Text hubHeaderText = CreateTmpTextObject("HubHeaderText");
            TMP_Text profilesSummaryText = CreateTmpTextObject("ProfilesSummaryText");
            TMP_Text statsText = CreateTmpTextObject("StatsText");
            TMP_Text calendarText = CreateTmpTextObject("CalendarText");

            mainMenu.SetReferences(careerManager);
            mainMenu.SetSectionPanels(
                profilesPanel,
                hubPanel,
                shopPanel,
                statsPanel,
                calendarPanel,
                settingsPanel);
            mainMenu.SetOutputTexts(hubHeaderText, profilesSummaryText, statsText, calendarText);

            Assert.That(profilesSummaryText.text, Does.Contain("No hay perfiles guardados"));

            // 1. Crear primer perfil: activa Hub y actualiza resumen
            CareerState first = mainMenu.CreateAndSelectProfile("Ana Gómez");
            Assert.That(first, Is.Not.Null);
            Assert.That(careerManager.HasActiveCareer, Is.True);
            Assert.That(careerManager.ActiveCareer.ProfileId, Is.EqualTo(first.ProfileId));
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(hubPanel.activeSelf, Is.True);
            Assert.That(profilesPanel.activeSelf, Is.False);
            Assert.That(profilesSummaryText.text, Does.Contain("Perfiles disponibles (1)"));
            Assert.That(profilesSummaryText.text, Does.Contain("Ana Gómez"));
            Assert.That(profilesSummaryText.text, Does.Contain($"{first.ProfileId}) [ACTIVO]"));
            Assert.That(hubHeaderText.text, Does.Contain("Ana Gómez"));

            // 2. Crear segundo perfil: cambia perfil activo
            CareerState second = mainMenu.CreateAndSelectProfile("Carlos Ruiz");
            Assert.That(second, Is.Not.Null);
            Assert.That(second.ProfileId, Is.Not.EqualTo(first.ProfileId));
            Assert.That(careerManager.ActiveCareer.ProfileId, Is.EqualTo(second.ProfileId));
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(profilesSummaryText.text, Does.Contain("Perfiles disponibles (2)"));
            Assert.That(profilesSummaryText.text, Does.Contain($"{second.ProfileId}) [ACTIVO]"));
            Assert.That(hubHeaderText.text, Does.Contain("Carlos Ruiz"));

            // 3. Seleccionar/recargar el primer perfil
            bool selectedFirst = mainMenu.SelectProfile(first.ProfileId);
            Assert.That(selectedFirst, Is.True);
            Assert.That(careerManager.ActiveCareer.ProfileId, Is.EqualTo(first.ProfileId));
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(profilesSummaryText.text, Does.Contain($"{first.ProfileId}) [ACTIVO]"));
            Assert.That(profilesSummaryText.text, Does.Not.Contain($"{second.ProfileId}) [ACTIVO]"));
            Assert.That(hubHeaderText.text, Does.Contain("Ana Gómez"));

            // Seleccionar perfil inexistente falla limpiamente
            Assert.That(mainMenu.SelectProfile("perfil_inexistente"), Is.False);

            // 4. Eliminar el perfil activo mientras queda otro: recarga el restante automáticamente
            bool deletedFirst = mainMenu.DeleteProfile(first.ProfileId);
            Assert.That(deletedFirst, Is.True);
            Assert.That(careerManager.HasActiveCareer, Is.True);
            Assert.That(careerManager.ActiveCareer.ProfileId, Is.EqualTo(second.ProfileId));
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(1));
            Assert.That(profilesSummaryText.text, Does.Contain("Perfiles disponibles (1)"));
            Assert.That(profilesSummaryText.text, Does.Not.Contain(first.ProfileId));
            Assert.That(profilesSummaryText.text, Does.Contain($"{second.ProfileId}) [ACTIVO]"));

            // 5. Eliminar el último perfil: vuelve a Profiles y limpia el resumen
            bool deletedSecond = mainMenu.DeleteProfile(second.ProfileId);
            Assert.That(deletedSecond, Is.True);
            Assert.That(careerManager.HasActiveCareer, Is.False);
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(0));
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(profilesPanel.activeSelf, Is.True);
            Assert.That(hubPanel.activeSelf, Is.False);
            Assert.That(profilesSummaryText.text, Does.Contain("No hay perfiles guardados"));
            Assert.That(hubHeaderText.text, Does.Contain("Sin perfil activo"));
        }

        [Test]
        public void MainMenuUIController_ShopStatsAndCalendar_UpdateTextsAndGarageBusShowcase()
        {
            CareerManager careerManager = CreateCareerManager();

            var shopGo = new GameObject("GarageShopUI");
            _createdObjects.Add(shopGo);
            var garageShopUI = shopGo.AddComponent<GarageShopUI>();

            var busGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            busGo.name = "ShowcaseBus";
            _createdObjects.Add(busGo);
            var bodyRenderer = busGo.GetComponent<MeshRenderer>();
            var visualizer = busGo.AddComponent<BusCosmeticsVisualizer>();
            visualizer.ConfigureVisuals(new Renderer[] { bodyRenderer });

            var showcaseGo = new GameObject("GarageBusShowcaseController");
            _createdObjects.Add(showcaseGo);
            var showcase = showcaseGo.AddComponent<GarageBusShowcaseController>();
            showcase.Configure(visualizer, busGo.transform);

            var menuGo = new GameObject("MainMenuUIController");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            TMP_Text hubHeaderText = CreateTmpTextObject("HubHeaderText");
            TMP_Text profilesSummaryText = CreateTmpTextObject("ProfilesSummaryText");
            TMP_Text statsText = CreateTmpTextObject("StatsText");
            TMP_Text calendarText = CreateTmpTextObject("CalendarText");
            TMP_Text shopText = CreateTmpTextObject("ShopText");

            mainMenu.SetReferences(careerManager, garageShopUI, showcase);
            mainMenu.SetOutputTexts(hubHeaderText, profilesSummaryText, statsText, calendarText, shopText);

            CareerState career = mainMenu.CreateAndSelectProfile("Elena Torres");
            career.Economy.Wallet.Credit(1000.0);

            // Compra mejora de Velocidad (Nv 1: 200 €) y cosméticos (150 € + 180 €) -> saldo restante 470.00 €
            UpgradePurchaseResult speedUpgrade = mainMenu.PurchaseUpgrade(UpgradeCategory.Speed);
            Assert.That(speedUpgrade.Succeeded, Is.True);
            Assert.That(speedUpgrade.NewLevel, Is.EqualTo(1));
            Assert.That(speedUpgrade.CostPaid, Is.EqualTo(200.0).Within(Tolerance));

            bool boughtPaint = mainMenu.PurchaseOrEquipCosmetic("PAINT_CANOVAS_BLUE");
            Assert.That(boughtPaint, Is.True);

            bool boughtAccessory = mainMenu.PurchaseOrEquipCosmetic("ACC_LED_SIGN");
            Assert.That(boughtAccessory, Is.True);

            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(470.0).Within(Tolerance));

            // Verificar actualización 3D en GarageBusShowcaseController / BusCosmeticsVisualizer (INT-05, INT-09)
            CosmeticItemDefinition expectedPaint = career.Economy.Cosmetics.Catalog.GetById("PAINT_CANOVAS_BLUE");
            Assert.That(showcase.BoundCareer, Is.SameAs(career));
            Assert.That(visualizer.AppliedPaintId, Is.EqualTo("PAINT_CANOVAS_BLUE"));
            AssertColorMatchesRgba(visualizer.AppliedPrimaryColor, expectedPaint.PrimaryColor);
            AssertColorMatchesRgba(visualizer.AppliedSecondaryColor, expectedPaint.SecondaryColor);

            var propertyBlock = new MaterialPropertyBlock();
            bodyRenderer.GetPropertyBlock(propertyBlock);
            AssertColorMatchesRgba(propertyBlock.GetColor(BaseColorShaderId), expectedPaint.PrimaryColor);
            AssertColorMatchesRgba(propertyBlock.GetColor(ColorShaderId), expectedPaint.PrimaryColor);

            Assert.That(visualizer.AppliedAccessoryId, Is.EqualTo("ACC_LED_SIGN"));
            Assert.That(visualizer.AppliedVisualKey, Is.EqualTo("acc_led_sign"));
            Assert.That(visualizer.AccessoryMount, Is.Not.Null);
            Assert.That(visualizer.ActiveAccessoryObject, Is.Not.Null);
            Assert.That(visualizer.ActiveAccessoryObject.activeSelf, Is.True);
            Assert.That(visualizer.ActiveAccessoryObject.transform.parent, Is.EqualTo(visualizer.AccessoryMount));

            // Registrar una jornada completada para comprobar reflejo de progreso en estadísticas y calendario
            var shiftEval = new ReputationEvaluation(6.0, 2.0, 0.0, 8.0, 50.0, 58.0);
            var shiftEarnings = new ShiftEarningsResult(false, 1.0, 58.0, 1.08, 25.0, 27.0, 3, 6.0, 33.0);
            careerManager.RecordAndSaveCompletedShift(
                shiftEval,
                shiftEarnings,
                DailyEventDefinition.None,
                passengersTransported: 23,
                passengerObjective: 20,
                incidentsCount: 0,
                applyEarningsToWallet: true);

            mainMenu.RefreshAllUI();

            // Verificar textos de tienda, estadísticas (INT-06), calendario y hub (INT-07)
            Assert.That(shopText.text, Does.Contain("TALLER Y COSMÉTICOS"));
            Assert.That(shopText.text, Does.Contain("503.00 €"));
            Assert.That(shopText.text, Does.Contain("Velocidad (Nv 1/5)"));
            Assert.That(shopText.text, Does.Contain("Azul Eje Cánovas: EQUIPADO"));
            Assert.That(shopText.text, Does.Contain("Luminoso LED Campus: EQUIPADO"));

            Assert.That(statsText.text, Does.Contain("ESTADÍSTICAS GLOBALES — Elena Torres"));
            Assert.That(statsText.text, Does.Contain("Progreso de temporada: 1 / 260 jornadas"));
            Assert.That(statsText.text, Does.Contain("Jornadas completadas: 1"));
            Assert.That(statsText.text, Does.Contain("Pasajeros transportados: 23"));
            Assert.That(statsText.text, Does.Contain("Saldo actual: 503.00 €"));
            Assert.That(statsText.text, Does.Contain("Reputación actual: 58.0"));

            Assert.That(calendarText.text, Does.Contain("CALENDARIO SEMANAL — Semana 1/52 · Martes · Jornada 2/260"));
            Assert.That(calendarText.text, Does.Contain("[COMPLETADA] Lunes (Jornada 1/260)"));
            Assert.That(calendarText.text, Does.Contain("[HOY] Martes (Jornada 2/260)"));

            Assert.That(hubHeaderText.text, Does.Contain("Elena Torres | Semana 1/52 · Martes | Jornada 2/260"));
            Assert.That(hubHeaderText.text, Does.Contain("Rep: 58.0 | Saldo: 503.00 €"));
        }

        [Test]
        public void MainMenuUIController_And_CareerManager_ApplySettings_SanitizesAndAppliesToInputAndCamera()
        {
            CareerManager careerManager = CreateCareerManager();

            var menuGo = new GameObject("MainMenuUIController");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            TMP_Text hubHeaderText = CreateTmpTextObject("HubHeaderText");
            TMP_Text profilesSummaryText = CreateTmpTextObject("ProfilesSummaryText");
            TMP_Text statsText = CreateTmpTextObject("StatsText");
            TMP_Text calendarText = CreateTmpTextObject("CalendarText");
            TMP_Text settingsSummaryText = CreateTmpTextObject("SettingsSummaryText");

            mainMenu.SetReferences(careerManager);
            mainMenu.SetOutputTexts(
                hubHeaderText,
                profilesSummaryText,
                statsText,
                calendarText,
                settingsSummaryText: settingsSummaryText);

            // Volúmenes fuera de rango deben clamparse a [0, 1]; calidad fuera de rango debe clamparse a [0, maxQuality]
            mainMenu.ApplySettingsFromInputs(
                masterVol: 1.85f,
                musicVol: -0.35f,
                sfxVol: 2.5f,
                cameraSens: 2.0f,
                invertSteering: true,
                fullScreen: false,
                qualityIndex: -4);

            Assert.That(careerManager.Settings.MasterVolume, Is.EqualTo(1.0f).Within(FloatTolerance));
            Assert.That(careerManager.Settings.MusicVolume, Is.EqualTo(0.0f).Within(FloatTolerance));
            Assert.That(careerManager.Settings.SfxVolume, Is.EqualTo(1.0f).Within(FloatTolerance));
            Assert.That(careerManager.Settings.CameraSensitivity, Is.EqualTo(2.0f).Within(FloatTolerance));
            Assert.That(careerManager.Settings.InverseSteering, Is.True);
            Assert.That(careerManager.Settings.FullScreen, Is.False);
            Assert.That(careerManager.Settings.QualityLevelIndex, Is.EqualTo(0));
            Assert.That(settingsSummaryText.text, Does.Contain("Sensibilidad Cámara: 2.00x"));
            Assert.That(settingsSummaryText.text, Does.Contain("Invertir Dirección: Sí"));
            Assert.That(settingsSummaryText.text, Does.Contain("[Ajustes guardados y aplicados]"));

            // Comprobar persistencia al recargar en otro CareerManager con el mismo directorio temporal
            CareerManager reloadedManager = CreateCareerManager("ReloadedCareerManager");
            Assert.That(reloadedManager.Settings.MasterVolume, Is.EqualTo(1.0f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.MusicVolume, Is.EqualTo(0.0f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.SfxVolume, Is.EqualTo(1.0f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.CameraSensitivity, Is.EqualTo(2.0f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.InverseSteering, Is.True);

            // Aplicar a BusInputReader y CameraFollow (INT-04)
            var inputGo = new GameObject("TestBusInputReader");
            _createdObjects.Add(inputGo);
            var inputReader = inputGo.AddComponent<BusInputReader>();
            inputReader.InvertSteering = false;

            var cameraGo = new GameObject("TestCameraFollow");
            _createdObjects.Add(cameraGo);
            var cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.ApplySensitivityMultiplier(1.0f);

            reloadedManager.ApplySettingsToScene(inputReader, cameraFollow);

            Assert.That(inputReader.InvertSteering, Is.True);
            Assert.That(cameraFollow.SensitivityMultiplier, Is.EqualTo(2.0f).Within(FloatTolerance));
        }

        [Test, Category("Scene")]
        public void MainMenuScene_SettingsGameCard_HasGamepadSensitivitySliderWiredAndPersisted()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");

            GameObject settingsModal = FindGameObjectInScene(mainMenuScene, "Panel_SettingsModal");
            Assert.That(settingsModal, Is.Not.Null, "Falta Panel_SettingsModal en MainMenuScene.");

            GameObject gameCardGo = FindGameObjectInScene(mainMenuScene, "Card_SettingsGame");
            Assert.That(gameCardGo, Is.Not.Null, "Falta Card_SettingsGame en MainMenuScene.");

            RectTransform gameCardRt = gameCardGo.GetComponent<RectTransform>();
            Assert.That(gameCardRt, Is.Not.Null);
            Assert.That(gameCardRt.sizeDelta.y, Is.EqualTo(428f).Within(0.5f), "Card_SettingsGame debe tener altura 428f.");

            LayoutElement gameLayout = gameCardGo.GetComponent<LayoutElement>();
            if (gameLayout != null)
            {
                Assert.That(gameLayout.preferredHeight, Is.EqualTo(428f).Within(0.5f));
            }

            Transform mouseRow = gameCardGo.transform.Find("Slider_CameraSensitivity");
            Assert.That(mouseRow, Is.Not.Null, "Falta Slider_CameraSensitivity en Card_SettingsGame.");
            TMP_Text mouseLabel = mouseRow.Find("Text_Label")?.GetComponent<TMP_Text>();
            Assert.That(mouseLabel, Is.Not.Null);
            Assert.That(mouseLabel.text, Is.EqualTo("Sensibilidad Cámara (Ratón)"));

            Transform gamepadRow = gameCardGo.transform.Find("Slider_GamepadCameraSensitivity");
            Assert.That(gamepadRow, Is.Not.Null, "Falta Slider_GamepadCameraSensitivity en Card_SettingsGame.");
            TMP_Text gamepadLabel = gamepadRow.Find("Text_Label")?.GetComponent<TMP_Text>();
            Assert.That(gamepadLabel, Is.Not.Null);
            Assert.That(gamepadLabel.text, Is.EqualTo("Sensibilidad Cámara (Mando)"));

            Slider gamepadSlider = gamepadRow.GetComponentInChildren<Slider>(true);
            Assert.That(gamepadSlider, Is.Not.Null, "Slider_GamepadCameraSensitivity debe contener Slider.");

            SerializedObject serializedMenu = new SerializedObject(mainMenu);
            SerializedProperty wiredSliderProp = serializedMenu.FindProperty("_gamepadCameraSensitivitySlider");
            SerializedProperty wiredValueTextProp = serializedMenu.FindProperty("_gamepadCameraSensitivityValueText");
            Assert.That(wiredSliderProp, Is.Not.Null);
            Assert.That(wiredValueTextProp, Is.Not.Null);
            Assert.That(wiredSliderProp.objectReferenceValue, Is.EqualTo(gamepadSlider), "MainMenuUIController._gamepadCameraSensitivitySlider debe estar cableado a Slider_GamepadCameraSensitivity.");
            Assert.That(wiredValueTextProp.objectReferenceValue, Is.Not.Null, "MainMenuUIController._gamepadCameraSensitivityValueText debe estar cableado.");

            CareerManager careerManager = CreateCareerManager("SceneGamepadSettingsCareer");
            mainMenu.SetReferences(careerManager);

            gamepadSlider.value = 1.85f;
            mainMenu.SaveSettingsFromUi();

            Assert.That(careerManager.Settings.GamepadCameraSensitivity, Is.EqualTo(1.85f).Within(FloatTolerance));

            CareerManager reloadedManager = CreateCareerManager("ReloadedGamepadSettingsCareer");
            Assert.That(reloadedManager.Settings.GamepadCameraSensitivity, Is.EqualTo(1.85f).Within(FloatTolerance));

            var cameraGo = new GameObject("TestGamepadCameraFollow");
            _createdObjects.Add(cameraGo);
            var cameraFollow = cameraGo.AddComponent<CameraFollow>();
            reloadedManager.ApplySettingsToScene(null, cameraFollow);
            Assert.That(cameraFollow.GamepadSensitivityMultiplier, Is.EqualTo(1.85f).Within(FloatTolerance));
        }

        [Test]
        public void MainMenuUIController_WeeklyCalendarAndCustomize_SeparateHubAndWeekendTiles()
        {
            CareerManager careerManager = CreateCareerManager();

            var menuGo = new GameObject("MainMenuUIController");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            GameObject headerPanel = CreatePanelObject("Panel_Header");
            GameObject profilesPanel = CreatePanelObject("Panel_ProfilesScreen");
            GameObject hubPanel = CreatePanelObject("Panel_GameHub");
            GameObject shopPanel = CreatePanelObject("Panel_UpgradesModal");
            GameObject customizePanel = CreatePanelObject("Panel_CustomizeModal");
            GameObject statsPanel = CreatePanelObject("Panel_StatsModal");
            GameObject calendarPanel = CreatePanelObject("Panel_Calendar");
            GameObject settingsPanel = CreatePanelObject("Panel_SettingsModal");

            TMP_Text detailTitleText = CreateTmpTextObject("CalendarDetailTitle");
            TMP_Text detailChipsText = CreateTmpTextObject("CalendarDetailChips");
            var dayShiftTexts = new TMP_Text[7];
            for (int i = 0; i < dayShiftTexts.Length; i++)
            {
                dayShiftTexts[i] = CreateTmpTextObject($"CalendarDayShift_{i}");
            }

            var serialized = new SerializedObject(mainMenu);
            serialized.FindProperty("_headerPanel").objectReferenceValue = headerPanel;
            serialized.FindProperty("_calendarDetailTitleText").objectReferenceValue = detailTitleText;
            serialized.FindProperty("_calendarDetailChipsText").objectReferenceValue = detailChipsText;
            SerializedProperty shiftArrayProp = serialized.FindProperty("_calendarDayShiftTexts");
            shiftArrayProp.arraySize = dayShiftTexts.Length;
            for (int i = 0; i < dayShiftTexts.Length; i++)
            {
                shiftArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = dayShiftTexts[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            mainMenu.SetReferences(careerManager);
            mainMenu.SetSectionPanels(
                profilesPanel,
                hubPanel,
                shopPanel,
                statsPanel,
                calendarPanel,
                settingsPanel);
            mainMenu.SetCustomizePanel(customizePanel);

            // 1. CreateAndSelectProfile activa Panel_Header + Hub
            CareerState career = mainMenu.CreateAndSelectProfile("Lucía Cáceres");
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(headerPanel.activeSelf, Is.True);
            Assert.That(hubPanel.activeSelf, Is.True);
            Assert.That(profilesPanel.activeSelf, Is.False);

            // 2. SelectCalendarDay(5) (Sábado) refleja estado sin servicio/descanso
            mainMenu.SelectCalendarDay(5);
            Assert.That(mainMenu.SelectedCalendarDayIndex, Is.EqualTo(5));
            Assert.That(dayShiftTexts[5].text, Is.EqualTo("DESC"));
            Assert.That(detailTitleText.text, Does.Contain("Sábado"));
            Assert.That(detailTitleText.text, Does.Contain("Sin servicio"));
            Assert.That(detailChipsText.text, Does.Contain("Descanso semanal"));

            // 3. ShowSection(MainMenuSection.Customize) abre el modal separado de Shop
            mainMenu.ShowSection(MainMenuSection.Customize);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Customize));
            Assert.That(customizePanel.activeSelf, Is.True);
            Assert.That(shopPanel.activeSelf, Is.False);
            Assert.That(hubPanel.activeSelf, Is.False);
            Assert.That(headerPanel.activeSelf, Is.True);

            // 4. ExitToProfiles() limpia ActiveCareer conservando el guardado en disco y oculta Panel_Header
            mainMenu.ExitToProfiles();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(careerManager.HasActiveCareer, Is.False);
            Assert.That(careerManager.ActiveCareer, Is.Null);
            Assert.That(careerManager.Repository.ProfileExists(career.ProfileId), Is.True);
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(1));
            Assert.That(headerPanel.activeSelf, Is.False);
            Assert.That(profilesPanel.activeSelf, Is.True);
            Assert.That(customizePanel.activeSelf, Is.False);
        }

        [Test]
        public void MainMenuUIController_AnnualCalendar_ShowsSchedulesOnlyInCurrentMonthWhileExposingYearEvents()
        {
            const int AnnualGridCellCount = 35;

            CareerManager careerManager = CreateCareerManager();

            var menuGo = new GameObject("MainMenuUIController");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            GameObject headerPanel = CreatePanelObject("Panel_Header");
            GameObject profilesPanel = CreatePanelObject("Panel_ProfilesScreen");
            GameObject hubPanel = CreatePanelObject("Panel_GameHub");
            GameObject shopPanel = CreatePanelObject("Panel_UpgradesModal");
            GameObject statsPanel = CreatePanelObject("Panel_StatsModal");
            GameObject calendarPanel = CreatePanelObject("Panel_AnnualCalendarModal");
            GameObject settingsPanel = CreatePanelObject("Panel_SettingsModal");

            TMP_Text nextShiftSummaryText = CreateTmpTextObject("NextShiftSummaryText");
            TMP_Text equippedBusSummaryText = CreateTmpTextObject("EquippedBusSummaryText");
            TMP_Text annualTitleText = CreateTmpTextObject("AnnualCalendarTitleText");
            TMP_Text annualSubtitleText = CreateTmpTextObject("AnnualCalendarMonthSubtitleText");
            TMP_Text annualDetailDateTitleText = CreateTmpTextObject("AnnualDetailDateTitleText");
            TMP_Text annualDetailScheduleText = CreateTmpTextObject("AnnualDetailScheduleText");
            TMP_Text annualDetailEventText = CreateTmpTextObject("AnnualDetailEventText");

            var annualDayNumberTexts = new TMP_Text[AnnualGridCellCount];
            var annualDayHoursTexts = new TMP_Text[AnnualGridCellCount];
            var annualDayEventTexts = new TMP_Text[AnnualGridCellCount];
            for (int i = 0; i < AnnualGridCellCount; i++)
            {
                annualDayNumberTexts[i] = CreateTmpTextObject($"AnnualDayNumber_{i}");
                annualDayHoursTexts[i] = CreateTmpTextObject($"AnnualDayHours_{i}");
                annualDayEventTexts[i] = CreateTmpTextObject($"AnnualDayEvent_{i}");
            }

            var serialized = new SerializedObject(mainMenu);
            serialized.FindProperty("_headerPanel").objectReferenceValue = headerPanel;
            serialized.FindProperty("_nextShiftSummaryText").objectReferenceValue = nextShiftSummaryText;
            serialized.FindProperty("_equippedBusSummaryText").objectReferenceValue = equippedBusSummaryText;
            serialized.FindProperty("_annualCalendarTitleText").objectReferenceValue = annualTitleText;
            serialized.FindProperty("_annualCalendarMonthSubtitleText").objectReferenceValue = annualSubtitleText;
            serialized.FindProperty("_annualDetailDateTitleText").objectReferenceValue = annualDetailDateTitleText;
            serialized.FindProperty("_annualDetailScheduleText").objectReferenceValue = annualDetailScheduleText;
            serialized.FindProperty("_annualDetailEventText").objectReferenceValue = annualDetailEventText;

            SerializedProperty numberArrayProp = serialized.FindProperty("_annualDayNumberTexts");
            numberArrayProp.arraySize = AnnualGridCellCount;
            SerializedProperty hoursArrayProp = serialized.FindProperty("_annualDayHoursTexts");
            hoursArrayProp.arraySize = AnnualGridCellCount;
            SerializedProperty eventArrayProp = serialized.FindProperty("_annualDayEventTexts");
            eventArrayProp.arraySize = AnnualGridCellCount;

            for (int i = 0; i < AnnualGridCellCount; i++)
            {
                numberArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = annualDayNumberTexts[i];
                hoursArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = annualDayHoursTexts[i];
                eventArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = annualDayEventTexts[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            mainMenu.SetReferences(careerManager);
            mainMenu.SetSectionPanels(
                profilesPanel,
                hubPanel,
                shopPanel,
                statsPanel,
                calendarPanel,
                settingsPanel);

            // 1. Perfil con carrera activa en Mes 1 (Enero)
            CareerState career = mainMenu.CreateAndSelectProfile("Clara Montaña");
            Assert.That(career, Is.Not.Null);
            Assert.That(AnnualCalendarSchedule.GetCurrentMonthIndex(career.Calendar), Is.EqualTo(1));

            AnnualMonthView januaryView = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, 1);
            Assert.That(januaryView.IsCurrentMonth, Is.True);
            AnnualDayCell firstWorkday = januaryView.Cells[0];
            Assert.That(firstWorkday.IsWorkday, Is.True);
            Assert.That(firstWorkday.AssignedSchedule.HasValue, Is.True);
            ShiftSchedule expectedDay0Schedule = ShiftSchedule.SelectVariableScheduleForDay(
                firstWorkday.DaySeed,
                ShiftTuning.Default);
            Assert.That(firstWorkday.AssignedSchedule.Value, Is.EqualTo(expectedDay0Schedule));

            Assert.That(nextShiftSummaryText.text, Does.Contain(expectedDay0Schedule.FormatRange24h()));
            Assert.That(equippedBusSummaryText.text, Is.Not.Empty);

            // 2. Abrir calendario anual -> sección Calendar, mes 1 y horarios variables deterministas en Enero
            mainMenu.OpenAnnualCalendar();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
            Assert.That(calendarPanel.activeSelf, Is.True);
            Assert.That(hubPanel.activeSelf, Is.False);
            Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(1));
            Assert.That(annualTitleText.text, Does.Contain("CALENDARIO ANUAL"));
            Assert.That(annualSubtitleText.text, Does.Contain("Enero"));
            Assert.That(annualSubtitleText.text, Does.Contain("Mes en curso"));
            Assert.That(annualDetailScheduleText.text, Does.Contain(expectedDay0Schedule.FormatRange24h()));

            for (int i = 0; i < januaryView.Cells.Count; i++)
            {
                AnnualDayCell cell = januaryView.Cells[i];
                if (cell.IsWorkday)
                {
                    ShiftSchedule expectedCellSchedule = ShiftSchedule.SelectVariableScheduleForDay(
                        cell.DaySeed,
                        ShiftTuning.Default);
                    Assert.That(cell.IsScheduleVisible, Is.True);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.True);
                    Assert.That(cell.AssignedSchedule.Value, Is.EqualTo(expectedCellSchedule));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo(expectedCellSchedule.FormatRange24h()));
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo(expectedCellSchedule.FormatCompactRange24h()));
                    Assert.That(annualDayHoursTexts[i].text, Is.EqualTo(expectedCellSchedule.FormatCompactRange24h()));
                }
                else
                {
                    Assert.That(cell.IsScheduleVisible, Is.False);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.False);
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo("DESC"));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo("Sin servicio"));
                    Assert.That(annualDayHoursTexts[i].text, Is.EqualTo("DESC"));
                }
            }

            // 3. Cambiar a Junio (Mes 6) y seleccionar día laboral 0 -> horario restringido pero evento expuesto (INT-08)
            mainMenu.SelectAnnualMonth(6);
            mainMenu.SelectAnnualDay(0);

            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
            Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(6));
            Assert.That(mainMenu.SelectedAnnualDayCellIndex, Is.EqualTo(0));
            Assert.That(annualSubtitleText.text, Does.Contain("Junio"));
            Assert.That(annualSubtitleText.text, Does.Contain("Horarios ocultos"));

            AnnualMonthView juneView = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, 6);
            Assert.That(juneView.IsCurrentMonth, Is.False);
            AnnualDayCell juneFirstWorkday = juneView.Cells[0];
            Assert.That(juneFirstWorkday.IsWorkday, Is.True);
            Assert.That(juneFirstWorkday.IsScheduleVisible, Is.False);
            Assert.That(juneFirstWorkday.AssignedSchedule.HasValue, Is.False);
            Assert.That(juneFirstWorkday.CompactHoursLabel, Is.EqualTo("Oculto"));
            Assert.That(juneFirstWorkday.AssignedHoursLabel, Is.EqualTo("Solo mes en curso"));

            Assert.That(annualDayHoursTexts[0].text, Is.EqualTo("Oculto"));
            Assert.That(annualDayHoursTexts[0].text, Does.Not.Contain(expectedDay0Schedule.FormatCompactRange24h()));
            Assert.That(annualDetailScheduleText.text, Does.Contain("mes actual"));
            Assert.That(annualDetailScheduleText.text, Does.Not.Contain(expectedDay0Schedule.FormatRange24h()));

            Assert.That(annualDayEventTexts[0].text, Is.EqualTo(juneFirstWorkday.DailyEvent.Title));
            Assert.That(annualDayEventTexts[0].text, Is.Not.Empty);
            Assert.That(annualDetailEventText.text, Does.Contain(juneFirstWorkday.DailyEvent.Description));
        }

        [Test, Category("Scene")]
        public void MainMenuScene_ExistsWithGarageBusShowcaseCanvasAndBuildSettings()
        {
            Assert.That(File.Exists(MainMenuScenePath), Is.True, $"Debe existir la escena '{MainMenuScenePath}'.");
            Assert.That(File.Exists(CaceresScenePath), Is.True, $"Debe existir la escena '{CaceresScenePath}'.");
            Assert.That(File.Exists(ThemeAssetPath), Is.True, $"Debe existir el tema '{ThemeAssetPath}'.");
            Assert.That(File.Exists(BusIconPath), Is.True, $"Debe existir el icono Phosphor '{BusIconPath}'.");
            Assert.That(File.Exists(CardRoundedSkinPath), Is.True, $"Debe existir el skin 9-Slice '{CardRoundedSkinPath}'.");
            Assert.That(File.Exists(LockIconPath), Is.True, $"Debe existir el icono Phosphor '{LockIconPath}'.");
            Assert.That(File.Exists(ClockIconPath), Is.True, $"Debe existir el icono Phosphor '{ClockIconPath}'.");
            Assert.That(File.Exists(PlusIconPath), Is.True, $"Debe existir el icono Phosphor '{PlusIconPath}'.");
            Assert.That(File.Exists(EventIconFreeTransitPath), Is.True, $"Debe existir el icono de evento '{EventIconFreeTransitPath}'.");
            Assert.That(File.Exists(EventIconCampusExamsPath), Is.True, $"Debe existir el icono de evento '{EventIconCampusExamsPath}'.");
            Assert.That(File.Exists(EventIconRoadWorksPath), Is.True, $"Debe existir el icono de evento '{EventIconRoadWorksPath}'.");
            Assert.That(File.Exists(EventIconFestivalPath), Is.True, $"Debe existir el icono de evento '{EventIconFestivalPath}'.");
            Assert.That(File.Exists(EventIconRainyDayPath), Is.True, $"Debe existir el icono de evento '{EventIconRainyDayPath}'.");
            Assert.That(File.Exists(BodyFontSdfPath), Is.True, $"Debe existir la fuente SDF '{BodyFontSdfPath}'.");

            Assert.That(
                AssetDatabase.LoadAssetAtPath<Sprite>(PlusIconPath),
                Is.Not.Null,
                $"'{PlusIconPath}' debe estar importado como Sprite.");

            CampusUiThemeAsset themeAsset = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            Assert.That(themeAsset, Is.Not.Null, $"No se pudo cargar CampusUiThemeAsset desde '{ThemeAssetPath}'.");
            Assert.That(themeAsset.HeadingBoldFont, Is.Not.Null, "CampusUiThemeAsset debe tener HeadingBoldFont SDF.");
            Assert.That(themeAsset.BodyRegularFont, Is.Not.Null, "CampusUiThemeAsset debe tener BodyRegularFont SDF.");
            Assert.That(themeAsset.CardSkin, Is.Not.Null, "CampusUiThemeAsset debe tener CardSkin 9-Slice.");

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            bool hasMainMenuEnabled = false;
            bool hasCaceresEnabled = false;
            for (int i = 0; i < buildScenes.Length; i++)
            {
                if (string.Equals(buildScenes[i].path, MainMenuScenePath, StringComparison.Ordinal) &&
                    buildScenes[i].enabled)
                {
                    hasMainMenuEnabled = true;
                }

                if (string.Equals(buildScenes[i].path, CaceresScenePath, StringComparison.Ordinal) &&
                    buildScenes[i].enabled)
                {
                    hasCaceresEnabled = true;
                }
            }

            Assert.That(
                hasMainMenuEnabled,
                Is.True,
                $"'{MainMenuScenePath}' debe estar registrada y habilitada en EditorBuildSettings.scenes.");
            Assert.That(
                hasCaceresEnabled,
                Is.True,
                $"'{CaceresScenePath}' debe estar registrada y habilitada en EditorBuildSettings.scenes.");

            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);

            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");
            Assert.That(mainMenu.Theme, Is.Not.Null, "MainMenuUIController debe resolver CampusUiThemeAsset.");
            Assert.That(
                FindInScene<CareerManager>(mainMenuScene),
                Is.Not.Null,
                "Falta CareerManager en MainMenuScene.");
            Assert.That(
                FindInScene<GarageShopUI>(mainMenuScene),
                Is.Not.Null,
                "Falta GarageShopUI en MainMenuScene.");
            Assert.That(
                FindInScene<GarageBusShowcaseController>(mainMenuScene),
                Is.Not.Null,
                "Falta GarageBusShowcaseController en MainMenuScene.");
            Assert.That(
                FindInScene<BusCosmeticsVisualizer>(mainMenuScene),
                Is.Not.Null,
                "Falta BusCosmeticsVisualizer en MainMenuScene.");
            Canvas canvas = FindInScene<Canvas>(mainMenuScene);
            Assert.That(canvas, Is.Not.Null, "Falta Canvas en MainMenuScene.");
            Assert.That(
                canvas.GetComponentsInChildren<TMP_Text>(true).Length,
                Is.GreaterThan(0),
                "El Canvas de MainMenuScene debe usar textos TMP_Text.");
            Assert.That(
                canvas.GetComponentsInChildren<TMP_InputField>(true).Length,
                Is.GreaterThan(0),
                "El Canvas de MainMenuScene debe usar TMP_InputField para la creación de perfiles.");
            Assert.That(
                canvas.GetComponentsInChildren<Text>(true),
                Is.Empty,
                "El Canvas de MainMenuScene no debe contener textos legacy UnityEngine.UI.Text.");
            Assert.That(
                canvas.GetComponentsInChildren<InputField>(true),
                Is.Empty,
                "El Canvas de MainMenuScene no debe contener InputField legacy.");
            Assert.That(
                FindInScene<EventSystem>(mainMenuScene),
                Is.Not.Null,
                "Falta EventSystem en MainMenuScene.");
            GameObject startScreenPanel = FindGameObjectInScene(mainMenuScene, "Panel_StartScreen");
            Assert.That(startScreenPanel, Is.Not.Null, "Falta Panel_StartScreen en MainMenuScene.");
            Assert.That(
                mainMenu.StartPanel,
                Is.EqualTo(startScreenPanel),
                "MainMenuUIController.StartPanel debe apuntar a Panel_StartScreen.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Panel_ProfilesScreen"),
                Is.Not.Null,
                "Falta Panel_ProfilesScreen en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Panel_GameHub"),
                Is.Not.Null,
                "Falta Panel_GameHub en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Card_ActionCustomize"),
                Is.Not.Null,
                "Falta Card_ActionCustomize en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Card_ActionUpgrades"),
                Is.Not.Null,
                "Falta Card_ActionUpgrades en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Card_WeeklyCalendar"),
                Is.Not.Null,
                "Falta Card_WeeklyCalendar en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Card_NextShiftBrief"),
                Is.Not.Null,
                "Falta Card_NextShiftBrief en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Panel_AnnualCalendarModal"),
                Is.Not.Null,
                "Falta Panel_AnnualCalendarModal en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Panel_CustomizeModal"),
                Is.Not.Null,
                "Falta Panel_CustomizeModal en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Panel_UpgradesModal"),
                Is.Not.Null,
                "Falta Panel_UpgradesModal en MainMenuScene.");
            Assert.That(
                FindButtonByTextInCanvas(canvas, "Ver año completo"),
                Is.Not.Null,
                "Debe existir el botón 'Ver año completo' en MainMenuScene.");

            bool hasDragZone = false;
            MonoBehaviour[] canvasBehaviours = canvas.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < canvasBehaviours.Length; i++)
            {
                if (canvasBehaviours[i] != null &&
                    string.Equals(canvasBehaviours[i].GetType().Name, "BusShowcaseDragZone", StringComparison.Ordinal))
                {
                    hasDragZone = true;
                    break;
                }
            }

            Assert.That(
                hasDragZone,
                Is.True,
                "MainMenuScene debe incluir BusShowcaseDragZone sobre la zona interactiva del autobús.");

            Scene caceresScene = OpenSceneAdditiveForInspection(CaceresScenePath);
            GameObject campusBus = FindGameObjectInScene(caceresScene, "CampusBus");
            Assert.That(campusBus, Is.Not.Null, "La escena CaceresCampusIntegrated debe contener 'CampusBus'.");
            Assert.That(
                campusBus.GetComponent<BusCosmeticsVisualizer>(),
                Is.Not.Null,
                "'CampusBus' en CaceresCampusIntegrated debe disponer de BusCosmeticsVisualizer.");
        }

        [Test]
        public void MainMenuUIController_StartFlow_StartToProfilesToHub_AndManualShowcaseRotation()
        {
            CareerManager careerManager = CreateCareerManager();
            MainMenuUIController mainMenu = CreateStartFlowMenuController(
                careerManager,
                out GameObject startPanel,
                out GameObject headerPanel,
                out GameObject profilesPanel,
                out GameObject hubPanel,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _);

            Assert.That(mainMenu.StartPanel, Is.SameAs(startPanel));
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Start));
            Assert.That(startPanel.activeSelf, Is.True);
            Assert.That(profilesPanel.activeSelf, Is.False);
            Assert.That(hubPanel.activeSelf, Is.False);
            Assert.That(headerPanel.activeSelf, Is.False);

            // 1. Inicio -> Partidas
            mainMenu.OpenProfilesFromStart();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(startPanel.activeSelf, Is.False);
            Assert.That(profilesPanel.activeSelf, Is.True);
            Assert.That(hubPanel.activeSelf, Is.False);
            Assert.That(headerPanel.activeSelf, Is.False);

            // 2. Partidas -> Garaje (creación y selección)
            CareerState created = mainMenu.CreateAndSelectProfile("Marta Cáceres");
            Assert.That(created, Is.Not.Null);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(startPanel.activeSelf, Is.False);
            Assert.That(profilesPanel.activeSelf, Is.False);
            Assert.That(hubPanel.activeSelf, Is.True);
            Assert.That(headerPanel.activeSelf, Is.True);

            mainMenu.ExitToProfiles();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(profilesPanel.activeSelf, Is.True);
            Assert.That(headerPanel.activeSelf, Is.False);

            Assert.That(mainMenu.SelectProfile(created.ProfileId), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(hubPanel.activeSelf, Is.True);
            Assert.That(headerPanel.activeSelf, Is.True);

            // 3. Rotación manual del showcase 3D en el garaje
            var busGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _createdObjects.Add(busGo);
            var visualizer = busGo.AddComponent<BusCosmeticsVisualizer>();
            visualizer.ConfigureVisuals(new Renderer[] { busGo.GetComponent<MeshRenderer>() });

            var showcaseGo = new GameObject("ShowcaseController");
            _createdObjects.Add(showcaseGo);
            var showcase = showcaseGo.AddComponent<GarageBusShowcaseController>();
            showcase.Configure(visualizer, busGo.transform, 18f);

            float initialYaw = busGo.transform.eulerAngles.y;
            showcase.RotateManual(45f);
            float deltaYaw = Mathf.DeltaAngle(initialYaw, busGo.transform.eulerAngles.y);
            Assert.That(deltaYaw, Is.EqualTo(45f).Within(0.01f));
        }

        [Test]
        public void MainMenuUIController_HandleBackAction_NavigatesBackFromAllSecondaryScreensAndModals()
        {
            CareerManager careerManager = CreateCareerManager();
            MainMenuUIController mainMenu = CreateStartFlowMenuController(
                careerManager,
                out GameObject startPanel,
                out GameObject headerPanel,
                out GameObject profilesPanel,
                out GameObject hubPanel,
                out GameObject shopPanel,
                out GameObject customizePanel,
                out GameObject statsPanel,
                out GameObject calendarPanel,
                out GameObject settingsPanel,
                out GameObject deleteConfirmModal);

            // Desde Start, HandleBackAction no navega más atrás y devuelve false
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Start));
            Assert.That(mainMenu.HandleBackAction(), Is.False);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Start));

            // Start -> Profiles -> Settings -> Profiles -> Start
            mainMenu.OpenProfilesFromStart();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));

            mainMenu.ShowSection(MainMenuSection.Settings);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Settings));
            Assert.That(settingsPanel.activeSelf, Is.True);
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(profilesPanel.activeSelf, Is.True);

            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Start));
            Assert.That(startPanel.activeSelf, Is.True);

            // Profiles -> Hub y regreso desde Shop / Customize / Stats / Calendar / Settings
            mainMenu.OpenProfilesFromStart();
            CareerState career = mainMenu.CreateAndSelectProfile("Carlos Vía");
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            mainMenu.ShowSection(MainMenuSection.Shop);
            Assert.That(shopPanel.activeSelf, Is.True);
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
            Assert.That(hubPanel.activeSelf, Is.True);

            mainMenu.ShowSection(MainMenuSection.Customize);
            Assert.That(customizePanel.activeSelf, Is.True);
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            mainMenu.ShowSection(MainMenuSection.Stats);
            Assert.That(statsPanel.activeSelf, Is.True);
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            mainMenu.OpenAnnualCalendar();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
            Assert.That(calendarPanel.activeSelf, Is.True);
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            mainMenu.ShowSection(MainMenuSection.Settings);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Settings));
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            // Hub -> Profiles mediante HandleBackAction
            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(careerManager.HasActiveCareer, Is.False);
            Assert.That(headerPanel.activeSelf, Is.False);
            Assert.That(careerManager.Repository.ProfileExists(career.ProfileId), Is.True);

            // Con modal de confirmación abierto, HandleBackAction solo cierra el modal sin salir ni borrar
            mainMenu.RequestDeleteProfile(career.ProfileId);
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.True);
            Assert.That(deleteConfirmModal.activeSelf, Is.True);

            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.False);
            Assert.That(deleteConfirmModal.activeSelf, Is.False);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));
            Assert.That(careerManager.Repository.ProfileExists(career.ProfileId), Is.True);
        }

        [Test]
        public void MainMenuUIController_DeleteProfileConfirmation_CancelPreservesAndConfirmDeletes()
        {
            CareerManager careerManager = CreateCareerManager();
            MainMenuUIController mainMenu = CreateStartFlowMenuController(
                careerManager,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject deleteConfirmModal);

            mainMenu.OpenProfilesFromStart();
            CareerState career = mainMenu.CreateAndSelectProfile("Pedro Cáceres");
            mainMenu.ExitToProfiles();

            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(1));
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.False);

            // 1. Solicitar borrado abre confirmación sin eliminar todavía el archivo
            mainMenu.RequestDeleteProfile(career.ProfileId);
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.True);
            Assert.That(deleteConfirmModal.activeSelf, Is.True);
            Assert.That(careerManager.Repository.ProfileExists(career.ProfileId), Is.True);
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(1));

            // 2. Cancelar cierra confirmación manteniendo el perfil intacto
            mainMenu.CancelDeleteProfile();
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.False);
            Assert.That(deleteConfirmModal.activeSelf, Is.False);
            Assert.That(careerManager.Repository.ProfileExists(career.ProfileId), Is.True);
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(1));

            // 3. Solicitar y confirmar borrado elimina el perfil de disco
            mainMenu.RequestDeleteProfile(career.ProfileId);
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.True);

            mainMenu.ConfirmDeleteProfile();
            Assert.That(mainMenu.IsDeleteConfirmationOpen, Is.False);
            Assert.That(deleteConfirmModal.activeSelf, Is.False);
            Assert.That(careerManager.Repository.ProfileExists(career.ProfileId), Is.False);
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(0));
            Assert.That(careerManager.HasActiveCareer, Is.False);
        }

        [Test, Category("Scene")]
        public void MainMenuScene_HasNoDriverAvatarElements_AndKeepsActiveBusShowcase()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);

            GameObject[] roots = mainMenuScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    string goName = transforms[j].name;
                    Assert.That(
                        goName.IndexOf("Avatar", StringComparison.OrdinalIgnoreCase),
                        Is.LessThan(0),
                        $"MainMenuScene no debe contener elementos de avatar ('{goName}').");
                    Assert.That(
                        goName.IndexOf("DriverModel", StringComparison.OrdinalIgnoreCase),
                        Is.LessThan(0),
                        $"MainMenuScene no debe contener modelos de conductor ('{goName}').");
                    Assert.That(
                        goName.IndexOf("DriverCharacter", StringComparison.OrdinalIgnoreCase),
                        Is.LessThan(0),
                        $"MainMenuScene no debe contener personajes de conductor ('{goName}').");
                }

                Animator[] animators = roots[i].GetComponentsInChildren<Animator>(true);
                for (int j = 0; j < animators.Length; j++)
                {
                    bool inCanvas = animators[j].GetComponentInParent<Canvas>(true) != null;
                    Assert.That(
                        inCanvas && !animators[j].isHuman,
                        Is.True,
                        $"No debe haber personajes ni avatares animados en el garaje 3D ('{animators[j].name}').");
                }
            }

            GarageBusShowcaseController showcase = FindInScene<GarageBusShowcaseController>(mainMenuScene);
            Assert.That(showcase, Is.Not.Null, "Falta GarageBusShowcaseController en MainMenuScene.");
            Assert.That(showcase.enabled, Is.True, "GarageBusShowcaseController debe estar habilitado.");
            Assert.That(showcase.gameObject.activeInHierarchy, Is.True, "El GameObject de GarageBusShowcaseController debe estar activo.");
            Assert.That(showcase.ShowcaseRoot, Is.Not.Null, "ShowcaseRoot debe estar enlazado.");
            Assert.That(showcase.ShowcaseRoot.gameObject.activeInHierarchy, Is.True, "El autobús 3D del garaje debe estar activo.");
            Assert.That(showcase.CosmeticsVisualizer, Is.Not.Null, "BusCosmeticsVisualizer debe estar enlazado en el garaje.");
        }

        [Test, Category("Scene")]
        public void MainMenuScene_CoopModeSelector_LayoutWiringAndLinkedHoverPartnersMatchSpec()
        {
            const string CoopIconPath = "Assets/UI/Icons/hud-coop-switch.png";
            Assert.That(File.Exists(CoopIconPath), Is.True, $"Debe existir el icono '{CoopIconPath}'.");

            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);

            // 1. El subtitulo heredado se ha eliminado (ni GameObject ni texto)
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Text_PlayShiftSubtitle"),
                Is.Null,
                "MainMenuScene no debe contener Text_PlayShiftSubtitle.");

            GameObject[] roots = mainMenuScene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                TMP_Text[] texts = roots[rootIndex].GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    Assert.That(
                        texts[i].text,
                        Does.Not.Contain("Cáceres · Línea Campus"),
                        $"Ningun texto de MainMenuScene debe mostrar el subtitulo eliminado ('{texts[i].name}').");
                }
            }

            // 2. Btn_PlayShift conserva su geometria
            GameObject playShiftGo = FindGameObjectInScene(mainMenuScene, "Btn_PlayShift");
            Assert.That(playShiftGo, Is.Not.Null, "Falta Btn_PlayShift en MainMenuScene.");
            RectTransform playShiftRect = playShiftGo.GetComponent<RectTransform>();
            Assert.That(playShiftRect, Is.Not.Null, "Btn_PlayShift debe tener RectTransform.");
            Assert.That(playShiftRect.sizeDelta.x, Is.EqualTo(460f).Within(0.5f), "Btn_PlayShift.sizeDelta.x debe ser 460.");
            Assert.That(playShiftRect.sizeDelta.y, Is.EqualTo(162f).Within(0.5f), "Btn_PlayShift.sizeDelta.y debe ser 162.");
            Assert.That(playShiftRect.anchoredPosition.x, Is.EqualTo(1400f).Within(0.5f), "Btn_PlayShift.anchoredPosition.x debe ser 1400.");
            Assert.That(playShiftRect.anchoredPosition.y, Is.EqualTo(-500f).Within(0.5f), "Btn_PlayShift.anchoredPosition.y debe ser -500.");

            // 3. Btn_ToggleCoopMode: geometria, componentes e icono Phosphor
            GameObject toggleGo = FindGameObjectInScene(mainMenuScene, "Btn_ToggleCoopMode");
            Assert.That(toggleGo, Is.Not.Null, "Falta Btn_ToggleCoopMode en MainMenuScene.");
            RectTransform toggleRect = toggleGo.GetComponent<RectTransform>();
            Assert.That(toggleRect, Is.Not.Null, "Btn_ToggleCoopMode debe tener RectTransform.");
            Assert.That(toggleRect.sizeDelta.x, Is.EqualTo(460f).Within(0.5f), "Btn_ToggleCoopMode.sizeDelta.x debe ser 460.");
            Assert.That(toggleRect.sizeDelta.y, Is.EqualTo(56f).Within(0.5f), "Btn_ToggleCoopMode.sizeDelta.y debe ser 56.");
            Assert.That(toggleRect.anchoredPosition.x, Is.EqualTo(1400f).Within(0.5f), "Btn_ToggleCoopMode.anchoredPosition.x debe ser 1400.");
            Assert.That(toggleRect.anchoredPosition.y, Is.EqualTo(-674f).Within(0.5f), "Btn_ToggleCoopMode.anchoredPosition.y debe ser -674.");

            Assert.That(toggleGo.GetComponent<Button>(), Is.Not.Null, "Btn_ToggleCoopMode debe tener Button.");
            Assert.That(toggleGo.GetComponent<Image>(), Is.Not.Null, "Btn_ToggleCoopMode debe tener Image.");
            Outline[] toggleOutlines = toggleGo.GetComponents<Outline>();
            Assert.That(toggleOutlines.Length, Is.EqualTo(1), "Btn_ToggleCoopMode debe tener exactamente un Outline.");

            GameObject coopIconGo = FindGameObjectInScene(mainMenuScene, "Icon_ToggleCoopMode");
            Assert.That(coopIconGo, Is.Not.Null, "Falta Icon_ToggleCoopMode en MainMenuScene.");
            Assert.That(coopIconGo.transform.IsChildOf(toggleGo.transform), Is.True, "Icon_ToggleCoopMode debe ser hijo de Btn_ToggleCoopMode.");
            Image coopIconImage = coopIconGo.GetComponent<Image>();
            Assert.That(coopIconImage, Is.Not.Null, "Icon_ToggleCoopMode debe tener Image.");
            Assert.That(coopIconImage.sprite, Is.Not.Null, "Icon_ToggleCoopMode debe tener un Sprite asignado.");
            string coopIconAssetPath = AssetDatabase.GetAssetPath(coopIconImage.sprite);
            Assert.That(coopIconAssetPath, Does.EndWith("hud-coop-switch.png"), $"El sprite de Icon_ToggleCoopMode debe ser hud-coop-switch.png (encontrado '{coopIconAssetPath}').");

            // 4. Btn_OpenAnnualCalendar no se ha desplazado
            AssertAnchoredPosition(mainMenuScene, "Btn_OpenAnnualCalendar", new Vector2(1400f, -760f));

            // 5. Los dos UiButtonHoverAnimator tienen _linkedHoverPartner serializado de forma reciproca
            UiButtonHoverAnimator playShiftAnimator = playShiftGo.GetComponent<UiButtonHoverAnimator>();
            UiButtonHoverAnimator toggleAnimator = toggleGo.GetComponent<UiButtonHoverAnimator>();
            Assert.That(playShiftAnimator, Is.Not.Null, "Btn_PlayShift debe tener UiButtonHoverAnimator.");
            Assert.That(toggleAnimator, Is.Not.Null, "Btn_ToggleCoopMode debe tener UiButtonHoverAnimator.");

            var playSerialized = new SerializedObject(playShiftAnimator);
            SerializedProperty playPartnerProp = playSerialized.FindProperty("_linkedHoverPartner");
            Assert.That(playPartnerProp, Is.Not.Null, "UiButtonHoverAnimator debe exponer _linkedHoverPartner.");
            Assert.That(playPartnerProp.objectReferenceValue, Is.SameAs(toggleAnimator), "Btn_PlayShift._linkedHoverPartner debe apuntar a Btn_ToggleCoopMode.");

            var toggleSerialized = new SerializedObject(toggleAnimator);
            SerializedProperty togglePartnerProp = toggleSerialized.FindProperty("_linkedHoverPartner");
            Assert.That(togglePartnerProp, Is.Not.Null, "UiButtonHoverAnimator debe exponer _linkedHoverPartner.");
            Assert.That(togglePartnerProp.objectReferenceValue, Is.SameAs(playShiftAnimator), "Btn_ToggleCoopMode._linkedHoverPartner debe apuntar a Btn_PlayShift.");

            // 6. MainMenuUIController mantiene las referencias serializadas del selector cooperativo
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");
            var menuSerialized = new SerializedObject(mainMenu);
            string[] requiredSerializedRefs =
            {
                "_playShiftTitleText",
                "_toggleCoopModeButton",
                "_toggleCoopModeBackground",
                "_toggleCoopModeOutline",
                "_toggleCoopModeIcon"
            };

            for (int i = 0; i < requiredSerializedRefs.Length; i++)
            {
                SerializedProperty property = menuSerialized.FindProperty(requiredSerializedRefs[i]);
                Assert.That(property, Is.Not.Null, $"MainMenuUIController debe exponer '{requiredSerializedRefs[i]}'.");
                Assert.That(property.objectReferenceValue, Is.Not.Null, $"MainMenuUIController.{requiredSerializedRefs[i]} debe estar serializado.");
            }
        }

        [Test, Category("Scene")]
        public void MainMenuScene_GarageActionCardsAndNavigation_AreWiredToCustomizeUpgradesAndAnnualCalendar()
        {
            Assert.That(File.Exists(PlusIconPath), Is.True, $"Debe existir '{PlusIconPath}'.");
            Sprite plusSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlusIconPath);
            Assert.That(plusSprite, Is.Not.Null, $"'{PlusIconPath}' debe estar importado como Sprite.");

            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Canvas canvas = FindInScene<Canvas>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null);
            Assert.That(canvas, Is.Not.Null);

            GameObject startScreenPanel = FindGameObjectInScene(mainMenuScene, "Panel_StartScreen");
            GameObject profilesScreenPanel = FindGameObjectInScene(mainMenuScene, "Panel_ProfilesScreen");
            GameObject gameHubPanel = FindGameObjectInScene(mainMenuScene, "Panel_GameHub");
            GameObject annualCalendarPanel = FindGameObjectInScene(mainMenuScene, "Panel_AnnualCalendarModal");
            GameObject customizeModalPanel = FindGameObjectInScene(mainMenuScene, "Panel_CustomizeModal");
            GameObject upgradesModalPanel = FindGameObjectInScene(mainMenuScene, "Panel_UpgradesModal");
            GameObject nextShiftBrief = FindGameObjectInScene(mainMenuScene, "Card_NextShiftBrief");
            GameObject weeklyCalendar = FindGameObjectInScene(mainMenuScene, "Card_WeeklyCalendar");
            GameObject actionCustomizeCard = FindGameObjectInScene(mainMenuScene, "Card_ActionCustomize");
            GameObject actionUpgradesCard = FindGameObjectInScene(mainMenuScene, "Card_ActionUpgrades");

            Assert.That(startScreenPanel, Is.Not.Null, "Falta Panel_StartScreen.");
            Assert.That(profilesScreenPanel, Is.Not.Null, "Falta Panel_ProfilesScreen.");
            Assert.That(gameHubPanel, Is.Not.Null, "Falta Panel_GameHub.");
            Assert.That(annualCalendarPanel, Is.Not.Null, "Falta Panel_AnnualCalendarModal.");
            Assert.That(customizeModalPanel, Is.Not.Null, "Falta Panel_CustomizeModal.");
            Assert.That(upgradesModalPanel, Is.Not.Null, "Falta Panel_UpgradesModal.");
            Assert.That(nextShiftBrief, Is.Not.Null, "Falta Card_NextShiftBrief.");
            Assert.That(weeklyCalendar, Is.Not.Null, "Falta Card_WeeklyCalendar.");
            Assert.That(actionCustomizeCard, Is.Not.Null, "Falta Card_ActionCustomize.");
            Assert.That(actionUpgradesCard, Is.Not.Null, "Falta Card_ActionUpgrades.");

            Button customizeButton = actionCustomizeCard.GetComponent<Button>() ?? actionCustomizeCard.GetComponentInChildren<Button>(true);
            Button upgradesButton = actionUpgradesCard.GetComponent<Button>() ?? actionUpgradesCard.GetComponentInChildren<Button>(true);
            Button annualCalendarButton = FindButtonByTextInCanvas(canvas, "Ver año completo");

            Assert.That(customizeButton, Is.Not.Null, "Card_ActionCustomize debe tener un componente Button enlazado.");
            Assert.That(upgradesButton, Is.Not.Null, "Card_ActionUpgrades debe tener un componente Button enlazado.");
            Assert.That(annualCalendarButton, Is.Not.Null, "Debe existir el botón 'Ver año completo' en el Hub.");

            CareerManager tempCareerManager = CreateCareerManager("SceneNavCareerManager");
            mainMenu.SetReferences(tempCareerManager);
            mainMenu.CreateAndSelectProfile("Inspector Cáceres");
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            customizeButton.onClick.Invoke();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Customize));
            Assert.That(customizeModalPanel.activeSelf, Is.True);

            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            upgradesButton.onClick.Invoke();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Shop));
            Assert.That(upgradesModalPanel.activeSelf, Is.True);

            Assert.That(mainMenu.HandleBackAction(), Is.True);
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            annualCalendarButton.onClick.Invoke();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
            Assert.That(annualCalendarPanel.activeSelf, Is.True);
        }

        [Test]
        public void EventStampWidget_MapsEventNaturesToThemeColorsIconsAndVisibility()
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath)
                                       ?? CampusUiThemeAsset.Default;
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            Sprite megaphoneSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EventIconFreeTransitPath);
            Sprite examsSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EventIconCampusExamsPath);
            Sprite worksSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EventIconRoadWorksPath);
            Sprite festivalSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EventIconFestivalPath);
            Sprite rainSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EventIconRainyDayPath);

            Assert.That(megaphoneSprite, Is.Not.Null);
            Assert.That(examsSprite, Is.Not.Null);
            Assert.That(worksSprite, Is.Not.Null);
            Assert.That(festivalSprite, Is.Not.Null);
            Assert.That(rainSprite, Is.Not.Null);

            EventStampWidget widget = CreateEventStampWidget(
                "TestEventStampWidget",
                theme,
                out Image background,
                out Image iconImage,
                out TMP_Text labelText);

            var expectedByEventId = new (string Id, string Label, DailyEventNature Nature, Color ExpectedColor, Sprite Icon)[]
            {
                ("FREE_TRANSIT", "GRATIS", DailyEventNature.Bonus, theme.BusGreenSoft, megaphoneSprite),
                ("CAMPUS_EXAMS", "EXÁMENES", DailyEventNature.Neutral, theme.SignalAmber, examsSprite),
                ("ROAD_WORKS", "OBRAS", DailyEventNature.Adverse, theme.AlertRed, worksSprite),
                ("UNIVERSITY_FESTIVAL", "FIESTA", DailyEventNature.Bonus, theme.BusGreenSoft, festivalSprite),
                ("RAINY_DAY", "LLUVIA", DailyEventNature.Adverse, theme.AlertRed, rainSprite)
            };

            for (int i = 0; i < expectedByEventId.Length; i++)
            {
                var entry = expectedByEventId[i];
                DailyEventStamp stamp = DailyEventStampMapper.Map(catalog.GetById(entry.Id));
                widget.ApplyStamp(stamp, theme, entry.Icon);

                Assert.That(widget.gameObject.activeSelf, Is.True, $"El sello '{entry.Id}' debe activar el widget.");
                Assert.That(widget.CurrentStamp.ShortLabel, Is.EqualTo(entry.Label));
                Assert.That(widget.CurrentStamp.Nature, Is.EqualTo(entry.Nature));
                AssertColorMatchesUnityColor(widget.StampColor, entry.ExpectedColor);
                AssertColorMatchesUnityColor(background.color, entry.ExpectedColor);
                Assert.That(iconImage.sprite, Is.SameAs(entry.Icon));
                Assert.That(labelText.text, Is.EqualTo(entry.Label));
            }

            // Jornada sin evento debe ocultar el widget
            widget.ApplyStamp(DailyEventStamp.None, theme, null);
            Assert.That(widget.gameObject.activeSelf, Is.False);
            Assert.That(widget.CurrentStamp.HasEvent, Is.False);

            // Verificar integración con MainMenuUIController.SetAnnualEventStamps en las 35 celdas anuales
            const int AnnualGridCellCount = 35;
            CareerManager careerManager = CreateCareerManager();
            MainMenuUIController mainMenu = CreateStartFlowMenuController(
                careerManager,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _,
                out GameObject _);

            var annualStamps = new EventStampWidget[AnnualGridCellCount];
            for (int i = 0; i < AnnualGridCellCount; i++)
            {
                annualStamps[i] = CreateEventStampWidget(
                    $"AnnualStamp_{i}",
                    theme,
                    out Image _,
                    out Image _,
                    out TMP_Text _);
            }

            mainMenu.SetAnnualEventStamps(annualStamps);
            mainMenu.OpenProfilesFromStart();
            CareerState career = mainMenu.CreateAndSelectProfile("Sellos Anuales");
            mainMenu.OpenAnnualCalendar();
            mainMenu.SelectAnnualMonth(6);

            AnnualMonthView juneView = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, 6);
            for (int i = 0; i < juneView.Cells.Count; i++)
            {
                AnnualDayCell cell = juneView.Cells[i];
                Assert.That(annualStamps[i].CurrentStamp.HasEvent, Is.EqualTo(cell.EventStamp.HasEvent));
                Assert.That(annualStamps[i].gameObject.activeSelf, Is.EqualTo(cell.EventStamp.HasEvent));
                if (cell.EventStamp.HasEvent)
                {
                    Assert.That(annualStamps[i].CurrentStamp.ShortLabel, Is.EqualTo(cell.EventStamp.ShortLabel));
                }
            }
        }

        [Test, Category("Scene")]
        public void MainMenuScene_EventStampsAndTypography_IconsAssignedAndNoTextBelow18PxAt1080p()
        {
            var expectedEventIconPaths = new[]
            {
                EventIconFreeTransitPath,
                EventIconCampusExamsPath,
                EventIconRoadWorksPath,
                EventIconFestivalPath,
                EventIconRainyDayPath
            };

            var expectedEventSprites = new HashSet<Sprite>();
            for (int i = 0; i < expectedEventIconPaths.Length; i++)
            {
                Assert.That(File.Exists(expectedEventIconPaths[i]), Is.True, $"Debe existir '{expectedEventIconPaths[i]}'.");
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(expectedEventIconPaths[i]);
                Assert.That(sprite, Is.Not.Null, $"'{expectedEventIconPaths[i]}' debe estar importado como Sprite.");
                expectedEventSprites.Add(sprite);
            }

            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Canvas canvas = FindInScene<Canvas>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null);
            Assert.That(canvas, Is.Not.Null);

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                Assert.That(
                    scaler.referenceResolution.y,
                    Is.GreaterThanOrEqualTo(1080f),
                    "El CanvasScaler de MainMenuScene debe tener resolución de referencia 1080p o superior.");
            }

            // Ningún texto TMP_Text en MainMenuScene puede estar por debajo de 18f a 1080p
            TMP_Text[] allTexts = canvas.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(allTexts.Length, Is.GreaterThan(0));
            for (int i = 0; i < allTexts.Length; i++)
            {
                TMP_Text text = allTexts[i];
                Assert.That(
                    text.fontSize,
                    Is.GreaterThanOrEqualTo(18f),
                    $"El texto '{text.gameObject.name}' tiene fontSize {text.fontSize:0.##} (< 18f a 1080p).");
                if (text.enableAutoSizing)
                {
                    Assert.That(
                        text.fontSizeMin,
                        Is.GreaterThanOrEqualTo(18f),
                        $"El texto auto-ajustable '{text.gameObject.name}' tiene fontSizeMin {text.fontSizeMin:0.##} (< 18f a 1080p).");
                }
            }

            // Verificar sellos EventStampWidget y asignación real de iconos Events/*.png sin nulls
            GameObject annualModal = FindGameObjectInScene(mainMenuScene, "Panel_AnnualCalendarModal");
            Assert.That(annualModal, Is.Not.Null, "Falta Panel_AnnualCalendarModal.");

            EventStampWidget[] annualStamps = annualModal.GetComponentsInChildren<EventStampWidget>(true);
            Assert.That(
                annualStamps.Length,
                Is.GreaterThanOrEqualTo(35),
                "Panel_AnnualCalendarModal debe contener los 35 EventStampWidget de la cuadrícula mensual.");

            CareerManager tempCareerManager = CreateCareerManager("SceneEventStampsCareerManager");
            mainMenu.SetReferences(tempCareerManager);
            mainMenu.CreateAndSelectProfile("Eventos Cáceres");
            mainMenu.OpenAnnualCalendar();

            var observedEventSprites = new HashSet<Sprite>();
            for (int month = 1; month <= AnnualCalendarSchedule.MonthCount; month++)
            {
                mainMenu.SelectAnnualMonth(month);
                for (int i = 0; i < annualStamps.Length; i++)
                {
                    EventStampWidget stampWidget = annualStamps[i];
                    if (!stampWidget.CurrentStamp.HasEvent)
                    {
                        Assert.That(
                            stampWidget.gameObject.activeSelf,
                            Is.False,
                            $"El sello '{stampWidget.name}' sin evento debe ocultarse.");
                        continue;
                    }

                    Assert.That(
                        stampWidget.gameObject.activeSelf,
                        Is.True,
                        $"El sello '{stampWidget.name}' con evento '{stampWidget.CurrentStamp.ShortLabel}' debe estar activo.");

                    Image[] childImages = stampWidget.GetComponentsInChildren<Image>(true);
                    Sprite assignedIcon = null;
                    for (int imgIndex = 0; imgIndex < childImages.Length; imgIndex++)
                    {
                        if (childImages[imgIndex].sprite != null && expectedEventSprites.Contains(childImages[imgIndex].sprite))
                        {
                            assignedIcon = childImages[imgIndex].sprite;
                            break;
                        }
                    }

                    Assert.That(
                        assignedIcon,
                        Is.Not.Null,
                        $"El sello '{stampWidget.name}' para '{stampWidget.CurrentStamp.ShortLabel}' debe tener asignado un icono Sprite de Events/*.png sin nulls.");
                    observedEventSprites.Add(assignedIcon);
                }
            }

            Assert.That(
                observedEventSprites.Count,
                Is.EqualTo(expectedEventSprites.Count),
                "Todos los iconos de Events/*.png deben aparecer asignados sin nulls en los eventos del calendario anual.");
        }

        [Test, Category("Scene")]
        public void MainMenuScene_VariableScheduleBriefAndCalendarIdentity_AndAnnualDetailWeekendCompaction()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null);

            CareerManager careerManager = CreateCareerManager("SceneTask040ScheduleCareer");
            mainMenu.SetReferences(careerManager);
            CareerState career = mainMenu.CreateAndSelectProfile("Horario Variable Cáceres");
            Assert.That(career, Is.Not.Null);

            // 1. Identidad exacta entre ShiftSchedule.SelectVariableScheduleForDay, Card_NextShiftBrief y Calendario Anual (mes actual)
            int todaySeed = career.Calendar.GetDaySeed(career.BaseSeed);
            ShiftSchedule expectedTodaySchedule = ShiftSchedule.SelectVariableScheduleForDay(todaySeed, ShiftTuning.Default);

            GameObject nextShiftBrief = FindGameObjectInScene(mainMenuScene, "Card_NextShiftBrief");
            Assert.That(nextShiftBrief, Is.Not.Null);
            TMP_Text nextShiftSummary = FindGameObjectInScene(mainMenuScene, "Text_NextShiftSummary")?.GetComponent<TMP_Text>();
            Assert.That(nextShiftSummary, Is.Not.Null);
            Assert.That(nextShiftSummary.text, Does.Contain(expectedTodaySchedule.FormatRange24h()));

            mainMenu.OpenAnnualCalendar();
            mainMenu.SelectAnnualMonth(1);
            AnnualMonthView januaryView = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, 1);
            Assert.That(januaryView.IsCurrentMonth, Is.True);
            Assert.That(januaryView.Cells[0].AssignedSchedule.HasValue, Is.True);
            Assert.That(januaryView.Cells[0].AssignedSchedule.Value, Is.EqualTo(expectedTodaySchedule));

            SerializedObject serializedMenu = new SerializedObject(mainMenu);
            SerializedProperty dayHoursArray = serializedMenu.FindProperty("_annualDayHoursTexts");
            Assert.That(dayHoursArray, Is.Not.Null);
            Assert.That(dayHoursArray.arraySize, Is.GreaterThanOrEqualTo(januaryView.Cells.Count));

            for (int i = 0; i < januaryView.Cells.Count; i++)
            {
                AnnualDayCell cell = januaryView.Cells[i];
                TMP_Text cellHoursText = dayHoursArray.GetArrayElementAtIndex(i).objectReferenceValue as TMP_Text;
                Assert.That(cellHoursText, Is.Not.Null);
                if (cell.IsWorkday)
                {
                    ShiftSchedule expectedCellSchedule = ShiftSchedule.SelectVariableScheduleForDay(cell.DaySeed, ShiftTuning.Default);
                    Assert.That(cellHoursText.text, Is.EqualTo(expectedCellSchedule.FormatCompactRange24h()));
                }
                else
                {
                    Assert.That(cellHoursText.text, Is.EqualTo("DESC"));
                }
            }

            // Mes bloqueado (Junio) mantiene horarios ocultos
            mainMenu.SelectAnnualMonth(6);
            TMP_Text juneWorkdayHours = dayHoursArray.GetArrayElementAtIndex(0).objectReferenceValue as TMP_Text;
            Assert.That(juneWorkdayHours, Is.Not.Null);
            Assert.That(juneWorkdayHours.text, Is.EqualTo("Oculto"));

            // 2. Compactación vertical de Panel_AnnualDetailStrip en fin de semana y restauración en día laborable
            mainMenu.SelectAnnualMonth(1);
            mainMenu.SelectAnnualDay(0);

            GameObject detailStrip = FindGameObjectInScene(mainMenuScene, "Panel_AnnualDetailStrip");
            GameObject jornadaObj = FindGameObjectInScene(mainMenuScene, "Text_AnnualDetailJornada");
            GameObject modifiersHeadingObj = FindGameObjectInScene(mainMenuScene, "Text_AnnualModifiersHeading");
            RectTransform scheduleIconRect = FindGameObjectInScene(mainMenuScene, "Icon_AnnualDetailSchedule")?.GetComponent<RectTransform>();
            RectTransform scheduleTextRect = FindGameObjectInScene(mainMenuScene, "Text_AnnualDetailSchedule")?.GetComponent<RectTransform>();
            RectTransform eventTextRect = FindGameObjectInScene(mainMenuScene, "Text_AnnualDetailEvent")?.GetComponent<RectTransform>();

            Assert.That(detailStrip, Is.Not.Null);
            Assert.That(jornadaObj, Is.Not.Null);
            Assert.That(modifiersHeadingObj, Is.Not.Null);
            Assert.That(scheduleIconRect, Is.Not.Null);
            Assert.That(scheduleTextRect, Is.Not.Null);
            Assert.That(eventTextRect, Is.Not.Null);

            Assert.That(jornadaObj.activeSelf, Is.True);
            Assert.That(modifiersHeadingObj.activeSelf, Is.True);
            float baseIconY = scheduleIconRect.anchoredPosition.y;
            float baseScheduleY = scheduleTextRect.anchoredPosition.y;
            float baseEventY = eventTextRect.anchoredPosition.y;

            // Seleccionar sábado (índice 5, fin de semana)
            mainMenu.SelectAnnualDay(5);
            Assert.That(jornadaObj.activeSelf, Is.False);
            Assert.That(modifiersHeadingObj.activeSelf, Is.False);
            Assert.That(scheduleIconRect.anchoredPosition.y, Is.GreaterThan(baseIconY));
            Assert.That(scheduleTextRect.anchoredPosition.y, Is.GreaterThan(baseScheduleY));
            Assert.That(eventTextRect.anchoredPosition.y, Is.GreaterThan(baseEventY));

            // Volver a día laborable (índice 0) -> restauración exacta
            mainMenu.SelectAnnualDay(0);
            Assert.That(jornadaObj.activeSelf, Is.True);
            Assert.That(modifiersHeadingObj.activeSelf, Is.True);
            Assert.That(scheduleIconRect.anchoredPosition.y, Is.EqualTo(baseIconY).Within(0.01f));
            Assert.That(scheduleTextRect.anchoredPosition.y, Is.EqualTo(baseScheduleY).Within(0.01f));
            Assert.That(eventTextRect.anchoredPosition.y, Is.EqualTo(baseEventY).Within(0.01f));
        }

        [Test, Category("Scene")]
        public void MainMenuScene_HubBottomShade_DragZoneSensitivity_NextShiftModifiers_AndCompatibility()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null);

            // 1. Geometría de Panel_HubBottomShade
            RectTransform bottomShadeRect = FindGameObjectInScene(mainMenuScene, "Panel_HubBottomShade")?.GetComponent<RectTransform>();
            Assert.That(bottomShadeRect, Is.Not.Null, "Falta Panel_HubBottomShade en MainMenuScene.");
            Assert.That(bottomShadeRect.anchorMin.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(bottomShadeRect.anchorMin.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(bottomShadeRect.anchorMax.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(bottomShadeRect.anchorMax.y, Is.EqualTo(0.32f).Within(0.001f));
            Assert.That(bottomShadeRect.sizeDelta.x, Is.EqualTo(960f).Within(0.01f));

            // 2. BusShowcaseDragZone sensibilidad 0.20f + pausa de auto-giro en GarageBusShowcaseController
            BusShowcaseDragZone dragZone = FindInScene<BusShowcaseDragZone>(mainMenuScene);
            Assert.That(dragZone, Is.Not.Null, "Falta BusShowcaseDragZone en MainMenuScene.");
            SerializedObject serializedDrag = new SerializedObject(dragZone);
            SerializedProperty sensitivityProp = serializedDrag.FindProperty("_sensitivity");
            Assert.That(sensitivityProp, Is.Not.Null);
            Assert.That(sensitivityProp.floatValue, Is.EqualTo(0.20f).Within(0.001f));

            var busGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _createdObjects.Add(busGo);
            var visualizer = busGo.AddComponent<BusCosmeticsVisualizer>();
            visualizer.ConfigureVisuals(new Renderer[] { busGo.GetComponent<MeshRenderer>() });

            var showcaseGo = new GameObject("DragShowcaseTest");
            _createdObjects.Add(showcaseGo);
            var showcase = showcaseGo.AddComponent<GarageBusShowcaseController>();
            showcase.Configure(visualizer, busGo.transform, 18f);

            var testDragGo = new GameObject("TestDragZone", typeof(RectTransform));
            _createdObjects.Add(testDragGo);
            var testDragZone = testDragGo.AddComponent<BusShowcaseDragZone>();
            testDragZone.Configure(showcase, 0.20f);

            FieldInfo manualDragField = typeof(GarageBusShowcaseController).GetField(
                "_isManualDragActive",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(manualDragField, Is.Not.Null);

            var pointerData = new PointerEventData(EventSystem.current)
            {
                delta = new Vector2(-50f, 0f)
            };

            float yawBefore = busGo.transform.eulerAngles.y;
            testDragZone.OnBeginDrag(pointerData);
            Assert.That((bool)manualDragField.GetValue(showcase), Is.True);

            testDragZone.OnDrag(pointerData);
            float yawAfterDrag = busGo.transform.eulerAngles.y;
            float appliedDelta = Mathf.DeltaAngle(yawBefore, yawAfterDrag);
            Assert.That(appliedDelta, Is.EqualTo(10f).Within(0.01f));

            testDragZone.OnEndDrag(pointerData);
            Assert.That((bool)manualDragField.GetValue(showcase), Is.False);

            // 3. Card_NextShiftBrief <= 460x340, Container_NextShiftModifiers / Row_NextShiftModifier_0..3 (icono + título sin valor numérico)
            RectTransform briefRect = FindGameObjectInScene(mainMenuScene, "Card_NextShiftBrief")?.GetComponent<RectTransform>();
            Assert.That(briefRect, Is.Not.Null);
            Assert.That(briefRect.sizeDelta.x, Is.LessThanOrEqualTo(460f + 0.01f));
            Assert.That(briefRect.sizeDelta.y, Is.LessThanOrEqualTo(340f + 0.01f));

            GameObject modifiersContainer = FindGameObjectInScene(mainMenuScene, "Container_NextShiftModifiers");
            Assert.That(modifiersContainer, Is.Not.Null);
            for (int i = 0; i < 4; i++)
            {
                Assert.That(
                    FindGameObjectInScene(mainMenuScene, $"Row_NextShiftModifier_{i}"),
                    Is.Not.Null,
                    $"Falta Row_NextShiftModifier_{i} en MainMenuScene.");
            }

            // Buscar evento con múltiples modificadores (p. ej. UNIVERSITY_FESTIVAL) y verificar filas en Card_NextShiftBrief
            MethodInfo refreshModifiersMethod = typeof(MainMenuUIController).GetMethod(
                "RefreshNextShiftModifiers",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(refreshModifiersMethod, Is.Not.Null);

            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            DailyEventDefinition festivalEvent = DailyEventCatalog.CreateDefault().GetById("UNIVERSITY_FESTIVAL");
            Assert.That(festivalEvent, Is.Not.Null);
            refreshModifiersMethod.Invoke(mainMenu, new object[] { festivalEvent, theme });

            int activeModifierRows = 0;
            for (int i = 0; i < 4; i++)
            {
                GameObject row = FindGameObjectInScene(mainMenuScene, $"Row_NextShiftModifier_{i}");
                if (row != null && row.activeSelf)
                {
                    activeModifierRows++;
                    Image rowIcon = row.GetComponentInChildren<Image>(true);
                    TMP_Text rowLabel = row.GetComponentInChildren<TMP_Text>(true);
                    Assert.That(rowIcon, Is.Not.Null);
                    Assert.That(rowIcon.enabled, Is.True);
                    Assert.That(rowIcon.sprite, Is.Not.Null);
                    Assert.That(rowLabel, Is.Not.Null);
                    Assert.That(rowLabel.text, Is.Not.Empty);
                    Assert.That(
                        Regex.IsMatch(rowLabel.text, @"\d"),
                        Is.False,
                        $"La fila '{row.name}' no debe incluir valores numéricos: '{rowLabel.text}'.");
                }
            }

            Assert.That(activeModifierRows, Is.GreaterThanOrEqualTo(2));

            // 4. _menuMusicClip intacto y compatibilidad con sellos de evento y Key_X
            SerializedObject serializedMenu = new SerializedObject(mainMenu);
            SerializedProperty musicProp = serializedMenu.FindProperty("_menuMusicClip");
            Assert.That(musicProp, Is.Not.Null);
            Assert.That(musicProp.objectReferenceValue, Is.Not.Null, "_menuMusicClip debe mantenerse asignado en MainMenuScene.");

            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Key_X"),
                Is.Not.Null,
                "Key_X debe mantenerse en MainMenuScene.");
            Assert.That(
                FindGameObjectInScene(mainMenuScene, "Panel_AnnualCalendarModal")?.GetComponentsInChildren<EventStampWidget>(true).Length,
                Is.GreaterThanOrEqualTo(35),
                "Los sellos EventStampWidget deben mantenerse en MainMenuScene.");
        }

        [Test, Category("Scene")]
        public void GarageBusShowcaseController_WithoutProfileAppliesCampusGreen_AndStartScreenLayoutMatchesSpec()
        {
            // 1. GarageBusShowcaseController sin perfil aplica PAINT_CAMPUS_GREEN (RGB(34, 122, 74))
            var busGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _createdObjects.Add(busGo);
            var visualizer = busGo.AddComponent<BusCosmeticsVisualizer>();
            visualizer.ConfigureVisuals(new Renderer[] { busGo.GetComponent<MeshRenderer>() });

            var showcaseGo = new GameObject("ShowcaseNoProfileTest");
            _createdObjects.Add(showcaseGo);
            var showcase = showcaseGo.AddComponent<GarageBusShowcaseController>();
            showcase.Configure(visualizer, busGo.transform, 18f);

            showcase.BindCareer(null);
            showcase.RefreshVisuals();

            Assert.That(visualizer.AppliedPaintId, Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(visualizer.AppliedPrimaryColor.r, Is.EqualTo(34f / 255f).Within(0.01f));
            Assert.That(visualizer.AppliedPrimaryColor.g, Is.EqualTo(122f / 255f).Within(0.01f));
            Assert.That(visualizer.AppliedPrimaryColor.b, Is.EqualTo(74f / 255f).Within(0.01f));

            // 2. MainMenuScene.unity: Panel_StartScreen sin Text_StartSubtitle y posiciones de elementos
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            GameObject startPanel = FindGameObjectInScene(mainMenuScene, "Panel_StartScreen");
            Assert.That(startPanel, Is.Not.Null, "Falta Panel_StartScreen en MainMenuScene.");

            bool hasSubtitleInStartPanel = false;
            foreach (Transform t in startPanel.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Text_StartSubtitle")
                {
                    hasSubtitleInStartPanel = true;
                    break;
                }
            }
            Assert.That(hasSubtitleInStartPanel, Is.False, "Panel_StartScreen no debe contener Text_StartSubtitle.");

            AssertAnchoredPosition(mainMenuScene, "Text_StartTitle", new Vector2(120f, -100f));
            AssertAnchoredPosition(mainMenuScene, "Text_StartTitleSecond", new Vector2(120f, -270f));
            AssertAnchoredPosition(mainMenuScene, "Panel_StartLed", new Vector2(120f, -525f));
            AssertAnchoredPosition(mainMenuScene, "Card_StartCta", new Vector2(120f, -705f));
        }

        [Test, Category("Scene")]
        public void MainMenuScene_SettingsGameCard_SliderLabelsDoNotOverlapSliders()
        {
            const float minMarginPx = 8f;

            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            GameObject gameCardGo = FindGameObjectInScene(mainMenuScene, "Card_SettingsGame");
            Assert.That(gameCardGo, Is.Not.Null, "Falta Card_SettingsGame en MainMenuScene.");

            RectTransform gameCardRt = gameCardGo.GetComponent<RectTransform>();
            Assert.That(gameCardRt, Is.Not.Null, "Card_SettingsGame debe tener RectTransform.");

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(gameCardRt);

            Transform mouseRow = gameCardGo.transform.Find("Slider_CameraSensitivity");
            Assert.That(mouseRow, Is.Not.Null, "Falta Slider_CameraSensitivity en Card_SettingsGame.");
            TMP_Text mouseLabel = mouseRow.Find("Text_Label")?.GetComponent<TMP_Text>();
            Assert.That(mouseLabel, Is.Not.Null, "Falta Text_Label en Slider_CameraSensitivity.");
            Assert.That(mouseLabel.text, Is.EqualTo("Sensibilidad Cámara (Ratón)"));
            AssertRowLabelHasClearanceToSlider(mouseRow, minMarginPx, "Card_SettingsGame/Slider_CameraSensitivity");

            Transform gamepadRow = gameCardGo.transform.Find("Slider_GamepadCameraSensitivity");
            Assert.That(gamepadRow, Is.Not.Null, "Falta Slider_GamepadCameraSensitivity en Card_SettingsGame.");
            TMP_Text gamepadLabel = gamepadRow.Find("Text_Label")?.GetComponent<TMP_Text>();
            Assert.That(gamepadLabel, Is.Not.Null, "Falta Text_Label en Slider_GamepadCameraSensitivity.");
            Assert.That(gamepadLabel.text, Is.EqualTo("Sensibilidad Cámara (Mando)"));
            AssertRowLabelHasClearanceToSlider(gamepadRow, minMarginPx, "Card_SettingsGame/Slider_GamepadCameraSensitivity");

            Slider[] allSliders = gameCardGo.GetComponentsInChildren<Slider>(true);
            Assert.That(allSliders.Length, Is.GreaterThanOrEqualTo(2), "Card_SettingsGame debe contener al menos 2 filas con Slider.");

            for (int i = 0; i < allSliders.Length; i++)
            {
                Transform row = allSliders[i].transform.parent;
                if (row == null || row.Find("Text_Label") == null)
                {
                    continue;
                }

                AssertRowLabelHasClearanceToSlider(row, minMarginPx, $"Card_SettingsGame/{row.name}");
            }
        }

        [Test]
        public void MainMenuUIController_ShopAndCosmeticButtons_RemainInteractableAndDoNotAlterStateWhenMaxedEquippedOrUnaffordable()
        {
            CareerManager careerManager = CreateCareerManager("ShopInteractableCareerManager");

            var menuGo = new GameObject("MainMenuUIController_ShopInteractable");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();
            var garageShopUI = menuGo.AddComponent<GarageShopUI>();

            GameObject startPanel = CreatePanelObject("Panel_StartScreen");
            GameObject headerPanel = CreatePanelObject("Panel_Header");
            GameObject profilesPanel = CreatePanelObject("Panel_ProfilesScreen");
            GameObject hubPanel = CreatePanelObject("Panel_GameHub");
            GameObject shopPanel = CreatePanelObject("Panel_UpgradesModal");
            GameObject customizePanel = CreatePanelObject("Panel_CustomizeModal");
            GameObject statsPanel = CreatePanelObject("Panel_StatsModal");
            GameObject calendarPanel = CreatePanelObject("Panel_AnnualCalendarModal");
            GameObject settingsPanel = CreatePanelObject("Panel_SettingsModal");

            Button CreateShopButton(string btnName, Transform parent)
            {
                var go = new GameObject(btnName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
                go.transform.SetParent(parent, false);
                return go.GetComponent<Button>();
            }

            Button upgradeBtnMax = CreateShopButton("Btn_Upgrade_0", shopPanel.transform);
            Button upgradeBtnUnaffordable = CreateShopButton("Btn_Upgrade_1", shopPanel.transform);
            Button cosmeticBtnEquipped = CreateShopButton("Btn_Cosmetic_0", customizePanel.transform);
            Button cosmeticBtnUnaffordable = CreateShopButton("Btn_Cosmetic_1", customizePanel.transform);

            var serialized = new SerializedObject(mainMenu);
            serialized.FindProperty("_headerPanel").objectReferenceValue = headerPanel;

            SerializedProperty upgradeButtonsProp = serialized.FindProperty("_upgradeButtons");
            upgradeButtonsProp.arraySize = 2;
            upgradeButtonsProp.GetArrayElementAtIndex(0).objectReferenceValue = upgradeBtnMax;
            upgradeButtonsProp.GetArrayElementAtIndex(1).objectReferenceValue = upgradeBtnUnaffordable;

            SerializedProperty cosmeticButtonsProp = serialized.FindProperty("_cosmeticButtons");
            cosmeticButtonsProp.arraySize = 2;
            cosmeticButtonsProp.GetArrayElementAtIndex(0).objectReferenceValue = cosmeticBtnEquipped;
            cosmeticButtonsProp.GetArrayElementAtIndex(1).objectReferenceValue = cosmeticBtnUnaffordable;

            SerializedProperty cosmeticIdsProp = serialized.FindProperty("_cosmeticItemIds");
            cosmeticIdsProp.arraySize = 2;
            cosmeticIdsProp.GetArrayElementAtIndex(0).stringValue = "PAINT_CANOVAS_BLUE";
            cosmeticIdsProp.GetArrayElementAtIndex(1).stringValue = "ACC_LED_SIGN";

            serialized.ApplyModifiedPropertiesWithoutUndo();

            mainMenu.SetReferences(careerManager, garageShopUI, null);
            mainMenu.SetSectionPanels(
                profilesPanel,
                hubPanel,
                shopPanel,
                statsPanel,
                calendarPanel,
                settingsPanel);
            mainMenu.SetCustomizePanel(customizePanel);
            mainMenu.SetStartPanel(startPanel);

            CareerState career = mainMenu.CreateAndSelectProfile("Tester Tienda");
            career.Economy.Wallet.Credit(500000.0);

            // Llevamos la primera mejora (Handling) a MÁX y equipamos PAINT_CANOVAS_BLUE
            while (!career.Economy.Upgrades.IsMaxLevel(UpgradeCategory.Handling))
            {
                Assert.That(mainMenu.PurchaseUpgrade(UpgradeCategory.Handling).Succeeded, Is.True);
            }
            Assert.That(mainMenu.PurchaseOrEquipCosmetic("PAINT_CANOVAS_BLUE"), Is.True);

            // Dejamos saldo insuficiente para la segunda mejora y el segundo cosmético
            double excess = career.Economy.Wallet.Balance - 1.0;
            if (excess > 0.0)
            {
                Assert.That(career.Economy.Wallet.TrySpend(excess), Is.True);
            }

            mainMenu.ShowSection(MainMenuSection.Shop);
            mainMenu.ShowSection(MainMenuSection.Customize);

            Assert.That(upgradeBtnMax.interactable, Is.True, "Botón de mejora en MÁX debe seguir siendo interactable para navegación con mando.");
            Assert.That(upgradeBtnUnaffordable.interactable, Is.True, "Botón de mejora sin saldo debe seguir siendo interactable para navegación con mando.");
            Assert.That(cosmeticBtnEquipped.interactable, Is.True, "Botón de cosmético ya equipado debe seguir siendo interactable para navegación con mando.");
            Assert.That(cosmeticBtnUnaffordable.interactable, Is.True, "Botón de cosmético sin saldo debe seguir siendo interactable para navegación con mando.");

            double balanceBefore = career.Economy.Wallet.Balance;
            int handlingLevelBefore = career.Economy.Upgrades.GetLevel(UpgradeCategory.Handling);
            int secondUpgradeLevelBefore = career.Economy.Upgrades.GetLevel(UpgradeCategory.Speed);
            string equippedPaintBefore = career.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint);
            string equippedAccessoryBefore = career.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory);

            upgradeBtnMax.onClick.Invoke();
            upgradeBtnUnaffordable.onClick.Invoke();
            cosmeticBtnEquipped.onClick.Invoke();
            cosmeticBtnUnaffordable.onClick.Invoke();

            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(balanceBefore).Within(Tolerance));
            Assert.That(career.Economy.Upgrades.GetLevel(UpgradeCategory.Handling), Is.EqualTo(handlingLevelBefore));
            Assert.That(career.Economy.Upgrades.GetLevel(UpgradeCategory.Speed), Is.EqualTo(secondUpgradeLevelBefore));
            Assert.That(career.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo(equippedPaintBefore));
            Assert.That(career.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory), Is.EqualTo(equippedAccessoryBefore));
        }

        [Test, Category("Scene")]
        public void MainMenuScene_OpenAnnualCalendarButton_HasOffDutyGreyBorder()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            Assert.That(theme, Is.Not.Null, $"Debe existir el tema '{ThemeAssetPath}'.");

            GameObject openCalendarBtnGo = FindGameObjectInScene(mainMenuScene, "Btn_OpenAnnualCalendar");
            Assert.That(openCalendarBtnGo, Is.Not.Null, "Falta Btn_OpenAnnualCalendar en MainMenuScene.");

            Outline outline = openCalendarBtnGo.GetComponent<Outline>();
            Assert.That(outline, Is.Not.Null, "Btn_OpenAnnualCalendar debe tener componente Outline.");
            Assert.That(outline.enabled, Is.True, "Outline de Btn_OpenAnnualCalendar debe estar habilitado.");
            AssertColorMatchesUnityColor(outline.effectColor, theme.OffDutyGrey);
            Assert.That(outline.effectColor, Is.Not.EqualTo(theme.SignalAmber), "El borde de Btn_OpenAnnualCalendar no debe ser SignalAmber.");
        }

        [Test, Category("Scene")]
        public void MainMenuScene_CardNextShiftBrief_OpensAnnualCalendarAtExactNextShiftDay()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);
            MainMenuUIController mainMenu = FindInScene<MainMenuUIController>(mainMenuScene);
            Assert.That(mainMenu, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");

            GameObject annualCalendarPanel = FindGameObjectInScene(mainMenuScene, "Panel_AnnualCalendarModal");
            GameObject nextShiftBrief = FindGameObjectInScene(mainMenuScene, "Card_NextShiftBrief");
            Assert.That(annualCalendarPanel, Is.Not.Null, "Falta Panel_AnnualCalendarModal en MainMenuScene.");
            Assert.That(nextShiftBrief, Is.Not.Null, "Falta Card_NextShiftBrief en MainMenuScene.");

            Button nextShiftButton = nextShiftBrief.GetComponent<Button>();
            Assert.That(nextShiftButton, Is.Not.Null, "Card_NextShiftBrief debe tener un componente Button.");

            CareerManager tempCareerManager = CreateCareerManager("NextShiftBriefCareerManager");
            mainMenu.SetReferences(tempCareerManager);
            CareerState career = mainMenu.CreateAndSelectProfile("Conductor Calendario");
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            int expectedMonthIndex = AnnualCalendarSchedule.GetCurrentMonthIndex(career.Calendar);
            ShiftTuning shiftTuning = career.Tuning != null ? career.Tuning.Shift : ShiftTuning.Default;
            AnnualMonthView expectedMonthView = AnnualCalendarSchedule.BuildMonth(
                career.Calendar,
                career.BaseSeed,
                expectedMonthIndex,
                shiftTuning);

            int expectedCellIndex = -1;
            for (int i = 0; i < expectedMonthView.Cells.Count; i++)
            {
                if (expectedMonthView.Cells[i].IsCurrent)
                {
                    expectedCellIndex = i;
                    break;
                }
            }
            Assert.That(expectedCellIndex, Is.GreaterThanOrEqualTo(0), "Debe existir una celda IsCurrent en el mes actual.");

            nextShiftButton.onClick.Invoke();

            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
            Assert.That(annualCalendarPanel.activeSelf, Is.True);
            Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(expectedMonthIndex));
            Assert.That(mainMenu.SelectedAnnualDayCellIndex, Is.EqualTo(expectedCellIndex));
            Assert.That(expectedMonthView.Cells[mainMenu.SelectedAnnualDayCellIndex].IsCurrent, Is.True);
        }

        [Test, Category("Scene")]
        public void MainMenuScene_HeaderLeftBlock_HasNoBackButton_StartsAt28_AndDoesNotOverlap()
        {
            Scene mainMenuScene = OpenSceneAdditiveForInspection(MainMenuScenePath);

            GameObject header = FindGameObjectInScene(mainMenuScene, "Panel_Header");
            Assert.That(header, Is.Not.Null, "Falta Panel_Header en MainMenuScene.");
            Assert.That(header.transform.Find("Btn_HeaderBack"), Is.Null,
                "Btn_HeaderBack ya no debe existir dentro de Panel_Header.");

            AssertAnchoredPosition(mainMenuScene, "Icon_HeaderUser", new Vector2(28f, 0f));
            AssertAnchoredPosition(mainMenuScene, "Text_HeaderDriverName", new Vector2(74f, 12f));
            AssertAnchoredPosition(mainMenuScene, "Text_HeaderSchedule", new Vector2(74f, -13f));
            AssertAnchoredPosition(mainMenuScene, "Badge_HeaderReputation", new Vector2(352f, 0f));
            AssertAnchoredPosition(mainMenuScene, "Badge_HeaderBalance", new Vector2(556f, 0f));

            RectTransform headerRt = header.GetComponent<RectTransform>();
            Assert.That(headerRt, Is.Not.Null);

            Rect iconRect = GetLocalRectInSpace(headerRt, FindGameObjectInScene(mainMenuScene, "Icon_HeaderUser").GetComponent<RectTransform>());
            Rect nameRect = GetLocalRectInSpace(headerRt, FindGameObjectInScene(mainMenuScene, "Text_HeaderDriverName").GetComponent<RectTransform>());
            Rect repRect = GetLocalRectInSpace(headerRt, FindGameObjectInScene(mainMenuScene, "Badge_HeaderReputation").GetComponent<RectTransform>());
            Rect balanceRect = GetLocalRectInSpace(headerRt, FindGameObjectInScene(mainMenuScene, "Badge_HeaderBalance").GetComponent<RectTransform>());
            Rect navAchievementsRect = GetLocalRectInSpace(headerRt, FindGameObjectInScene(mainMenuScene, "Btn_NavAchievements").GetComponent<RectTransform>());

            Assert.That(iconRect.xMax, Is.LessThanOrEqualTo(nameRect.xMin + 0.5f), "El icono de usuario no debe solapar con el nombre.");
            Assert.That(nameRect.xMax, Is.LessThanOrEqualTo(repRect.xMin + 0.5f), "El nombre no debe solapar con la reputacion.");
            Assert.That(repRect.xMax, Is.LessThanOrEqualTo(balanceRect.xMin + 0.5f), "La reputacion no debe solapar con el saldo.");
            Assert.That(balanceRect.xMax, Is.LessThanOrEqualTo(navAchievementsRect.xMin + 0.5f), "El saldo no debe solapar con Btn_NavAchievements.");

            GameObject achievementsPanel = FindGameObjectInScene(mainMenuScene, "Panel_AchievementsModal");
            Assert.That(achievementsPanel, Is.Not.Null, "Falta Panel_AchievementsModal.");
            Scrollbar achievementsScrollbar = achievementsPanel.GetComponentInChildren<Scrollbar>(true);
            Assert.That(achievementsScrollbar, Is.Not.Null, "Panel_AchievementsModal debe tener un Scrollbar.");
            Assert.That(achievementsScrollbar.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                "El Scrollbar de Logros debe tener Navigation.Mode.None.");
        }

        [Test]
        public void ShowLoadingOverlay_DoesNotCreateAccentTopBar()
        {
            GameObject canvasGo = new GameObject("Canvas_LoadingOverlayTest", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(canvasGo);

            MainMenuUIController mainMenu = canvasGo.AddComponent<MainMenuUIController>();
            CareerManager careerManager = CreateCareerManager("LoadingOverlayCareerManager");
            mainMenu.SetReferences(careerManager);

            MethodInfo showLoadingMethod = typeof(MainMenuUIController).GetMethod(
                "ShowLoadingOverlay",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(showLoadingMethod, Is.Not.Null, "No se encontro MainMenuUIController.ShowLoadingOverlay.");

            showLoadingMethod.Invoke(mainMenu, null);

            Transform overlay = canvasGo.transform.Find("Panel_LoadingOverlay");
            Assert.That(overlay, Is.Not.Null, "ShowLoadingOverlay debe crear Panel_LoadingOverlay.");

            Transform card = overlay.Find("Card_LoadingEvent");
            Assert.That(card, Is.Not.Null, "ShowLoadingOverlay debe crear Card_LoadingEvent.");
            Assert.That(card.Find("Accent_TopBar"), Is.Null,
                "Card_LoadingEvent ya no debe contener la barra Accent_TopBar.");
        }

        [Test]
        public void MainMenuUIController_CoopModeSelector_RefreshesStateAndPropagatesPendingPlayMode()
        {
            var menuGo = new GameObject("MainMenuUIController_CoopModeSelector");
            _createdObjects.Add(menuGo);
            var mainMenu = menuGo.AddComponent<MainMenuUIController>();

            GameObject hubPanel = CreatePanelObject("Panel_GameHub");

            // Btn_PlayShift con Icon_PlayShift/Text_PlayShiftTitle
            var playShiftGo = new GameObject("Btn_PlayShift", typeof(RectTransform), typeof(Image), typeof(Button));
            playShiftGo.transform.SetParent(hubPanel.transform, false);
            Button playShiftButton = playShiftGo.GetComponent<Button>();

            var playIconGo = new GameObject("Icon_PlayShift", typeof(RectTransform), typeof(Image));
            playIconGo.transform.SetParent(playShiftGo.transform, false);

            var playTitleGo = new GameObject("Text_PlayShiftTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            playTitleGo.transform.SetParent(playShiftGo.transform, false);
            TMP_Text playTitleText = playTitleGo.GetComponent<TextMeshProUGUI>();

            // Btn_ToggleCoopMode con Button + Image + Outline + hijo Icon_ToggleCoopMode
            var toggleGo = new GameObject("Btn_ToggleCoopMode", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            toggleGo.transform.SetParent(hubPanel.transform, false);
            Button toggleButton = toggleGo.GetComponent<Button>();
            Outline toggleOutline = toggleGo.GetComponent<Outline>();

            var toggleIconGo = new GameObject("Icon_ToggleCoopMode", typeof(RectTransform), typeof(Image));
            toggleIconGo.transform.SetParent(toggleGo.transform, false);

            var serialized = new SerializedObject(mainMenu);
            serialized.FindProperty("_playShiftButton").objectReferenceValue = playShiftButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            mainMenu.SetSectionPanels(null, hubPanel, null, null, null, null);

            // Sin mandos: el selector sigue disponible (la cooperacion puede jugarse por LAN),
            // pero la pantalla dividida no esta disponible.
            mainMenu.SetConnectedGamepadCountProviderForTest(() => 0);
            mainMenu.RefreshCoopModeUi();
            Assert.That(mainMenu.IsCoopAvailable, Is.True, "La cooperacion debe estar disponible aunque no haya mandos.");
            Assert.That(mainMenu.IsSplitScreenAvailable, Is.False, "Sin mandos no hay pantalla dividida disponible.");
            Assert.That(mainMenu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.SinglePlayer));
            Assert.That(toggleButton.interactable, Is.True, "Sin mandos, Btn_ToggleCoopMode debe seguir disponible para abrir el popover cooperativo.");
            Assert.That(toggleOutline.enabled, Is.False, "Sin cooperacion activa, el Outline debe estar desactivado.");
            Assert.That(playTitleText.text, Is.EqualTo("COMENZAR\nJORNADA"));

            mainMenu.ToggleCoopMode();
            Assert.That(mainMenu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative), "ToggleCoopMode debe poder activar la cooperacion sin mandos para elegir LAN.");
            Assert.That(playTitleText.text, Is.EqualTo("JORNADA\nCOOP."));
            Assert.That(toggleOutline.enabled, Is.True, "Con cooperacion activa el Outline debe estar habilitado.");
            Assert.That(toggleOutline.effectColor.r, Is.EqualTo(1f).Within(0.001f));
            Assert.That(toggleOutline.effectColor.g, Is.EqualTo(1f).Within(0.001f));
            Assert.That(toggleOutline.effectColor.b, Is.EqualTo(1f).Within(0.001f));
            Assert.That(toggleOutline.effectDistance.x, Is.EqualTo(2.5f).Within(0.001f));
            Assert.That(toggleOutline.effectDistance.y, Is.EqualTo(-2.5f).Within(0.001f));

            mainMenu.ToggleCoopMode();
            Assert.That(mainMenu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.SinglePlayer));
            Assert.That(playTitleText.text, Is.EqualTo("COMENZAR\nJORNADA"));
            Assert.That(toggleOutline.enabled, Is.False);

            // Con un mando: se habilita la pantalla dividida y se alterna el modo
            mainMenu.SetConnectedGamepadCountProviderForTest(() => 1);
            mainMenu.RefreshCoopModeUi();
            Assert.That(mainMenu.IsSplitScreenAvailable, Is.True);
            Assert.That(toggleButton.interactable, Is.True, "Con un mando, Btn_ToggleCoopMode debe ser interactivo.");

            mainMenu.ToggleCoopMode();
            Assert.That(mainMenu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));
            Assert.That(playTitleText.text, Is.EqualTo("JORNADA\nCOOP."));
            Assert.That(toggleOutline.enabled, Is.True);

            // Desconexion simulada: el modo cooperativo se mantiene para poder elegir LAN
            mainMenu.SetConnectedGamepadCountProviderForTest(() => 0);
            mainMenu.RefreshCoopModeUi();
            Assert.That(mainMenu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative),
                "Al quedarse sin mando no debe abortarse el flujo cooperativo; debe ofrecerse LAN.");
            Assert.That(mainMenu.IsSplitScreenAvailable, Is.False);
            Assert.That(toggleButton.interactable, Is.True);
            Assert.That(playTitleText.text, Is.EqualTo("JORNADA\nCOOP."));

            // Sin popover cableado y sin mandos, StartNextShift debe sanitizar SplitScreen a individual
            CareerManager careerManager = CreateCareerManager("CoopModeCareerManager");
            mainMenu.SetReferences(careerManager, gameplaySceneName: string.Empty);
            mainMenu.SetConnectedGamepadCountProviderForTest(() => 0);
            mainMenu.RefreshCoopModeUi();

            mainMenu.CreateAndSelectProfile("Conductor Cooperativo");
            Assert.That(careerManager.HasActiveCareer, Is.True);
            Assert.That(mainMenu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));

            mainMenu.StartNextShift();
            Assert.That(
                careerManager.PendingPlayMode,
                Is.EqualTo(SessionPlayMode.SinglePlayer),
                "StartNextShift debe sanitizar SplitScreen a individual cuando no hay mandos ni popover LAN.");
            Assert.That(
                careerManager.PendingCoopVariant,
                Is.EqualTo(CoopPlayVariant.None),
                "Sin pantalla dividida disponible no debe fijarse la variante cooperativa.");
        }

        private static void AssertRowLabelHasClearanceToSlider(Transform row, float minMarginPx, string contextLabel)
        {
            RectTransform rowRt = row as RectTransform;
            Assert.That(rowRt, Is.Not.Null, $"{contextLabel} debe tener RectTransform.");

            Transform labelTf = row.Find("Text_Label");
            Assert.That(labelTf, Is.Not.Null, $"Falta Text_Label en {contextLabel}.");
            RectTransform labelRt = labelTf as RectTransform;
            Assert.That(labelRt, Is.Not.Null, $"Text_Label en {contextLabel} debe tener RectTransform.");

            Slider slider = row.GetComponentInChildren<Slider>(true);
            Assert.That(slider, Is.Not.Null, $"Falta Slider en {contextLabel}.");
            Assert.That(slider.transform, Is.Not.EqualTo(row), $"Slider en {contextLabel} debe estar en un hijo de la fila.");
            RectTransform sliderRt = slider.GetComponent<RectTransform>();
            Assert.That(sliderRt, Is.Not.Null, $"Slider en {contextLabel} debe tener RectTransform.");

            Rect labelRect = GetLocalRectInSpace(rowRt, labelRt);
            Rect sliderRect = GetLocalRectInSpace(rowRt, sliderRt);
            float marginPx = sliderRect.xMin - labelRect.xMax;

            Assert.That(
                marginPx,
                Is.GreaterThanOrEqualTo(minMarginPx),
                $"{contextLabel}: Text_Label (xMax={labelRect.xMax:F2}) debe dejar >= {minMarginPx:F1} px antes del Slider (xMin={sliderRect.xMin:F2}), margen actual={marginPx:F2}.");
        }

        private static Rect GetLocalRectInSpace(RectTransform space, RectTransform target)
        {
            Vector3[] localCorners = new Vector3[4];
            target.GetLocalCorners(localCorners);

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < 4; i++)
            {
                Vector3 inSpace = space.InverseTransformPoint(target.TransformPoint(localCorners[i]));
                if (inSpace.x < minX) minX = inSpace.x;
                if (inSpace.y < minY) minY = inSpace.y;
                if (inSpace.x > maxX) maxX = inSpace.x;
                if (inSpace.y > maxY) maxY = inSpace.y;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static void AssertAnchoredPosition(Scene scene, string objectName, Vector2 expected)
        {
            GameObject go = FindGameObjectInScene(scene, objectName);
            Assert.That(go, Is.Not.Null, $"Falta '{objectName}' en MainMenuScene.");
            RectTransform rect = go.GetComponent<RectTransform>();
            Assert.That(rect, Is.Not.Null, $"'{objectName}' debe tener RectTransform.");
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(expected.x).Within(0.5f), $"Posición X inesperada en '{objectName}'.");
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(expected.y).Within(0.5f), $"Posición Y inesperada en '{objectName}'.");
        }
    }
}
