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

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class CaceresSceneTests
    {
        private const string ScenePath = "Assets/Scenes/CaceresCampusScene.unity";
        private const string EnvironmentFbxPath = "Assets/Models/Environment/caceres-lc.fbx";

        private Scene _loadedScene;
        private bool _openedByTest;

        [SetUp]
        public void SetUp()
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

        [TearDown]
        public void TearDown()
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
            Assert.That(hud.ClockText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener ClockText enlazado.");
            Assert.That(hud.RemainingClockText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener RemainingClockText enlazado.");
            Assert.That(hud.NextStopHeaderText, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener NextStopHeaderText enlazado.");
            Assert.That(hud.NextStopLedDisplay, Is.Not.Null, $"[{scenePath}] DrivingHUDController debe tener NextStopLedDisplay enlazado.");

            GameObject canvasHud = FindGameObjectInScene(scene, "Canvas_HUD");
            Assert.That(canvasHud, Is.Not.Null, $"[{scenePath}] Falta 'Canvas_HUD' en la escena.");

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

            StartShiftPromptUI startPrompt = FindInScene<StartShiftPromptUI>(scene);
            Assert.That(startPrompt, Is.Not.Null, $"[{scenePath}] Falta StartShiftPromptUI en la escena.");
            Assert.That(startPrompt.MinimalistPrompt, Is.True, $"[{scenePath}] StartShiftPromptUI debe tener MinimalistPrompt == true.");
            Assert.That(startPrompt.DailyEventText, Is.Null, $"[{scenePath}] StartShiftPromptUI debe tener DailyEventText == null en modo minimalista.");
            Assert.That(startPrompt.PromptText, Is.Not.Null, $"[{scenePath}] StartShiftPromptUI debe tener PromptText enlazado.");
            Assert.That(startPrompt.StartButton, Is.Not.Null, $"[{scenePath}] StartShiftPromptUI debe tener StartButton enlazado.");
        }
    }
}
