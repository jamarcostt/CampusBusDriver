using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Verifica la eliminacion de franjas verdes decorativas solicitadas en MainMenuScene
    /// y CaceresCampusIntegrated preservando barras funcionales, controladores y audio.
    /// </summary>
    [TestFixture, Category("Scene")]
    public sealed class UiDecorativeStripeRemovalTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        private static readonly string[] StatsKpiCardNames =
        {
            "KPI_SeasonProgress",
            "KPI_ShiftsCompleted",
            "KPI_ObjectivesMet",
            "KPI_Passengers",
            "KPI_Earnings",
            "KPI_Reputation",
            "KPI_Incidents",
            "KPI_Abandoned"
        };

        [Test]
        public void MainMenuScene_RequestedDecorativeGreenStripes_AreRemoved_WhilePreservingLayoutAndFunctionalBars()
        {
            WithSceneAdditive(MainMenuScenePath, scene =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "MainMenuScene debe cargarse correctamente.");

                GameObject profilesScreen = FindObjectInScene(scene, "Panel_ProfilesScreen");
                Assert.That(profilesScreen, Is.Not.Null, "Falta Panel_ProfilesScreen en MainMenuScene.");

                for (int i = 0; i < 10; i++)
                {
                    string slotName = $"Card_ProfileSlot_{i}";
                    GameObject slot = FindDescendantByName(profilesScreen, slotName);
                    Assert.That(slot, Is.Not.Null, $"Falta {slotName} dentro de Panel_ProfilesScreen.");
                    Assert.That(FindDescendantByName(slot, "Stripe_CardTop"), Is.Null, $"{slotName} no debe contener Stripe_CardTop.");
                }

                GameObject annualCalendarModal = FindObjectInScene(scene, "Panel_AnnualCalendarModal");
                Assert.That(annualCalendarModal, Is.Not.Null, "Falta Panel_AnnualCalendarModal en MainMenuScene.");

                Transform annualDetailStrip = annualCalendarModal.transform.Find("Panel_AnnualDetailStrip");
                if (annualDetailStrip == null)
                {
                    GameObject fallback = FindDescendantByName(annualCalendarModal, "Panel_AnnualDetailStrip");
                    annualDetailStrip = fallback != null ? fallback.transform : null;
                }

                Assert.That(annualDetailStrip, Is.Not.Null, "Falta Panel_AnnualCalendarModal/Panel_AnnualDetailStrip.");
                Assert.That(FindDescendantByName(annualDetailStrip.gameObject, "Stripe_AnnualDetail"), Is.Null, "Panel_AnnualDetailStrip no debe contener Stripe_AnnualDetail.");

                GameObject statsModal = FindObjectInScene(scene, "Panel_StatsModal");
                Assert.That(statsModal, Is.Not.Null, "Falta Panel_StatsModal en MainMenuScene.");

                for (int i = 0; i < StatsKpiCardNames.Length; i++)
                {
                    string kpiName = StatsKpiCardNames[i];
                    GameObject kpiCard = FindDescendantByName(statsModal, kpiName);
                    Assert.That(kpiCard, Is.Not.Null, $"Falta la tarjeta {kpiName} en Panel_StatsModal.");
                    Assert.That(FindDescendantByName(kpiCard, "AccentStripe"), Is.Null, $"{kpiName} no debe contener AccentStripe.");
                }

                Assert.That(FindDescendantByName(statsModal, "ProgressBar_Fill"), Is.Not.Null, "Se debe conservar ProgressBar_Fill en Panel_StatsModal.");
                Assert.That(FindDescendantByName(statsModal, "RepRangeBar_Current"), Is.Not.Null, "Se debe conservar RepRangeBar_Current en Panel_StatsModal.");
                Assert.That(FindDescendantByName(statsModal, "Marker_RepMin"), Is.Not.Null, "Se debe conservar Marker_RepMin en Panel_StatsModal.");
                Assert.That(FindDescendantByName(statsModal, "Marker_RepMax"), Is.Not.Null, "Se debe conservar Marker_RepMax en Panel_StatsModal.");

                MainMenuUIController menuController = FindInScene<MainMenuUIController>(scene);
                Assert.That(menuController, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");

                SerializedObject menuSo = new SerializedObject(menuController);
                SerializedProperty menuMusicProp = menuSo.FindProperty("_menuMusicClip");
                Assert.That(menuMusicProp, Is.Not.Null, "No se encontro el campo _menuMusicClip en MainMenuUIController.");
                Assert.That(menuMusicProp.objectReferenceValue, Is.Not.Null, "MainMenuUIController._menuMusicClip debe permanecer asignado.");
            });
        }

        [Test]
        public void CaceresIntegratedScene_PausePauseSettingsAndSummary_HaveNoTopStripe_AndKeepAudioAndControls()
        {
            WithSceneAdditive(IntegratedScenePath, scene =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "CaceresCampusIntegrated debe cargarse correctamente.");

                GameObject pauseMenu = FindObjectInScene(scene, "Panel_PauseMenu");
                Assert.That(pauseMenu, Is.Not.Null, "Falta Panel_PauseMenu en CaceresCampusIntegrated.");

                GameObject pauseTicket = FindChildOrDescendant(pauseMenu, "Card_PauseTicket");
                Assert.That(pauseTicket, Is.Not.Null, "Falta Panel_PauseMenu/Card_PauseTicket.");
                Assert.That(FindDescendantByName(pauseTicket, "TopStripe"), Is.Null, "Card_PauseTicket no debe contener TopStripe.");

                GameObject pauseSettings = FindChildOrDescendant(pauseMenu, "Card_PauseSettings");
                Assert.That(pauseSettings, Is.Not.Null, "Falta Panel_PauseMenu/Card_PauseSettings.");
                Assert.That(FindDescendantByName(pauseSettings, "TopStripe"), Is.Null, "Card_PauseSettings no debe contener TopStripe.");

                GameObject shiftSummary = FindObjectInScene(scene, "Panel_ShiftSummary");
                Assert.That(shiftSummary, Is.Not.Null, "Falta Panel_ShiftSummary en CaceresCampusIntegrated.");

                GameObject shiftSummaryTicket = FindChildOrDescendant(shiftSummary, "Card_ShiftSummaryTicket");
                Assert.That(shiftSummaryTicket, Is.Not.Null, "Falta Panel_ShiftSummary/Card_ShiftSummaryTicket.");
                Assert.That(FindDescendantByName(shiftSummaryTicket, "TopStripe"), Is.Null, "Card_ShiftSummaryTicket no debe contener TopStripe.");

                PauseMenuController pauseController = FindInScene<PauseMenuController>(scene);
                Assert.That(pauseController, Is.Not.Null, "Falta PauseMenuController en CaceresCampusIntegrated.");

                SerializedObject pauseSo = new SerializedObject(pauseController);
                AssertPropertyAssigned(pauseSo, "_pausePanel", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_pauseCardRoot", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_settingsPanel", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_settingsBackButton", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_masterVolumeSlider", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_musicVolumeSlider", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_sfxVolumeSlider", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_resumeButton", nameof(PauseMenuController));
                AssertPropertyAssigned(pauseSo, "_settingsButton", nameof(PauseMenuController));

                ShiftSummaryUI summaryUi = FindInScene<ShiftSummaryUI>(scene);
                Assert.That(summaryUi, Is.Not.Null, "Falta ShiftSummaryUI en CaceresCampusIntegrated.");

                SerializedObject summarySo = new SerializedObject(summaryUi);
                AssertPropertyAssigned(summarySo, "_summaryPanel", nameof(ShiftSummaryUI));
                AssertPropertyAssigned(summarySo, "_continueButton", nameof(ShiftSummaryUI));
                AssertPropertyAssigned(summarySo, "_passengersBarFill", nameof(ShiftSummaryUI));

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                Assert.That(refTrafico, Is.Not.Null, "Falta Ref_Trafico en CaceresCampusIntegrated.");
                Assert.That(refTrafico.activeSelf, Is.False, "Ref_Trafico debe permanecer inactivo (activeSelf == false).");
            });
        }

        private static void WithSceneAdditive(string scenePath, Action<Scene> assertions)
        {
            Scene existing = SceneManager.GetSceneByPath(scenePath);
            bool wasAlreadyLoaded = existing.IsValid() && existing.isLoaded;
            Scene loaded = wasAlreadyLoaded
                ? existing
                : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                assertions(loaded);
            }
            finally
            {
                if (!wasAlreadyLoaded && loaded.IsValid() && loaded.isLoaded)
                {
                    EditorSceneManager.CloseScene(loaded, true);
                }
            }
        }

        private static void AssertPropertyAssigned(SerializedObject so, string propertyName, string ownerName)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            Assert.That(prop, Is.Not.Null, $"No se encontro {propertyName} en {ownerName}.");
            Assert.That(prop.objectReferenceValue, Is.Not.Null, $"{ownerName}.{propertyName} debe estar asignado.");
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

        private static GameObject FindObjectInScene(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject found = FindDescendantByName(roots[i], objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static GameObject FindChildOrDescendant(GameObject parent, string childName)
        {
            Transform direct = parent.transform.Find(childName);
            return direct != null ? direct.gameObject : FindDescendantByName(parent, childName);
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
    }
}
