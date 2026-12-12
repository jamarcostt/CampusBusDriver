using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el HUD cooperativo de pantalla dividida (sincronizacion espejo de paneles,
    /// proxima parada por jugador, velocimetros, indicadores y minimapas alternados) y el
    /// resumen de jornada cooperativo frente al individual. Sin escenas salvo el test final
    /// de categoria Scene.
    /// </summary>
    [TestFixture]
    public sealed class CoopHudAndSummaryRuntimeTests
    {
        private InputTestFixture _inputFixture;
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Object> _createdAssets = new List<Object>();
        private readonly List<Gamepad> _createdGamepads = new List<Gamepad>();
        private CoopRuntimeRig _rig;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();

            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_rig != null)
            {
                DetachRigDeviceChange(_rig);

                if (_rig.Player2Camera != null)
                {
                    _rig.Player2Camera.gameObject.SetActive(false);
                    Object.DestroyImmediate(_rig.Player2Camera.gameObject);
                }

                if (_rig.Player2Bus != null)
                {
                    _rig.Player2Bus.gameObject.SetActive(false);
                    Object.DestroyImmediate(_rig.Player2Bus.gameObject);
                }

                _rig = null;
            }

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = _createdAssets.Count - 1; i >= 0; i--)
            {
                if (_createdAssets[i] != null)
                {
                    Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();

            for (int i = _createdGamepads.Count - 1; i >= 0; i--)
            {
                if (_createdGamepads[i] != null && _createdGamepads[i].added)
                {
                    InputSystem.RemoveDevice(_createdGamepads[i]);
                }
            }
            _createdGamepads.Clear();

            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            _inputFixture.TearDown();
        }

        // ------------------------------------------------------------------
        // Caso 1: layout cooperativo de pantalla dividida
        // ------------------------------------------------------------------

        [Test]
        public void CoopHudLayout_BuildsSplitScreenPanels_DividerAnchorsAndShiftInfo()
        {
            CoopSessionFixture coop = CreateCoopSession("Layout");
            ShiftSessionController session = coop.Session;
            SyntheticHud hud = CreateSyntheticHud(session);

            Assert.That(hud.Hud.TrySetupCoopHudLayout(), Is.True);
            Assert.That(hud.Hud.IsCoopLayoutActive, Is.True);

            // Divisor vertical en la mitad exacta de la pantalla.
            GameObject divider = hud.Hud.CoopDividerObject;
            Assert.That(divider, Is.Not.Null);
            Assert.That(divider.activeSelf, Is.True);
            RectTransform dividerRect = divider.GetComponent<RectTransform>();
            Assert.That(dividerRect, Is.Not.Null);
            Assert.That(dividerRect.anchorMin.x, Is.EqualTo(0.5f).Within(0.0001f));

            // Paneles de proxima parada por jugador.
            Assert.That(hud.Root.transform.Find("Panel_NextStop_P1"), Is.Not.Null);
            Assert.That(hud.Root.transform.Find("Panel_NextStop_P2"), Is.Not.Null);
            Assert.That(hud.Hud.CoopNextStopP1Text, Is.Not.Null);
            Assert.That(hud.Hud.CoopNextStopP2Text, Is.Not.Null);

            // Cabeceras heredadas ocultas en cooperativo.
            Assert.That(hud.NextStopHeader.gameObject.activeSelf, Is.False);
            Assert.That(hud.StopRequestedPilot.gameObject.activeSelf, Is.False);

            hud.Hud.RefreshAll();

            int p1Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1);
            int p2Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player2);
            string p1Code = session.Route.GetStop(p1Next).Id;
            string p2Code = session.Route.GetStop(p2Next).Id;

            Assert.That(hud.Hud.CoopNextStopP1Text.text, Is.EqualTo(p1Code));
            Assert.That(hud.Hud.CoopNextStopP2Text.text, Is.EqualTo(p2Code));
            Assert.That(hud.Hud.CoopNextStopP1Text.text, Does.Not.Contain("PARADA"));
            Assert.That(hud.Hud.CoopNextStopP2Text.text, Does.Not.Contain("PARADA"));

            // Velocimetros anclados a cada mitad inferior.
            RectTransform p1SpeedRect = hud.SpeedPanel.GetComponent<RectTransform>();
            RectTransform p2SpeedRect = hud.Root.transform.Find("Panel_Speedometer_P2").GetComponent<RectTransform>();
            Assert.That(p1SpeedRect.anchorMin, Is.EqualTo(new Vector2(0f, 0f)));
            Assert.That(p2SpeedRect.anchorMin, Is.EqualTo(new Vector2(1f, 0f)));

            // Indicadores ordenados verticalmente Stress -> Passengers -> Doors -> Horn -> SpeedLimiter.
            Transform p1Status = hud.StatusPanel.transform;
            Transform p2Status = hud.Root.transform.Find("Panel_StatusIndicators_P2");
            Assert.That(p2Status, Is.Not.Null);
            AssertIndicatorOrder(p1Status);
            AssertIndicatorOrder(p2Status);

            // Panel_ShiftInfo con etiqueta cooperativa y ancho ampliado.
            Assert.That(hud.InfoRemainingStops.text,
                Is.EqualTo("Paradas restantes: P1: 22 | P2: 22"));
            Assert.That(hud.InfoRemainingStops.rectTransform.sizeDelta.x, Is.GreaterThanOrEqualTo(420f));

            PassengerSpawnPlan expectedWave = PassengerSpawnPlanner.Create(
                session.Route,
                session.GameplayTuning.Passengers,
                session.DaySeed,
                session.ActiveDailyEvent.PassengerDemandMultiplier * session.ActiveScheduleModifiers.PassengerDemandMultiplier,
                outboundEndStopIndex: 12);
            Assert.That(session.PassengerObjective, Is.EqualTo(expectedWave.Objective * 2));
            Assert.That(hud.InfoPassengers.text,
                Is.EqualTo($"Pasajeros: 0 / {session.PassengerObjective}"));
        }

        [Test]
        public void CoopHud_Player2SpeedGearAndPassengersReflectPlayer2_WithoutOverwritingPlayer1()
        {
            CoopSessionFixture coop = CreateCoopSession("SpeedGear");
            ShiftSessionController session = coop.Session;
            SyntheticHud hud = CreateSyntheticHud(session);

            Assert.That(hud.Hud.TrySetupCoopHudLayout(), Is.True);

            // Transporte combinado (P1 y P2) sobre el objetivo doble.
            Assert.That(TransportPassengers(session, CoopPlayerSlot.Player1, 1), Is.EqualTo(1));
            Assert.That(TransportPassengers(session, CoopPlayerSlot.Player2, 1), Is.EqualTo(1));

            // Un pasajero de P2 queda a bordo para el indicador circular.
            int p2Origin = FindStopWithWaiting(session);
            Assert.That(session.CoopPassengers.BoardOne(CoopPlayerSlot.Player2, p2Origin), Is.True);
            Assert.That(session.GetPlayerOnBoardCount(CoopPlayerSlot.Player2), Is.EqualTo(1));

            hud.Hud.RefreshAll();

            Assert.That(hud.InfoPassengers.text,
                Is.EqualTo($"Pasajeros: 2 / {session.PassengerObjective}"));
            Assert.That(hud.InfoRemainingStops.text,
                Is.EqualTo("Paradas restantes: P1: 22 | P2: 22"));

            TMP_Text player2Passengers = hud.Hud.Player2PassengersCircleText;
            Assert.That(player2Passengers, Is.Not.Null);
            int capacity = session.GameplayTuning.Passengers.BusCapacity;
            Assert.That(player2Passengers.text, Is.EqualTo($"1/{capacity}"));

            // Velocidad y marcha distintas por jugador; P1 no debe sobrescribirse.
            SetBusSpeed(coop.Player1Bus, 20f);
            SetBusSpeed(coop.Player2Bus, 45f);
            coop.Player1Bus.Transmission.SetMode(CampusBusDriver.Core.Powertrain.TransmissionMode.Neutral);
            coop.Player2Bus.Transmission.SetMode(CampusBusDriver.Core.Powertrain.TransmissionMode.Drive);

            InvokePrivate(hud.Hud, "UpdateCoopHud");

            Assert.That(hud.Hud.Player2SpeedValueText, Is.Not.Null);
            Assert.That(hud.Hud.Player2GearText, Is.Not.Null);
            Assert.That(hud.Hud.Player2SpeedValueText.text,
                Is.EqualTo(Mathf.RoundToInt(coop.Player2Bus.CurrentSpeedKmh).ToString(CultureInfo.InvariantCulture)));
            Assert.That(hud.Hud.Player2SpeedValueText.text, Is.EqualTo("45"));
            Assert.That(hud.Hud.Player2GearText.text, Is.EqualTo("1"));

            Assert.That(hud.Player1SpeedValue.text, Is.EqualTo("20"),
                "El velocimetro de P1 no debe ser sobrescrito por P2.");
            Assert.That(hud.Player1Gear.text, Is.EqualTo("N"));
        }

        [Test]
        public void CoopHud_NextStopBorderUsesPerPlayerStopRequestedState()
        {
            CoopSessionFixture coop = CreateCoopSession("NextStopBorder");
            ShiftSessionController session = coop.Session;
            SyntheticHud hud = CreateSyntheticHud(session);

            Assert.That(hud.Hud.TrySetupCoopHudLayout(), Is.True);
            hud.Hud.RefreshAll();

            CampusUiThemeAsset theme = hud.Hud.Theme;

            // En reposo ambos bordes granito.
            Assert.That(hud.Hud.CoopNextStopP1Border.color, Is.EqualTo(theme.BorderGranite));
            Assert.That(hud.Hud.CoopNextStopP2Border.color, Is.EqualTo(theme.BorderGranite));
            Assert.That(session.IsPlayerStopRequestedActive(CoopPlayerSlot.Player2), Is.False);

            // P1 embarca un pasajero y se le marca fuera de parada durante mas de 2 s.
            int origin = FindStopWithWaiting(session);
            Assert.That(session.CoopPassengers.BoardOne(CoopPlayerSlot.Player1, origin), Is.True);
            int destination = FindOnBoardStop(session, CoopPlayerSlot.Player1);
            Assert.That(destination, Is.GreaterThanOrEqualTo(0));

            int stopCount = session.Route.StopCount;
            int previousStop = (destination - 1 + stopCount) % stopCount;
            session.CoopRoute.GetProgress(CoopPlayerSlot.Player1).AdvanceToStop(previousStop);
            Assert.That(session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1), Is.EqualTo(destination));

            SetPlayerSecondsSinceLeftStop(session, CoopPlayerSlot.Player1, 3f);

            Assert.That(session.IsPlayerStopRequestedActive(CoopPlayerSlot.Player1), Is.True);
            Assert.That(session.IsPlayerStopRequestedActive(CoopPlayerSlot.Player2), Is.False);

            InvokePrivate(hud.Hud, "UpdateCoopHud");

            Assert.That(hud.Hud.CoopNextStopP1Border.color, Is.EqualTo(theme.AlertRed));
            Assert.That(hud.Hud.CoopNextStopP2Border.color, Is.EqualTo(theme.BorderGranite));
            Assert.That(hud.Hud.CoopNextStopP1Text.text,
                Is.EqualTo(session.Route.GetStop(destination).Id));

            // Al entrar en reposo el borde de P1 vuelve a granito.
            SetPlayerSecondsSinceLeftStop(session, CoopPlayerSlot.Player1, 0f);
            Assert.That(session.IsPlayerStopRequestedActive(CoopPlayerSlot.Player1), Is.False);

            InvokePrivate(hud.Hud, "UpdateCoopHud");

            Assert.That(hud.Hud.CoopNextStopP1Border.color, Is.EqualTo(theme.BorderGranite));
        }

        [Test]
        public void CoopHud_RepositionPromptsSplitByPlayerHalf_AndFollowStuckState()
        {
            CoopSessionFixture coop = CreateCoopSession("Reposition");
            ShiftSessionController session = coop.Session;
            SyntheticHud hud = CreateSyntheticHud(session);

            Assert.That(hud.Hud.TrySetupCoopHudLayout(), Is.True);
            hud.Hud.RefreshAll();

            CanvasGroup player1Group = hud.RepositionGroup;
            CanvasGroup player2Group = hud.Hud.Player2RepositionPromptGroup;
            Assert.That(player1Group, Is.Not.Null);
            Assert.That(player2Group, Is.Not.Null);

            RectTransform player1Rect = player1Group.GetComponent<RectTransform>();
            RectTransform player2Rect = player2Group.GetComponent<RectTransform>();
            Assert.That(player1Rect.anchorMin.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(player1Rect.anchorMax.x, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(player2Rect.anchorMin.x, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(player2Rect.anchorMax.x, Is.EqualTo(1f).Within(0.0001f));

            // En reposo ambas notificaciones ocultas.
            Assert.That(player1Group.gameObject.activeSelf, Is.False);
            Assert.That(player2Group.gameObject.activeSelf, Is.False);

            ForceBusStuck(coop.Player1Bus);
            Assert.That(coop.Player1Bus.IsStuck, Is.True);

            InvokePrivate(hud.Hud, "UpdateCoopHud");

            Assert.That(player1Group.gameObject.activeSelf, Is.True);
            Assert.That(player2Group.gameObject.activeSelf, Is.False);

            GetStuckDetector(coop.Player1Bus).Reset();
            Assert.That(coop.Player1Bus.IsStuck, Is.False);

            InvokePrivate(hud.Hud, "UpdateCoopHud");

            Assert.That(player1Group.gameObject.activeSelf, Is.False);
            Assert.That(player2Group.gameObject.activeSelf, Is.False);
        }

        // ------------------------------------------------------------------
        // Caso 2: minimapas alternados 14 Hz y GPS por jugador
        // ------------------------------------------------------------------

        [Test]
        public void CoopMinimaps_ConfigureForCoopPlayer_SetsSlotParityFrequencyGpsAndRebuildsBlips()
        {
            CoopSessionFixture coop = CreateCoopSession("Minimaps");
            ShiftSessionController session = coop.Session;

            // Un ancla de trafico nula es suficiente: la rama de llegada no consulta el grafo.
            var trafficAnchorGo = Track(new GameObject("TrafficAnchor_Minimaps"));
            TrafficNetworkSceneAnchor trafficAnchor = trafficAnchorGo.AddComponent<TrafficNetworkSceneAnchor>();

            var p1Target = Track(new GameObject("MinimapTarget_P1"));
            var p2Target = Track(new GameObject("MinimapTarget_P2"));
            p1Target.transform.position = new Vector3(0f, 0f, 0f);
            p2Target.transform.position = new Vector3(200f, 0f, 0f);

            MinimapController p1Minimap = CreateMinimapController("Minimap_P1", p1Target.transform, session, trafficAnchor);
            MinimapController p2Minimap = CreateMinimapController("Minimap_P2", p2Target.transform, session, trafficAnchor);

            var p1RenderTexture = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32);
            p1RenderTexture.Create();
            _createdAssets.Add(p1RenderTexture);

            var p2RenderTexture = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32);
            p2RenderTexture.Create();
            _createdAssets.Add(p2RenderTexture);

            p1Minimap.ConfigureForCoopPlayer(
                CoopPlayerSlot.Player1,
                p1Target.transform,
                p1Minimap.MinimapCamera,
                p1RenderTexture,
                14f,
                0);
            p2Minimap.ConfigureForCoopPlayer(
                CoopPlayerSlot.Player2,
                p2Target.transform,
                p2Minimap.MinimapCamera,
                p2RenderTexture,
                14f,
                1,
                ownsRenderTexture: true);

            Assert.That(p1Minimap.IsCoopMode, Is.True);
            Assert.That(p1Minimap.CoopSlot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(p1Minimap.RenderFrameParity, Is.EqualTo(0));
            Assert.That(p1Minimap.RenderFrequencyHz, Is.EqualTo(14f).Within(0.0001f));

            Assert.That(p2Minimap.IsCoopMode, Is.True);
            Assert.That(p2Minimap.CoopSlot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(p2Minimap.RenderFrameParity, Is.EqualTo(1));
            Assert.That(p2Minimap.RenderFrequencyHz, Is.EqualTo(14f).Within(0.0001f));

            // GPS por franja: cada minimapa debe resolver el proximo destino de su jugador.
            int p1Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1);
            int p2Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player2);
            Assert.That(p1Next, Is.Not.EqualTo(p2Next));

            StopZoneTrigger p1Trigger = CreateStopTrigger(p1Next, p1Target.transform.position + new Vector3(0f, 0f, 5f));
            StopZoneTrigger p2Trigger = CreateStopTrigger(p2Next, p2Target.transform.position + new Vector3(0f, 0f, 5f));

            AddGpsTrigger(p1Minimap, p1Next, p1Trigger);
            AddGpsTrigger(p2Minimap, p2Next, p2Trigger);

            InvokePrivate(
                p1Minimap,
                "UpdateGpsRoute",
                p1Target.transform.position,
                p1Target.transform.forward,
                0f);
            InvokePrivate(
                p2Minimap,
                "UpdateGpsRoute",
                p2Target.transform.position,
                p2Target.transform.forward,
                0f);

            Assert.That(GetPrivateField(p1Minimap, "_lastGpsStopIndex"), Is.EqualTo(p1Next),
                "El GPS de P1 debe usar GetPlayerNextExpectedStopIndex(Player1).");
            Assert.That(GetPrivateField(p2Minimap, "_lastGpsStopIndex"), Is.EqualTo(p2Next),
                "El GPS de P2 debe usar GetPlayerNextExpectedStopIndex(Player2).");

            // RebuildStopBlips no debe acumular blips huerfanos en cada reconstruccion.
            RebuildAndAssertBlips(p1Minimap, "Minimap_P1");
            RebuildAndAssertBlips(p2Minimap, "Minimap_P2");

            // Paridad de frame: el render solo ocurre cuando (frameCount & 1) coincide.
            AssertRenderParity(p1Minimap, p1Target.transform, 0);
            AssertRenderParity(p2Minimap, p2Target.transform, 1);
        }

        // ------------------------------------------------------------------
        // Caso 3: resumen cooperativo frente a individual
        // ------------------------------------------------------------------

        [Test]
        public void ShiftSummaryUI_Coop_UsesCombinedPassengersBreakdownStressAndDualCameraMenu()
        {
            CoopSessionFixture coop = CreateCoopSession("SummaryCoop");
            ShiftSessionController session = coop.Session;

            // Pasajeros combinados: uno transportado por cada jugador.
            Assert.That(TransportPassengers(session, CoopPlayerSlot.Player1, 1), Is.EqualTo(1));
            Assert.That(TransportPassengers(session, CoopPlayerSlot.Player2, 1), Is.EqualTo(1));

            // Estrés efectivo: P2 en zona roja con 3 s acumulados, P1 a cero.
            StressMeter player2Stress = GetPlayerStressMeter(session, CoopPlayerSlot.Player2);
            player2Stress.ApplyIncrease(100.0);
            player2Stress.Advance(3.0, false);
            Assert.That(session.GetEffectiveFinalStress(), Is.GreaterThan(0.0));
            Assert.That(session.GetEffectiveRedZoneStressSeconds(), Is.GreaterThanOrEqualTo(3.0));

            // Desglose cooperativo sembrado (API publica/reflexion).
            SeedCoopBreakdown(session, 7, 2, 1, 5, 0, 3);

            CameraFollow player1Camera = coop.Player1Camera;
            CameraFollow player2Camera = coop.Player2Camera;
            Assert.That(player1Camera, Is.Not.Null);
            Assert.That(player2Camera, Is.Not.Null);

            ShiftSummaryUI summary = CreateShiftSummary(
                session,
                player1Camera,
                out TMP_Text passengersText,
                out TMP_Text passengersBigText,
                out TMP_Text stressSummaryText,
                out TMP_Text stressValueText,
                out TMP_Text redZoneValueText,
                out TMP_Text coopBreakdownText);

            ShiftPassengerSummary combined = session.GetActivePassengerSummary();
            Assert.That(combined.Transported, Is.EqualTo(2));

            // Ruta de finalizacion de jornada.
            var evaluation = new ReputationEvaluation(0.0, 0.0, 0.0, 0.0, 50.0, 50.0);
            InvokePrivate(summary, "HandleShiftFinished", evaluation);

            Assert.That(summary.IsVisible, Is.True);
            Assert.That(player1Camera.IsMenuOpen, Is.True);
            Assert.That(player2Camera.IsMenuOpen, Is.True);

            AssertSummaryFields(
                session,
                passengersText,
                passengersBigText,
                stressSummaryText,
                stressValueText,
                redZoneValueText,
                coopBreakdownText,
                combined.Transported,
                combined.Objective);

            // Ruta de abandono: reutiliza el resumen combinado y el desglose.
            summary.ShowSummaryForAbandonment();

            AssertSummaryFields(
                session,
                passengersText,
                passengersBigText,
                stressSummaryText,
                stressValueText,
                redZoneValueText,
                coopBreakdownText,
                combined.Transported,
                combined.Objective);

            // OnContinueClicked debe liberar ambas camaras.
            Assert.That(player1Camera.IsMenuOpen, Is.True);
            Assert.That(player2Camera.IsMenuOpen, Is.True);

            InvokeOnContinueClickedSafely(summary);

            Assert.That(player1Camera.IsMenuOpen, Is.False);
            Assert.That(player2Camera.IsMenuOpen, Is.False);
        }

        [Test]
        public void ShiftSummaryUI_SinglePlayerWithoutBreakdown_HidesCoopBreakdown()
        {
            ShiftSessionController session = CreateSinglePlayerSession();

            var summaryGo = Track(new GameObject("ShiftSummary_SinglePlayer"));
            ShiftSummaryUI summary = summaryGo.AddComponent<ShiftSummaryUI>();
            GameObject panel = Track(new GameObject("Panel_ShiftSummary_SP", typeof(RectTransform)));
            TMP_Text passengersText = CreateUiText("Text_Passengers", panel.transform, 18f);
            TMP_Text coopBreakdown = CreateUiText("Text_CoopBreakdown", panel.transform, 18f, "P1: 1 pas. (+0 extra) \u00B7 0 inc.");
            coopBreakdown.gameObject.SetActive(true);

            summary.SetReferences(session, panel, null, passengersText, null, null, null, null);
            SetSerializedField(summary, "_coopBreakdownText", coopBreakdown);

            Assert.That(session.HasCoopBreakdown, Is.False);

            summary.ShowSummaryForAbandonment();

            Assert.That(summary.IsVisible, Is.True);
            Assert.That(coopBreakdown.gameObject.activeSelf, Is.False,
                "En 1J el desglose cooperativo debe quedar oculto.");
            Assert.That(passengersText.text, Does.Not.Contain("P1:"));
            Assert.That(passengersText.text, Does.Contain("Pasajeros transportados: 0"));
            Assert.That(session.GetEffectiveFinalStress(), Is.EqualTo(session.CurrentStress).Within(1e-9));
        }

        // ------------------------------------------------------------------
        // Caso 4: escena real (ligero)
        // ------------------------------------------------------------------

        [Test, Category("Scene")]
        public void IntegratedScene_RealHudPanelsExist_AndCoopSetupDoesNotThrow()
        {
            const string scenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
            Scene scene = OpenSceneForInspection(scenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "No se pudo abrir CaceresCampusIntegrated.");

                Transform canvasTf = FindTransformByPathInScene(scene, "Canvas_HUD");
                Assert.That(canvasTf, Is.Not.Null, "Falta Canvas_HUD en CaceresCampusIntegrated.");

                Assert.That(FindTransformByPathInScene(scene, "Canvas_HUD/Panel_ShiftInfo"), Is.Not.Null);
                Assert.That(
                    FindTransformByPathInScene(scene, "Canvas_HUD/Panel_NextStop") ??
                    FindTransformByPathInScene(scene, "Canvas_HUD/Panel_NextStopLed"),
                    Is.Not.Null,
                    "Falta un panel de proxima parada en Canvas_HUD.");
                Assert.That(
                    FindTransformByPathInScene(scene, "Canvas_HUD/Panel_ArcSpeedometer") ??
                    FindTransformByPathInScene(scene, "Canvas_HUD/Panel_Speedometer"),
                    Is.Not.Null,
                    "Falta un panel de velocimetro en Canvas_HUD.");
                Assert.That(FindTransformByPathInScene(scene, "Canvas_HUD/Panel_StatusIndicators"), Is.Not.Null);
                Assert.That(FindTransformByPathInScene(scene, "Canvas_HUD/Panel_Minimap"), Is.Not.Null);
                Assert.That(FindTransformByPathInScene(scene, "Canvas_HUD/Panel_RepositionNotification"), Is.Not.Null);
                Assert.That(FindTransformByPathInScene(scene, "Canvas_HUD/Panel_ShiftSummary"), Is.Not.Null);

                DrivingHUDController hud = canvasTf.GetComponent<DrivingHUDController>();
                Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en Canvas_HUD.");

                Assert.DoesNotThrow(() => hud.TrySetupCoopHudLayout(),
                    "TrySetupCoopHudLayout no debe lanzar con la jerarquia real.");

                Assert.That(hud.SessionController ?? FindComponentInScene<ShiftSessionController>(scene), Is.Not.Null);
                Assert.That(hud.BusController ?? FindComponentInScene<BusController>(scene), Is.Not.Null);
                Assert.That(hud.DoorController ?? FindComponentInScene<BusDoorController>(scene), Is.Not.Null);
            }
            finally
            {
                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        // ------------------------------------------------------------------
        // Helpers de resumen cooperativo
        // ------------------------------------------------------------------

        private static void AssertSummaryFields(
            ShiftSessionController session,
            TMP_Text passengersText,
            TMP_Text passengersBigText,
            TMP_Text stressSummaryText,
            TMP_Text stressValueText,
            TMP_Text redZoneValueText,
            TMP_Text coopBreakdownText,
            int expectedTransported,
            int expectedObjective)
        {
            Assert.That(passengersBigText, Is.Not.Null);
            Assert.That(passengersBigText.text, Is.EqualTo(expectedTransported.ToString(CultureInfo.InvariantCulture)));

            Assert.That(passengersText, Is.Not.Null);
            Assert.That(passengersText.text,
                Does.StartWith($"Pasajeros transportados: {expectedTransported} / {expectedObjective}"));

            Assert.That(coopBreakdownText, Is.Not.Null);
            Assert.That(coopBreakdownText.gameObject.activeSelf, Is.True,
                "El desglose cooperativo debe mostrarse cuando hay breakdown.");
            Assert.That(coopBreakdownText.text, Does.Contain("P1: 7 pas. (+2 extra) \u00B7 1 inc."));
            Assert.That(coopBreakdownText.text, Does.Contain("P2: 5 pas. (+0 extra) \u00B7 3 inc."));

            double effectiveStress = session.GetEffectiveFinalStress();
            double effectiveRedZone = session.GetEffectiveRedZoneStressSeconds();

            Assert.That(stressSummaryText, Is.Not.Null);
            Assert.That(stressSummaryText.text, Is.EqualTo(string.Format(
                CultureInfo.InvariantCulture,
                "Estrés final: {0:F1} / 100 (Zona roja: {1:F1} s)",
                effectiveStress,
                effectiveRedZone)));

            Assert.That(stressValueText, Is.Not.Null);
            Assert.That(stressValueText.text, Is.EqualTo(string.Format(
                CultureInfo.InvariantCulture,
                "{0:F0} %",
                effectiveStress)));

            Assert.That(redZoneValueText, Is.Not.Null);
            int totalSeconds = Mathf.Max(0, (int)Math.Floor(effectiveRedZone));
            Assert.That(redZoneValueText.text, Is.EqualTo(string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1:00}",
                totalSeconds / 60,
                totalSeconds % 60)));
        }

        private ShiftSummaryUI CreateShiftSummary(
            ShiftSessionController session,
            CameraFollow player1Camera,
            out TMP_Text passengersText,
            out TMP_Text passengersBigText,
            out TMP_Text stressSummaryText,
            out TMP_Text stressValueText,
            out TMP_Text redZoneValueText,
            out TMP_Text coopBreakdownText)
        {
            var summaryGo = Track(new GameObject("ShiftSummary_Coop"));
            ShiftSummaryUI summary = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject panel = Track(new GameObject("Panel_ShiftSummary", typeof(RectTransform)));
            GameObject ticket = CreateUiObject("Card_ShiftSummaryTicket", panel.transform);

            passengersText = CreateUiText("Text_Passengers", ticket.transform, 18f);
            passengersBigText = CreateUiText("Text_PassengersBig", ticket.transform, 48f);
            stressSummaryText = CreateUiText("Text_StressSummary", ticket.transform, 18f);
            stressValueText = CreateUiText("Text_StressValue", ticket.transform, 18f);
            redZoneValueText = CreateUiText("Text_RedZoneValue", ticket.transform, 18f);
            coopBreakdownText = CreateUiText("Text_CoopBreakdown", ticket.transform, 18f);

            summary.SetReferences(session, panel, null, passengersText, null, null, null, player1Camera);
            SetSerializedField(summary, "_passengersBigText", passengersBigText);
            SetSerializedField(summary, "_stressSummaryText", stressSummaryText);
            SetSerializedField(summary, "_stressValueText", stressValueText);
            SetSerializedField(summary, "_redZoneValueText", redZoneValueText);
            SetSerializedField(summary, "_coopBreakdownText", coopBreakdownText);
            SetSerializedField(summary, "_continueSceneName", "CoopHudSummary_NonexistentScene");

            return summary;
        }

        private static void SeedCoopBreakdown(
            ShiftSessionController session,
            int p1Transported,
            int p1Extra,
            int p1Incidents,
            int p2Transported,
            int p2Extra,
            int p2Incidents)
        {
            var player1 = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player1,
                p1Transported,
                p1Extra,
                p1Incidents,
                completedPrimaryCycle: false,
                remainingStops: 22);
            var player2 = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player2,
                p2Transported,
                p2Extra,
                p2Incidents,
                completedPrimaryCycle: false,
                remainingStops: 22);

            var breakdown = new CoopShiftBreakdown(true, player1, player2, session.PassengerObjective);
            SetPrivateField(session, "_lastCoopBreakdown", breakdown);
            SetPrivateField(session, "_hasCoopBreakdown", true);

            Assert.That(session.HasCoopBreakdown, Is.True);
            Assert.That(session.LastCoopBreakdown.IsCooperative, Is.True);
        }

        private static void InvokeOnContinueClickedSafely(ShiftSummaryUI summary)
        {
            // El metodo finaliza intentando cargar una escena. Se usa un nombre inexistente
            // para impedir que se descargue la escena activa y se silencia el log esperado.
            bool previousIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            try
            {
                InvokePrivate(summary, "OnContinueClicked");
            }
            catch (TargetInvocationException)
            {
                // La carga de una escena inexistente en EditMode puede lanzar; el estado de
                // las camaras ya se ha actualizado antes de ese punto.
            }
            finally
            {
                LogAssert.ignoreFailingMessages = previousIgnore;
            }
        }

        // ------------------------------------------------------------------
        // Helpers de minimapa
        // ------------------------------------------------------------------

        private MinimapController CreateMinimapController(
            string name,
            Transform target,
            ShiftSessionController session,
            TrafficNetworkSceneAnchor trafficAnchor)
        {
            var go = Track(new GameObject(name, typeof(RectTransform)));
            MinimapController minimap = go.AddComponent<MinimapController>();

            var cameraGo = Track(new GameObject(name + "_Camera", typeof(UnityEngine.Camera)));
            UnityEngine.Camera minimapCamera = cameraGo.GetComponent<UnityEngine.Camera>();
            minimapCamera.enabled = true;

            var markers = CreateUiObject("Markers", go.transform);
            RectTransform markersRect = markers.GetComponent<RectTransform>();

            SetSerializedField(minimap, "_target", target);
            SetSerializedField(minimap, "_minimapCamera", minimapCamera);
            SetSerializedField(minimap, "_markersContainer", markersRect);
            SetSerializedField(minimap, "_sessionController", session);
            SetSerializedField(minimap, "_trafficAnchor", trafficAnchor);

            return minimap;
        }

        private static void AddGpsTrigger(MinimapController minimap, int stopIndex, StopZoneTrigger trigger)
        {
            object dictionary = GetPrivateField(minimap, "_stopTriggersByIndex");
            Assert.That(dictionary, Is.Not.Null);
            MethodInfo indexer = dictionary.GetType().GetProperty("Item")?.GetSetMethod();
            Assert.That(indexer, Is.Not.Null);
            indexer.Invoke(dictionary, new object[] { stopIndex, trigger });
        }

        private void RebuildAndAssertBlips(MinimapController minimap, string label)
        {
            object markers = GetPrivateField(minimap, "_markersContainer");
            Assert.That(markers, Is.Not.Null, label + " debe tener contenedor de marcadores.");
            Transform markersTransform = (Transform)markers;

            int before = CountStopBlipChildren(markersTransform);
            minimap.RebuildStopBlips();
            int after = CountStopBlipChildren(markersTransform);

            int expectedTriggers = Object.FindObjectsByType<StopZoneTrigger>(FindObjectsInactive.Exclude).Length;
            Assert.That(before, Is.EqualTo(0), label + " debe partir sin blips huerfanos.");
            Assert.That(after, Is.EqualTo(expectedTriggers),
                label + " debe generar exactamente un blip por parada tras la reconstruccion.");

            // En EditMode Destroy se difiere, por lo que la limpieza de blips previos no es
            // observable en el recuento de hijos. Se valida en cambio el seguimiento interno:
            // una unica lista con exactamente una entrada por parada (sin duplicados huerfanos).
            object stopBlips = GetPrivateField(minimap, "_stopBlips");
            Assert.That(stopBlips, Is.Not.Null);
            PropertyInfo countProperty = stopBlips.GetType().GetProperty("Count");
            Assert.That(countProperty, Is.Not.Null);
            Assert.That((int)countProperty.GetValue(stopBlips), Is.EqualTo(expectedTriggers),
                label + " no debe acumular blips en el seguimiento interno.");
        }

        private static int CountStopBlipChildren(Transform markers)
        {
            int count = 0;
            for (int i = 0; i < markers.childCount; i++)
            {
                if (markers.GetChild(i).name.StartsWith("StopBlip_", StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        private static void AssertRenderParity(MinimapController minimap, Transform target, int parity)
        {
            int rendersBefore = minimap.ManualRenderCount;
            SetPrivateField(minimap, "_renderTimer", 1f);
            SetPrivateField(minimap, "_hasRenderedOnce", true);
            target.position += new Vector3(5f, 0f, 0f);

            int frameCount = Time.frameCount;
            InvokePrivate(minimap, "LateUpdate");

            bool parityMatches = (frameCount & 1) == (parity & 1);
            Assert.That(minimap.ManualRenderCount,
                Is.EqualTo(rendersBefore + (parityMatches ? 1 : 0)),
                $"La paridad de frame {parity} debe gobernar el render del minimapa.");
        }

        private StopZoneTrigger CreateStopTrigger(int stopIndex, Vector3 position)
        {
            var go = Track(new GameObject("StopTrigger_" + stopIndex));
            go.transform.position = position;
            go.AddComponent<BoxCollider>();
            var trigger = go.AddComponent<StopZoneTrigger>();
            trigger.Configure(stopIndex, "LC-" + (stopIndex + 1).ToString("00", CultureInfo.InvariantCulture), "Coop Stop");
            return trigger;
        }

        // ------------------------------------------------------------------
        // Helpers de buses, pasajeros y HUD sintetico
        // ------------------------------------------------------------------

        private static int TransportPassengers(ShiftSessionController session, CoopPlayerSlot slot, int count)
        {
            int transported = 0;
            int stopCount = session.Route.StopCount;

            for (int origin = 0; origin < stopCount && transported < count; origin++)
            {
                while (transported < count && session.GetWaitingCountAt(origin) > 0)
                {
                    if (!session.CoopPassengers.BoardOne(slot, origin))
                    {
                        break;
                    }

                    int destination = FindOnBoardStop(session, slot);
                    Assert.That(destination, Is.GreaterThanOrEqualTo(0),
                        "El pasajero embarcado debe tener un destino valido.");
                    Assert.That(session.CoopPassengers.AlightOne(slot, destination), Is.True);
                    transported++;
                }
            }

            return transported;
        }

        private static int FindOnBoardStop(ShiftSessionController session, CoopPlayerSlot slot)
        {
            for (int i = 0; i < session.Route.StopCount; i++)
            {
                if (session.CoopPassengers.OnBoardForStop(slot, i) > 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int FindStopWithWaiting(ShiftSessionController session)
        {
            for (int i = 0; i < session.Route.StopCount; i++)
            {
                if (session.GetWaitingCountAt(i) > 0)
                {
                    return i;
                }
            }

            Assert.Fail("No se encontro ninguna parada con pasajeros en espera.");
            return -1;
        }

        private static void SetBusSpeed(BusController bus, float speedKmh)
        {
            Assert.That(bus, Is.Not.Null);
            bus.Rigidbody.linearVelocity = bus.transform.forward * (speedKmh / 3.6f);
        }

        private static BusStuckDetector GetStuckDetector(BusController bus)
        {
            object detector = GetPrivateField(bus, "_stuckDetector");
            Assert.That(detector, Is.Not.Null);
            return (BusStuckDetector)detector;
        }

        private static void ForceBusStuck(BusController bus)
        {
            BusStuckDetector detector = GetStuckDetector(bus);
            detector.Evaluate(1.1f, 5.0f, 1.9f, 0.0f, 0.0f, 1.0f, 2, false);
            detector.Evaluate(0.15f, 5.0f, 1.9f, 0.0f, 0.0f, 1.0f, 2, false);
        }

        private static StressMeter GetPlayerStressMeter(ShiftSessionController session, CoopPlayerSlot slot)
        {
            object state = GetPlayerState(session, slot);
            Assert.That(state, Is.Not.Null);
            FieldInfo meterField = state.GetType().GetField("StressMeter", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(meterField, Is.Not.Null);
            return (StressMeter)meterField.GetValue(state);
        }

        private static void SetPlayerSecondsSinceLeftStop(
            ShiftSessionController session,
            CoopPlayerSlot slot,
            float seconds)
        {
            object state = GetPlayerState(session, slot);
            Assert.That(state, Is.Not.Null);
            FieldInfo field = state.GetType().GetField("SecondsSinceLeftStop", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(field, Is.Not.Null);
            field.SetValue(state, seconds);
        }

        private static object GetPlayerState(ShiftSessionController session, CoopPlayerSlot slot)
        {
            string fieldName = slot == CoopPlayerSlot.Player1 ? "_player1State" : "_player2State";
            return GetPrivateField(session, fieldName);
        }

        private static void AssertIndicatorOrder(Transform statusPanel)
        {
            Assert.That(statusPanel, Is.Not.Null);
            float stressY = GetIndicatorY(statusPanel, "Indicator_Stress");
            float passengersY = GetIndicatorY(statusPanel, "Indicator_Passengers");
            float doorsY = GetIndicatorY(statusPanel, "Indicator_Doors");
            float hornY = GetIndicatorY(statusPanel, "Indicator_Horn");
            float limiterY = GetIndicatorY(statusPanel, "Indicator_SpeedLimiter");

            Assert.That(stressY, Is.GreaterThan(passengersY), "Stress debe ir por encima de Passengers.");
            Assert.That(passengersY, Is.GreaterThan(doorsY), "Passengers debe ir por encima de Doors.");
            Assert.That(doorsY, Is.GreaterThan(hornY), "Doors debe ir por encima de Horn.");
            Assert.That(hornY, Is.GreaterThan(limiterY), "Horn debe ir por encima de SpeedLimiter.");
        }

        private static float GetIndicatorY(Transform statusPanel, string name)
        {
            Transform indicator = statusPanel.Find(name);
            Assert.That(indicator, Is.Not.Null, $"Falta {name} en el panel de indicadores.");
            RectTransform rect = indicator.GetComponent<RectTransform>();
            Assert.That(rect, Is.Not.Null);
            return rect.anchoredPosition.y;
        }

        private SyntheticHud CreateSyntheticHud(ShiftSessionController session)
        {
            var root = Track(new GameObject("Canvas_HUD", typeof(RectTransform)));
            DrivingHUDController hud = root.AddComponent<DrivingHUDController>();

            GameObject statusPanel = CreateUiObject("Panel_StatusIndicators", root.transform);
            string[] indicatorNames =
            {
                "Indicator_Stress",
                "Indicator_Passengers",
                "Indicator_Doors",
                "Indicator_Horn",
                "Indicator_SpeedLimiter"
            };
            for (int i = 0; i < indicatorNames.Length; i++)
            {
                CreateUiObject(indicatorNames[i], statusPanel.transform);
            }

            CreateUiText("Text_OccupancyValue", statusPanel.transform.Find("Indicator_Passengers"), 18f);
            CreateUiText("Text_SpeedLimiterValue", statusPanel.transform.Find("Indicator_SpeedLimiter"), 18f);

            GameObject speedPanel = CreateUiObject("Panel_ArcSpeedometer", root.transform);
            TMP_Text player1SpeedValue = CreateUiText("Text_SpeedValue", speedPanel.transform, 48f);
            CreateUiText("Text_SpeedUnit", speedPanel.transform, 18f, "KM/H");
            TMP_Text player1Gear = CreateUiText("Text_GearValue", speedPanel.transform, 18f);
            CreateUiImage("Img_SpeedoArcFill", speedPanel.transform);

            // El layout sintetico omite Panel_Minimap: SetupCoopMinimaps degrada sin el y evita
            // invocar Camera.Render() en EditMode junto a graficos uGUI (limitacion del runner).
            GameObject repositionPanel = CreateUiObject("Panel_RepositionNotification", root.transform);
            CanvasGroup repositionGroup = repositionPanel.AddComponent<CanvasGroup>();

            GameObject shiftInfo = CreateUiObject("Panel_ShiftInfo", root.transform);
            TMP_Text infoPassengers = CreateUiText("Text_InfoPassengers", shiftInfo.transform, 18f);
            TMP_Text infoRemainingStops = CreateUiText("Text_InfoRemainingStops", shiftInfo.transform, 18f);

            TMP_Text nextStopHeader = CreateUiText("Text_NextStopHeader", root.transform, 18f, "PRÓXIMA PARADA");
            TMP_Text stopRequestedPilot = CreateUiText("Text_StopRequestedPilot", root.transform, 18f, "PARADA SOLICITADA");

            SetSerializedField(hud, "_sessionController", session);
            SetSerializedField(hud, "_busController", session.BusController);
            SetSerializedField(hud, "_panelStatusIndicators", statusPanel);
            SetSerializedField(hud, "_repositionPromptGroup", repositionGroup);
            SetSerializedField(hud, "_infoPassengersValueText", infoPassengers);
            SetSerializedField(hud, "_infoRemainingStopsValueText", infoRemainingStops);
            SetSerializedField(hud, "_nextStopHeaderText", nextStopHeader);
            SetSerializedField(hud, "_stopRequestedPilotText", stopRequestedPilot);

            return new SyntheticHud
            {
                Root = root,
                Hud = hud,
                StatusPanel = statusPanel,
                SpeedPanel = speedPanel,
                Player1SpeedValue = player1SpeedValue,
                Player1Gear = player1Gear,
                InfoPassengers = infoPassengers,
                InfoRemainingStops = infoRemainingStops,
                NextStopHeader = nextStopHeader,
                StopRequestedPilot = stopRequestedPilot,
                RepositionGroup = repositionGroup
            };
        }

        private GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            return go;
        }

        private TMP_Text CreateUiText(string name, Transform parent, float fontSize, string text = null)
        {
            GameObject go = CreateUiObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            if (text != null)
            {
                tmp.text = text;
            }

            return tmp;
        }

        private Image CreateUiImage(string name, Transform parent)
        {
            GameObject go = CreateUiObject(name, parent);
            return go.AddComponent<Image>();
        }

        // ------------------------------------------------------------------
        // Helpers de sesion
        // ------------------------------------------------------------------

        private CoopSessionFixture CreateCoopSession(string suffix)
        {
            var busGo = Track(new GameObject("Bus_P1_" + suffix));
            busGo.AddComponent<BoxCollider>();
            busGo.AddComponent<Rigidbody>();
            var input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;
            var bus = busGo.AddComponent<BusController>();
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();
            var collision = busGo.AddComponent<BusCollisionMonitor>();
            var cosmetics = busGo.AddComponent<BusCosmeticsVisualizer>();
            bus.InputReader = input;
            door.SetBusController(bus);
            door.SetInputReader(input);
            occupancy.SetBusController(bus);

            var cameraGo = Track(new GameObject("Main Camera " + suffix));
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<UnityEngine.Camera>();
            cameraGo.AddComponent<AudioListener>();
            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = bus.transform;

            var sessionGo = Track(new GameObject("Session_" + suffix));
            ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.SetCollisionMonitor(collision);
            session.SetCosmeticsVisualizer(cosmetics);
            session.Initialize(seed: 42, dailyEventId: "NONE");

            SetPrivateField(session, "_cameraFollow", cameraFollow);
            SetPrivateField(session, "_careerManager", null);
            SetPrivateField(session, "_boundCareer", null);

            var pads = new List<Gamepad>
            {
                AddGamepad("Pad_" + suffix + "_A"),
                AddGamepad("Pad_" + suffix + "_B")
            };

            var rigGo = Track(new GameObject("CoopRuntimeRig_" + suffix));
            var rig = rigGo.AddComponent<CoopRuntimeRig>();
            _rig = rig;
            bool coop = rig.InitializeForSession(session, SessionPlayMode.Cooperative, () => pads);
            Assert.That(coop, Is.True, "El rig debe activar el modo cooperativo con dos mandos.");

            session.ActivateCooperativeModeForTest(rig);
            Assert.That(session.IsCooperativeMode, Is.True);
            Assert.That(rig.Player2Bus, Is.Not.Null);
            Assert.That(rig.Player2Camera, Is.Not.Null);

            return new CoopSessionFixture
            {
                Session = session,
                Rig = rig,
                Player1Bus = bus,
                Player2Bus = rig.Player2Bus,
                Player1Camera = cameraFollow,
                Player2Camera = rig.Player2Camera
            };
        }

        private ShiftSessionController CreateSinglePlayerSession()
        {
            var busGo = Track(new GameObject("Bus_SinglePlayer"));
            busGo.AddComponent<BoxCollider>();
            busGo.AddComponent<Rigidbody>();
            var input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;
            var bus = busGo.AddComponent<BusController>();
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();

            var sessionGo = Track(new GameObject("Session_SinglePlayer"));
            ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.Initialize(seed: 7, dailyEventId: "NONE");

            SetPrivateField(session, "_careerManager", null);
            SetPrivateField(session, "_boundCareer", null);
            return session;
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>(name);
            _createdGamepads.Add(gamepad);
            return gamepad;
        }

        private GameObject Track(GameObject go)
        {
            _createdObjects.Add(go);
            return go;
        }

        // ------------------------------------------------------------------
        // Helpers de reflexion / serializacion
        // ------------------------------------------------------------------

        private static object GetPrivateField(object target, string fieldName)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"No se encontro el campo '{fieldName}' en {target.GetType().Name}.");
            return field.GetValue(target);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"No se encontro el campo '{fieldName}' en {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            Assert.That(target, Is.Not.Null);
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"No se encontro el metodo '{methodName}' en {target.GetType().Name}.");
            method.Invoke(target, args);
        }

        private static void SetSerializedField(Object target, string fieldName, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            Assert.That(property, Is.Not.Null,
                $"No se encontro la propiedad serializada '{fieldName}' en {target.GetType().Name}.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedField(Object target, string fieldName, string value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            Assert.That(property, Is.Not.Null,
                $"No se encontro la propiedad serializada '{fieldName}' en {target.GetType().Name}.");
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DetachRigDeviceChange(CoopRuntimeRig rig)
        {
            MethodInfo handler = typeof(CoopRuntimeRig).GetMethod(
                "HandleInputDeviceChange",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (handler == null)
            {
                return;
            }

            var action = (Action<InputDevice, InputDeviceChange>)Delegate.CreateDelegate(
                typeof(Action<InputDevice, InputDeviceChange>),
                rig,
                handler,
                throwOnBindFailure: false);
            if (action != null)
            {
                InputSystem.onDeviceChange -= action;
            }
        }

        // ------------------------------------------------------------------
        // Helpers de escena
        // ------------------------------------------------------------------

        private static Scene OpenSceneForInspection(string path, out bool openedByTest)
        {
            openedByTest = false;
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                return scene;
            }

            openedByTest = true;
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static void CloseSceneIfOpened(Scene scene, bool openedByTest)
        {
            if (openedByTest && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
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

        private static Transform FindTransformByPathInScene(Scene scene, string hierarchyPath)
        {
            string[] parts = hierarchyPath.Split('/');
            if (parts.Length == 0)
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            Transform current = null;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == parts[0])
                {
                    current = roots[i].transform;
                    break;
                }
            }

            for (int p = 1; p < parts.Length && current != null; p++)
            {
                current = current.Find(parts[p]);
            }

            return current;
        }

        // ------------------------------------------------------------------
        // Tipos auxiliares
        // ------------------------------------------------------------------

        private sealed class CoopSessionFixture
        {
            public ShiftSessionController Session;
            public CoopRuntimeRig Rig;
            public BusController Player1Bus;
            public BusController Player2Bus;
            public CameraFollow Player1Camera;
            public CameraFollow Player2Camera;
        }

        private sealed class SyntheticHud
        {
            public GameObject Root;
            public DrivingHUDController Hud;
            public GameObject StatusPanel;
            public GameObject SpeedPanel;
            public TMP_Text Player1SpeedValue;
            public TMP_Text Player1Gear;
            public TMP_Text InfoPassengers;
            public TMP_Text InfoRemainingStops;
            public TMP_Text NextStopHeader;
            public TMP_Text StopRequestedPilot;
            public CanvasGroup RepositionGroup;
        }
    }
}
