using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Generador procedural de la escena greybox de pruebas (ENT-01, ENT-02, JUG-06..21, GRA-02).
    /// Construye la explanada, carretera, 6 paradas señalizadas, autobús y sesión completa
    /// con contraste de materiales y elementos visuales interactivos.
    /// Invocable por menú y reflexivamente vía bridge (/unity-execute).
    /// </summary>
    public static class GreyboxSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/GreyboxScene.unity";

        [MenuItem("CampusBusDriver/Build Greybox Scene")]
        public static string BuildGreyboxScene()
        {
            // 1. Crear escena nueva y vacía
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materiales con alto contraste de color
            Material grassMat = GetOrCreateMaterial("Mat_Grass_Green", new Color(0.298f, 0.686f, 0.314f));       // Verde césped #4CAF50
            Material roadMat = GetOrCreateMaterial("Mat_Asphalt_Dark", new Color(0.145f, 0.145f, 0.145f));       // Asfalto gris oscuro #252525
            Material busBodyMat = GetOrCreateMaterial("Mat_Bus_Blue", new Color(0.098f, 0.463f, 0.824f));        // Azul brillante #1976D2
            Material wheelMat = GetOrCreateMaterial("Mat_Wheel_Black", new Color(0.067f, 0.067f, 0.067f));       // Negro carbón #111111
            Material postMat = GetOrCreateMaterial("Mat_Post_Orange", new Color(1.0f, 0.627f, 0.0f));            // Naranja/Amarillo #FFA000
            Material curbMat = GetOrCreateMaterial("Mat_Curb_White", new Color(0.96f, 0.96f, 0.96f));            // Blanco reflectante #F5F5F5
            Material doorMat = GetOrCreateMaterial("Mat_Door_Panel", new Color(0.75f, 0.85f, 0.92f));            // Panel puerta celeste metal
            Material indicatorMat = GetOrCreateMaterial("Mat_Door_Indicator", new Color(0.95f, 0.15f, 0.15f));   // Indicador cerrado (rojo)
            Material bayMat = GetOrCreateMaterial("Mat_Stop_Bay_Yellow", new Color(1.0f, 0.85f, 0.0f));          // Señalización vial amarilla #FFD700

            // 2. Iluminación direccional
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.0f;
            dirLight.color = Color.white;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 3. Explanada base (Ground) en verde césped
            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            groundGo.name = "Ground_Greybox";
            groundGo.transform.position = new Vector3(0f, -0.5f, 0f);
            groundGo.transform.localScale = new Vector3(300f, 1f, 300f);
            groundGo.GetComponent<Renderer>().sharedMaterial = grassMat;

            // 4. Circuito de carretera rectangular cerrado (200m x 80m) en asfalto oscuro (superficie a Y = 0.02m)
            GameObject roadRoot = new GameObject("RoadCircuit");
            CreateRoadSegment(roadRoot, "Road_South", new Vector3(0f, 0.01f, -40f), new Vector3(200f, 0.02f, 12f), roadMat);
            CreateRoadSegment(roadRoot, "Road_North", new Vector3(0f, 0.01f, 40f), new Vector3(200f, 0.02f, 12f), roadMat);
            CreateRoadSegment(roadRoot, "Road_East", new Vector3(100f, 0.01f, 0f), new Vector3(12f, 0.02f, 92f), roadMat);
            CreateRoadSegment(roadRoot, "Road_West", new Vector3(-100f, 0.01f, 0f), new Vector3(12f, 0.02f, 92f), roadMat);

            // 5. Señalización de las 6 paradas de Línea Campus (LC-01 a LC-06)
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            GameObject stopsRoot = new GameObject("Stops");

            Vector3[] stopPositions = new[]
            {
                new Vector3(-50f, 0f, -40f), // LC-01 Cánovas (Tramo Sur)
                new Vector3(0f, 0f, -40f),   // LC-02 Hacienda (Tramo Sur)
                new Vector3(50f, 0f, -40f),  // LC-03 Plaza de América (Tramo Sur)
                new Vector3(100f, 0f, 0f),   // LC-04 Campus Universitario (Tramo Este)
                new Vector3(30f, 0f, 40f),   // LC-05 Ronda del Carmen (Tramo Norte)
                new Vector3(-50f, 0f, 40f)   // LC-06 San Blas (Tramo Norte)
            };

            Vector3[] curbOffsets = new[]
            {
                new Vector3(0f, 0.15f, -6.5f), // Sur (acera hacia Z negativa)
                new Vector3(0f, 0.15f, -6.5f),
                new Vector3(0f, 0.15f, -6.5f),
                new Vector3(6.5f, 0.15f, 0f),  // Este (acera hacia X positiva)
                new Vector3(0f, 0.15f, 6.5f),  // Norte (acera hacia Z positiva)
                new Vector3(0f, 0.15f, 6.5f)
            };

            Vector3[] zoneSizes = new[]
            {
                new Vector3(26f, 5f, 10f), // Sur (LC-01): 26m longitud x 5m altura x 10m profundidad
                new Vector3(26f, 5f, 10f), // Sur (LC-02)
                new Vector3(26f, 5f, 10f), // Sur (LC-03)
                new Vector3(10f, 5f, 26f), // Este (LC-04): 10m profundidad x 5m altura x 26m longitud en Z
                new Vector3(26f, 5f, 10f), // Norte (LC-05)
                new Vector3(26f, 5f, 10f)  // Norte (LC-06)
            };

            Vector3[] postOffsets = new[]
            {
                new Vector3(0f, 1.5f, -1.5f), // Paradas 0, 1, 2 (Tramo Sur): acera hacia Z negativa
                new Vector3(0f, 1.5f, -1.5f),
                new Vector3(0f, 1.5f, -1.5f),
                new Vector3(1.5f, 1.5f, 0f),  // Parada 3 (Tramo Este): acera hacia X positiva
                new Vector3(0f, 1.5f, 1.5f),  // Paradas 4, 5 (Tramo Norte): acera hacia Z positiva
                new Vector3(0f, 1.5f, 1.5f)
            };

            Vector3[] roofScales = new[]
            {
                new Vector3(4.0f, 0.15f, 2.5f),
                new Vector3(4.0f, 0.15f, 2.5f),
                new Vector3(4.0f, 0.15f, 2.5f),
                new Vector3(2.5f, 0.15f, 4.0f), // Parada 3 (Tramo Este): orientación longitudinal en Z
                new Vector3(4.0f, 0.15f, 2.5f),
                new Vector3(4.0f, 0.15f, 2.5f)
            };

            Vector3[] bayOffsets = new[]
            {
                new Vector3(0f, 0.03f, -4.25f), // Paradas 0, 1, 2 (Tramo Sur): carril adyacente a acera sur
                new Vector3(0f, 0.03f, -4.25f),
                new Vector3(0f, 0.03f, -4.25f),
                new Vector3(4.25f, 0.03f, 0f),  // Parada 3 (Tramo Este): carril adyacente a acera este
                new Vector3(0f, 0.03f, 4.25f),  // Paradas 4, 5 (Tramo Norte): carril adyacente a acera norte
                new Vector3(0f, 0.03f, 4.25f)
            };

            Vector3[] bayScales = new[]
            {
                new Vector3(18f, 0.01f, 3.5f), // Sur: 18m de longitud x 0.01m de grosor x 3.5m de ancho
                new Vector3(18f, 0.01f, 3.5f),
                new Vector3(18f, 0.01f, 3.5f),
                new Vector3(3.5f, 0.01f, 18f), // Este: 3.5m de ancho x 0.01m de grosor x 18m de longitud en Z
                new Vector3(18f, 0.01f, 3.5f), // Norte: 18m de longitud x 0.01m de grosor x 3.5m de ancho
                new Vector3(18f, 0.01f, 3.5f)
            };

            for (int i = 0; i < route.StopCount; i++)
            {
                StopDefinition stopDef = route.GetStop(i);
                Vector3 stopPos = stopPositions[i];
                Vector3 curbPos = stopPos + curbOffsets[i];

                GameObject stopParent = new GameObject($"Stop_{stopDef.Id}_{stopDef.DisplayName}");
                stopParent.transform.SetParent(stopsRoot.transform, false);
                stopParent.transform.position = stopPos;

                // Señalización horizontal de parada (Cajón amarillo en el suelo)
                GameObject bayMarking = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bayMarking.name = "StopBayMarking";
                bayMarking.transform.SetParent(stopParent.transform, false);
                bayMarking.transform.position = new Vector3(stopPos.x + bayOffsets[i].x, 0.03f, stopPos.z + bayOffsets[i].z);
                bayMarking.transform.localScale = bayScales[i];
                bayMarking.GetComponent<Renderer>().sharedMaterial = bayMat;
                UnityEngine.Object.DestroyImmediate(bayMarking.GetComponent<Collider>());

                // Acera física (Curb) en blanco reflectante
                GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                curb.name = "Curb";
                curb.transform.SetParent(stopParent.transform, false);
                curb.transform.position = curbPos;
                curb.transform.localScale = i == 3
                    ? new Vector3(0.6f, 0.3f, 18f)
                    : new Vector3(18f, 0.3f, 0.6f);
                curb.GetComponent<Renderer>().sharedMaterial = curbMat;

                // Marquesina / Poste en naranja/amarillo
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "Post";
                post.transform.SetParent(stopParent.transform, false);
                post.transform.position = curbPos + postOffsets[i];
                post.transform.localScale = new Vector3(0.3f, 3.0f, 0.3f);
                post.GetComponent<Renderer>().sharedMaterial = postMat;

                GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.name = "CanopyRoof";
                roof.transform.SetParent(stopParent.transform, false);
                roof.transform.position = post.transform.position + new Vector3(0f, 1.5f, 0f);
                roof.transform.localScale = roofScales[i];
                roof.GetComponent<Renderer>().sharedMaterial = postMat;

                // Zona de parada con trigger generoso cubriendo aproximación, bahía y acera
                Vector3 curbDir = new Vector3(curbOffsets[i].x, 0f, curbOffsets[i].z).normalized;
                Vector3 zonePos = stopPos + (curbDir * 3.5f) + new Vector3(0f, 2.5f, 0f);

                GameObject zoneGo = new GameObject("StopZone");
                zoneGo.transform.SetParent(stopParent.transform, false);
                zoneGo.transform.position = zonePos;

                BoxCollider zoneCollider = zoneGo.AddComponent<BoxCollider>();
                zoneCollider.isTrigger = true;
                zoneCollider.size = zoneSizes[i];

                StopZoneTrigger trigger = zoneGo.AddComponent<StopZoneTrigger>();
                trigger.Configure(
                    stopDef.Order,
                    stopDef.Id,
                    stopDef.DisplayName,
                    curb.transform,
                    curbTolerance: 2.0f,
                    curb.GetComponent<Collider>(),
                    busWidth: 2.05f,
                    exitGraceSeconds: 2.0f,
                    immediateExitSpeedKmh: 15.0f);

                SerializedObject triggerSo = new SerializedObject(trigger);
                triggerSo.FindProperty("_curbMarker").objectReferenceValue = curb.transform;
                triggerSo.FindProperty("_curbCollider").objectReferenceValue = curb.GetComponent<Collider>();
                triggerSo.FindProperty("_curbTolerance").floatValue = 2.0f;
                triggerSo.FindProperty("_busWidth").floatValue = 2.05f;
                triggerSo.FindProperty("_exitGraceSeconds").floatValue = 2.0f;
                triggerSo.FindProperty("_immediateExitSpeedKmh").floatValue = 15.0f;
                triggerSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 6. Autobús CampusBus (spawn cerca de LC-01 mirando al este)
            GameObject busGo = new GameObject("CampusBus");
            busGo.transform.position = new Vector3(-80f, 0.5f, -40f);
            busGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            Rigidbody busRb = busGo.AddComponent<Rigidbody>();
            busRb.mass = 9000f;
            busRb.linearDamping = 0.015f;
            busRb.angularDamping = 0.5f;
            busRb.interpolation = RigidbodyInterpolation.Interpolate;

            BoxCollider busChassisCollider = busGo.AddComponent<BoxCollider>();
            busChassisCollider.size = new Vector3(2.05f, 2.45f, 8.2f);
            busChassisCollider.center = new Vector3(0f, 1.40f, 0f);

            // Malla visual del chasis en azul brillante
            GameObject visualChassis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visualChassis.name = "VisualChassis";
            visualChassis.transform.SetParent(busGo.transform, false);
            visualChassis.transform.localPosition = new Vector3(0f, 1.40f, 0f);
            visualChassis.transform.localScale = new Vector3(2.05f, 2.45f, 8.2f);
            UnityEngine.Object.DestroyImmediate(visualChassis.GetComponent<Collider>());
            visualChassis.GetComponent<Renderer>().sharedMaterial = busBodyMat;

            // Paneles visuales de puertas en lateral derecho (X = +1.035m)
            GameObject frontDoor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frontDoor.name = "FrontDoorPanel";
            frontDoor.transform.SetParent(busGo.transform, false);
            frontDoor.transform.localPosition = new Vector3(1.035f, 1.25f, 2.6f);
            frontDoor.transform.localScale = new Vector3(0.07f, 1.85f, 0.9f);
            UnityEngine.Object.DestroyImmediate(frontDoor.GetComponent<Collider>());
            frontDoor.GetComponent<Renderer>().sharedMaterial = doorMat;

            GameObject rearDoor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rearDoor.name = "RearDoorPanel";
            rearDoor.transform.SetParent(busGo.transform, false);
            rearDoor.transform.localPosition = new Vector3(1.035f, 1.25f, -1.8f);
            rearDoor.transform.localScale = new Vector3(0.07f, 1.85f, 0.9f);
            UnityEngine.Object.DestroyImmediate(rearDoor.GetComponent<Collider>());
            rearDoor.GetComponent<Renderer>().sharedMaterial = doorMat;

            // Indicador luminoso de estado de puertas
            GameObject doorIndicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            doorIndicator.name = "DoorIndicatorLight";
            doorIndicator.transform.SetParent(busGo.transform, false);
            doorIndicator.transform.localPosition = new Vector3(1.07f, 2.38f, 2.6f);
            doorIndicator.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
            UnityEngine.Object.DestroyImmediate(doorIndicator.GetComponent<Collider>());
            Renderer indicatorRenderer = doorIndicator.GetComponent<Renderer>();
            indicatorRenderer.sharedMaterial = indicatorMat;

            // 4 WheelColliders con ruedas visuales en negro carbón
            WheelCollider wheelFL = CreateWheel(busGo, "Wheel_FL", new Vector3(-0.98f, 0.45f, 2.45f), wheelMat);
            WheelCollider wheelFR = CreateWheel(busGo, "Wheel_FR", new Vector3(0.98f, 0.45f, 2.45f), wheelMat);
            WheelCollider wheelRL = CreateWheel(busGo, "Wheel_RL", new Vector3(-0.98f, 0.45f, -2.45f), wheelMat);
            WheelCollider wheelRR = CreateWheel(busGo, "Wheel_RR", new Vector3(0.98f, 0.45f, -2.45f), wheelMat);

            // Componentes de control
            BusController busController = busGo.AddComponent<BusController>();
            busController.ConfigureWheels(wheelFL, wheelFR, wheelRL, wheelRR);

            BusInputReader busInputReader = busGo.AddComponent<BusInputReader>();
            busController.InputReader = busInputReader;

            BusDoorController busDoorController = busGo.AddComponent<BusDoorController>();
            busDoorController.SetInputReader(busInputReader);
            busDoorController.ConfigureVisuals(
                frontDoor.transform,
                rearDoor.transform,
                new Vector3(0f, 0f, 0.85f),
                indicatorRenderer);

            BusOccupancyDynamics busOccupancy = busGo.AddComponent<BusOccupancyDynamics>();
            BusCollisionMonitor busCollisionMonitor = busGo.AddComponent<BusCollisionMonitor>();

            // 7. SessionManager con ShiftSessionController
            GameObject sessionGo = new GameObject("SessionManager");
            ShiftSessionController sessionController = sessionGo.AddComponent<ShiftSessionController>();

            // Enlazar campos serializados
            SerializedObject sessionSo = new SerializedObject(sessionController);
            sessionSo.FindProperty("_busController").objectReferenceValue = busController;
            sessionSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            sessionSo.FindProperty("_occupancyDynamics").objectReferenceValue = busOccupancy;
            sessionSo.FindProperty("_inputReader").objectReferenceValue = busInputReader;
            sessionSo.FindProperty("_collisionMonitor").objectReferenceValue = busCollisionMonitor;
            sessionSo.FindProperty("_autoStartShift").boolValue = false;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 7.b. NPCs Low-Poly, StopPassengerVisualizer y paso de cebra sur (JUG-15, JUG-16)
            LowPolyNpcBuilder.EnsureNpcAssets(out GameObject npcPrefab, out Material npcTorsoMat, out Material npcSkinMat);
            LowPolyNpcBuilder.CreateNpcCoordinator(sessionController, busController, npcPrefab, npcTorsoMat, npcSkinMat);

            GameObject crosswalksRoot = new GameObject("Crosswalks");
            LowPolyNpcBuilder.CreateCrosswalk(
                crosswalksRoot.transform,
                "Crosswalk_South",
                new Vector3(25f, 0.02f, -40f),
                Vector3.right,
                Vector3.up,
                crossingLength: 11f,
                curbMat,
                npcPrefab,
                npcTorsoMat,
                npcSkinMat,
                sessionController,
                pedestrianCount: 1,
                startAtOppositeCurb: false);

            // 8. Cámara en tercera persona
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();

            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = busGo.transform;
            cameraFollow.Offset = new Vector3(0f, 3.9f, -7.8f);
            cameraFollow.LookOffset = new Vector3(0f, 1.45f, 0f);
            cameraFollow.MinDistance = 3.5f;
            cameraFollow.MaxDistance = 20.0f;
            cameraFollow.SnapToTarget();

            // 9. UI Canvas y EventSystem (INT-01, INT-03, INT-10, INT-12, JUG-08) con tema CampusUiThemeAsset
            CampusUiThemeAsset theme = LoadOrCreateThemeAsset();
            Color hudSurface = new Color(theme.SurfaceBase.r, theme.SurfaceBase.g, theme.SurfaceBase.b, 0.94f);
            Color modalSurface = new Color(theme.SurfaceBase.r, theme.SurfaceBase.g, theme.SurfaceBase.b, 0.97f);

            GameObject canvasGo = new GameObject("Canvas_HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // EventSystem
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

            // A. Panel_TopHUD con DrivingHUDController
            GameObject topHudPanel = CreatePanel(
                canvasGo.transform,
                "Panel_TopHUD",
                hudSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 75f));

            TextMeshProUGUI speedText = CreateText(
                topHudPanel.transform,
                "Text_Speedometer",
                "0 km/h",
                28f,
                TextRole.Led,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(30f, 0f),
                new Vector2(340f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI nextStopText = CreateText(
                topHudPanel.transform,
                "Text_NextStop",
                "Próxima parada: LC-01 Cánovas",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(380f, 0f),
                new Vector2(450f, 50f),
                theme);

            TextMeshProUGUI occupancyText = CreateText(
                topHudPanel.transform,
                "Text_Occupancy",
                "Pasajeros: 0 / 40",
                20f,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.TextOnDark,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-580f, 0f),
                new Vector2(280f, 50f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI doorsText = CreateText(
                topHudPanel.transform,
                "Text_DoorsState",
                "Puertas: CERRADAS",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineRight,
                theme.AlertRed,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-330f, 0f),
                new Vector2(210f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI clockText = CreateText(
                topHudPanel.transform,
                "Text_Clock",
                "09:00 | Restante: 3h 00m",
                22f,
                TextRole.Led,
                TextAlignmentOptions.MidlineRight,
                theme.TextOnDark,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-30f, 0f),
                new Vector2(290f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // A.2. Panel_StressAndHorn debajo de Panel_TopHUD
            GameObject stressHornPanel = CreatePanel(
                canvasGo.transform,
                "Panel_StressAndHorn",
                hudSurface,
                theme.CardSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(20f, -85f),
                new Vector2(380f, 76f));

            TextMeshProUGUI stressText = CreateText(
                stressHornPanel.transform,
                "Text_Stress",
                "Estrés: 0 %",
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(12f, -6f),
                new Vector2(160f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI hornStatusText = CreateText(
                stressHornPanel.transform,
                "Text_HornStatus",
                "Claxon [H]: LISTO",
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.BusGreenSoft,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-12f, -6f),
                new Vector2(190f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject stressBarBg = CreatePanel(
                stressHornPanel.transform,
                "StressBar_Background",
                theme.ProgressTrackBackground,
                theme.LedHousingSkin,
                theme.BorderGranite,
                1f,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 10f),
                new Vector2(-24f, 22f));
            stressBarBg.GetComponent<Image>().raycastTarget = false;

            GameObject stressBarFillGo = new GameObject("StressBar_Fill", typeof(RectTransform), typeof(Image));
            stressBarFillGo.transform.SetParent(stressBarBg.transform, false);
            RectTransform stressFillRt = stressBarFillGo.GetComponent<RectTransform>();
            stressFillRt.anchorMin = Vector2.zero;
            stressFillRt.anchorMax = Vector2.one;
            stressFillRt.offsetMin = new Vector2(2f, 2f);
            stressFillRt.offsetMax = new Vector2(-2f, -2f);

            Image stressBarFill = stressBarFillGo.GetComponent<Image>();
            stressBarFill.sprite = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            stressBarFill.color = theme.StressZoneGreen;
            stressBarFill.type = Image.Type.Filled;
            stressBarFill.fillMethod = Image.FillMethod.Horizontal;
            stressBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            stressBarFill.fillAmount = 0f;
            stressBarFill.raycastTarget = false;

            DrivingHUDController hudController = topHudPanel.AddComponent<DrivingHUDController>();
            SerializedObject hudSo = new SerializedObject(hudController);
            hudSo.FindProperty("_theme").objectReferenceValue = theme;
            hudSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            hudSo.FindProperty("_busController").objectReferenceValue = busController;
            hudSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            hudSo.FindProperty("_speedometerText").objectReferenceValue = speedText;
            hudSo.FindProperty("_clockText").objectReferenceValue = clockText;
            hudSo.FindProperty("_occupancyText").objectReferenceValue = occupancyText;
            hudSo.FindProperty("_doorsStateText").objectReferenceValue = doorsText;
            hudSo.FindProperty("_nextStopText").objectReferenceValue = nextStopText;
            hudSo.FindProperty("_stressBarFill").objectReferenceValue = stressBarFill;
            hudSo.FindProperty("_stressText").objectReferenceValue = stressText;
            hudSo.FindProperty("_hornStatusText").objectReferenceValue = hornStatusText;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // B. Panel_ShiftSummary con ShiftSummaryUI (se crea antes para que PauseMenu pueda enlazarlo)
            GameObject summaryPanel = CreatePanel(
                canvasGo.transform,
                "Panel_ShiftSummary",
                modalSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 640f));

            TextMeshProUGUI summaryTitleText = CreateText(
                summaryPanel.transform,
                "Text_SummaryTitle",
                "RESUMEN DE JORNADA",
                30f,
                TextRole.Title,
                TextAlignmentOptions.Center,
                theme.SignalAmber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(700f, 50f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI passengersSummaryText = CreateText(
                summaryPanel.transform,
                "Text_PassengersSummary",
                "Pasajeros transportados: 0 / 0 (NO ALCANZADO)\nNo transportados: 0 (En espera: 0, A bordo: 0)",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextOnDark,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -110f),
                new Vector2(700f, 70f),
                theme);

            TextMeshProUGUI incidentsSummaryText = CreateText(
                summaryPanel.transform,
                "Text_IncidentsSummary",
                "Choques: 0\nAtropellos: 0\nParadas saltadas: 0\nParadas mal posicionadas: 0\nArranques indebidos: 0\nExcesos de velocidad: 0\nTotal incidentes: 0",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -200f),
                new Vector2(700f, 170f),
                theme);

            TextMeshProUGUI reputationSummaryText = CreateText(
                summaryPanel.transform,
                "Text_ReputationSummary",
                "Reputación inicial: 50.0\nVariación: +0.0 pts\nReputación final: 50.0",
                18f,
                TextRole.Data,
                TextAlignmentOptions.TopLeft,
                theme.BusGreenSoft,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -385f),
                new Vector2(700f, 78f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI stressSummaryText = CreateText(
                summaryPanel.transform,
                "Text_StressSummary",
                "Estrés final: 0.0 / 100 (Zona roja: 0.0 s)",
                18f,
                TextRole.Data,
                TextAlignmentOptions.TopLeft,
                theme.SignalAmber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -475f),
                new Vector2(700f, 40f),
                theme,
                FontStyles.Bold);

            Button summaryContinueButton = CreateButton(
                summaryPanel.transform,
                "Btn_Continue",
                "Continuar / Reiniciar",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 45f),
                new Vector2(280f, 52f),
                ButtonRole.Primary,
                theme);

            ShiftSummaryUI summaryUI = canvasGo.AddComponent<ShiftSummaryUI>();
            SerializedObject summarySo = new SerializedObject(summaryUI);
            summarySo.FindProperty("_theme").objectReferenceValue = theme;
            summarySo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            summarySo.FindProperty("_summaryPanel").objectReferenceValue = summaryPanel;
            summarySo.FindProperty("_titleText").objectReferenceValue = summaryTitleText;
            summarySo.FindProperty("_passengersText").objectReferenceValue = passengersSummaryText;
            summarySo.FindProperty("_incidentsText").objectReferenceValue = incidentsSummaryText;
            summarySo.FindProperty("_reputationText").objectReferenceValue = reputationSummaryText;
            summarySo.FindProperty("_stressSummaryText").objectReferenceValue = stressSummaryText;
            summarySo.FindProperty("_continueButton").objectReferenceValue = summaryContinueButton;
            summarySo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            summarySo.ApplyModifiedPropertiesWithoutUndo();
            summaryPanel.SetActive(false);

            // C. Panel_PauseMenu con PauseMenuController
            GameObject pausePanel = CreatePanel(
                canvasGo.transform,
                "Panel_PauseMenu",
                modalSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(480f, 420f));

            CreateText(
                pausePanel.transform,
                "Text_PauseTitle",
                "JUEGO EN PAUSA",
                32f,
                TextRole.Title,
                TextAlignmentOptions.Center,
                theme.TextOnDark,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(440f, 50f),
                theme,
                FontStyles.Bold);

            Button resumeButton = CreateButton(
                pausePanel.transform,
                "Btn_Resume",
                "Reanudar",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 50f),
                new Vector2(280f, 50f),
                ButtonRole.Primary,
                theme);

            Button restartButton = CreateButton(
                pausePanel.transform,
                "Btn_Restart",
                "Reiniciar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(280f, 50f),
                ButtonRole.Secondary,
                theme);

            Button abandonButton = CreateButton(
                pausePanel.transform,
                "Btn_Abandon",
                "Abandonar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -90f),
                new Vector2(280f, 50f),
                ButtonRole.Danger,
                theme);

            CreateText(
                pausePanel.transform,
                "Text_PauseHint",
                "Pulsa Escape o P para alternar la pausa",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.Center,
                theme.TextMutedOnDark,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 25f),
                new Vector2(440f, 34f),
                theme);

            PauseMenuController pauseController = canvasGo.AddComponent<PauseMenuController>();
            SerializedObject pauseSo = new SerializedObject(pauseController);
            pauseSo.FindProperty("_theme").objectReferenceValue = theme;
            pauseSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            pauseSo.FindProperty("_pausePanel").objectReferenceValue = pausePanel;
            pauseSo.FindProperty("_resumeButton").objectReferenceValue = resumeButton;
            pauseSo.FindProperty("_restartButton").objectReferenceValue = restartButton;
            pauseSo.FindProperty("_abandonButton").objectReferenceValue = abandonButton;
            pauseSo.FindProperty("_summaryUI").objectReferenceValue = summaryUI;
            pauseSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            pauseSo.ApplyModifiedPropertiesWithoutUndo();
            pausePanel.SetActive(false);

            // D. Panel_StartPrompt con StartShiftPromptUI
            GameObject promptPanel = CreatePanel(
                canvasGo.transform,
                "Panel_StartPrompt",
                modalSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(700f, 320f));

            CreateText(
                promptPanel.transform,
                "Text_PromptTitle",
                "CAMPUS BUS DRIVER - CÁCERES",
                26f,
                TextRole.Title,
                TextAlignmentOptions.Center,
                theme.SignalAmber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(660f, 45f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI promptDescText = CreateText(
                promptPanel.transform,
                "Text_PromptDesc",
                "LÍNEA CAMPUS - TURNO DE MAÑANA (09:00 - 12:00)\nPulsa cualquier tecla o haz clic para iniciar la jornada",
                20f,
                TextRole.Body,
                TextAlignmentOptions.Center,
                theme.TextOnDark,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f),
                new Vector2(640f, 70f),
                theme);

            Button startButton = CreateButton(
                promptPanel.transform,
                "Btn_StartShift",
                "Comenzar Jornada",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 45f),
                new Vector2(260f, 55f),
                ButtonRole.Primary,
                theme);

            StartShiftPromptUI promptUI = canvasGo.AddComponent<StartShiftPromptUI>();
            SerializedObject promptSo = new SerializedObject(promptUI);
            promptSo.FindProperty("_theme").objectReferenceValue = theme;
            promptSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            promptSo.FindProperty("_promptPanel").objectReferenceValue = promptPanel;
            promptSo.FindProperty("_promptText").objectReferenceValue = promptDescText;
            promptSo.FindProperty("_startButton").objectReferenceValue = startButton;
            promptSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            promptSo.ApplyModifiedPropertiesWithoutUndo();
            promptPanel.SetActive(true);

            SerializedObject pausePromptLinkSo = new SerializedObject(pauseController);
            pausePromptLinkSo.FindProperty("_startPromptUI").objectReferenceValue = promptUI;
            pausePromptLinkSo.ApplyModifiedPropertiesWithoutUndo();

            // 10. Guardar escena
            EnsureDirectoryExists("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            string resultJson = $"{{\"status\":\"success\",\"scene\":\"{ScenePath}\",\"stops\":{route.StopCount},\"bus\":\"{busGo.name}\"}}";
            Debug.Log($"[GreyboxSceneBuilder] Escena construida con éxito con materiales de contraste y UI completa en {ScenePath}");
            return resultJson;
        }

        private static GameObject CreateRoadSegment(GameObject parent, string name, Vector3 pos, Vector3 scale, Material roadMat)
        {
            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            segment.name = name;
            segment.transform.SetParent(parent.transform, false);
            segment.transform.position = pos;
            segment.transform.localScale = scale;
            if (roadMat != null)
            {
                segment.GetComponent<Renderer>().sharedMaterial = roadMat;
            }
            return segment;
        }

        private static WheelCollider CreateWheel(GameObject parent, string name, Vector3 localPos, Material wheelMat)
        {
            GameObject wheelGo = new GameObject(name);
            wheelGo.transform.SetParent(parent.transform, false);
            wheelGo.transform.localPosition = localPos;

            WheelCollider wc = wheelGo.AddComponent<WheelCollider>();
            wc.radius = 0.45f;
            wc.suspensionDistance = 0.22f;
            wc.mass = 50f;

            JointSpring spring = wc.suspensionSpring;
            spring.spring = 35000f;
            spring.damper = 4500f;
            spring.targetPosition = 0.5f;
            wc.suspensionSpring = spring;

            WheelFrictionCurve fFriction = wc.forwardFriction;
            fFriction.extremumSlip = 0.3f;
            fFriction.extremumValue = 1.15f;
            fFriction.asymptoteSlip = 0.6f;
            fFriction.asymptoteValue = 0.80f;
            fFriction.stiffness = 1.25f;
            wc.forwardFriction = fFriction;

            WheelFrictionCurve sFriction = wc.sidewaysFriction;
            sFriction.extremumSlip = 0.25f;
            sFriction.extremumValue = 1.15f;
            sFriction.asymptoteSlip = 0.5f;
            sFriction.asymptoteValue = 0.80f;
            sFriction.stiffness = 1.25f;
            wc.sidewaysFriction = sFriction;

            // Rueda visual cilíndrica en negro carbón
            GameObject visualWheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visualWheel.name = "VisualWheel";
            visualWheel.transform.SetParent(wheelGo.transform, false);
            visualWheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            visualWheel.transform.localScale = new Vector3(0.82f, 0.20f, 0.82f);
            UnityEngine.Object.DestroyImmediate(visualWheel.GetComponent<Collider>());
            if (wheelMat != null)
            {
                visualWheel.GetComponent<Renderer>().sharedMaterial = wheelMat;
            }

            return wc;
        }

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            EnsureDirectoryExists("Assets/Materials/Greybox");
            string assetPath = $"Assets/Materials/Greybox/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }
                if (shader == null)
                {
                    shader = Shader.Find("Hidden/InternalErrorShader");
                }

                mat = new Material(shader) { name = name };
                SetMaterialColor(mat, color);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                SetMaterialColor(mat, color);
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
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

        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Color color,
            Sprite skin,
            Color borderColor,
            float borderThickness,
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
            CampusUiTheme.ApplyImageSkin(img, skin, color);
            img.raycastTarget = true;
            CampusUiTheme.ApplyBorder(panelGo, borderColor, borderThickness);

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
            TextWrappingModes wrapping = TextWrappingModes.Normal)
        {
            GameObject textGo = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(parent, false);

            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI text = textGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = theme.GetFont(role);
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = Mathf.Max(theme.MinTextSize, fontSize);
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = color;
            text.text = initialText;
            text.textWrappingMode = wrapping;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            CampusUiThemeAsset theme)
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
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            CreateText(
                btnGo.transform,
                "Label",
                label,
                theme.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.GetButtonForegroundColor(role),
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            return btn;
        }

        private static void EnsureDirectoryExists(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
        }
    }
}
