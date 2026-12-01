using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Verifica que CaceresCampusIntegrated es la escena jugable de produccion y
    /// que conserva los sistemas necesarios para el flujo de Pausa, Resumen y retorno al Garaje.
    /// </summary>
    [TestFixture]
    public sealed class CaceresIntegratedSceneTests
    {
        private const string ScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string MainMenuPath = "Assets/Scenes/MainMenuScene.unity";

        [Test]
        public void IntegratedScene_ContainsProductionSystemsAndHud()
        {
            Scene scene = OpenForInspection(ScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);
                Assert.That(FindInScene<ShiftSessionController>(scene), Is.Not.Null);
                Assert.That(FindInScene<PauseMenuController>(scene), Is.Not.Null);
                Assert.That(FindInScene<ShiftSummaryUI>(scene), Is.Not.Null);
                Assert.That(FindInScene<MinimapController>(scene), Is.Not.Null);

                Assert.That(
                    FindInScene<CareerManager>(scene),
                    Is.Null,
                    "La escena integrada debe depender del CareerManager persistente del menú.");

                GameObject canvas = FindObjectInScene(scene, "Canvas_HUD");
                Assert.That(canvas, Is.Not.Null, "Falta Canvas_HUD.");
                Assert.That(
                    canvas.GetComponentsInChildren<TMP_Text>(true).Length,
                    Is.GreaterThan(0),
                    "El HUD integrado debe usar TMP_Text.");
                Assert.That(
                    canvas.GetComponentsInChildren<Text>(true),
                    Is.Empty,
                    "El HUD integrado no debe contener textos legacy UnityEngine.UI.Text.");

                Assert.That(FindObjectInScene(scene, "Panel_PauseMenu"), Is.Not.Null);
                Assert.That(FindObjectInScene(scene, "Panel_ShiftSummary"), Is.Not.Null);
                Assert.That(FindObjectInScene(scene, "Btn_Abandon"), Is.Not.Null);
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void MainMenu_TargetsIntegratedScene()
        {
            Scene scene = OpenForInspection(MainMenuPath, out bool openedByTest);
            try
            {
                MainMenuUIController controller = FindInScene<MainMenuUIController>(scene);
                Assert.That(controller, Is.Not.Null, "Falta MainMenuUIController.");

                var serialized = new SerializedObject(controller);
                SerializedProperty gameplayScene = serialized.FindProperty("_gameplaySceneName");
                Assert.That(gameplayScene, Is.Not.Null);
                Assert.That(gameplayScene.stringValue, Is.EqualTo("CaceresCampusIntegrated"));
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void BuildSettings_ContainsIntegratedSceneEnabled()
        {
            bool found = false;
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i] != null &&
                    scenes[i].enabled &&
                    string.Equals(scenes[i].path, ScenePath, System.StringComparison.Ordinal))
                {
                    found = true;
                    break;
                }
            }

            Assert.That(found, Is.True, "CaceresCampusIntegrated debe estar habilitada en EditorBuildSettings.");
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
