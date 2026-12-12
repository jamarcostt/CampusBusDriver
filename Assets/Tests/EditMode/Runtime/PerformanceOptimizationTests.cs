using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Powertrain;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Environment;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Tests de optimización de rendimiento y regresión de invariantes de escena (GRA-01, TEC-01).
    /// </summary>
    [TestFixture]
    public sealed class PerformanceOptimizationTests
    {
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string MinimapRtPath = "Assets/Settings/MinimapRT.renderTexture";
        private const string UrpAssetPath = "Assets/Settings/PC_RPAsset.asset";

        private List<GameObject> _createdObjects;
        private List<UnityEngine.Object> _createdAssets;
        private bool _hadEventSystemBeforeTest;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();
            _createdAssets = new List<UnityEngine.Object>();
            _hadEventSystemBeforeTest = UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();

            if (!_hadEventSystemBeforeTest)
            {
                EventSystem stray = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
                if (stray != null)
                {
                    UnityEngine.Object.DestroyImmediate(stray.gameObject);
                }
            }
        }

        [Test]
        public void DrivingHUDController_DirtyChecking_UpdatesValuesAccuratelyAndSkipsRedundantLedFormatting()
        {
            GameObject busGo = new GameObject("PerfTest_Bus", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);
            BusController bus = busGo.AddComponent<BusController>();
            BusDoorController door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;

            GameObject sessionGo = new GameObject("PerfTest_Session");
            _createdObjects.Add(sessionGo);
            ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.Initialize();

            GameObject hudGo = new GameObject("PerfTest_HUD");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            TMP_Text occupancyText = CreateText("OccupancyText");
            TMP_Text doorsStateText = CreateText("DoorsStateText");
            TMP_Text nextStopText = CreateText("NextStopText");
            TMP_Text speedValueText = CreateText("SpeedValueText");
            TMP_Text speedUnitText = CreateText("SpeedUnitText");
            TMP_Text gearText = CreateText("GearText");
            Image speedArcFill = CreateImage("SpeedArcFill");
            TMP_Text nextStopHeaderText = CreateText("NextStopHeaderText");
            Image doorIndicatorLight = CreateImage("DoorIndicatorLight");
            Image stressBarFill = CreateImage("StressBarFill");
            TMP_Text stressText = CreateText("StressText");
            TMP_Text hornStatusText = CreateText("HornStatusText");
            Image hornCooldownFill = CreateImage("HornCooldownFill");

            GameObject ledGo = new GameObject("NextStopLed", typeof(RectTransform), typeof(Image), typeof(LedDotMatrixDisplay));
            _createdObjects.Add(ledGo);
            TMP_Text ledInnerText = CreateText("LedInnerText");
            LedDotMatrixDisplay ledDisplay = ledGo.GetComponent<LedDotMatrixDisplay>();
            ledDisplay.ConfigureReferences(null, ledInnerText);

            hud.SetReferences(session, bus, door, null, null, occupancyText, doorsStateText, nextStopText);
            hud.SetStressAndHornReferences(stressBarFill, stressText, hornStatusText, hornCooldownFill);
            hud.SetHudVisualReferences(
                speedValueText,
                speedUnitText,
                gearText,
                speedArcFill,
                null,
                nextStopHeaderText,
                ledDisplay,
                doorIndicatorLight);

            // Estado inicial
            Assert.That(speedValueText.text, Is.EqualTo("0"));
            Assert.That(gearText.text, Is.EqualTo("N"));
            Assert.That(doorsStateText.text, Does.Contain("CERRADAS").IgnoreCase);
            Assert.That(stressText.text, Is.EqualTo("Estrés: 0 %"));
            Assert.That(hornStatusText.text, Does.Contain("LISTO").IgnoreCase);
            string initialOccupancy = occupancyText.text;
            string initialNextStop = nextStopText.text;
            string initialLedText = ledDisplay.CurrentText;
            Assert.That(initialLedText, Is.Not.Empty);

            // Cambio de velocidad, marcha, puertas, ocupación, estrés y claxon
            Rigidbody rb = busGo.GetComponent<Rigidbody>();
            rb.linearVelocity = new Vector3(10f, 0f, 0f); // 36 km/h
            bus.Transmission.SetMode(TransmissionMode.Drive);

            door.OpenDoors();
            session.Passengers.Board(0, true);
            session.Stress.ApplyIncrease(45.0);
            Assert.That(session.Horn.TryHonk(), Is.True);

            hud.InvalidateUiCache();
            InvokeMethod(hud, "Update");

            Assert.That(speedValueText.text, Is.EqualTo("36"));
            Assert.That(gearText.text, Is.EqualTo("1"));
            Assert.That(doorsStateText.text, Does.Contain("ABIERTAS").IgnoreCase);
            Assert.That(stressText.text, Is.EqualTo("Estrés: 45 %"));
            Assert.That(hornStatusText.text, Does.Not.Contain("LISTO").IgnoreCase);
            Assert.That(occupancyText.text, Is.Not.EqualTo(initialOccupancy));
            Assert.That(nextStopText.text, Is.EqualTo(initialNextStop));

            // LedDotMatrixDisplay: formateo y dirty-checking en llamadas repetidas con el mismo string
            ledDisplay.SetDisplayText("campus universitario");
            Assert.That(ledDisplay.CurrentText, Is.EqualTo("CAMPUS UNIVERSITARIO"));

            // Mutamos internamente el TMP_Text para comprobar que la llamada repetida con el mismo string omite el reformateo
            ledInnerText.text = "SENTINEL_UNTOUCHED";
            ledDisplay.SetDisplayText("campus universitario");
            Assert.That(ledInnerText.text, Is.EqualTo("SENTINEL_UNTOUCHED"));

            // Al cambiar a un nuevo string sí debe formatear y actualizar
            ledDisplay.SetDisplayText("plaza mayor");
            Assert.That(ledDisplay.CurrentText, Is.EqualTo("PLAZA MAYOR"));
        }

        [Test]
        public void MinimapController_OnDemandRendering_DisablesContinuousCameraAndRendersOnIntervalOrMotion()
        {
            GameObject targetGo = new GameObject("PerfTest_MinimapTarget");
            _createdObjects.Add(targetGo);

            GameObject camGo = new GameObject("PerfTest_MinimapCam", typeof(UnityEngine.Camera));
            _createdObjects.Add(camGo);
            UnityEngine.Camera minimapCam = camGo.GetComponent<UnityEngine.Camera>();
            minimapCam.enabled = true;

            RenderTexture rt = new RenderTexture(64, 64, 16);
            rt.Create();
            _createdAssets.Add(rt);
            minimapCam.targetTexture = rt;

            GameObject minimapGo = new GameObject("PerfTest_MinimapController");
            _createdObjects.Add(minimapGo);
            MinimapController controller = minimapGo.AddComponent<MinimapController>();

            SetSerializedField(controller, "_target", targetGo.transform);
            SetSerializedField(controller, "_minimapCamera", minimapCam);
            SetSerializedField(controller, "_renderTexture", rt);
            SetSerializedFloat(controller, "_renderFrequencyHz", 1f); // minInterval = 1.0s
            SetSerializedFloat(controller, "_minPositionDeltaMeters", 0.20f);
            SetSerializedFloat(controller, "_minYawDeltaDegrees", 0.75f);
            SetSerializedBool(controller, "_useOnDemandRendering", true);

            Assert.That(controller.UseOnDemandRendering, Is.True);

            InvokeMethod(controller, "Awake");
            InvokeMethod(controller, "Start");

            Assert.That(minimapCam.enabled, Is.False, "MinimapCamera debe deshabilitarse en modo bajo demanda.");
            Assert.That(controller.ManualRenderCount, Is.EqualTo(1), "Start() debe realizar el render inicial.");

            // Invocación inmediata sin movimiento ni intervalo cumplido: debe omitir render
            SetPrivateField(controller, "_renderTimer", -Time.unscaledDeltaTime - 0.5f);
            InvokeMethod(controller, "LateUpdate");
            Assert.That(controller.ManualRenderCount, Is.EqualTo(1), "No debe re-renderizar si no se ha cumplido el intervalo.");
            Assert.That(minimapCam.enabled, Is.False);

            // Mover target y superar intervalo configurado -> debe incrementar ManualRenderCount
            targetGo.transform.position = new Vector3(5f, 0f, 0f);
            targetGo.transform.eulerAngles = new Vector3(0f, 30f, 0f);
            SetPrivateField(controller, "_renderTimer", 1.1f);
            InvokeMethod(controller, "LateUpdate");

            Assert.That(controller.ManualRenderCount, Is.EqualTo(2), "Debe renderizar al mover/girar el target tras el intervalo.");
            Assert.That(minimapCam.enabled, Is.False);
        }

        [Test]
        public void CrosswalkZone_And_LowPolyNpcVisual_DistanceCulling_PausesDistantUpdatesWithoutBreakingDirectApi()
        {
            // 1. Valores por defecto de distancia de culling
            GameObject zoneGo = new GameObject("PerfTest_CrosswalkZone");
            _createdObjects.Add(zoneGo);
            CrosswalkZone zone = zoneGo.AddComponent<CrosswalkZone>();
            Assert.That(zone.WaveActivationDistanceMeters, Is.EqualTo(220f).Within(0.001f));

            GameObject npcGo = LowPolyNpcVisual.CreateBasicLowPolyNpc(
                "PerfTest_Npc",
                null,
                null,
                null,
                Color.cyan);
            _createdObjects.Add(npcGo);
            LowPolyNpcVisual npcVisual = npcGo.GetComponent<LowPolyNpcVisual>();
            Assert.That(npcVisual, Is.Not.Null);
            Assert.That(npcVisual.AnimationCullDistanceMeters, Is.EqualTo(90f).Within(0.001f));

            // 2. API directa determinista CrosswalkZone.AdvanceWaveStep(dt)
            zone.Configure(new Vector3(-4f, 0f, 0f), new Vector3(4f, 0f, 0f), true, 2, false, null, null, null, null);
            zone.ConfigureWaves(true, 1, 1, 1f, 1f, 0f, 0f, true, 42);
            zone.SpawnPedestrians();
            zone.TriggerWaveNowForTest(1, false);
            Assert.That(zone.IsWaveActive, Is.True);
            Assert.That(zone.ActivePedestrianCount, Is.EqualTo(1));

            Vector3 pedPosBefore = zone.SpawnedPedestrians[0].transform.position;
            zone.AdvanceWaveStep(0.25f);
            zone.AdvanceWaveStep(0.25f);
            Vector3 pedPosAfter = zone.SpawnedPedestrians[0].transform.position;
            Assert.That(pedPosAfter, Is.Not.EqualTo(pedPosBefore), "AdvanceWaveStep(dt) debe seguir moviendo al peatón directamente.");

            // 3. Distance culling de LowPolyNpcVisual.Update() y API directa UpdateVisual(dt)
            GameObject mainCamGo = new GameObject("PerfTest_MainCamera", typeof(UnityEngine.Camera));
            mainCamGo.tag = "MainCamera";
            mainCamGo.transform.position = Vector3.zero;
            _createdObjects.Add(mainCamGo);

            npcVisual.SetMoving(true);
            npcVisual.UpdateVisual(0.20f);
            Vector3 closePose = npcVisual.BodyPivot.localPosition;
            Assert.That(npcVisual.BodyPivot.localRotation.eulerAngles.x, Is.EqualTo(10f).Within(0.1f));

            // Lejos de Main Camera (> 90 m): Update() debe pausar animación
            npcGo.transform.position = new Vector3(200f, 0f, 0f);
            InvokeMethod(npcVisual, "Update");
            Assert.That(npcVisual.BodyPivot.localPosition, Is.EqualTo(closePose), "Fuera de AnimationCullDistanceMeters no debe animar en Update().");

            // Llamada directa a UpdateVisual(dt) debe seguir funcionando intacta incluso lejos
            npcVisual.UpdateVisual(0.20f);
            Assert.That(npcVisual.BodyPivot.localPosition, Is.Not.EqualTo(closePose), "UpdateVisual(dt) directo debe actualizar la pose.");
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_PerformanceInvariants_ParkVegetationHasNoColliders_AndRenderSettingsOptimized()
        {
            Scene scene = OpenForInspection(IntegratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                // 1. Vegetación de parques sin colliders
                GameObject parkVeg = FindObjectInScene(scene, "Park_Vegetation");
                Assert.That(parkVeg, Is.Not.Null, "Falta Park_Vegetation en CaceresCampusIntegrated.");
                Assert.That(parkVeg.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(0),
                    "Park_Vegetation debe tener 0 colliders en todo su sub-árbol.");

                GameObject parkGreenVeg = FindObjectInScene(scene, "Park_CaceresGreenVegetation");
                Assert.That(parkGreenVeg, Is.Not.Null, "Falta Park_CaceresGreenVegetation en CaceresCampusIntegrated.");
                Assert.That(parkGreenVeg.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(0),
                    "Park_CaceresGreenVegetation debe tener 0 colliders en todo su sub-árbol.");

                // 2. Rayas Stripe_* bajo Crosswalks sin colliders no-trigger
                GameObject crosswalksRoot = FindObjectInScene(scene, "Crosswalks");
                Assert.That(crosswalksRoot, Is.Not.Null, "Falta el contenedor Crosswalks en la escena integrada.");
                Transform[] crosswalkTransforms = crosswalksRoot.GetComponentsInChildren<Transform>(true);
                int stripeCount = 0;
                for (int i = 0; i < crosswalkTransforms.Length; i++)
                {
                    Transform t = crosswalkTransforms[i];
                    if (t != null && t.name.StartsWith("Stripe_", StringComparison.Ordinal))
                    {
                        stripeCount++;
                        Collider[] stripeColliders = t.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < stripeColliders.Length; c++)
                        {
                            Assert.That(stripeColliders[c].isTrigger, Is.True,
                                $"Stripe '{t.name}' no debe tener colliders no-trigger.");
                        }
                    }
                }
                Assert.That(stripeCount, Is.GreaterThan(0), "Debe haber rayas Stripe_* bajo Crosswalks.");

                // 3. Calzadas Ways:highway* conservan colliders activos y StopZoneTrigger intactos
                int activeRoadColliderCount = 0;
                int stopTriggerCount = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    Transform[] allTransforms = roots[i].GetComponentsInChildren<Transform>(true);
                    for (int j = 0; j < allTransforms.Length; j++)
                    {
                        Transform t = allTransforms[j];
                        if (t != null && t.name.StartsWith("Ways:highway", StringComparison.Ordinal))
                        {
                            Collider[] roadCols = t.GetComponents<Collider>();
                            for (int k = 0; k < roadCols.Length; k++)
                            {
                                if (roadCols[k] != null && roadCols[k].enabled)
                                {
                                    activeRoadColliderCount++;
                                }
                            }
                        }
                    }

                    StopZoneTrigger[] stops = roots[i].GetComponentsInChildren<StopZoneTrigger>(true);
                    for (int s = 0; s < stops.Length; s++)
                    {
                        if (stops[s] != null)
                        {
                            stopTriggerCount++;
                            Collider stopCol = stops[s].GetComponent<Collider>();
                            Assert.That(stopCol, Is.Not.Null, $"StopZoneTrigger '{stops[s].name}' debe conservar su Collider.");
                            Assert.That(stopCol.enabled, Is.True, $"StopZoneTrigger '{stops[s].name}' debe tener Collider habilitado.");
                        }
                    }
                }
                Assert.That(activeRoadColliderCount, Is.GreaterThan(0), "Las calzadas Ways:highway* deben conservar colliders activos.");
                Assert.That(stopTriggerCount, Is.GreaterThanOrEqualTo(6), "Todos los StopZoneTrigger deben seguir intactos.");

                // 4. Main Camera farClipPlane <= 1050f
                GameObject mainCamGo = FindObjectInScene(scene, "Main Camera");
                Assert.That(mainCamGo, Is.Not.Null, "Falta Main Camera en la escena integrada.");
                UnityEngine.Camera mainCam = mainCamGo.GetComponent<UnityEngine.Camera>();
                Assert.That(mainCam, Is.Not.Null);
                Assert.That(mainCam.farClipPlane, Is.LessThanOrEqualTo(1050f));

                // 5. MinimapRT y MinimapCamera
                RenderTexture minimapRt = AssetDatabase.LoadAssetAtPath<RenderTexture>(MinimapRtPath);
                Assert.That(minimapRt, Is.Not.Null, $"Falta {MinimapRtPath}.");
                Assert.That(minimapRt.width, Is.EqualTo(256));
                Assert.That(minimapRt.height, Is.EqualTo(256));
                Assert.That(minimapRt.useMipMap, Is.False);

                GameObject minimapCamGo = FindObjectInScene(scene, "MinimapCamera");
                Assert.That(minimapCamGo, Is.Not.Null, "Falta MinimapCamera en la escena integrada.");
                UnityEngine.Camera minimapCam = minimapCamGo.GetComponent<UnityEngine.Camera>();
                Assert.That(minimapCam, Is.Not.Null);
                Assert.That(minimapCam.enabled, Is.False, "MinimapCamera debe estar deshabilitada para render bajo demanda.");

                UniversalAdditionalCameraData minimapUrpData = minimapCamGo.GetComponent<UniversalAdditionalCameraData>();
                Assert.That(minimapUrpData, Is.Not.Null, "MinimapCamera debe tener UniversalAdditionalCameraData.");
                Assert.That(minimapUrpData.renderShadows, Is.False);
                Assert.That(minimapUrpData.renderPostProcessing, Is.False);

                // 6. PC_RPAsset.asset
                UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
                Assert.That(rpAsset, Is.Not.Null, $"Falta {UrpAssetPath}.");
                Assert.That(rpAsset.useSRPBatcher, Is.True);
                Assert.That(rpAsset.shadowDistance, Is.LessThanOrEqualTo(110f));
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_Phase2Optimizations_LayersRoadSurface_SedanLod_StaticCombining_AndOcclusionBaked()
        {
            // 1. Capas registradas y matriz de colisiones
            int roadSurfaceLayer = LayerMask.NameToLayer("RoadSurface");
            int trafficDrivingLayer = LayerMask.NameToLayer("TrafficDriving");
            int trafficDisabledLayer = LayerMask.NameToLayer("TrafficDisabled");
            int busLayer = LayerMask.NameToLayer("Bus");
            int pedestrianLayer = LayerMask.NameToLayer("Pedestrian");
            int decorSmallLayer = LayerMask.NameToLayer("DecorSmall");
            int defaultLayer = LayerMask.NameToLayer("Default");

            Assert.That(roadSurfaceLayer, Is.GreaterThanOrEqualTo(0), "La capa 'RoadSurface' debe estar registrada.");
            Assert.That(trafficDrivingLayer, Is.GreaterThanOrEqualTo(0), "La capa 'TrafficDriving' debe estar registrada.");
            Assert.That(trafficDisabledLayer, Is.GreaterThanOrEqualTo(0), "La capa 'TrafficDisabled' debe estar registrada.");
            Assert.That(busLayer, Is.GreaterThanOrEqualTo(0), "La capa 'Bus' debe estar registrada.");
            Assert.That(pedestrianLayer, Is.GreaterThanOrEqualTo(0), "La capa 'Pedestrian' debe estar registrada.");
            Assert.That(decorSmallLayer, Is.GreaterThanOrEqualTo(0), "La capa 'DecorSmall' debe estar registrada.");

            Assert.That(Physics.GetIgnoreLayerCollision(trafficDrivingLayer, trafficDrivingLayer), Is.True,
                "TrafficDriving debe ignorar colisiones consigo misma.");
            Assert.That(Physics.GetIgnoreLayerCollision(trafficDrivingLayer, pedestrianLayer), Is.True,
                "TrafficDriving debe ignorar colisiones con Pedestrian.");
            Assert.That(Physics.GetIgnoreLayerCollision(busLayer, roadSurfaceLayer), Is.False,
                "Bus debe mantener colisión activa contra RoadSurface.");
            Assert.That(Physics.GetIgnoreLayerCollision(busLayer, trafficDrivingLayer), Is.False,
                "Bus debe mantener colisión activa contra TrafficDriving.");
            Assert.That(Physics.GetIgnoreLayerCollision(busLayer, trafficDisabledLayer), Is.False,
                "Bus debe mantener colisión activa contra TrafficDisabled.");
            Assert.That(Physics.GetIgnoreLayerCollision(busLayer, pedestrianLayer), Is.False,
                "Bus debe mantener colisión activa contra Pedestrian.");
            Assert.That(Physics.GetIgnoreLayerCollision(busLayer, defaultLayer), Is.False,
                "Bus debe mantener colisión activa contra Default.");

            // 2. OcclusionCullingData.asset en disco (> 0 bytes)
            const string occlusionDataPath = "Assets/Scenes/CaceresCampusIntegrated/OcclusionCullingData.asset";
            Assert.That(File.Exists(occlusionDataPath), Is.True, $"Debe existir '{occlusionDataPath}'.");
            Assert.That(new FileInfo(occlusionDataPath).Length, Is.GreaterThan(0),
                $"'{occlusionDataPath}' debe tener tamaño > 0.");

            Scene scene = OpenForInspection(IntegratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                // 3. Ways:highway* en capa RoadSurface con colliders activos, CrosswalkZone y StopZoneTrigger intactos
                int highwayCount = 0;
                int activeRoadColliderCount = 0;
                int crosswalkZoneCount = 0;
                int stopTriggerCount = 0;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    Transform[] allTransforms = roots[i].GetComponentsInChildren<Transform>(true);
                    for (int j = 0; j < allTransforms.Length; j++)
                    {
                        Transform t = allTransforms[j];
                        if (t != null && t.name.StartsWith("Ways:highway", StringComparison.Ordinal))
                        {
                            highwayCount++;
                            Assert.That(t.gameObject.layer, Is.EqualTo(roadSurfaceLayer),
                                $"'{t.name}' debe estar en la capa RoadSurface.");

                            Collider[] roadCols = t.GetComponents<Collider>();
                            for (int k = 0; k < roadCols.Length; k++)
                            {
                                if (roadCols[k] != null && roadCols[k].enabled)
                                {
                                    activeRoadColliderCount++;
                                }
                            }
                        }
                    }

                    CrosswalkZone[] zones = roots[i].GetComponentsInChildren<CrosswalkZone>(true);
                    for (int z = 0; z < zones.Length; z++)
                    {
                        if (zones[z] != null)
                        {
                            crosswalkZoneCount++;
                        }
                    }

                    StopZoneTrigger[] stops = roots[i].GetComponentsInChildren<StopZoneTrigger>(true);
                    for (int s = 0; s < stops.Length; s++)
                    {
                        if (stops[s] != null)
                        {
                            stopTriggerCount++;
                            Collider stopCol = stops[s].GetComponent<Collider>();
                            Assert.That(stopCol, Is.Not.Null, $"StopZoneTrigger '{stops[s].name}' debe conservar su Collider.");
                            Assert.That(stopCol.enabled, Is.True, $"StopZoneTrigger '{stops[s].name}' debe tener Collider habilitado.");
                        }
                    }
                }

                Assert.That(highwayCount, Is.GreaterThan(0), "Debe haber objetos Ways:highway* en la escena integrada.");
                Assert.That(activeRoadColliderCount, Is.GreaterThan(0), "Las calzadas Ways:highway* deben conservar colliders activos.");
                Assert.That(crosswalkZoneCount, Is.GreaterThan(0), "Los CrosswalkZone deben seguir intactos.");
                Assert.That(stopTriggerCount, Is.GreaterThanOrEqualTo(6), "Todos los StopZoneTrigger deben seguir intactos.");

                // 4. Main Camera useOcclusionCulling == true y MinimapCamera.cullingMask excluye DecorSmall y Pedestrian
                GameObject mainCamGo = FindObjectInScene(scene, "Main Camera");
                Assert.That(mainCamGo, Is.Not.Null, "Falta Main Camera en la escena integrada.");
                UnityEngine.Camera mainCam = mainCamGo.GetComponent<UnityEngine.Camera>();
                Assert.That(mainCam, Is.Not.Null);
                Assert.That(mainCam.useOcclusionCulling, Is.True, "Main Camera debe tener useOcclusionCulling == true.");

                GameObject minimapCamGo = FindObjectInScene(scene, "MinimapCamera");
                Assert.That(minimapCamGo, Is.Not.Null, "Falta MinimapCamera en la escena integrada.");
                UnityEngine.Camera minimapCam = minimapCamGo.GetComponent<UnityEngine.Camera>();
                Assert.That(minimapCam, Is.Not.Null);
                Assert.That((minimapCam.cullingMask & (1 << decorSmallLayer)), Is.EqualTo(0),
                    "MinimapCamera.cullingMask debe excluir DecorSmall.");
                Assert.That((minimapCam.cullingMask & (1 << pedestrianLayer)), Is.EqualTo(0),
                    "MinimapCamera.cullingMask debe excluir Pedestrian.");

                // 5. Mallas combinadas Stripe_Combined_* bajo Crosswalks sin colliders no-trigger
                GameObject crosswalksRoot = FindObjectInScene(scene, "Crosswalks");
                Assert.That(crosswalksRoot, Is.Not.Null, "Falta el contenedor Crosswalks en la escena integrada.");
                Transform[] crosswalkTransforms = crosswalksRoot.GetComponentsInChildren<Transform>(true);
                int combinedStripeCount = 0;
                for (int i = 0; i < crosswalkTransforms.Length; i++)
                {
                    Transform t = crosswalkTransforms[i];
                    if (t != null && t.name.StartsWith("Stripe_Combined_", StringComparison.Ordinal))
                    {
                        combinedStripeCount++;
                        Collider[] colliders = t.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < colliders.Length; c++)
                        {
                            Assert.That(colliders[c].isTrigger, Is.True,
                                $"Malla combinada '{t.name}' no debe tener colliders no-trigger.");
                        }
                    }
                }

                Assert.That(combinedStripeCount, Is.GreaterThan(0),
                    "Deben existir mallas combinadas 'Stripe_Combined_*' bajo Crosswalks.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_LightingShaderUrpSubCanvasesAndHierarchyBudget_AreConfigured()
        {
            // 1. Shader CampusStylizedLit soporta _ADDITIONAL_LIGHTS y _FORWARD_PLUS
            const string shaderPath = "Assets/Materials/Shaders/CampusStylizedLit.shader";
            Assert.That(File.Exists(shaderPath), Is.True, $"Debe existir '{shaderPath}'.");
            string shaderSource = File.ReadAllText(shaderPath);
            Assert.That(shaderSource, Does.Contain("_ADDITIONAL_LIGHTS"),
                "CampusStylizedLit.shader debe declarar soporte para _ADDITIONAL_LIGHTS.");
            Assert.That(shaderSource, Does.Contain("_FORWARD_PLUS"),
                "CampusStylizedLit.shader debe declarar soporte para _FORWARD_PLUS.");

            // 2. PC_RPAsset.asset: luces adicionales PerPixel y >= 8 luces
            UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            Assert.That(rpAsset, Is.Not.Null, $"Falta {UrpAssetPath}.");
            Assert.That(rpAsset.additionalLightsRenderingMode, Is.EqualTo(LightRenderingMode.PerPixel),
                "PC_RPAsset.asset debe tener additionalLightsRenderingMode == LightRenderingMode.PerPixel.");
            Assert.That(rpAsset.maxAdditionalLightsCount, Is.GreaterThanOrEqualTo(8),
                "PC_RPAsset.asset debe tener maxAdditionalLightsCount >= 8.");

            // 3. OcclusionCullingData.asset > 0 bytes
            const string occlusionDataPath = "Assets/Scenes/CaceresCampusIntegrated/OcclusionCullingData.asset";
            Assert.That(File.Exists(occlusionDataPath), Is.True, $"Debe existir '{occlusionDataPath}'.");
            Assert.That(new FileInfo(occlusionDataPath).Length, Is.GreaterThan(0),
                $"'{occlusionDataPath}' debe tener tamaño > 0.");

            Scene scene = OpenForInspection(IntegratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                // 4. Presupuesto de jerarquía (< 15500 GameObjects en escena)
                int totalGameObjects = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    totalGameObjects += roots[i].GetComponentsInChildren<Transform>(true).Length;
                }
                Assert.That(totalGameObjects, Is.LessThan(15500),
                    $"El total de GameObjects en escena debe ser < 15500 (actual: {totalGameObjects}).");

                // 5. StreetLightPoolController enlazado en DayNightLighting con RegisteredLampCount > 0 y LightShadows.None
                DayNightLightingController dayNight = null;
                for (int i = 0; i < roots.Length; i++)
                {
                    dayNight = roots[i].GetComponentInChildren<DayNightLightingController>(true);
                    if (dayNight != null)
                    {
                        break;
                    }
                }
                Assert.That(dayNight, Is.Not.Null, "Falta DayNightLightingController en la escena integrada.");

                SerializedObject dayNightSo = new SerializedObject(dayNight);
                StreetLightPoolController pool = dayNightSo.FindProperty("_streetLightPool").objectReferenceValue as StreetLightPoolController;
                Assert.That(pool, Is.Not.Null, "DayNightLightingController._streetLightPool debe estar enlazado.");
                Assert.That(pool.RegisteredLampCount, Is.GreaterThan(0), "StreetLightPoolController.RegisteredLampCount debe ser > 0.");

                for (int i = 0; i < pool.PooledLights.Count; i++)
                {
                    if (pool.PooledLights[i] != null)
                    {
                        Assert.That(pool.PooledLights[i].shadows, Is.EqualTo(LightShadows.None),
                            $"PooledLights[{i}] debe tener LightShadows.None.");
                    }
                }

                Light[] childLights = pool.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < childLights.Length; i++)
                {
                    Assert.That(childLights[i].shadows, Is.EqualTo(LightShadows.None),
                        $"La luz '{childLights[i].name}' del pool debe tener LightShadows.None.");
                }

                // 6. Sub-Canvas en Panel_ArcSpeedometer (o Panel_Speedometer) y Panel_StatusIndicators
                GameObject canvasHud = FindObjectInScene(scene, "Canvas_HUD");
                Assert.That(canvasHud, Is.Not.Null, "Falta Canvas_HUD en la escena integrada.");

                GameObject speedPanel = FindDescendantByName(canvasHud, "Panel_ArcSpeedometer")
                    ?? FindDescendantByName(canvasHud, "Panel_Speedometer");
                AssertSubCanvasWithoutRaycaster(speedPanel, "Panel_ArcSpeedometer / Panel_Speedometer");

                GameObject statusPanel = FindDescendantByName(canvasHud, "Panel_StatusIndicators");
                AssertSubCanvasWithoutRaycaster(statusPanel, "Panel_StatusIndicators");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_GoogleSatSurface_HasPartitionedOptimizedCollider()
        {
            Scene scene = OpenForInspection(IntegratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                GameObject sat = FindObjectInScene(scene, "EXPORT_GOOGLE_SAT_WM");
                Assert.That(sat, Is.Not.Null, "Falta EXPORT_GOOGLE_SAT_WM en CaceresCampusIntegrated.");
                Assert.That(sat.layer, Is.EqualTo(0), "EXPORT_GOOGLE_SAT_WM debe estar en capa Default (0).");
                Assert.That(sat.GetComponent<MeshCollider>(), Is.Null,
                    "EXPORT_GOOGLE_SAT_WM no debe tener un MeshCollider monolitico sobre todo el mapa.");

                Transform container = sat.transform.Find("EXPORT_GOOGLE_SAT_WM_Colliders");
                Assert.That(container, Is.Not.Null, "Falta el contenedor EXPORT_GOOGLE_SAT_WM_Colliders.");
                Assert.That(container.gameObject.layer, Is.EqualTo(0), "El contenedor de colliders debe estar en capa Default (0).");
                Assert.That(container.GetComponent<MeshRenderer>(), Is.Null, "El contenedor de colliders no debe tener MeshRenderer.");

                MeshCollider[] meshColliders = container.GetComponentsInChildren<MeshCollider>(true);
                BoxCollider[] boxColliders = container.GetComponentsInChildren<BoxCollider>(true);
                Assert.That(meshColliders.Length + boxColliders.Length, Is.GreaterThan(0),
                    "EXPORT_GOOGLE_SAT_WM_Colliders debe contener soporte fisico.");

                Renderer satRenderer = sat.GetComponent<Renderer>();
                float boundsSizeY = satRenderer != null ? satRenderer.bounds.size.y : 0f;
                if (boundsSizeY >= 0.25f)
                {
                    Assert.That(meshColliders.Length, Is.GreaterThan(0),
                        "Un terreno con relieve debe usar chunks MeshCollider, no un unico BoxCollider.");
                }

                for (int i = 0; i < meshColliders.Length; i++)
                {
                    MeshCollider collider = meshColliders[i];
                    Assert.That(collider.enabled, Is.True, $"El MeshCollider '{collider.name}' debe estar habilitado.");
                    Assert.That(collider.isTrigger, Is.False, $"El MeshCollider '{collider.name}' no debe ser trigger.");
                    Assert.That(collider.gameObject.layer, Is.EqualTo(0), $"El chunk '{collider.name}' debe estar en capa Default (0).");
                    Assert.That(collider.sharedMesh, Is.Not.Null, $"El MeshCollider '{collider.name}' debe tener malla.");

                    // Atajo barato: ninguna arista puede superar la diagonal del AABB.
                    // Solo se recorre la malla cuando esa cota superior ya excede el limite.
                    Bounds meshBounds = collider.sharedMesh.bounds;
                    if (meshBounds.size.magnitude > 400f)
                    {
                        float maxEdge = ComputeMaxTriangleEdge(collider.sharedMesh);
                        Assert.That(maxEdge, Is.LessThanOrEqualTo(400f),
                            $"El chunk '{collider.name}' tiene un triangulo de arista {maxEdge:F1} m (> 400 m).");
                    }
                }

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                if (refTrafico != null)
                {
                    Assert.That(refTrafico.activeSelf, Is.False, "Ref_Trafico debe permanecer inactivo.");
                }

                Assert.That(File.Exists("Assets/Scenes/CaceresCampusIntegrated/OcclusionCullingData.asset"), Is.True,
                    "Debe conservarse OcclusionCullingData.asset.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        private static float ComputeMaxTriangleEdge(Mesh mesh)
        {
            if (mesh == null || mesh.vertexCount == 0)
            {
                return 0f;
            }

            Vector3[] vertices = mesh.vertices;
            float maxEdge = 0f;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] indices = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    Vector3 a = vertices[indices[i]];
                    Vector3 b = vertices[indices[i + 1]];
                    Vector3 c = vertices[indices[i + 2]];
                    maxEdge = Mathf.Max(maxEdge, (a - b).magnitude);
                    maxEdge = Mathf.Max(maxEdge, (b - c).magnitude);
                    maxEdge = Mathf.Max(maxEdge, (c - a).magnitude);
                }
            }

            return maxEdge;
        }

        private static void AssertSubCanvasWithoutRaycaster(GameObject panelGo, string panelLabel)
        {
            Assert.That(panelGo, Is.Not.Null, $"Falta '{panelLabel}' dentro de Canvas_HUD.");
            Canvas subCanvas = panelGo.GetComponent<Canvas>();
            Assert.That(subCanvas, Is.Not.Null, $"'{panelGo.name}' debe tener un sub-Canvas.");
            Assert.That(subCanvas.overrideSorting, Is.False, $"El sub-Canvas de '{panelGo.name}' debe tener overrideSorting == false.");
            Assert.That(panelGo.GetComponent<GraphicRaycaster>(), Is.Null,
                $"'{panelGo.name}' no debe tener GraphicRaycaster.");
        }

        [Test]
        public void LowPolyNpcVisual_SharedPalette_ReusesSharedMaterialWithoutMaterialPropertyBlock()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material templateMat = new Material(urpLit);
            _createdAssets.Add(templateMat);

            LowPolyNpcVisual npc1 = CreateNpcVisual("PerfTest_Npc1", templateMat);
            LowPolyNpcVisual npc2 = CreateNpcVisual("PerfTest_Npc2", templateMat);
            LowPolyNpcVisual npc3 = CreateNpcVisual("PerfTest_Npc3", templateMat);

            Color colorA = new Color(0.20f, 0.45f, 0.75f, 1f);
            Color colorB = new Color(0.85f, 0.30f, 0.25f, 1f);

            npc1.SetTorsoColor(colorA);
            npc2.SetTorsoColor(colorA);
            npc3.SetTorsoColor(colorB);

            Material mat1 = npc1.TorsoRenderer.sharedMaterial;
            Material mat2 = npc2.TorsoRenderer.sharedMaterial;
            Material mat3 = npc3.TorsoRenderer.sharedMaterial;

            Assert.That(mat1, Is.Not.Null);
            Assert.That(mat1, Is.SameAs(mat2), "Dos NPCs con el mismo color deben compartir exactamente la misma instancia de Material.");
            Assert.That(mat3, Is.Not.SameAs(mat1), "Un NPC con otro color debe usar otro material de la paleta compartida.");
            Assert.That(npc1.TorsoRenderer.HasPropertyBlock(), Is.False, "LowPolyNpcVisual no debe usar MaterialPropertyBlock.");
            Assert.That(npc2.TorsoRenderer.HasPropertyBlock(), Is.False, "LowPolyNpcVisual no debe usar MaterialPropertyBlock.");
            Assert.That(npc3.TorsoRenderer.HasPropertyBlock(), Is.False, "LowPolyNpcVisual no debe usar MaterialPropertyBlock.");
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_HudSubCanvases_HaveCanvasAndNoGraphicRaycaster()
        {
            Scene scene = OpenForInspection(IntegratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);
                GameObject canvasHud = FindObjectInScene(scene, "Canvas_HUD");
                Assert.That(canvasHud, Is.Not.Null, "Falta Canvas_HUD en la escena integrada.");

                string[] panelNames =
                {
                    "Panel_Minimap",
                    "Panel_ShiftClock",
                    "Panel_RepositionNotification",
                    "Panel_ShiftInfo"
                };

                for (int i = 0; i < panelNames.Length; i++)
                {
                    GameObject panel = FindDescendantByName(canvasHud, panelNames[i]);
                    Assert.That(panel, Is.Not.Null, $"Falta el panel '{panelNames[i]}' bajo Canvas_HUD.");
                    Assert.That(panel.GetComponent<Canvas>(), Is.Not.Null, $"'{panelNames[i]}' debe tener su propio sub-Canvas.");
                    Assert.That(panel.GetComponent<GraphicRaycaster>(), Is.Null, $"'{panelNames[i]}' no debe tener GraphicRaycaster.");
                }
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        private LowPolyNpcVisual CreateNpcVisual(string name, Material templateMat)
        {
            GameObject root = new GameObject(name);
            _createdObjects.Add(root);
            GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            torso.name = "Torso";
            torso.transform.SetParent(root.transform, false);
            Renderer torsoRenderer = torso.GetComponent<Renderer>();
            torsoRenderer.sharedMaterial = templateMat;

            LowPolyNpcVisual visual = root.AddComponent<LowPolyNpcVisual>();
            SetPrivateField(visual, "_torsoRenderer", torsoRenderer);
            return visual;
        }

        private static GameObject FindDescendantByName(GameObject root, string name)
        {
            if (root == null)
            {
                return null;
            }

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && transforms[i].name == name)
                {
                    return transforms[i].gameObject;
                }
            }

            return null;
        }

        private TMP_Text CreateText(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private Image CreateImage(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go.GetComponent<Image>();
        }

        private static void InvokeMethod(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, $"Método '{methodName}' no encontrado en {target.GetType().Name}.");
            method.Invoke(target, null);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(field, Is.Not.Null, $"Campo '{fieldName}' no encontrado en {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void SetSerializedField(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            Assert.That(prop, Is.Not.Null, $"SerializedProperty '{propertyName}' no encontrada en {target.GetType().Name}.");
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedFloat(UnityEngine.Object target, string propertyName, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            Assert.That(prop, Is.Not.Null, $"SerializedProperty '{propertyName}' no encontrada en {target.GetType().Name}.");
            prop.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedBool(UnityEngine.Object target, string propertyName, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            Assert.That(prop, Is.Not.Null, $"SerializedProperty '{propertyName}' no encontrada en {target.GetType().Name}.");
            prop.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Scene OpenForInspection(string path, out bool openedByTest)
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

        private static void CloseIfOpened(Scene scene, bool openedByTest)
        {
            if (openedByTest && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static GameObject FindObjectInScene(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root.name == name)
                {
                    return root;
                }

                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    if (transforms[j] != null && transforms[j].name == name)
                    {
                        return transforms[j].gameObject;
                    }
                }
            }

            return null;
        }
    }
}
