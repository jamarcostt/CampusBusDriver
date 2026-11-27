using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.UI;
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
        private const string CaceresScenePath = "Assets/Scenes/CaceresCampusScene.unity";
        private const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";
        private const string BusIconPath = "Assets/UI/Icons/bus.png";
        private const string CardRoundedSkinPath = "Assets/UI/Textures/Tex_Card_9Slice.png";
        private const string LockIconPath = "Assets/UI/Icons/lock.png";
        private const string ClockIconPath = "Assets/UI/Icons/clock.png";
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
            Assert.That(nextShiftSummaryText.text, Does.Contain("09:00 - 12:00"));
            Assert.That(equippedBusSummaryText.text, Is.Not.Empty);

            // 2. Abrir calendario anual -> sección Calendar, mes 1 y horarios visibles en días laborables de Enero
            mainMenu.OpenAnnualCalendar();
            Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
            Assert.That(calendarPanel.activeSelf, Is.True);
            Assert.That(hubPanel.activeSelf, Is.False);
            Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(1));
            Assert.That(annualTitleText.text, Does.Contain("CALENDARIO ANUAL"));
            Assert.That(annualSubtitleText.text, Does.Contain("Enero"));
            Assert.That(annualSubtitleText.text, Does.Contain("Mes en curso"));
            Assert.That(annualDetailScheduleText.text, Does.Contain("09:00 - 12:00"));

            AnnualMonthView januaryView = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, 1);
            Assert.That(januaryView.IsCurrentMonth, Is.True);
            for (int i = 0; i < januaryView.Cells.Count; i++)
            {
                AnnualDayCell cell = januaryView.Cells[i];
                if (cell.IsWorkday)
                {
                    Assert.That(cell.IsScheduleVisible, Is.True);
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo("09:00 - 12:00"));
                    Assert.That(annualDayHoursTexts[i].text, Is.EqualTo("09-12"));
                }
                else
                {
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
            Assert.That(juneFirstWorkday.AssignedHoursLabel, Is.EqualTo("Solo mes en curso"));

            Assert.That(annualDayHoursTexts[0].text, Is.EqualTo("Oculto"));
            Assert.That(annualDayHoursTexts[0].text, Does.Not.Contain("09-12"));
            Assert.That(annualDetailScheduleText.text, Does.Contain("mes actual"));
            Assert.That(annualDetailScheduleText.text, Does.Not.Contain("09:00 - 12:00"));

            Assert.That(annualDayEventTexts[0].text, Is.EqualTo(juneFirstWorkday.DailyEvent.Title));
            Assert.That(annualDayEventTexts[0].text, Is.Not.Empty);
            Assert.That(annualDetailEventText.text, Does.Contain(juneFirstWorkday.DailyEvent.Description));
        }

        [Test]
        public void MainMenuScene_ExistsWithGarageBusShowcaseCanvasAndBuildSettings()
        {
            Assert.That(File.Exists(MainMenuScenePath), Is.True, $"Debe existir la escena '{MainMenuScenePath}'.");
            Assert.That(File.Exists(CaceresScenePath), Is.True, $"Debe existir la escena '{CaceresScenePath}'.");
            Assert.That(File.Exists(ThemeAssetPath), Is.True, $"Debe existir el tema '{ThemeAssetPath}'.");
            Assert.That(File.Exists(BusIconPath), Is.True, $"Debe existir el icono Phosphor '{BusIconPath}'.");
            Assert.That(File.Exists(CardRoundedSkinPath), Is.True, $"Debe existir el skin 9-Slice '{CardRoundedSkinPath}'.");
            Assert.That(File.Exists(LockIconPath), Is.True, $"Debe existir el icono Phosphor '{LockIconPath}'.");
            Assert.That(File.Exists(ClockIconPath), Is.True, $"Debe existir el icono Phosphor '{ClockIconPath}'.");
            Assert.That(File.Exists(BodyFontSdfPath), Is.True, $"Debe existir la fuente SDF '{BodyFontSdfPath}'.");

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

            Scene caceresScene = OpenSceneAdditiveForInspection(CaceresScenePath);
            GameObject campusBus = FindGameObjectInScene(caceresScene, "CampusBus");
            Assert.That(campusBus, Is.Not.Null, "La escena CaceresCampusScene debe contener 'CampusBus'.");
            Assert.That(
                campusBus.GetComponent<BusCosmeticsVisualizer>(),
                Is.Not.Null,
                "'CampusBus' en CaceresCampusScene debe disponer de BusCosmeticsVisualizer.");
        }
    }
}
