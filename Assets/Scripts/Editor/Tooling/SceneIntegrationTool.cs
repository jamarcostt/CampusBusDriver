using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Passengers;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Crea una nueva escena integrada combinando el mapa decorado de CaceresCampusDef1
    /// con el vehículo, lógica de sesión, peatones, iluminación y HUD temático de CaceresCampusScene.
    /// </summary>
    public static class SceneIntegrationTool
    {
        private const string DecoratedScenePath = "Assets/Scenes/CaceresCampusDef1.unity";
        private const string DevelopScenePath = "Assets/Scenes/CaceresCampusScene.unity";
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        public static string FinalizeIntegrationAndMenuFlow(string argsJson = null)
        {
            // 1. Mover Panel_PassengersAndDoors en CaceresCampusIntegrated.unity debajo de Panel_StressAndHorn
            Scene integrated = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            GameObject canvas = FindRoot(integrated, "Canvas_HUD");
            if (canvas == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Canvas_HUD en CaceresCampusIntegrated.unity.\"}";
            }

            Transform passTr = canvas.transform.Find("Panel_PassengersAndDoors");
            if (passTr is RectTransform passRt)
            {
                passRt.anchorMin = new Vector2(0f, 1f);
                passRt.anchorMax = new Vector2(0f, 1f);
                passRt.pivot = new Vector2(0f, 1f);
                passRt.anchoredPosition = new Vector2(24f, -140f);
            }

            EditorSceneManager.MarkSceneDirty(integrated);
            EditorSceneManager.SaveScene(integrated, IntegratedScenePath);

            // 2. Añadir CaceresCampusIntegrated.unity a EditorBuildSettings.scenes si no está
            var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool foundInBuild = false;
            for (int i = 0; i < buildScenes.Count; i++)
            {
                if (buildScenes[i].path == IntegratedScenePath)
                {
                    buildScenes[i].enabled = true;
                    foundInBuild = true;
                    break;
                }
            }
            if (!foundInBuild)
            {
                buildScenes.Add(new EditorBuildSettingsScene(IntegratedScenePath, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }

            // 3. Actualizar MainMenuUIController._gameplaySceneName en MainMenuScene.unity
            const string mainMenuPath = "Assets/Scenes/MainMenuScene.unity";
            Scene menuScene = EditorSceneManager.OpenScene(mainMenuPath, OpenSceneMode.Additive);
            bool updatedMenu = false;
            try
            {
                foreach (GameObject root in menuScene.GetRootGameObjects())
                {
                    var menuCtrl = root.GetComponentInChildren<CampusBusDriver.Runtime.UI.MainMenuUIController>(true);
                    if (menuCtrl != null)
                    {
                        SerializedObject mso = new SerializedObject(menuCtrl);
                        mso.FindProperty("_gameplaySceneName").stringValue = "CaceresCampusIntegrated";
                        mso.ApplyModifiedPropertiesWithoutUndo();
                        updatedMenu = true;
                        break;
                    }
                }

                if (updatedMenu)
                {
                    EditorSceneManager.MarkSceneDirty(menuScene);
                    EditorSceneManager.SaveScene(menuScene, mainMenuPath);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(menuScene, true);
            }

            return $"{{\"status\":\"success\",\"integratedScene\":\"{IntegratedScenePath}\",\"addedToBuild\":true,\"menuUpdated\":{(updatedMenu ? "true" : "false")}}}";
        }

        /// <summary>
        /// Sincroniza de forma incremental Panel_PauseMenu (con Btn_Help), Panel_HelpModal,
        /// Panel_StartCountdown, PauseMenuController y StartShiftPromptUI en CaceresCampusIntegrated.unity
        /// sin alterar MinimapController ni el entorno decorado.
        /// </summary>
        [MenuItem("CampusBusDriver/Rebuild HUD in Integrated Scene")]
        public static string RebuildHudInIntegratedScene(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);

            GameObject oldCanvas = FindRoot(scene, "Canvas_HUD");
            GameObject preservedMinimap = null;
            AudioClip preservedClockAlarmClip = null;
            AudioClip preservedClockTickTockClip = null;
            float preservedClockAlarmVolume = 0.45f;
            float preservedClockTickTockVolume = 0.95f;
            AudioClip[] preservedPaClips = null;
            float preservedPaVolume = 0.70f;
            bool hasPreservedHudAudio = false;
            if (oldCanvas != null)
            {
                DrivingHUDController oldHud = oldCanvas.GetComponentInChildren<DrivingHUDController>(true);
                if (oldHud != null)
                {
                    SerializedObject oldHudSo = new SerializedObject(oldHud);
                    preservedClockAlarmClip = oldHudSo.FindProperty("_clockAlarmClip")?.objectReferenceValue as AudioClip;
                    preservedClockTickTockClip = oldHudSo.FindProperty("_clockTickTockClip")?.objectReferenceValue as AudioClip;
                    SerializedProperty alarmVolProp = oldHudSo.FindProperty("_clockAlarmVolume");
                    if (alarmVolProp != null) preservedClockAlarmVolume = alarmVolProp.floatValue;
                    SerializedProperty tickVolProp = oldHudSo.FindProperty("_clockTickTockVolume");
                    if (tickVolProp != null) preservedClockTickTockVolume = tickVolProp.floatValue;
                    SerializedProperty paVolProp = oldHudSo.FindProperty("_nextStopAnnouncementVolume");
                    if (paVolProp != null) preservedPaVolume = paVolProp.floatValue;
                    SerializedProperty paProp = oldHudSo.FindProperty("_nextStopAnnouncementClips");
                    if (paProp != null && paProp.isArray && paProp.arraySize > 0)
                    {
                        preservedPaClips = new AudioClip[paProp.arraySize];
                        for (int i = 0; i < paProp.arraySize; i++)
                        {
                            preservedPaClips[i] = paProp.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
                        }
                    }
                    hasPreservedHudAudio = true;
                }

                Transform minimapTf = oldCanvas.transform.Find("Panel_Minimap");
                if (minimapTf != null)
                {
                    preservedMinimap = minimapTf.gameObject;
                    preservedMinimap.transform.SetParent(null, false);
                    SceneManager.MoveGameObjectToScene(preservedMinimap, scene);
                }

                Object.DestroyImmediate(oldCanvas);
            }

            ShiftSessionController sessionCtrl = Object.FindAnyObjectByType<ShiftSessionController>();
            BusController busCtrl = Object.FindAnyObjectByType<BusController>();
            BusDoorController doorCtrl = Object.FindAnyObjectByType<BusDoorController>();
            CameraFollow camFollow = Object.FindAnyObjectByType<CameraFollow>();

            bool linkedTrafficNetwork = false;
            if (sessionCtrl != null)
            {
                SerializedObject sessionSo = new SerializedObject(sessionCtrl);
                SerializedProperty trafficProp = sessionSo.FindProperty("_trafficNetworkAsset");
                if (trafficProp != null && trafficProp.objectReferenceValue == null)
                {
                    string[] guids = AssetDatabase.FindAssets("t:TrafficNetworkAsset");
                    if (guids.Length > 0)
                    {
                        TrafficNetworkAsset asset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
                        if (asset != null)
                        {
                            trafficProp.objectReferenceValue = asset;
                            sessionSo.ApplyModifiedPropertiesWithoutUndo();
                            linkedTrafficNetwork = true;
                        }
                    }
                }
            }

            GameObject refTrafico = FindRoot(scene, "Ref_Trafico");
            if (refTrafico != null && refTrafico.activeSelf)
            {
                refTrafico.SetActive(false);
            }

            Canvas newCanvas = DrivingHudScaffoldBuilder.BuildHudAndEventSystem(
                sessionCtrl,
                busCtrl,
                doorCtrl,
                camFollow);

            if (preservedMinimap != null && newCanvas != null)
            {
                preservedMinimap.transform.SetParent(newCanvas.transform, false);
                preservedMinimap.transform.SetSiblingIndex(0);
            }

            if (hasPreservedHudAudio && newCanvas != null)
            {
                DrivingHUDController newHud = newCanvas.GetComponentInChildren<DrivingHUDController>(true);
                if (newHud != null)
                {
                    SerializedObject newHudSo = new SerializedObject(newHud);
                    SerializedProperty alarmProp = newHudSo.FindProperty("_clockAlarmClip");
                    if (alarmProp != null) alarmProp.objectReferenceValue = preservedClockAlarmClip;
                    SerializedProperty tickProp = newHudSo.FindProperty("_clockTickTockClip");
                    if (tickProp != null) tickProp.objectReferenceValue = preservedClockTickTockClip;
                    SerializedProperty alarmVolProp = newHudSo.FindProperty("_clockAlarmVolume");
                    if (alarmVolProp != null) alarmVolProp.floatValue = preservedClockAlarmVolume;
                    SerializedProperty tickVolProp = newHudSo.FindProperty("_clockTickTockVolume");
                    if (tickVolProp != null) tickVolProp.floatValue = preservedClockTickTockVolume;
                    SerializedProperty paVolProp = newHudSo.FindProperty("_nextStopAnnouncementVolume");
                    if (paVolProp != null) paVolProp.floatValue = preservedPaVolume;
                    SerializedProperty paProp = newHudSo.FindProperty("_nextStopAnnouncementClips");
                    if (paProp != null && preservedPaClips != null)
                    {
                        paProp.arraySize = preservedPaClips.Length;
                        for (int i = 0; i < preservedPaClips.Length; i++)
                        {
                            paProp.GetArrayElementAtIndex(i).objectReferenceValue = preservedPaClips[i];
                        }
                    }
                    newHudSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(newHud);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IntegratedScenePath);

            return $"{{\"status\":\"success\",\"scene\":\"{IntegratedScenePath}\",\"minimapPreserved\":{(preservedMinimap != null ? "true" : "false")},\"linkedTrafficNetwork\":{(linkedTrafficNetwork ? "true" : "false")}}}";
        }

        [MenuItem("CampusBusDriver/Sync Help and Pause in Integrated Scene")]
        public static string SyncHelpAndPauseInIntegratedScene(string argsJson = null)
        {
            return SyncHelpPauseAndCountdownInScene(IntegratedScenePath);
        }

        public static string SyncHelpAndPauseInGreyboxScene(string argsJson = null)
        {
            return SyncHelpPauseAndCountdownInScene("Assets/Scenes/GreyboxScene.unity");
        }

        [MenuItem("CampusBusDriver/Sync Analog Clock in Integrated Scene")]
        public static string SyncAnalogClockInIntegratedScene(string argsJson = null)
        {
            return SyncAnalogClockInScene(IntegratedScenePath);
        }

        public static string SyncAnalogClockInGreyboxScene(string argsJson = null)
        {
            return SyncAnalogClockInScene("Assets/Scenes/GreyboxScene.unity");
        }

        public static string SyncAnalogClockInScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject canvas = FindRoot(scene, "Canvas_HUD");
            if (canvas == null)
            {
                return $"{{\"status\":\"error\",\"message\":\"No se encontró Canvas_HUD en {scenePath}.\"}}";
            }

            Transform existingClock = canvas.transform.Find("Panel_ShiftClock");
            int targetSiblingIndex = 1;
            if (existingClock != null)
            {
                targetSiblingIndex = existingClock.GetSiblingIndex();
                Object.DestroyImmediate(existingClock.gameObject);
            }
            else
            {
                Transform ledPanel = canvas.transform.Find("Panel_NextStopLed");
                if (ledPanel != null)
                {
                    targetSiblingIndex = ledPanel.GetSiblingIndex() + 1;
                }
            }

            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(
                CampusBusDriver.Editor.Scaffolding.CampusUiAssetPipeline.ThemeAssetPath);

            AnalogShiftClockWidget clockWidget = DrivingHudScaffoldBuilder.BuildShiftClockPanel(canvas.transform, theme);
            int maxIndex = Mathf.Max(0, canvas.transform.childCount - 1);
            clockWidget.transform.SetSiblingIndex(Mathf.Clamp(targetSiblingIndex, 0, maxIndex));

            DrivingHUDController hudController = canvas.GetComponent<DrivingHUDController>();
            if (hudController == null)
            {
                hudController = Object.FindAnyObjectByType<DrivingHUDController>();
            }

            if (hudController != null)
            {
                SerializedObject hudSo = new SerializedObject(hudController);
                SerializedProperty analogProp = hudSo.FindProperty("_analogShiftClock");
                if (analogProp != null)
                {
                    analogProp.objectReferenceValue = clockWidget;
                }

                SerializedProperty clockTextProp = hudSo.FindProperty("_clockText");
                if (clockTextProp != null)
                {
                    clockTextProp.objectReferenceValue = null;
                }

                SerializedProperty remainingClockProp = hudSo.FindProperty("_remainingClockText");
                if (remainingClockProp != null)
                {
                    remainingClockProp.objectReferenceValue = null;
                }

                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);

            return $"{{\"status\":\"success\",\"scene\":\"{scenePath}\",\"analogClockSynced\":true,\"siblingIndex\":{clockWidget.transform.GetSiblingIndex()}}}";
        }

        private static string SyncHelpPauseAndCountdownInScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject canvas = FindRoot(scene, "Canvas_HUD");
            if (canvas == null)
            {
                return $"{{\"status\":\"error\",\"message\":\"No se encontró Canvas_HUD en {scenePath}.\"}}";
            }

            string[] panelsToReplace =
            {
                "Panel_HelpModal",
                "Panel_PauseMenu",
                "Panel_StartPrompt",
                "Panel_StartCountdown"
            };
            foreach (string panelName in panelsToReplace)
            {
                Transform existingPanel = canvas.transform.Find(panelName);
                if (existingPanel != null)
                {
                    Object.DestroyImmediate(existingPanel.gameObject);
                }
            }

            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(
                CampusBusDriver.Editor.Scaffolding.CampusUiAssetPipeline.ThemeAssetPath);
            ShiftSessionController sessionCtrl = Object.FindAnyObjectByType<ShiftSessionController>();
            ShiftSummaryUI summaryUI = Object.FindAnyObjectByType<ShiftSummaryUI>();
            CameraFollow cameraFollow = Object.FindAnyObjectByType<CameraFollow>();
            BusInputReader busInputReader = Object.FindAnyObjectByType<BusInputReader>();

            if (sessionCtrl != null)
            {
                SerializedObject sessionSo = new SerializedObject(sessionCtrl);
                SerializedProperty autoStartProp = sessionSo.FindProperty("_autoStartShift");
                if (autoStartProp != null && autoStartProp.boolValue)
                {
                    autoStartProp.boolValue = false;
                    sessionSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            HelpPanelController helpController = DrivingHudScaffoldBuilder.BuildHelpModal(canvas, theme);
            PauseMenuController pauseController = DrivingHudScaffoldBuilder.BuildPauseMenuModal(
                canvas,
                theme,
                sessionCtrl,
                summaryUI,
                cameraFollow,
                helpController);

            StartShiftPromptUI startPrompt = DrivingHudScaffoldBuilder.BuildStartCountdownOverlay(
                canvas,
                theme,
                sessionCtrl,
                cameraFollow,
                helpController,
                busInputReader);

            SerializedObject pauseSo = new SerializedObject(pauseController);
            pauseSo.FindProperty("_startPromptUI").objectReferenceValue = startPrompt;
            pauseSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);

            bool autoStartDisabled = true;
            if (sessionCtrl != null)
            {
                SerializedObject verifySessionSo = new SerializedObject(sessionCtrl);
                SerializedProperty verifyAutoStart = verifySessionSo.FindProperty("_autoStartShift");
                autoStartDisabled = verifyAutoStart == null || !verifyAutoStart.boolValue;
            }

            return $"{{\"status\":\"success\",\"scene\":\"{scenePath}\",\"synced\":true,\"autoStartDisabled\":{(autoStartDisabled ? "true" : "false")}}}";
        }

        public static string InspectHudLayout(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject canvas = FindRoot(scene, "Canvas_HUD");
            if (canvas == null) return "Canvas_HUD not found in active scene: " + scene.path;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"Scene: {scene.path} | Canvas_HUD children ({canvas.transform.childCount}):");
            for (int i = 0; i < canvas.transform.childCount; i++)
            {
                RectTransform rt = canvas.transform.GetChild(i) as RectTransform;
                if (rt == null) continue;
                sb.AppendLine($"  {rt.name}: anchorMin={rt.anchorMin} anchorMax={rt.anchorMax} pivot={rt.pivot} pos={rt.anchoredPosition} size={rt.sizeDelta}");
            }
            return sb.ToString();
        }

        public static string BuildIntegratedScene(string argsJson = null)
        {
            // 1. Abrir la escena decorada y guardarla inmediatamente como nueva escena integrada (sin tocar el original)
            Scene targetScene = EditorSceneManager.OpenScene(DecoratedScenePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(targetScene, IntegratedScenePath);
            targetScene = SceneManager.GetActiveScene();

            // Guardar transform del autobús de la escena decorada
            Vector3 busSpawnPos = new Vector3(1887.04f, 462.90f, 1065.41f);
            Quaternion busSpawnRot = Quaternion.identity;
            GameObject oldBus = FindRoot(targetScene, "CampusBus");
            if (oldBus != null)
            {
                busSpawnPos = oldBus.transform.position;
                busSpawnRot = oldBus.transform.rotation;
            }

            // Eliminar sistemas antiguos de la nueva escena que serán sustituidos por los de develop
            string[] oldSystemRoots =
            {
                "Directional Light",
                "CampusBus",
                "SessionManager",
                "Main Camera",
                "Canvas_HUD",
                "EventSystem",
                "MinimapCamera"
            };
            foreach (string name in oldSystemRoots)
            {
                GameObject go = FindRoot(targetScene, name);
                if (go != null) Object.DestroyImmediate(go);
            }

            // 2. Abrir CaceresCampusScene.unity de forma aditiva y trasladar sus sistemas actualizados
            Scene devScene = EditorSceneManager.OpenScene(DevelopScenePath, OpenSceneMode.Additive);
            Material devSkybox = RenderSettings.skybox;
            Color devAmbient = RenderSettings.ambientLight;
            bool devFog = RenderSettings.fog;

            string[] devSystemRoots =
            {
                "Directional Light",
                "Caceres_PostProcessVolume",
                "CampusBus",
                "SessionManager",
                "NpcCoordinator",
                "Main Camera",
                "Canvas_HUD",
                "EventSystem"
            };

            List<GameObject> moved = new List<GameObject>();
            foreach (string name in devSystemRoots)
            {
                GameObject go = FindRoot(devScene, name);
                if (go != null)
                {
                    SceneManager.MoveGameObjectToScene(go, targetScene);
                    moved.Add(go);
                }
            }

            EditorSceneManager.CloseScene(devScene, true);

            // Restaurar configuración de iluminación/skybox de la escena de develop
            if (devSkybox != null) RenderSettings.skybox = devSkybox;
            RenderSettings.ambientLight = devAmbient;
            RenderSettings.fog = devFog;

            // 3. Reenlazar referencias entre los sistemas movidos y el mapa decorado
            GameObject newBusGo = FindRoot(targetScene, "CampusBus");
            BusController busCtrl = newBusGo != null ? newBusGo.GetComponent<BusController>() : null;
            BusDoorController doorCtrl = newBusGo != null ? newBusGo.GetComponent<BusDoorController>() : null;
            BusOccupancyDynamics occDyn = newBusGo != null ? newBusGo.GetComponent<BusOccupancyDynamics>() : null;

            if (newBusGo != null)
            {
                newBusGo.transform.position = busSpawnPos;
                newBusGo.transform.rotation = busSpawnRot;
            }

            GameObject camGo = FindRoot(targetScene, "Main Camera");
            if (camGo != null && newBusGo != null && camGo.TryGetComponent<CameraFollow>(out var camFollow))
            {
                camFollow.Target = newBusGo.transform;
                camFollow.SnapToTarget();
            }

            GameObject sessionGo = FindRoot(targetScene, "SessionManager");
            ShiftSessionController sessionCtrl = sessionGo != null ? sessionGo.GetComponent<ShiftSessionController>() : null;
            if (sessionCtrl != null)
            {
                SerializedObject sso = new SerializedObject(sessionCtrl);
                sso.FindProperty("_busController").objectReferenceValue = busCtrl;
                sso.FindProperty("_doorController").objectReferenceValue = doorCtrl;
                sso.FindProperty("_occupancyDynamics").objectReferenceValue = occDyn;
                sso.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject npcGo = FindRoot(targetScene, "NpcCoordinator");
            if (npcGo != null && npcGo.TryGetComponent<StopPassengerVisualizer>(out var passengerVis))
            {
                passengerVis.SetReferences(sessionCtrl, busCtrl);
            }

            // 4. Integrar CrosswalkZone en todos los pasos de peatones físicos
            int crosswalkZonesAdded = AttachCrosswalkZones(targetScene, sessionCtrl);

            // 5. Configurar el minimapa sobre el nuevo Canvas_HUD y el nuevo CampusBus
            MinimapSetupTool.SetupMinimapInActiveScene();

            EditorSceneManager.MarkSceneDirty(targetScene);
            EditorSceneManager.SaveScene(targetScene, IntegratedScenePath);

            return $"{{\"status\":\"success\",\"scene\":\"{IntegratedScenePath}\",\"movedRoots\":{moved.Count},\"crosswalkZones\":{crosswalkZonesAdded}}}";
        }

        private static int AttachCrosswalkZones(Scene scene, ShiftSessionController sessionCtrl)
        {
            GameObject cwRoot = FindRoot(scene, "Crosswalks");
            if (cwRoot == null) return 0;

            int count = 0;
            for (int i = 0; i < cwRoot.transform.childCount; i++)
            {
                Transform cw = cwRoot.transform.GetChild(i);
                if (cw.childCount < 2) continue;

                Vector3 firstWorld = cw.GetChild(0).position;
                Vector3 lastWorld = cw.GetChild(cw.childCount - 1).position;
                Vector3 dir = (lastWorld - firstWorld);
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.1f) continue;
                dir.Normalize();

                Vector3 startLocal = cw.InverseTransformPoint(firstWorld - dir * 1.5f);
                Vector3 endLocal = cw.InverseTransformPoint(lastWorld + dir * 1.5f);

                CrosswalkZone zone = cw.GetComponent<CrosswalkZone>();
                if (zone == null)
                {
                    zone = cw.gameObject.AddComponent<CrosswalkZone>();
                }

                zone.Configure(
                    startLocal,
                    endLocal,
                    useLocalOffsets: true,
                    pedestrianCount: 1,
                    startAtOppositeCurb: (i % 2 == 1),
                    sessionController: sessionCtrl);

                SerializedObject zso = new SerializedObject(zone);
                zso.FindProperty("_startCurbPoint").vector3Value = startLocal;
                zso.FindProperty("_endCurbPoint").vector3Value = endLocal;
                zso.FindProperty("_useLocalOffsets").boolValue = true;
                zso.FindProperty("_pedestrianCount").intValue = 1;
                zso.FindProperty("_startAtOppositeCurb").boolValue = (i % 2 == 1);
                zso.FindProperty("_sessionController").objectReferenceValue = sessionCtrl;
                zso.ApplyModifiedPropertiesWithoutUndo();

                count++;
            }

            return count;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == name) return go;
            }
            return null;
        }
    }
}
