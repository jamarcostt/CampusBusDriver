using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture, Category("Scene")]
    public class CaceresSceneTests
    {
        private const string ScenePath = "Assets/Scenes/CaceresCampusScene.unity";
        private const string EnvironmentFbxPath = "Assets/Models/Environment/caceres-lc.fbx";

        private Scene _loadedScene;
        private bool _openedByTest;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _openedByTest = false;
            _loadedScene = SceneManager.GetSceneByPath(ScenePath);

            if (!_loadedScene.IsValid() || !_loadedScene.isLoaded)
            {
                Assert.That(
                    File.Exists(ScenePath),
                    Is.True,
                    $"No existe el archivo de escena '{ScenePath}'.");

                _loadedScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                _openedByTest = true;
            }

            Assert.That(
                _loadedScene.IsValid() && _loadedScene.isLoaded,
                Is.True,
                $"La escena '{ScenePath}' no pudo cargarse en EditMode.");
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (_openedByTest && _loadedScene.IsValid() && _loadedScene.isLoaded)
            {
                EditorSceneManager.CloseScene(_loadedScene, true);
            }

            _openedByTest = false;
            _loadedScene = default;
        }

        private T FindInScene<T>() where T : Component
        {
            return FindInScene<T>(_loadedScene);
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

        private List<T> FindAllInScene<T>() where T : Component
        {
            var results = new List<T>();
            GameObject[] roots = _loadedScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                results.AddRange(roots[i].GetComponentsInChildren<T>(true));
            }

            return results;
        }

        private GameObject FindGameObjectInScene(string name)
        {
            return FindGameObjectInScene(_loadedScene, name);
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

        private static GameObject FindDescendantByName(GameObject root, string name)
        {
            if (root == null)
            {
                return null;
            }

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (string.Equals(transforms[i].name, name, StringComparison.Ordinal))
                {
                    return transforms[i].gameObject;
                }
            }

            return null;
        }

        private static bool HasDescendantWithNameContaining(GameObject root, string token)
        {
            if (root == null)
            {
                return false;
            }

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        [Test]
        public void CaceresCampusScene_ExistsAndContainsEnvironmentRoot()
        {
            Assert.That(File.Exists(ScenePath), Is.True, $"Debe existir la escena '{ScenePath}'.");
            Assert.That(_loadedScene.IsValid() && _loadedScene.isLoaded, Is.True);

            GameObject envRoot = FindGameObjectInScene("Caceres_Environment");
            Assert.That(envRoot, Is.Not.Null, "La escena debe contener el nodo raíz 'Caceres_Environment'.");
            Assert.That(envRoot.activeInHierarchy, Is.True, "'Caceres_Environment' debe estar activo.");

            ModelImporter importer = AssetImporter.GetAtPath(EnvironmentFbxPath) as ModelImporter;
            Assert.That(importer, Is.Not.Null, $"El asset '{EnvironmentFbxPath}' debe disponer de ModelImporter válido.");

            Assert.That(HasDescendantWithNameContaining(envRoot, "Canovas"), Is.True, "Faltan nodos del sector 'Canovas' en 'Caceres_Environment'.");
            Assert.That(HasDescendantWithNameContaining(envRoot, "Av-Universidad"), Is.True, "Faltan nodos del sector 'Av-Universidad' en 'Caceres_Environment'.");
            Assert.That(HasDescendantWithNameContaining(envRoot, "Campus"), Is.True, "Faltan nodos del sector 'Campus' en 'Caceres_Environment'.");
        }

        [Test]
        public void CaceresCampusScene_EnvironmentMeshes_HaveValidMeshColliders()
        {
            GameObject envRoot = FindGameObjectInScene("Caceres_Environment");
            Assert.That(envRoot, Is.Not.Null, "No se encontró 'Caceres_Environment' en la escena.");

            string[] requiredMeshNodes =
            {
                "Ways:highway.Canovas",
                "Ways:highway.Av-Universidad",
                "Ways:highway.Campus",
                "Base-Canovas",
                "Base-Av-Univrsidad",
                "Base-Campus",
                "Areas:Canovas",
                "Areas:Av-Universidad",
                "Areas:Campus"
            };

            for (int i = 0; i < requiredMeshNodes.Length; i++)
            {
                string nodeName = requiredMeshNodes[i];
                GameObject node = FindDescendantByName(envRoot, nodeName);
                Assert.That(node, Is.Not.Null, $"Falta el nodo de entorno '{nodeName}'.");
                Assert.That(node.activeInHierarchy, Is.True, $"El nodo '{nodeName}' debe estar activo.");

                MeshCollider mc = node.GetComponent<MeshCollider>();
                Assert.That(mc, Is.Not.Null, $"El nodo '{nodeName}' debe tener MeshCollider.");
                Assert.That(mc.enabled, Is.True, $"El MeshCollider de '{nodeName}' debe estar habilitado.");
                Assert.That(mc.sharedMesh, Is.Not.Null, $"El MeshCollider de '{nodeName}' debe tener sharedMesh asignado.");
                Assert.That(mc.sharedMesh.vertexCount, Is.GreaterThan(0), $"La malla de '{nodeName}' debe tener vertexCount > 0.");
            }

            MeshCollider[] allColliders = envRoot.GetComponentsInChildren<MeshCollider>(true);
            for (int i = 0; i < allColliders.Length; i++)
            {
                MeshCollider mc = allColliders[i];
                if (!mc.gameObject.activeInHierarchy || !mc.enabled)
                {
                    continue;
                }

                Assert.That(
                    mc.sharedMesh,
                    Is.Not.Null,
                    $"El MeshCollider activo en '{mc.gameObject.name}' tiene sharedMesh nulo.");
                Assert.That(
                    mc.sharedMesh.vertexCount,
                    Is.GreaterThan(0),
                    $"El MeshCollider activo en '{mc.gameObject.name}' apunta a una malla vacía (vertexCount == 0).");
            }
        }

        [Test]
        public void CaceresCampusScene_CampusBus_IsConfiguredAndSupportedOnRoad()
        {
            GameObject busGo = FindGameObjectInScene("CampusBus");
            Assert.That(busGo, Is.Not.Null, "La escena debe contener el GameObject 'CampusBus'.");

            Assert.That(busGo.GetComponent<Rigidbody>(), Is.Not.Null, "'CampusBus' requiere Rigidbody.");
            Assert.That(busGo.GetComponent<BoxCollider>(), Is.Not.Null, "'CampusBus' requiere BoxCollider.");
            Assert.That(busGo.GetComponent<BusInputReader>(), Is.Not.Null, "'CampusBus' requiere BusInputReader.");
            Assert.That(busGo.GetComponent<BusDoorController>(), Is.Not.Null, "'CampusBus' requiere BusDoorController.");
            Assert.That(busGo.GetComponent<BusOccupancyDynamics>(), Is.Not.Null, "'CampusBus' requiere BusOccupancyDynamics.");

            BusController busController = busGo.GetComponent<BusController>();
            Assert.That(busController, Is.Not.Null, "'CampusBus' requiere BusController.");
            Assert.That(busController.FrontLeftWheel, Is.Not.Null, "Falta asignar FrontLeftWheel en BusController.");
            Assert.That(busController.FrontRightWheel, Is.Not.Null, "Falta asignar FrontRightWheel en BusController.");
            Assert.That(busController.RearLeftWheel, Is.Not.Null, "Falta asignar RearLeftWheel en BusController.");
            Assert.That(busController.RearRightWheel, Is.Not.Null, "Falta asignar RearRightWheel en BusController.");

            Physics.SyncTransforms();

            Vector3 rayOrigin = busGo.transform.position + Vector3.up * 2.0f;
            var hits = new RaycastHit[16];
            int hitCount = _loadedScene.GetPhysicsScene().Raycast(
                rayOrigin,
                Vector3.down,
                hits,
                4.0f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool hasRoadSupport = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = hits[i].collider;
                if (hitCollider != null && !hitCollider.transform.IsChildOf(busGo.transform))
                {
                    hasRoadSupport = true;
                    break;
                }
            }

            Assert.That(
                hasRoadSupport,
                Is.True,
                $"No se detectó superficie colisionable bajo 'CampusBus' a menos de 4.0m desde {rayOrigin}.");
        }

        [Test]
        public void CaceresCampusScene_HasSixLineaCampusStops_AndSessionAndUI()
        {
            var expectedStops = new[]
            {
                new StopDefinition("LC-01", "Cánovas", 0),
                new StopDefinition("LC-02", "Hacienda", 1),
                new StopDefinition("LC-03", "Plaza de América", 2),
                new StopDefinition("LC-04", "Campus Universitario", 3),
                new StopDefinition("LC-05", "Ronda del Carmen", 4),
                new StopDefinition("LC-06", "San Blas", 5),
            };
            List<StopZoneTrigger> stops = FindAllInScene<StopZoneTrigger>();

            Assert.That(
                stops.Count,
                Is.EqualTo(expectedStops.Length),
                $"Se esperaban {expectedStops.Length} StopZoneTriggers en la escena.");

            for (int i = 0; i < expectedStops.Length; i++)
            {
                StopDefinition expected = expectedStops[i];
                StopZoneTrigger actual = stops[i];

                Assert.That(actual.StopIndex, Is.EqualTo(expected.Order), $"Parada #{i} debe tener StopIndex {expected.Order}.");
                Assert.That(actual.StopId, Is.EqualTo(expected.Id), $"Parada #{i} debe tener StopId '{expected.Id}'.");
                Assert.That(actual.StopName, Is.EqualTo(expected.DisplayName), $"Parada #{i} debe tener StopName '{expected.DisplayName}'.");
                Assert.That(actual.CurbCollider, Is.Not.Null, $"La parada '{expected.Id}' debe tener CurbCollider asignado.");
            }

            Assert.That(FindInScene<ShiftSessionController>(), Is.Not.Null, "Falta ShiftSessionController en la escena.");

            GameObject busGo = FindGameObjectInScene("CampusBus");
            Assert.That(busGo, Is.Not.Null, "Falta 'CampusBus' para validar CameraFollow.Target.");

            CameraFollow cameraFollow = FindInScene<CameraFollow>();
            Assert.That(cameraFollow, Is.Not.Null, "Falta CameraFollow en la escena.");
            Assert.That(cameraFollow.Target, Is.EqualTo(busGo.transform), "CameraFollow.Target debe apuntar a 'CampusBus'.");

            UnityEngine.Camera mainCamera = cameraFollow.GetComponent<UnityEngine.Camera>();
            Assert.That(mainCamera, Is.Not.Null, "El objeto con CameraFollow debe tener componente Camera.");
            Assert.That(mainCamera.farClipPlane, Is.GreaterThanOrEqualTo(2000f), "Camera.farClipPlane debe ser >= 2000f.");

            DrivingHUDController hud = FindInScene<DrivingHUDController>();
            Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en la escena.");
            Assert.That(hud.Theme, Is.Not.Null, "DrivingHUDController debe tener CampusUiThemeAsset resuelto.");
            Assert.That(hud.SpeedometerText, Is.Not.Null, "DrivingHUDController debe tener SpeedometerText (TMP_Text) asignado.");
            Assert.That(FindInScene<PauseMenuController>(), Is.Not.Null, "Falta PauseMenuController en la escena.");
            Assert.That(FindInScene<ShiftSummaryUI>(), Is.Not.Null, "Falta ShiftSummaryUI en la escena.");
            Assert.That(FindInScene<StartShiftPromptUI>(), Is.Not.Null, "Falta StartShiftPromptUI en la escena.");

            Canvas hudCanvas = FindInScene<Canvas>();
            Assert.That(hudCanvas, Is.Not.Null, "Falta Canvas en la escena.");
            Assert.That(hudCanvas.GetComponentsInChildren<TMP_Text>(true).Length, Is.GreaterThan(0), "El Canvas de CaceresCampusScene debe contener textos TMP_Text.");
            Assert.That(hudCanvas.GetComponentsInChildren<Text>(true), Is.Empty, "El Canvas de CaceresCampusScene no debe contener textos legacy UnityEngine.UI.Text.");
            Assert.That(hudCanvas.GetComponentsInChildren<InputField>(true), Is.Empty, "El Canvas de CaceresCampusScene no debe contener InputField legacy.");
        }

        [Test]
        public void CaceresCampusScene_HudRedesignPhase3_HasArcSpeedometerLedClockAndMinimalPrompt()
        {
            AssertHudRedesignPhase3(_loadedScene, ScenePath);
        }

        [TestCase("Assets/Scenes/GreyboxScene.unity")]
        [TestCase("Assets/Scenes/AdvancedTrackScene.unity")]
        public void DrivingTestScenes_HudRedesignPhase3_HaveCompatibleArcSpeedometerLedClockAndMinimalPrompt(string scenePath)
        {
            Assert.That(File.Exists(scenePath), Is.True, $"No existe el archivo de escena '{scenePath}'.");

            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool openedByTest = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedByTest = true;
            }

            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, $"La escena '{scenePath}' no pudo cargarse en EditMode.");
                AssertHudRedesignPhase3(scene, scenePath);
            }
            finally
            {
                if (openedByTest && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void AssertHudRedesignPhase3(Scene scene, string scenePath)
        {
            DrivingHUDController hud = FindInScene<DrivingHUDController>(scene);
            Assert.That(hud, Is.Not.Null, $"[{scenePath}] Falta DrivingHUDController en la escena.");
            Assert.That(hud.SpeedometerText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener SpeedometerText enlazado.");
            Assert.That(hud.SpeedValueText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener SpeedValueText enlazado.");
            Assert.That(hud.SpeedUnitText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener SpeedUnitText enlazado.");
            Assert.That(hud.GearText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener GearText enlazado.");
            Assert.That(hud.SpeedArcFill, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener SpeedArcFill enlazado.");
            Assert.That(hud.SpeedArcFill.type, Is.EqualTo(Image.Type.Filled), $"[{scenePath}] SpeedArcFill debe ser Image.Type.Filled.");
            Assert.That(hud.SpeedArcFill.fillMethod, Is.EqualTo(Image.FillMethod.Radial360), $"[{scenePath}] SpeedArcFill debe usar Image.FillMethod.Radial360.");
            Assert.That(hud.NextStopHeaderText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener NextStopHeaderText enlazado.");
            Assert.That(hud.NextStopLedDisplay, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener NextStopLedDisplay enlazado.");
            Assert.That(hud.AnalogShiftClock, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener AnalogShiftClock enlazado.");

            GameObject canvasHud = FindGameObjectInScene(scene, "Canvas_HUD");
            Assert.That(canvasHud, Is.Not.Null, $"[{scenePath}] Falta 'Canvas_HUD' en la escena.");

            AssertAnalogShiftClockConfigured(scenePath, hud, canvasHud);

            Transform panelStatusIndicators = canvasHud.transform.Find("Panel_StatusIndicators");
            Assert.That(panelStatusIndicators, Is.Not.Null, $"[{scenePath}] Falta 'Panel_StatusIndicators' en Canvas_HUD.");
            Assert.That(panelStatusIndicators.Find("Indicator_Stress"), Is.Not.Null, $"[{scenePath}] Falta 'Indicator_Stress' en Panel_StatusIndicators.");
            Assert.That(panelStatusIndicators.Find("Indicator_Passengers"), Is.Not.Null, $"[{scenePath}] Falta 'Indicator_Passengers' en Panel_StatusIndicators.");
            Assert.That(panelStatusIndicators.Find("Indicator_Doors"), Is.Not.Null, $"[{scenePath}] Falta 'Indicator_Doors' en Panel_StatusIndicators.");
            Assert.That(panelStatusIndicators.Find("Indicator_Horn"), Is.Not.Null, $"[{scenePath}] Falta 'Indicator_Horn' en Panel_StatusIndicators.");

            TMP_Text[] hudTexts = canvasHud.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(hudTexts.Length, Is.GreaterThan(0), $"[{scenePath}] 'Canvas_HUD' debe contener componentes TMP_Text.");

            for (int i = 0; i < hudTexts.Length; i++)
            {
                TMP_Text textComponent = hudTexts[i];
                string content = textComponent.text ?? string.Empty;
                Assert.That(
                    content.IndexOf("RPM", StringComparison.OrdinalIgnoreCase),
                    Is.LessThan(0),
                    $"[{scenePath}] El TMP_Text '{textComponent.gameObject.name}' en Canvas_HUD no debe contener 'RPM' ('{content}').");
                Assert.That(
                    textComponent.overflowMode,
                    Is.Not.EqualTo(TextOverflowModes.Ellipsis),
                    $"[{scenePath}] El TMP_Text '{textComponent.gameObject.name}' en Canvas_HUD no debe usar TextOverflowModes.Ellipsis.");
            }

            Assert.That(
                FindGameObjectInScene(scene, "Panel_StartPrompt"),
                Is.Null,
                $"[{scenePath}] 'Panel_StartPrompt' no debe existir tras migrar al conteo regresivo 3-2-1-¡YA!.");
            Assert.That(
                FindGameObjectInScene(scene, "Btn_StartShift"),
                Is.Null,
                $"[{scenePath}] 'Btn_StartShift' no debe existir tras migrar al conteo regresivo 3-2-1-¡YA!.");

            GameObject countdownPanel = FindGameObjectInScene(scene, "Panel_StartCountdown");
            Assert.That(countdownPanel, Is.Not.Null, $"[{scenePath}] Falta 'Panel_StartCountdown' en Canvas_HUD.");

            GameObject countdownTextGo = FindDescendantByName(countdownPanel, "Text_CountdownValue");
            Assert.That(countdownTextGo, Is.Not.Null, $"[{scenePath}] Falta 'Text_CountdownValue' en Panel_StartCountdown.");
            TMP_Text countdownText = countdownTextGo.GetComponent<TMP_Text>();
            Assert.That(countdownText, Is.Not.Null, $"[{scenePath}] 'Text_CountdownValue' debe tener TMP_Text.");

            StartShiftPromptUI startPrompt = FindInScene<StartShiftPromptUI>(scene);
            Assert.That(startPrompt, Is.Not.Null, $"[{scenePath}] Falta StartShiftPromptUI en la escena.");
            Assert.That(startPrompt.CountdownPanel, Is.EqualTo(countdownPanel), $"[{scenePath}] StartShiftPromptUI.CountdownPanel debe apuntar a Panel_StartCountdown.");
            Assert.That(startPrompt.CountdownCanvasGroup, Is.Not.Null, $"[{scenePath}] StartShiftPromptUI.CountdownCanvasGroup debe estar enlazado.");
            Assert.That(startPrompt.CountdownText, Is.EqualTo(countdownText), $"[{scenePath}] StartShiftPromptUI.CountdownText debe apuntar a Text_CountdownValue.");
            Assert.That(startPrompt.BusInputReader, Is.Not.Null, $"[{scenePath}] StartShiftPromptUI.BusInputReader debe estar enlazado.");
            Assert.That(startPrompt.StartButton, Is.Null, $"[{scenePath}] StartShiftPromptUI.StartButton debe ser null.");
        }

        private static void AssertAnalogShiftClockConfigured(string scenePath, DrivingHUDController hud, GameObject canvasHud)
        {
            Transform shiftClockTransform = canvasHud.transform.Find("Panel_ShiftClock");
            Assert.That(shiftClockTransform, Is.Not.Null, $"[{scenePath}] Falta 'Panel_ShiftClock' en Canvas_HUD.");

            GameObject shiftClockGo = shiftClockTransform.gameObject;
            Assert.That(
                hud.AnalogShiftClock,
                Is.EqualTo(shiftClockGo.GetComponent<AnalogShiftClockWidget>()),
                $"[{scenePath}] DrivingHUDController.AnalogShiftClock debe apuntar al AnalogShiftClockWidget de Panel_ShiftClock.");

            RectTransform shiftClockRt = shiftClockGo.GetComponent<RectTransform>();
            Assert.That(shiftClockRt, Is.Not.Null, $"[{scenePath}] 'Panel_ShiftClock' debe tener RectTransform.");
            Assert.That(
                shiftClockRt.sizeDelta.x,
                Is.InRange(200f, 230f),
                $"[{scenePath}] 'Panel_ShiftClock' debe tener sizeDelta.x entre 200f y 230f (actual: {shiftClockRt.sizeDelta.x}).");

            GameObject animRootGo = FindDescendantByName(shiftClockGo, "Clock_AnimRoot");
            Assert.That(animRootGo, Is.Not.Null, $"[{scenePath}] Falta 'Clock_AnimRoot' en Panel_ShiftClock.");
            RectTransform animRootRt = animRootGo.GetComponent<RectTransform>();
            Assert.That(animRootRt, Is.Not.Null, $"[{scenePath}] 'Clock_AnimRoot' requiere RectTransform.");
            Assert.That(
                animRootRt.pivot,
                Is.EqualTo(new Vector2(0.5f, 0.5f)),
                $"[{scenePath}] 'Clock_AnimRoot' debe tener pivot == (0.5f, 0.5f).");

            string[] sectorNames = { "Img_ShiftRemainingSector", "Img_ShiftElapsedSector" };
            for (int i = 0; i < sectorNames.Length; i++)
            {
                GameObject sectorGo = FindDescendantByName(shiftClockGo, sectorNames[i]);
                Assert.That(sectorGo, Is.Not.Null, $"[{scenePath}] Falta '{sectorNames[i]}' en Panel_ShiftClock.");
                Image sectorImg = sectorGo.GetComponent<Image>();
                Assert.That(sectorImg, Is.Not.Null, $"[{scenePath}] '{sectorNames[i]}' requiere Image.");
                Assert.That(sectorImg.type, Is.EqualTo(Image.Type.Filled), $"[{scenePath}] '{sectorNames[i]}' debe ser Image.Type.Filled.");
                Assert.That(sectorImg.fillMethod, Is.EqualTo(Image.FillMethod.Radial360), $"[{scenePath}] '{sectorNames[i]}' debe usar Radial360.");
                Assert.That(sectorImg.fillOrigin, Is.EqualTo((int)Image.Origin360.Top), $"[{scenePath}] '{sectorNames[i]}' debe usar Origin360.Top.");
                Assert.That(sectorImg.fillClockwise, Is.True, $"[{scenePath}] '{sectorNames[i]}' debe tener fillClockwise == true.");
            }

            GameObject startMarkerGo = FindDescendantByName(shiftClockGo, "Marker_ShiftStart");
            GameObject endMarkerGo = FindDescendantByName(shiftClockGo, "Marker_ShiftEnd");
            GameObject bezelGo = FindDescendantByName(shiftClockGo, "Img_ClockBezel");
            Assert.That(startMarkerGo, Is.Not.Null, $"[{scenePath}] Falta 'Marker_ShiftStart' en Panel_ShiftClock.");
            Assert.That(endMarkerGo, Is.Not.Null, $"[{scenePath}] Falta 'Marker_ShiftEnd' en Panel_ShiftClock.");
            Assert.That(bezelGo, Is.Not.Null, $"[{scenePath}] Falta 'Img_ClockBezel' en Panel_ShiftClock.");
            Assert.That(
                startMarkerGo.transform.GetSiblingIndex(),
                Is.GreaterThan(bezelGo.transform.GetSiblingIndex()),
                $"[{scenePath}] 'Marker_ShiftStart' debe renderizarse por encima de 'Img_ClockBezel'.");
            Assert.That(
                endMarkerGo.transform.GetSiblingIndex(),
                Is.GreaterThan(bezelGo.transform.GetSiblingIndex()),
                $"[{scenePath}] 'Marker_ShiftEnd' debe renderizarse por encima de 'Img_ClockBezel'.");

            CampusUiThemeAsset theme = hud.Theme ?? CampusUiThemeAsset.Resolve(null);
            GameObject hourHandGo = FindDescendantByName(shiftClockGo, "Hand_ShiftHour");
            GameObject minuteHandGo = FindDescendantByName(shiftClockGo, "Hand_ShiftMinute");
            Assert.That(hourHandGo, Is.Not.Null, $"[{scenePath}] Falta 'Hand_ShiftHour' en Panel_ShiftClock.");
            Assert.That(minuteHandGo, Is.Not.Null, $"[{scenePath}] Falta 'Hand_ShiftMinute' en Panel_ShiftClock.");

            Image hourHandImg = hourHandGo.GetComponent<Image>();
            Image minuteHandImg = minuteHandGo.GetComponent<Image>();
            Assert.That(hourHandImg, Is.Not.Null, $"[{scenePath}] 'Hand_ShiftHour' requiere Image.");
            Assert.That(minuteHandImg, Is.Not.Null, $"[{scenePath}] 'Hand_ShiftMinute' requiere Image.");
            Assert.That(hourHandImg.sprite, Is.Not.Null, $"[{scenePath}] 'Hand_ShiftHour' requiere sprite real.");
            Assert.That(minuteHandImg.sprite, Is.Not.Null, $"[{scenePath}] 'Hand_ShiftMinute' requiere sprite real.");
            Assert.That(hourHandImg.sprite.name, Is.EqualTo("hud-clock-hour-hand"), $"[{scenePath}] 'Hand_ShiftHour' debe usar 'hud-clock-hour-hand'.");
            Assert.That(minuteHandImg.sprite.name, Is.EqualTo("hud-clock-minute-hand"), $"[{scenePath}] 'Hand_ShiftMinute' debe usar 'hud-clock-minute-hand'.");
            Assert.That(hourHandImg.sprite, Is.Not.EqualTo(minuteHandImg.sprite), $"[{scenePath}] Las manecillas horaria y minutera deben usar sprites distintos.");
            Assert.That(hourHandImg.color, Is.EqualTo(theme.TextMutedOnDark), $"[{scenePath}] 'Hand_ShiftHour' debe usar theme.TextMutedOnDark.");
            Assert.That(minuteHandImg.color, Is.EqualTo(theme.TextMutedOnDark), $"[{scenePath}] 'Hand_ShiftMinute' debe usar theme.TextMutedOnDark.");

            GameObject ticksGo = FindDescendantByName(shiftClockGo, "Img_ClockTicks");
            Assert.That(ticksGo, Is.Not.Null, $"[{scenePath}] Falta 'Img_ClockTicks' en Panel_ShiftClock.");
            Image ticksImg = ticksGo.GetComponent<Image>();
            Assert.That(ticksImg, Is.Not.Null, $"[{scenePath}] 'Img_ClockTicks' requiere Image.");
            Assert.That(ticksImg.sprite, Is.Not.Null, $"[{scenePath}] 'Img_ClockTicks' requiere sprite real asignado.");

            string[] cardinals = { "12", "3", "6", "9" };
            for (int i = 0; i < cardinals.Length; i++)
            {
                string cardinal = cardinals[i];
                GameObject cardinalGo = FindDescendantByName(shiftClockGo, $"Text_Cardinal_{cardinal}");
                Assert.That(cardinalGo, Is.Not.Null, $"[{scenePath}] Falta 'Text_Cardinal_{cardinal}' en Panel_ShiftClock.");
                TMP_Text cardinalText = cardinalGo.GetComponent<TMP_Text>();
                Assert.That(cardinalText, Is.Not.Null, $"[{scenePath}] 'Text_Cardinal_{cardinal}' requiere TMP_Text.");
                Assert.That(cardinalText.text, Is.EqualTo(cardinal), $"[{scenePath}] 'Text_Cardinal_{cardinal}' debe mostrar '{cardinal}'.");
                Assert.That(cardinalText.fontSize, Is.GreaterThanOrEqualTo(18f), $"[{scenePath}] 'Text_Cardinal_{cardinal}' debe tener fontSize >= 18f.");
                Assert.That(cardinalText.overflowMode, Is.Not.EqualTo(TextOverflowModes.Ellipsis), $"[{scenePath}] 'Text_Cardinal_{cardinal}' no debe usar TextOverflowModes.Ellipsis.");
            }
        }

        [Test]
        public void CaceresCampusScene_HelpModal_IsConfiguredWithCategoriesAndPreviewWidgets()
        {
            AssertHelpModalConfigured(_loadedScene, ScenePath);
        }

        [TestCase("Assets/Scenes/GreyboxScene.unity")]
        [TestCase("Assets/Scenes/AdvancedTrackScene.unity")]
        public void DrivingTestScenes_HelpModal_IsConfiguredWithCategoriesAndPreviewWidgets(string scenePath)
        {
            Assert.That(File.Exists(scenePath), Is.True, $"No existe el archivo de escena '{scenePath}'.");

            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool openedByTest = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedByTest = true;
            }

            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, $"La escena '{scenePath}' no pudo cargarse en EditMode.");
                AssertHelpModalConfigured(scene, scenePath);
            }
            finally
            {
                if (openedByTest && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void AssertHelpModalConfigured(Scene scene, string scenePath)
        {
            GameObject btnHelp = FindGameObjectInScene(scene, "Btn_Help");
            Assert.That(btnHelp, Is.Not.Null, $"[{scenePath}] Falta 'Btn_Help' en Panel_PauseMenu.");
            Assert.That(btnHelp.GetComponent<Button>(), Is.Not.Null, $"[{scenePath}] 'Btn_Help' debe tener componente Button.");

            GameObject helpModal = FindGameObjectInScene(scene, "Panel_HelpModal");
            Assert.That(helpModal, Is.Not.Null, $"[{scenePath}] Falta 'Panel_HelpModal' en Canvas_HUD.");

            ScrollRect scrollRect = helpModal.GetComponentInChildren<ScrollRect>(true);
            Assert.That(scrollRect, Is.Not.Null, $"[{scenePath}] 'Panel_HelpModal' debe contener un ScrollRect.");

            HelpPanelController helpController = FindInScene<HelpPanelController>(scene);
            Assert.That(helpController, Is.Not.Null, $"[{scenePath}] Falta HelpPanelController en la escena.");

            var helpSo = new SerializedObject(helpController);
            Assert.That(helpSo.FindProperty("_helpPanel").objectReferenceValue, Is.EqualTo(helpModal), $"[{scenePath}] HelpPanelController._helpPanel debe apuntar a Panel_HelpModal.");
            Assert.That(helpSo.FindProperty("_scrollRect").objectReferenceValue, Is.EqualTo(scrollRect), $"[{scenePath}] HelpPanelController._scrollRect debe estar enlazado.");
            Assert.That(helpSo.FindProperty("_backButton").objectReferenceValue, Is.Not.Null, $"[{scenePath}] HelpPanelController._backButton debe estar enlazado.");
            Assert.That(helpSo.FindProperty("_startShiftButton").objectReferenceValue, Is.Not.Null, $"[{scenePath}] HelpPanelController._startShiftButton debe estar enlazado.");
            Assert.That(helpSo.FindProperty("_footerContainer").objectReferenceValue, Is.Not.Null, $"[{scenePath}] HelpPanelController._footerContainer debe estar enlazado.");
            Assert.That(helpSo.FindProperty("_dontShowAgainToggle").objectReferenceValue, Is.Not.Null, $"[{scenePath}] HelpPanelController._dontShowAgainToggle debe estar enlazado.");

            PauseMenuController pauseController = FindInScene<PauseMenuController>(scene);
            Assert.That(pauseController, Is.Not.Null, $"[{scenePath}] Falta PauseMenuController en la escena.");
            var pauseSo = new SerializedObject(pauseController);
            Assert.That(pauseSo.FindProperty("_helpButton").objectReferenceValue, Is.EqualTo(btnHelp.GetComponent<Button>()), $"[{scenePath}] PauseMenuController._helpButton debe apuntar a Btn_Help.");
            Assert.That(pauseSo.FindProperty("_helpPanelController").objectReferenceValue, Is.EqualTo(helpController), $"[{scenePath}] PauseMenuController._helpPanelController debe apuntar a HelpPanelController.");

            StartShiftPromptUI startPrompt = FindInScene<StartShiftPromptUI>(scene);
            Assert.That(startPrompt, Is.Not.Null, $"[{scenePath}] Falta StartShiftPromptUI en la escena.");
            var promptSo = new SerializedObject(startPrompt);
            Assert.That(promptSo.FindProperty("_helpPanelController").objectReferenceValue, Is.EqualTo(helpController), $"[{scenePath}] StartShiftPromptUI._helpPanelController debe apuntar a HelpPanelController.");

            GameObject helpWindow = FindDescendantByName(helpModal, "Panel_HelpWindow");
            Assert.That(helpWindow, Is.Not.Null, $"[{scenePath}] Falta 'Panel_HelpWindow' en Panel_HelpModal.");
            RectTransform helpWindowRt = helpWindow.GetComponent<RectTransform>();
            Assert.That(helpWindowRt, Is.Not.Null, $"[{scenePath}] 'Panel_HelpWindow' debe tener RectTransform.");
            Assert.That(helpWindowRt.sizeDelta.x, Is.LessThanOrEqualTo(1120f), $"[{scenePath}] 'Panel_HelpWindow' debe tener ancho <= 1120f.");

            CampusUiThemeAsset theme = helpController.Theme;
            Assert.That(theme, Is.Not.Null, $"[{scenePath}] HelpPanelController debe resolver CampusUiThemeAsset.");

            GameObject titleLedGo = FindDescendantByName(helpModal, "Display_HelpTitleLed");
            Assert.That(titleLedGo, Is.Not.Null, $"[{scenePath}] Falta 'Display_HelpTitleLed' en Panel_HelpModal.");
            LedDotMatrixDisplay titleLed = titleLedGo.GetComponent<LedDotMatrixDisplay>();
            Assert.That(titleLed, Is.Not.Null, $"[{scenePath}] 'Display_HelpTitleLed' debe tener componente LedDotMatrixDisplay.");

            TMP_Text titleText = FindDescendantByName(titleLedGo, "Text_HelpTitle")?.GetComponent<TMP_Text>();
            Assert.That(titleText, Is.Not.Null, $"[{scenePath}] Falta 'Text_HelpTitle' dentro de 'Display_HelpTitleLed'.");
            Assert.That(titleText.text, Does.Contain("INFORMACIÓN"), $"[{scenePath}] 'Text_HelpTitle' debe contener 'INFORMACIÓN'.");
            Assert.That(titleText.alignment, Is.EqualTo(TextAlignmentOptions.Center), $"[{scenePath}] 'Text_HelpTitle' debe estar centrado.");
            Assert.That(titleText.font, Is.EqualTo(theme.LedMatrixFont), $"[{scenePath}] 'Text_HelpTitle' debe usar theme.LedMatrixFont.");

            GameObject objCard = FindDescendantByName(helpModal, "Card_HelpObjective");
            GameObject mechCard = FindDescendantByName(helpModal, "Card_HelpMechanics");
            GameObject indCard = FindDescendantByName(helpModal, "Card_HelpIndicators");
            Assert.That(objCard, Is.Not.Null, $"[{scenePath}] Falta tarjeta 'Card_HelpObjective'.");
            Assert.That(mechCard, Is.Not.Null, $"[{scenePath}] Falta tarjeta 'Card_HelpMechanics'.");
            Assert.That(indCard, Is.Not.Null, $"[{scenePath}] Falta tarjeta 'Card_HelpIndicators'.");

            TMP_Text objHeader = FindDescendantByName(objCard, "Text_ObjectiveHeader")?.GetComponent<TMP_Text>();
            TMP_Text mechHeader = FindDescendantByName(mechCard, "Text_MechanicsHeader")?.GetComponent<TMP_Text>();
            TMP_Text indHeader = FindDescendantByName(indCard, "Text_IndicatorsHeader")?.GetComponent<TMP_Text>();
            Assert.That(objHeader?.text, Is.EqualTo("OBJETIVO DEL JUEGO"));
            Assert.That(mechHeader?.text, Is.EqualTo("MECÁNICAS BÁSICAS"));
            Assert.That(indHeader?.text, Is.EqualTo("INDICADORES"));

            Assert.That(objHeader.GetComponent<ThemedLabel>()?.Tone, Is.EqualTo(LabelTone.DeepInk));
            Assert.That(mechHeader.GetComponent<ThemedLabel>()?.Tone, Is.EqualTo(LabelTone.DeepInk));
            Assert.That(indHeader.GetComponent<ThemedLabel>()?.Tone, Is.EqualTo(LabelTone.DeepInk));
            Assert.That(objHeader.color, Is.EqualTo(theme.LedHousingDark));
            Assert.That(mechHeader.color, Is.EqualTo(theme.LedHousingDark));
            Assert.That(indHeader.color, Is.EqualTo(theme.LedHousingDark));

            Assert.That(FindDescendantByName(objCard, "Diagram_RouteLine"), Is.Null, $"[{scenePath}] 'Diagram_RouteLine' no debe existir en Card_HelpObjective.");
            Assert.That(FindDescendantByName(objCard, "Row_ObjectivePillars"), Is.Null, $"[{scenePath}] 'Row_ObjectivePillars' no debe existir en Card_HelpObjective.");

            GameObject goalsList = FindDescendantByName(objCard, "List_ObjectiveGoals");
            Assert.That(goalsList, Is.Not.Null, $"[{scenePath}] Falta 'List_ObjectiveGoals' en Card_HelpObjective.");
            Assert.That(goalsList.transform.childCount, Is.EqualTo(3), $"[{scenePath}] 'List_ObjectiveGoals' debe tener 3 filas.");
            for (int i = 0; i < goalsList.transform.childCount; i++)
            {
                Image[] rowImages = goalsList.transform.GetChild(i).GetComponentsInChildren<Image>(true);
                bool hasAssignedIcon = false;
                for (int j = 0; j < rowImages.Length; j++)
                {
                    if (rowImages[j] != null && rowImages[j].sprite != null)
                    {
                        hasAssignedIcon = true;
                        break;
                    }
                }
                Assert.That(hasAssignedIcon, Is.True, $"[{scenePath}] La fila #{i} de 'List_ObjectiveGoals' debe tener un icono asignado.");
            }

            HudIndicatorPreviewWidget[] previewWidgets = helpModal.GetComponentsInChildren<HudIndicatorPreviewWidget>(true);
            Assert.That(previewWidgets.Length, Is.GreaterThanOrEqualTo(11), $"[{scenePath}] Se esperaban al menos 11 HudIndicatorPreviewWidget en Panel_HelpModal.");

            for (int i = 0; i < previewWidgets.Length; i++)
            {
                var widgetSo = new SerializedObject(previewWidgets[i]);
                var bg = widgetSo.FindProperty("_circleBackground").objectReferenceValue as Image;
                var icon = widgetSo.FindProperty("_icon").objectReferenceValue as Image;
                var alertRing = widgetSo.FindProperty("_alertRing").objectReferenceValue as Image;
                var ringFill = widgetSo.FindProperty("_ringFill").objectReferenceValue as Image;

                Assert.That(bg, Is.Not.Null, $"[{scenePath}] HudIndicatorPreviewWidget '{previewWidgets[i].name}' requiere _circleBackground.");
                Assert.That(bg.sprite, Is.Not.Null, $"[{scenePath}] _circleBackground de '{previewWidgets[i].name}' requiere sprite real.");
                Assert.That(icon, Is.Not.Null, $"[{scenePath}] HudIndicatorPreviewWidget '{previewWidgets[i].name}' requiere _icon.");
                Assert.That(icon.sprite, Is.Not.Null, $"[{scenePath}] _icon de '{previewWidgets[i].name}' requiere sprite real.");

                if (alertRing != null)
                {
                    Assert.That(alertRing.sprite, Is.Not.Null, $"[{scenePath}] _alertRing de '{previewWidgets[i].name}' requiere sprite real.");
                }

                if (ringFill != null)
                {
                    Assert.That(ringFill.sprite, Is.Not.Null, $"[{scenePath}] _ringFill de '{previewWidgets[i].name}' requiere sprite real.");
                }
            }

            Assert.That(helpModal.GetComponentsInChildren<Text>(true), Is.Empty, $"[{scenePath}] Panel_HelpModal no debe contener UnityEngine.UI.Text legacy.");

            TMP_Text[] helpTexts = helpModal.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(helpTexts.Length, Is.GreaterThan(0), $"[{scenePath}] Panel_HelpModal debe contener componentes TMP_Text.");
            for (int i = 0; i < helpTexts.Length; i++)
            {
                TMP_Text t = helpTexts[i];
                Assert.That(t.fontSize, Is.GreaterThanOrEqualTo(18f), $"[{scenePath}] El TMP_Text '{t.gameObject.name}' en Panel_HelpModal tiene fontSize < 18f ({t.fontSize}).");
                Assert.That(t.overflowMode, Is.Not.EqualTo(TextOverflowModes.Ellipsis), $"[{scenePath}] El TMP_Text '{t.gameObject.name}' en Panel_HelpModal no debe usar TextOverflowModes.Ellipsis.");
            }
        }
    }
}
