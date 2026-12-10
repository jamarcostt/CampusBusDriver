using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Persistence;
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
    /// Verifica la tarjeta de ajustes del menú de pausa en CaceresCampusIntegrated.unity:
    /// geometría, ausencia de TopStripe, cableado de los 5 sliders + toggle de dirección inversa,
    /// animador del botón Volver y propagación a CameraFollow, BusInputReader y CareerManager.Settings.
    /// </summary>
    [TestFixture, Category("Scene")]
    public sealed class PauseSettingsGamepadTests
    {
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const float FloatTolerance = 1e-4f;

        private string _tempDirectory;
        private GameObject _tempCareerGo;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "CampusBusDriver_PauseSettingsTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_tempCareerGo != null)
            {
                Object.DestroyImmediate(_tempCareerGo);
                _tempCareerGo = null;
            }

            if (!string.IsNullOrEmpty(_tempDirectory) && Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }

        [Test]
        public void CaceresIntegratedScene_PauseSettingsCard_LayoutWiringAndRuntimePropagation()
        {
            WithSceneAdditive(IntegratedScenePath, (scene, wasAlreadyLoaded) =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "CaceresCampusIntegrated debe cargarse correctamente.");

                PauseMenuController pauseMenu = FindInScene<PauseMenuController>(scene);
                Assert.That(pauseMenu, Is.Not.Null, "Falta PauseMenuController en CaceresCampusIntegrated.");
                Assert.That(pauseMenu.PausePanel, Is.Not.Null, "PauseMenuController.PausePanel no debe ser null.");

                Transform settingsCardTf = pauseMenu.PausePanel.transform.Find("Card_PauseSettings");
                Assert.That(settingsCardTf, Is.Not.Null, "Falta Card_PauseSettings dentro de PausePanel.");

                RectTransform settingsCardRt = settingsCardTf as RectTransform;
                Assert.That(settingsCardRt, Is.Not.Null, "Card_PauseSettings debe tener RectTransform.");
                Assert.That(settingsCardRt.sizeDelta.x, Is.EqualTo(560f).Within(0.5f), "Card_PauseSettings ancho debe ser 560.");
                Assert.That(settingsCardRt.sizeDelta.y, Is.EqualTo(628f).Within(0.5f), "Card_PauseSettings alto debe ser 628.");

                Assert.That(FindDescendantByName(settingsCardTf.gameObject, "TopStripe"), Is.Null, "Card_PauseSettings no debe contener TopStripe.");

                Slider masterSlider = AssertRowHasSlider(settingsCardTf, "Row_MasterVolume");
                Slider musicSlider = AssertRowHasSlider(settingsCardTf, "Row_MusicVolume");
                Slider sfxSlider = AssertRowHasSlider(settingsCardTf, "Row_SfxVolume");
                Slider mouseSensSlider = AssertRowHasSlider(settingsCardTf, "Row_MouseCameraSensitivity");
                Slider gamepadSensSlider = AssertRowHasSlider(settingsCardTf, "Row_GamepadCameraSensitivity");
                Toggle inverseSteeringToggle = AssertRowHasToggle(settingsCardTf, "Row_InverseSteering");

                Transform btnBackTf = settingsCardTf.Find("Btn_SettingsBack");
                Assert.That(btnBackTf, Is.Not.Null, "Falta Btn_SettingsBack en Card_PauseSettings.");
                Assert.That(btnBackTf.GetComponent<Button>(), Is.Not.Null, "Btn_SettingsBack debe tener Button.");
                Assert.That(btnBackTf.GetComponent<UiButtonHoverAnimator>(), Is.Not.Null, "Btn_SettingsBack debe tener UiButtonHoverAnimator.");

                SerializedObject pauseSo = new SerializedObject(pauseMenu);
                Assert.That(pauseSo.FindProperty("_masterVolumeSlider").objectReferenceValue, Is.EqualTo(masterSlider));
                Assert.That(pauseSo.FindProperty("_musicVolumeSlider").objectReferenceValue, Is.EqualTo(musicSlider));
                Assert.That(pauseSo.FindProperty("_sfxVolumeSlider").objectReferenceValue, Is.EqualTo(sfxSlider));
                Assert.That(pauseSo.FindProperty("_cameraSensitivitySlider").objectReferenceValue, Is.EqualTo(mouseSensSlider));
                Assert.That(pauseSo.FindProperty("_gamepadCameraSensitivitySlider").objectReferenceValue, Is.EqualTo(gamepadSensSlider));
                Assert.That(pauseSo.FindProperty("_inverseSteeringToggle").objectReferenceValue, Is.EqualTo(inverseSteeringToggle));
                Assert.That(pauseSo.FindProperty("_settingsBackButton").objectReferenceValue, Is.EqualTo(btnBackTf.GetComponent<Button>()));

                CameraFollow cameraFollow = FindInScene<CameraFollow>(scene);
                BusInputReader inputReader = FindInScene<BusInputReader>(scene);
                Assert.That(cameraFollow, Is.Not.Null, "Falta CameraFollow en CaceresCampusIntegrated.");
                Assert.That(inputReader, Is.Not.Null, "Falta BusInputReader en CaceresCampusIntegrated.");

                Object origCareerRef = pauseSo.FindProperty("_careerManager").objectReferenceValue;
                Object origCameraRef = pauseSo.FindProperty("_cameraFollow").objectReferenceValue;
                Object origInputRef = pauseSo.FindProperty("_busInputReader").objectReferenceValue;
                float origMouseSlider = mouseSensSlider.value;
                float origGamepadSlider = gamepadSensSlider.value;
                bool origInverseToggle = inverseSteeringToggle.isOn;
                float origCamSens = cameraFollow.SensitivityMultiplier;
                float origCamGamepadSens = cameraFollow.GamepadSensitivityMultiplier;
                bool origInvertSteering = inputReader.InvertSteering;

                try
                {
                    _tempCareerGo = new GameObject("TempPauseSettingsCareerManager");
                    CareerManager careerManager = _tempCareerGo.AddComponent<CareerManager>();
                    careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));

                    pauseSo.FindProperty("_careerManager").objectReferenceValue = careerManager;
                    pauseSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
                    pauseSo.FindProperty("_busInputReader").objectReferenceValue = inputReader;
                    pauseSo.ApplyModifiedPropertiesWithoutUndo();

                    MethodInfo bindButtonsMethod = typeof(PauseMenuController).GetMethod(
                        "BindButtons",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.That(bindButtonsMethod, Is.Not.Null, "Debe existir PauseMenuController.BindButtons.");
                    bindButtonsMethod.Invoke(pauseMenu, null);

                    mouseSensSlider.value = 1.75f;
                    gamepadSensSlider.value = 2.25f;
                    inverseSteeringToggle.isOn = true;

                    Assert.That(careerManager.Settings.CameraSensitivity, Is.EqualTo(1.75f).Within(FloatTolerance));
                    Assert.That(careerManager.Settings.GamepadCameraSensitivity, Is.EqualTo(2.25f).Within(FloatTolerance));
                    Assert.That(careerManager.Settings.InverseSteering, Is.True);

                    Assert.That(cameraFollow.SensitivityMultiplier, Is.EqualTo(1.75f).Within(FloatTolerance));
                    Assert.That(cameraFollow.GamepadSensitivityMultiplier, Is.EqualTo(2.25f).Within(FloatTolerance));
                    Assert.That(inputReader.InvertSteering, Is.True);
                }
                finally
                {
                    if (wasAlreadyLoaded)
                    {
                        mouseSensSlider.SetValueWithoutNotify(origMouseSlider);
                        gamepadSensSlider.SetValueWithoutNotify(origGamepadSlider);
                        inverseSteeringToggle.SetIsOnWithoutNotify(origInverseToggle);
                        cameraFollow.ApplySensitivityMultiplier(origCamSens);
                        cameraFollow.ApplyGamepadSensitivityMultiplier(origCamGamepadSens);
                        inputReader.InvertSteering = origInvertSteering;

                        pauseSo.FindProperty("_careerManager").objectReferenceValue = origCareerRef;
                        pauseSo.FindProperty("_cameraFollow").objectReferenceValue = origCameraRef;
                        pauseSo.FindProperty("_busInputReader").objectReferenceValue = origInputRef;
                        pauseSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            });
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_PauseSettingsCard_SensitivityLabelsDoNotOverlapSliders()
        {
            const float minMarginPx = 8f;

            WithSceneAdditive(IntegratedScenePath, (scene, _) =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "CaceresCampusIntegrated debe cargarse correctamente.");

                PauseMenuController pauseMenu = FindInScene<PauseMenuController>(scene);
                Assert.That(pauseMenu, Is.Not.Null, "Falta PauseMenuController en CaceresCampusIntegrated.");
                Assert.That(pauseMenu.PausePanel, Is.Not.Null, "PauseMenuController.PausePanel no debe ser null.");

                Transform settingsCardTf = pauseMenu.PausePanel.transform.Find("Card_PauseSettings");
                Assert.That(settingsCardTf, Is.Not.Null, "Falta Card_PauseSettings dentro de PausePanel.");

                RectTransform settingsCardRt = settingsCardTf as RectTransform;
                Assert.That(settingsCardRt, Is.Not.Null, "Card_PauseSettings debe tener RectTransform.");

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(settingsCardRt);

                Transform mouseRow = settingsCardTf.Find("Row_MouseCameraSensitivity");
                Assert.That(mouseRow, Is.Not.Null, "Falta Row_MouseCameraSensitivity en Card_PauseSettings.");
                TMP_Text mouseLabel = mouseRow.Find("Text_Label")?.GetComponent<TMP_Text>();
                Assert.That(mouseLabel, Is.Not.Null, "Falta Text_Label en Row_MouseCameraSensitivity.");
                Assert.That(mouseLabel.text, Is.EqualTo("Sensibilidad Cámara (Ratón)"));
                AssertRowLabelHasClearanceToSlider(mouseRow, minMarginPx, "Card_PauseSettings/Row_MouseCameraSensitivity");

                Transform gamepadRow = settingsCardTf.Find("Row_GamepadCameraSensitivity");
                Assert.That(gamepadRow, Is.Not.Null, "Falta Row_GamepadCameraSensitivity en Card_PauseSettings.");
                TMP_Text gamepadLabel = gamepadRow.Find("Text_Label")?.GetComponent<TMP_Text>();
                Assert.That(gamepadLabel, Is.Not.Null, "Falta Text_Label en Row_GamepadCameraSensitivity.");
                Assert.That(gamepadLabel.text, Is.EqualTo("Sensibilidad Cámara (Mando)"));
                AssertRowLabelHasClearanceToSlider(gamepadRow, minMarginPx, "Card_PauseSettings/Row_GamepadCameraSensitivity");
            });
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

        private static Slider AssertRowHasSlider(Transform parent, string rowName)
        {
            Transform row = parent.Find(rowName);
            Assert.That(row, Is.Not.Null, $"Falta {rowName} en {parent.name}.");
            Slider slider = row.GetComponentInChildren<Slider>(true);
            Assert.That(slider, Is.Not.Null, $"{rowName} debe contener Slider.");
            return slider;
        }

        private static Toggle AssertRowHasToggle(Transform parent, string rowName)
        {
            Transform row = parent.Find(rowName);
            Assert.That(row, Is.Not.Null, $"Falta {rowName} en {parent.name}.");
            Toggle toggle = row.GetComponentInChildren<Toggle>(true);
            Assert.That(toggle, Is.Not.Null, $"{rowName} debe contener Toggle.");
            return toggle;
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

        private static GameObject FindDescendantByName(GameObject root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            if (string.Equals(root.name, targetName, StringComparison.Ordinal))
            {
                return root;
            }

            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                GameObject match = FindDescendantByName(t.GetChild(i).gameObject, targetName);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        private static void WithSceneAdditive(string scenePath, Action<Scene, bool> assertions)
        {
            Scene existing = SceneManager.GetSceneByPath(scenePath);
            bool wasAlreadyLoaded = existing.IsValid() && existing.isLoaded;
            Scene loaded = wasAlreadyLoaded
                ? existing
                : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                assertions(loaded, wasAlreadyLoaded);
            }
            finally
            {
                if (!wasAlreadyLoaded && loaded.IsValid() && loaded.isLoaded)
                {
                    EditorSceneManager.CloseScene(loaded, true);
                }
            }
        }
    }
}
