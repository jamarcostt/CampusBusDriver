using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas de integración en EditMode para persistencia JSON, progresión de carrera,
    /// autoguardado en sesión y visualización de calendario en UI (JUG-05, JUG-08, GUA-01..GUA-03).
    /// </summary>
    [TestFixture]
    public sealed class PersistenceAndCareerRuntimeTests
    {
        private const double Tolerance = 1e-6;
        private const float FloatTolerance = 1e-4f;

        private List<Object> _createdObjects;
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<Object>();

            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "CampusBusDriver_PersistenceTests_" + Guid.NewGuid().ToString("N"));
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

        private (ShiftSessionController session, BusController bus, BusDoorController door, BusOccupancyDynamics occupancy) CreateSimulationRig(
            CareerManager careerManager = null,
            string dailyEventId = "NONE",
            bool initializeNow = true)
        {
            var busGo = new GameObject("TestBus", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);

            var bus = busGo.AddComponent<BusController>();
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();

            var sessionGo = new GameObject("TestSession");
            _createdObjects.Add(sessionGo);
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            if (careerManager != null)
            {
                session.SetCareerManager(careerManager);
            }

            if (initializeNow)
            {
                session.Initialize(dailyEventId: dailyEventId);
            }

            return (session, bus, door, occupancy);
        }

        private TMP_Text CreateTmpTextObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private Button CreateButtonObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            _createdObjects.Add(go);
            return go.GetComponent<Button>();
        }

        private GameObject CreatePanelObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go;
        }

        [Test]
        public void JsonSaveGameRepository_RoundTripProfilesSettingsAndCorruptFiles_WorksCleanly()
        {
            var repository = new JsonSaveGameRepository(_tempDirectory);

            var alphaData = new SaveGameData
            {
                SchemaVersion = SaveGameData.CurrentSchemaVersion,
                ProfileId = "profile_alpha",
                DriverName = "Lucía Cáceres",
                CreatedUtcIso = "2026-01-10T08:00:00.0000000Z",
                LastSavedUtcIso = "2026-01-12T12:30:00.0000000Z",
                BaseSeed = 1337,
                ShiftsCompleted = 7,
                CurrentReputation = 78.5,
                WalletBalance = 640.25,
                TotalEarned = 980.75,
                TotalSpent = 340.50,
                HandlingLevel = 3,
                SpeedLevel = 2,
                AccelerationLevel = 4,
                DoorsLevel = 1,
                ComfortLevel = 5,
                HornLevel = 2,
                OwnedCosmeticIds = new[]
                {
                    "PAINT_CAMPUS_GREEN",
                    "PAINT_CANOVAS_BLUE",
                    "ACC_NONE",
                    "ACC_LED_SIGN"
                },
                EquippedPaintId = "PAINT_CANOVAS_BLUE",
                EquippedAccessoryId = "ACC_LED_SIGN",
                Stats = new SaveCampaignStatsData
                {
                    TotalShiftsCompleted = 7,
                    TotalShiftsAbandoned = 1,
                    TotalPassengersTransported = 165,
                    TotalIncidents = 3,
                    TotalEarnings = 980.75,
                    HighestReputation = 82.0,
                    LowestReputation = 44.0,
                    ObjectiveMetCount = 6
                },
                History = new[]
                {
                    new SaveShiftHistoryEntry
                    {
                        ShiftNumber = 1,
                        WeekIndex = 1,
                        DayOfWeekIndex = 1,
                        DailyEventId = "NONE",
                        PassengersTransported = 22,
                        PassengerObjective = 20,
                        ReputationBefore = 50.0,
                        ReputationAfter = 58.0,
                        Earnings = 95.5,
                        WasAbandoned = false,
                        IncidentsCount = 0
                    },
                    new SaveShiftHistoryEntry
                    {
                        ShiftNumber = 2,
                        WeekIndex = 1,
                        DayOfWeekIndex = 2,
                        DailyEventId = "RAIN",
                        PassengersTransported = 10,
                        PassengerObjective = 20,
                        ReputationBefore = 58.0,
                        ReputationAfter = 48.0,
                        Earnings = 0.0,
                        WasAbandoned = true,
                        IncidentsCount = 1
                    }
                }
            };

            repository.SaveProfile(alphaData);
            Assert.That(repository.ProfileExists("profile_alpha"), Is.True);

            Assert.That(repository.TryLoadProfile("profile_alpha", out SaveGameData loadedAlpha), Is.True);
            Assert.That(loadedAlpha, Is.Not.Null);
            Assert.That(loadedAlpha.SchemaVersion, Is.EqualTo(SaveGameData.CurrentSchemaVersion));
            Assert.That(loadedAlpha.ProfileId, Is.EqualTo("profile_alpha"));
            Assert.That(loadedAlpha.DriverName, Is.EqualTo("Lucía Cáceres"));
            Assert.That(loadedAlpha.CreatedUtcIso, Is.EqualTo("2026-01-10T08:00:00.0000000Z"));
            Assert.That(loadedAlpha.LastSavedUtcIso, Is.EqualTo("2026-01-12T12:30:00.0000000Z"));
            Assert.That(loadedAlpha.BaseSeed, Is.EqualTo(1337));
            Assert.That(loadedAlpha.ShiftsCompleted, Is.EqualTo(7));
            Assert.That(loadedAlpha.CurrentReputation, Is.EqualTo(78.5).Within(Tolerance));
            Assert.That(loadedAlpha.WalletBalance, Is.EqualTo(640.25).Within(Tolerance));
            Assert.That(loadedAlpha.TotalEarned, Is.EqualTo(980.75).Within(Tolerance));
            Assert.That(loadedAlpha.TotalSpent, Is.EqualTo(340.50).Within(Tolerance));
            Assert.That(loadedAlpha.HandlingLevel, Is.EqualTo(3));
            Assert.That(loadedAlpha.SpeedLevel, Is.EqualTo(2));
            Assert.That(loadedAlpha.AccelerationLevel, Is.EqualTo(4));
            Assert.That(loadedAlpha.DoorsLevel, Is.EqualTo(1));
            Assert.That(loadedAlpha.ComfortLevel, Is.EqualTo(5));
            Assert.That(loadedAlpha.HornLevel, Is.EqualTo(2));
            Assert.That(loadedAlpha.OwnedCosmeticIds, Is.EqualTo(alphaData.OwnedCosmeticIds));
            Assert.That(loadedAlpha.EquippedPaintId, Is.EqualTo("PAINT_CANOVAS_BLUE"));
            Assert.That(loadedAlpha.EquippedAccessoryId, Is.EqualTo("ACC_LED_SIGN"));

            Assert.That(loadedAlpha.Stats.TotalShiftsCompleted, Is.EqualTo(7));
            Assert.That(loadedAlpha.Stats.TotalShiftsAbandoned, Is.EqualTo(1));
            Assert.That(loadedAlpha.Stats.TotalPassengersTransported, Is.EqualTo(165));
            Assert.That(loadedAlpha.Stats.TotalIncidents, Is.EqualTo(3));
            Assert.That(loadedAlpha.Stats.TotalEarnings, Is.EqualTo(980.75).Within(Tolerance));
            Assert.That(loadedAlpha.Stats.HighestReputation, Is.EqualTo(82.0).Within(Tolerance));
            Assert.That(loadedAlpha.Stats.LowestReputation, Is.EqualTo(44.0).Within(Tolerance));
            Assert.That(loadedAlpha.Stats.ObjectiveMetCount, Is.EqualTo(6));

            Assert.That(loadedAlpha.History.Length, Is.EqualTo(2));
            Assert.That(loadedAlpha.History[0].ShiftNumber, Is.EqualTo(1));
            Assert.That(loadedAlpha.History[0].DailyEventId, Is.EqualTo("NONE"));
            Assert.That(loadedAlpha.History[0].Earnings, Is.EqualTo(95.5).Within(Tolerance));
            Assert.That(loadedAlpha.History[0].WasAbandoned, Is.False);
            Assert.That(loadedAlpha.History[1].ShiftNumber, Is.EqualTo(2));
            Assert.That(loadedAlpha.History[1].DailyEventId, Is.EqualTo("RAIN"));
            Assert.That(loadedAlpha.History[1].WasAbandoned, Is.True);
            Assert.That(loadedAlpha.History[1].IncidentsCount, Is.EqualTo(1));

            // Round-trip de ajustes globales
            var customSettings = new SaveSettingsData
            {
                SchemaVersion = SaveSettingsData.CurrentSchemaVersion,
                MasterVolume = 0.75f,
                MusicVolume = 0.35f,
                SfxVolume = 0.90f,
                FullScreen = false,
                QualityLevelIndex = 1,
                CameraSensitivity = 1.65f,
                InverseSteering = true
            };
            repository.SaveSettings(customSettings);

            SaveSettingsData loadedSettings = repository.LoadSettings();
            Assert.That(loadedSettings.MasterVolume, Is.EqualTo(0.75f).Within(FloatTolerance));
            Assert.That(loadedSettings.MusicVolume, Is.EqualTo(0.35f).Within(FloatTolerance));
            Assert.That(loadedSettings.SfxVolume, Is.EqualTo(0.90f).Within(FloatTolerance));
            Assert.That(loadedSettings.FullScreen, Is.False);
            Assert.That(loadedSettings.QualityLevelIndex, Is.EqualTo(1));
            Assert.That(loadedSettings.CameraSensitivity, Is.EqualTo(1.65f).Within(FloatTolerance));
            Assert.That(loadedSettings.InverseSteering, Is.True);

            // Ordenación de ListProfiles() por fecha descendente y tie-break ordinal
            var betaData = new SaveGameData
            {
                ProfileId = "profile_beta",
                DriverName = "Mateo",
                LastSavedUtcIso = "2026-01-15T10:00:00.0000000Z",
                ShiftsCompleted = 12
            };
            var gammaData = new SaveGameData
            {
                ProfileId = "profile_gamma",
                DriverName = "Sofía",
                LastSavedUtcIso = "2026-01-05T09:00:00.0000000Z",
                ShiftsCompleted = 2
            };
            repository.SaveProfile(gammaData);
            repository.SaveProfile(betaData);

            // Tolerancia a archivos corruptos en Profiles/ y settings.json
            File.WriteAllText(Path.Combine(repository.ProfilesDirectory, "corrupt_file.json"), "{ invalid json !!");
            File.WriteAllText(Path.Combine(repository.ProfilesDirectory, "empty_file.json"), string.Empty);
            File.WriteAllText(Path.Combine(repository.ProfilesDirectory, "unsafe_id_inside.json"), "{\"ProfileId\":\"../bad\"}");
            File.WriteAllText(repository.SettingsFilePath, "{ broken_settings_json");

            IReadOnlyList<ProfileSlotSummary> summaries = repository.ListProfiles();
            Assert.That(summaries.Count, Is.EqualTo(3));
            Assert.That(summaries[0].ProfileId, Is.EqualTo("profile_beta"));
            Assert.That(summaries[1].ProfileId, Is.EqualTo("profile_alpha"));
            Assert.That(summaries[2].ProfileId, Is.EqualTo("profile_gamma"));
            Assert.That(summaries[1].WeekIndex, Is.EqualTo(2));
            Assert.That(summaries[1].DayOfWeekIndex, Is.EqualTo(3));

            Assert.That(repository.TryLoadProfile("corrupt_file", out SaveGameData corruptLoaded), Is.False);
            Assert.That(corruptLoaded, Is.Null);

            SaveSettingsData fallbackSettings = repository.LoadSettings();
            SaveSettingsData defaults = SaveSettingsData.CreateDefault();
            Assert.That(fallbackSettings.MasterVolume, Is.EqualTo(defaults.MasterVolume).Within(FloatTolerance));
            Assert.That(fallbackSettings.MusicVolume, Is.EqualTo(defaults.MusicVolume).Within(FloatTolerance));
            Assert.That(fallbackSettings.FullScreen, Is.EqualTo(defaults.FullScreen));
            Assert.That(fallbackSettings.QualityLevelIndex, Is.EqualTo(defaults.QualityLevelIndex));

            // Eliminación de perfil
            Assert.That(repository.DeleteProfile("profile_alpha"), Is.True);
            Assert.That(repository.ProfileExists("profile_alpha"), Is.False);
            Assert.That(repository.TryLoadProfile("profile_alpha", out _), Is.False);
            Assert.That(repository.DeleteProfile("profile_alpha"), Is.False);

            // Rechazo de ProfileId inseguro
            Assert.That(repository.ProfileExists("../hack"), Is.False);
            Assert.That(repository.TryLoadProfile("../hack", out SaveGameData unsafeLoaded), Is.False);
            Assert.That(unsafeLoaded, Is.Null);
            Assert.That(repository.DeleteProfile("../hack"), Is.False);

            var unsafeProfile = new SaveGameData
            {
                ProfileId = "../hack",
                DriverName = "Intruso"
            };
            Assert.Throws<ArgumentException>(() => repository.SaveProfile(unsafeProfile));
        }

        [Test]
        public void CareerManager_CreateLoadDeleteAndSettings_PersistsViaRepository()
        {
            CareerManager careerManager = CreateCareerManager();

            var changedCareers = new List<CareerState>();
            var savedDatas = new List<SaveGameData>();
            var savedSettings = new List<SaveSettingsData>();

            careerManager.OnCareerChanged += state => changedCareers.Add(state);
            careerManager.OnCareerSaved += data => savedDatas.Add(data);
            careerManager.OnSettingsChanged += settings => savedSettings.Add(settings);

            // Crear perfiles y verificar eventos
            CareerState first = careerManager.CreateProfile("carrera_1", "Ana Gómez", baseSeed: 101);
            Assert.That(first, Is.Not.Null);
            Assert.That(careerManager.HasActiveCareer, Is.True);
            Assert.That(careerManager.ActiveCareer, Is.SameAs(first));
            Assert.That(changedCareers.Count, Is.EqualTo(1));
            Assert.That(changedCareers[0], Is.SameAs(first));
            Assert.That(savedDatas.Count, Is.EqualTo(1));
            Assert.That(savedDatas[0].ProfileId, Is.EqualTo("carrera_1"));

            CareerState second = careerManager.CreateProfile("carrera_2", "Carlos Ruiz", baseSeed: 202);
            Assert.That(careerManager.ActiveCareer, Is.SameAs(second));
            Assert.That(changedCareers.Count, Is.EqualTo(2));
            Assert.That(savedDatas.Count, Is.EqualTo(2));
            Assert.That(savedDatas[1].ProfileId, Is.EqualTo("carrera_2"));

            // Listar perfiles disponibles
            IReadOnlyList<ProfileSlotSummary> profiles = careerManager.ListProfiles();
            Assert.That(profiles.Count, Is.EqualTo(2));

            // Recargar el primer perfil
            bool loaded = careerManager.LoadProfile("carrera_1");
            Assert.That(loaded, Is.True);
            Assert.That(careerManager.ActiveCareer, Is.Not.Null);
            Assert.That(careerManager.ActiveCareer.ProfileId, Is.EqualTo("carrera_1"));
            Assert.That(careerManager.ActiveCareer.DriverName, Is.EqualTo("Ana Gómez"));
            Assert.That(careerManager.ActiveCareer.BaseSeed, Is.EqualTo(101));
            Assert.That(changedCareers.Count, Is.EqualTo(3));
            Assert.That(savedDatas.Count, Is.EqualTo(2));

            Assert.That(careerManager.LoadProfile("no_existe"), Is.False);

            // Guardar ajustes globales y comprobar persistencia en nuevo CareerManager
            var updatedSettings = new SaveSettingsData
            {
                MasterVolume = 0.55f,
                MusicVolume = 0.25f,
                SfxVolume = 0.80f,
                FullScreen = false,
                QualityLevelIndex = 0,
                CameraSensitivity = 1.35f,
                InverseSteering = true
            };
            careerManager.ApplyAndSaveSettings(updatedSettings);

            Assert.That(savedSettings.Count, Is.EqualTo(1));
            Assert.That(savedSettings[0].MasterVolume, Is.EqualTo(0.55f).Within(FloatTolerance));
            Assert.That(careerManager.Settings.InverseSteering, Is.True);

            CareerManager reloadedManager = CreateCareerManager("ReloadedCareerManager");
            Assert.That(reloadedManager.Settings.MasterVolume, Is.EqualTo(0.55f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.MusicVolume, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.SfxVolume, Is.EqualTo(0.80f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.FullScreen, Is.False);
            Assert.That(reloadedManager.Settings.QualityLevelIndex, Is.EqualTo(0));
            Assert.That(reloadedManager.Settings.CameraSensitivity, Is.EqualTo(1.35f).Within(FloatTolerance));
            Assert.That(reloadedManager.Settings.InverseSteering, Is.True);
            Assert.That(reloadedManager.ListProfiles().Count, Is.EqualTo(2));

            // Eliminar perfil activo limpia ActiveCareer y emite OnCareerChanged(null)
            Assert.That(careerManager.DeleteProfile("carrera_1"), Is.True);
            Assert.That(careerManager.HasActiveCareer, Is.False);
            Assert.That(careerManager.ActiveCareer, Is.Null);
            Assert.That(changedCareers.Count, Is.EqualTo(4));
            Assert.That(changedCareers[3], Is.Null);
            Assert.That(careerManager.ListProfiles().Count, Is.EqualTo(1));
            Assert.That(careerManager.ListProfiles()[0].ProfileId, Is.EqualTo("carrera_2"));
            Assert.That(careerManager.DeleteProfile("carrera_1"), Is.False);
        }

        [Test]
        public void CareerManager_LoadMostRecentProfile_LoadsLatestSavedWhenNoActiveCareer()
        {
            CareerManager careerManager = CreateCareerManager();
            careerManager.CreateProfile("driver_old", "Conductor antiguo", baseSeed: 11);
            System.Threading.Thread.Sleep(10);
            careerManager.CreateProfile("driver_new", "Conductor reciente", baseSeed: 22);

            careerManager.SetActiveCareer(null, saveImmediately: false);
            Assert.That(careerManager.HasActiveCareer, Is.False);

            Assert.That(careerManager.LoadMostRecentProfile(), Is.True);
            Assert.That(careerManager.HasActiveCareer, Is.True);
            Assert.That(careerManager.ActiveCareer.ProfileId, Is.EqualTo("driver_new"));
        }

        [Test]
        public void ShiftSessionController_WithCareerManager_AutoSavesAndAdvancesCalendarWithoutDoubleCredit()
        {
            CareerManager careerManager = CreateCareerManager();
            CareerState career = careerManager.CreateProfile("driver_shift_1", "María López", baseSeed: 42);

            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(career.Calendar.CurrentShiftNumber, Is.EqualTo(1));
            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));

            int autoSaveCount = 0;
            careerManager.OnCareerSaved += _ => autoSaveCount++;

            var (session, _, _, _) = CreateSimulationRig(careerManager: careerManager, dailyEventId: "NONE");
            Assert.That(session.BoundCareer, Is.SameAs(career));
            Assert.That(session.EconomyProfile, Is.SameAs(career.Economy));

            session.StartShift();
            CompleteShift(session);

            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.HasEarningsResult, Is.True);
            Assert.That(session.LastEarningsResult.IsAbandoned, Is.False);
            Assert.That(session.LastEarningsResult.TotalEarnings, Is.GreaterThan(0.0));
            Assert.That(autoSaveCount, Is.EqualTo(1));

            // Calendario avanza a Week 1 Day 2 (TotalShiftsCompleted == 1) y el saldo no se abona por duplicado
            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(career.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(career.Calendar.DayOfWeekIndex, Is.EqualTo(2));
            Assert.That(career.Calendar.CurrentShiftNumber, Is.EqualTo(2));
            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(session.LastEarningsResult.TotalEarnings).Within(Tolerance));
            Assert.That(career.Economy.Wallet.TotalEarned, Is.EqualTo(session.LastEarningsResult.TotalEarnings).Within(Tolerance));
            Assert.That(career.CurrentReputation, Is.EqualTo(session.FinalEvaluation.NewReputation).Within(Tolerance));
            Assert.That(career.Stats.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(career.History.Count, Is.EqualTo(1));

            // Recargar desde disco con un nuevo CareerManager recupera exactamente el estado persistido
            CareerManager reloadedManager = CreateCareerManager("ReloadedCareerManager");
            Assert.That(reloadedManager.LoadProfile("driver_shift_1"), Is.True);

            CareerState reloaded = reloadedManager.ActiveCareer;
            Assert.That(reloaded, Is.Not.Null);
            Assert.That(reloaded.CurrentReputation, Is.EqualTo(career.CurrentReputation).Within(Tolerance));
            Assert.That(reloaded.Economy.Wallet.Balance, Is.EqualTo(session.LastEarningsResult.TotalEarnings).Within(Tolerance));
            Assert.That(reloaded.Economy.Wallet.TotalEarned, Is.EqualTo(session.LastEarningsResult.TotalEarnings).Within(Tolerance));
            Assert.That(reloaded.Calendar.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(reloaded.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(reloaded.Calendar.DayOfWeekIndex, Is.EqualTo(2));
            Assert.That(reloaded.Stats.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(reloaded.History.Count, Is.EqualTo(1));
            Assert.That(reloaded.History[0].ShiftNumber, Is.EqualTo(1));
            Assert.That(reloaded.History[0].WeekIndex, Is.EqualTo(1));
            Assert.That(reloaded.History[0].DayOfWeekIndex, Is.EqualTo(1));
            Assert.That(reloaded.History[0].DailyEventId, Is.EqualTo("NONE"));
            Assert.That(reloaded.History[0].Earnings, Is.EqualTo(session.LastEarningsResult.TotalEarnings).Within(Tolerance));
            Assert.That(reloaded.History[0].ReputationAfter, Is.EqualTo(career.CurrentReputation).Within(Tolerance));
            Assert.That(reloaded.History[0].WasAbandoned, Is.False);
        }

        [Test]
        public void ShiftSessionController_WithCareerManager_AbandonShiftPersistsPenaltyAndAdvancesCalendar()
        {
            CareerManager careerManager = CreateCareerManager();
            CareerState career = careerManager.CreateProfile("driver_abandon_1", "Pedro Sánchez", baseSeed: 42);
            double initialReputation = career.CurrentReputation;

            int autoSaveCount = 0;
            careerManager.OnCareerSaved += _ => autoSaveCount++;

            var (session, _, _, _) = CreateSimulationRig(careerManager: careerManager, dailyEventId: "NONE");
            session.StartShift();
            session.AbandonShift();

            Assert.That(autoSaveCount, Is.EqualTo(1));
            Assert.That(session.HasEarningsResult, Is.True);
            Assert.That(session.LastEarningsResult.IsAbandoned, Is.True);
            Assert.That(session.LastEarningsResult.TotalEarnings, Is.EqualTo(0.0).Within(Tolerance));

            // GUA-03: saldo sigue a 0, calendario avanza al día siguiente y la penalización de reputación se aplica
            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(career.Calendar.CurrentShiftNumber, Is.EqualTo(2));
            Assert.That(career.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(career.Calendar.DayOfWeekIndex, Is.EqualTo(2));
            Assert.That(career.Stats.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(career.Stats.TotalShiftsAbandoned, Is.EqualTo(1));
            Assert.That(career.CurrentReputation, Is.LessThan(initialReputation));
            Assert.That(career.CurrentReputation, Is.EqualTo(session.CurrentReputation).Within(Tolerance));
            Assert.That(career.History.Count, Is.EqualTo(1));
            Assert.That(career.History[0].WasAbandoned, Is.True);
            Assert.That(career.History[0].ShiftNumber, Is.EqualTo(1));
            Assert.That(career.History[0].Earnings, Is.EqualTo(0.0).Within(Tolerance));

            // Recargar desde disco y comprobar persistencia de penalización y del avance de calendario
            CareerManager reloadedManager = CreateCareerManager("ReloadedCareerManager");
            Assert.That(reloadedManager.LoadProfile("driver_abandon_1"), Is.True);

            CareerState reloaded = reloadedManager.ActiveCareer;
            Assert.That(reloaded.Economy.Wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(reloaded.Calendar.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(reloaded.Calendar.CurrentShiftNumber, Is.EqualTo(2));
            Assert.That(reloaded.Stats.TotalShiftsAbandoned, Is.EqualTo(1));
            Assert.That(reloaded.CurrentReputation, Is.LessThan(initialReputation));
            Assert.That(reloaded.CurrentReputation, Is.EqualTo(career.CurrentReputation).Within(Tolerance));
            Assert.That(reloaded.History.Count, Is.EqualTo(1));
            Assert.That(reloaded.History[0].WasAbandoned, Is.True);
        }

        [Test]
        public void ShiftSummaryUI_And_StartShiftPromptUI_DisplayCareerCalendarInfo()
        {
            CareerManager careerManager = CreateCareerManager();
            careerManager.CreateProfile("driver_ui_1", "Elena Torres", baseSeed: 42);

            var (session, _, _, _) = CreateSimulationRig(careerManager: careerManager, dailyEventId: "NONE");

            // 1. StartShiftPromptUI con _dailyEventText dedicado y fallback a _promptText
            var promptGo = new GameObject("StartShiftPromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();

            GameObject promptPanel = CreatePanelObject("PromptPanel");
            TMP_Text promptText = CreateTmpTextObject("PromptText");
            Button startButton = CreateButtonObject("StartButton");
            TMP_Text promptEventText = CreateTmpTextObject("PromptDailyEventText");

            promptUI.SetReferences(
                session,
                promptPanel,
                promptText,
                startButton,
                dailyEventText: promptEventText);

            Assert.That(promptEventText.text, Does.Contain("Semana 1"));
            Assert.That(promptEventText.text, Does.Contain("Jornada 1/260"));
            Assert.That(promptEventText.text, Does.Contain("Evento del día:"));
            Assert.That(promptText.text, Does.Contain("LÍNEA CAMPUS"));

            promptUI.SetDailyEventText(null);
            Assert.That(promptText.text, Does.Contain("LÍNEA CAMPUS"));
            Assert.That(promptText.text, Does.Contain("Semana 1"));
            Assert.That(promptText.text, Does.Contain("Jornada 1/260"));
            Assert.That(promptText.text, Does.Contain("Evento del día:"));

            // 2. ShiftSummaryUI actualiza _calendarText al llamar ShowSummary(...)
            var summaryGo = new GameObject("ShiftSummaryUI");
            _createdObjects.Add(summaryGo);
            var summaryUI = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject summaryPanel = CreatePanelObject("SummaryPanel");
            TMP_Text titleText = CreateTmpTextObject("TitleText");
            TMP_Text passengersText = CreateTmpTextObject("PassengersText");
            TMP_Text incidentsText = CreateTmpTextObject("IncidentsText");
            TMP_Text reputationText = CreateTmpTextObject("ReputationText");
            TMP_Text calendarText = CreateTmpTextObject("CalendarText");
            Button continueBtn = CreateButtonObject("ContinueButton");

            summaryUI.SetReferences(
                session,
                summaryPanel,
                titleText,
                passengersText,
                incidentsText,
                reputationText,
                continueBtn);
            summaryUI.SetCalendarText(calendarText);

            var initialEval = new ReputationEvaluation(0.0, 0.0, 0.0, 0.0, 50.0, 50.0);
            summaryUI.ShowSummary(
                initialEval,
                session.Passengers.GetSummary(),
                session.Incidents.Tally,
                abandoned: false);

            Assert.That(summaryUI.IsVisible, Is.True);
            Assert.That(calendarText.text, Does.Contain("Semana 1"));
            Assert.That(calendarText.text, Does.Contain("Lunes"));
            Assert.That(calendarText.text, Does.Contain("Jornada 1/260"));

            // Tras completar la jornada, el calendario mostrado refleja el avance a Jornada 2/260
            session.StartShift();
            CompleteShift(session);

            Assert.That(calendarText.text, Does.Contain("Semana 1"));
            Assert.That(calendarText.text, Does.Contain("Martes"));
            Assert.That(calendarText.text, Does.Contain("Jornada 2/260"));
        }

        private static void CompleteShift(ShiftSessionController session)
        {
            double fullShiftRealSeconds = (session.Clock.Schedule.DurationGameMinutes / session.GameplayTuning.Shift.GameMinutesPerRealSecond) + 20.0;
            session.Clock.Advance(fullShiftRealSeconds);
        }
    }
}
