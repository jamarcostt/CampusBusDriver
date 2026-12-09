using System;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Verifica la presencia, jerarquia, textos y ausencia de solapes en Diagram_Controls
    /// (incluyendo el limitador Key_X) en MainMenuScene y CaceresCampusIntegrated.
    /// </summary>
    [TestFixture]
    public sealed class ControlsDiagramUiTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        private static readonly string[] RequiredKeyNames =
        {
            "Key_W",
            "Key_A",
            "Key_S",
            "Key_D",
            "Key_Space",
            "Key_E",
            "Key_R",
            "Key_H",
            "Key_X"
        };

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
        public void MainMenuScene_SettingsControlsDiagram_IncludesSpeedLimiterKeyX_WithAllNineControls()
        {
            WithSceneSingle(MainMenuScenePath, scene =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "MainMenuScene debe cargarse correctamente.");

                GameObject settingsModal = FindObjectInScene(scene, "Panel_SettingsModal");
                Assert.That(settingsModal, Is.Not.Null, "Falta Panel_SettingsModal en MainMenuScene.");

                GameObject settingsControlsCard = FindDescendantByName(settingsModal, "Card_SettingsControls");
                Assert.That(settingsControlsCard, Is.Not.Null, "Falta Card_SettingsControls dentro de Panel_SettingsModal.");

                GameObject diagramControls = FindChildOrDescendant(settingsControlsCard, "Diagram_Controls");
                Assert.That(diagramControls, Is.Not.Null, "Falta Diagram_Controls dentro de Card_SettingsControls.");

                AssertAllNineControlsPresent(diagramControls);

                GameObject arrowX = FindDescendantByName(diagramControls, "Arrow_X");
                Assert.That(arrowX, Is.Not.Null, "Falta Arrow_X en Diagram_Controls.");

                GameObject labelXGo = FindDescendantByName(diagramControls, "Label_X");
                Assert.That(labelXGo, Is.Not.Null, "Falta Label_X en Diagram_Controls.");

                TMP_Text labelXText = labelXGo.GetComponent<TMP_Text>();
                Assert.That(labelXText, Is.Not.Null, "Label_X debe tener componente TMP_Text.");
                Assert.That(
                    labelXText.text,
                    Does.Contain("LIMITADOR").IgnoreCase,
                    "Label_X debe contener 'LIMITADOR'.");

                RectTransform diagramRt = diagramControls.GetComponent<RectTransform>();
                Assert.That(diagramRt, Is.Not.Null, "Diagram_Controls debe tener RectTransform.");

                RectTransform keyHRt = GetRequiredRectTransform(diagramControls, "Key_H");
                RectTransform keyXRt = GetRequiredRectTransform(diagramControls, "Key_X");
                RectTransform labelSpaceRt = GetRequiredRectTransform(diagramControls, "Label_Space");

                AssertNoOverlap(diagramRt, keyHRt, keyXRt);
                AssertNoOverlap(diagramRt, keyHRt, labelSpaceRt);
                AssertNoOverlap(diagramRt, keyXRt, labelSpaceRt);

                MainMenuUIController menuController = FindInScene<MainMenuUIController>(scene);
                if (menuController != null)
                {
                    SerializedObject menuSo = new SerializedObject(menuController);
                    SerializedProperty menuMusicProp = menuSo.FindProperty("_menuMusicClip");
                    Assert.That(menuMusicProp, Is.Not.Null, "No se encontro _menuMusicClip en MainMenuUIController.");
                    Assert.That(menuMusicProp.objectReferenceValue, Is.Not.Null, "MainMenuUIController._menuMusicClip debe permanecer asignado.");
                }

                AssertTask039MainMenuStripesRemoved(scene);
            });
        }

        [Test]
        public void CaceresIntegratedScene_HelpModal_ContainsControlsCardBetweenMechanicsAndIndicators()
        {
            WithSceneSingle(IntegratedScenePath, scene =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "CaceresCampusIntegrated debe cargarse correctamente.");

                GameObject helpModal = FindObjectInScene(scene, "Panel_HelpModal");
                Assert.That(helpModal, Is.Not.Null, "Falta Panel_HelpModal en CaceresCampusIntegrated.");

                Transform contentTransform = helpModal.transform.Find("Panel_HelpWindow/Scroll_HelpContent/Viewport/Content");
                Assert.That(contentTransform, Is.Not.Null, "Falta Panel_HelpModal/Panel_HelpWindow/Scroll_HelpContent/Viewport/Content.");

                Transform objective = contentTransform.Find("Card_HelpObjective");
                Transform mechanics = contentTransform.Find("Card_HelpMechanics");
                Transform controls = contentTransform.Find("Card_HelpControls");
                Transform indicators = contentTransform.Find("Card_HelpIndicators");

                Assert.That(objective, Is.Not.Null, "Falta Card_HelpObjective en HelpModal Content.");
                Assert.That(mechanics, Is.Not.Null, "Falta Card_HelpMechanics en HelpModal Content.");
                Assert.That(controls, Is.Not.Null, "Falta Card_HelpControls en HelpModal Content.");
                Assert.That(indicators, Is.Not.Null, "Falta Card_HelpIndicators en HelpModal Content.");

                Assert.That(
                    objective.GetSiblingIndex(),
                    Is.LessThan(mechanics.GetSiblingIndex()),
                    "Card_HelpObjective debe preceder a Card_HelpMechanics.");
                Assert.That(
                    mechanics.GetSiblingIndex(),
                    Is.LessThan(controls.GetSiblingIndex()),
                    "Card_HelpMechanics debe preceder a Card_HelpControls.");
                Assert.That(
                    controls.GetSiblingIndex(),
                    Is.LessThan(indicators.GetSiblingIndex()),
                    "Card_HelpControls debe preceder a Card_HelpIndicators.");

                GameObject controlsHeaderGo = FindDescendantByName(controls.gameObject, "Text_ControlsHeader");
                Assert.That(controlsHeaderGo, Is.Not.Null, "Falta Text_ControlsHeader dentro de Card_HelpControls.");

                TMP_Text controlsHeaderText = controlsHeaderGo.GetComponent<TMP_Text>();
                Assert.That(controlsHeaderText, Is.Not.Null, "Text_ControlsHeader debe tener TMP_Text.");
                Assert.That(controlsHeaderText.text, Is.EqualTo("CONTROLES"), "Text_ControlsHeader debe mostrar 'CONTROLES'.");

                GameObject diagramControls = FindChildOrDescendant(controls.gameObject, "Diagram_Controls");
                Assert.That(diagramControls, Is.Not.Null, "Falta Diagram_Controls dentro de Card_HelpControls.");

                AssertAllNineControlsPresent(diagramControls);

                GameObject labelXGo = FindDescendantByName(diagramControls, "Label_X");
                Assert.That(labelXGo, Is.Not.Null, "Falta Label_X en Card_HelpControls/Diagram_Controls.");

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                Assert.That(refTrafico, Is.Not.Null, "Falta Ref_Trafico en CaceresCampusIntegrated.");
                Assert.That(refTrafico.activeSelf, Is.False, "Ref_Trafico debe permanecer inactivo (activeSelf == false).");

                GameObject pauseTicket = FindObjectInScene(scene, "Card_PauseTicket");
                Assert.That(pauseTicket, Is.Not.Null, "Falta Card_PauseTicket en CaceresCampusIntegrated.");
                Assert.That(FindDescendantByName(pauseTicket, "TopStripe"), Is.Null, "Card_PauseTicket no debe contener TopStripe.");

                GameObject shiftSummaryTicket = FindObjectInScene(scene, "Card_ShiftSummaryTicket");
                Assert.That(shiftSummaryTicket, Is.Not.Null, "Falta Card_ShiftSummaryTicket en CaceresCampusIntegrated.");
                Assert.That(FindDescendantByName(shiftSummaryTicket, "TopStripe"), Is.Null, "Card_ShiftSummaryTicket no debe contener TopStripe.");
            });
        }

        private static void AssertTask039MainMenuStripesRemoved(Scene scene)
        {
            GameObject profilesScreen = FindObjectInScene(scene, "Panel_ProfilesScreen");
            if (profilesScreen != null)
            {
                for (int i = 0; i < 10; i++)
                {
                    GameObject slot = FindDescendantByName(profilesScreen, $"Card_ProfileSlot_{i}");
                    if (slot != null)
                    {
                        Assert.That(
                            FindDescendantByName(slot, "Stripe_CardTop"),
                            Is.Null,
                            $"Card_ProfileSlot_{i} no debe contener Stripe_CardTop.");
                    }
                }
            }

            GameObject annualCalendarModal = FindObjectInScene(scene, "Panel_AnnualCalendarModal");
            if (annualCalendarModal != null)
            {
                GameObject annualDetailStrip = FindChildOrDescendant(annualCalendarModal, "Panel_AnnualDetailStrip");
                if (annualDetailStrip != null)
                {
                    Assert.That(
                        FindDescendantByName(annualDetailStrip, "Stripe_AnnualDetail"),
                        Is.Null,
                        "Panel_AnnualDetailStrip no debe contener Stripe_AnnualDetail.");
                }
            }

            GameObject statsModal = FindObjectInScene(scene, "Panel_StatsModal");
            if (statsModal != null)
            {
                for (int i = 0; i < StatsKpiCardNames.Length; i++)
                {
                    GameObject kpiCard = FindDescendantByName(statsModal, StatsKpiCardNames[i]);
                    if (kpiCard != null)
                    {
                        Assert.That(
                            FindDescendantByName(kpiCard, "AccentStripe"),
                            Is.Null,
                            $"{StatsKpiCardNames[i]} no debe contener AccentStripe.");
                    }
                }
            }
        }

        private static void AssertAllNineControlsPresent(GameObject diagramControls)
        {
            for (int i = 0; i < RequiredKeyNames.Length; i++)
            {
                string keyName = RequiredKeyNames[i];
                GameObject keyGo = FindDescendantByName(diagramControls, keyName);
                Assert.That(keyGo, Is.Not.Null, $"Falta {keyName} dentro de Diagram_Controls.");
            }
        }

        private static RectTransform GetRequiredRectTransform(GameObject root, string targetName)
        {
            GameObject go = FindDescendantByName(root, targetName);
            Assert.That(go, Is.Not.Null, $"Falta {targetName} dentro de {root.name}.");
            RectTransform rt = go.GetComponent<RectTransform>();
            Assert.That(rt, Is.Not.Null, $"{targetName} debe tener RectTransform.");
            return rt;
        }

        private static void AssertNoOverlap(RectTransform space, RectTransform a, RectTransform b)
        {
            Rect rectA = GetLocalRectInSpace(space, a);
            Rect rectB = GetLocalRectInSpace(space, b);

            bool overlapsX = rectA.xMin < rectB.xMax && rectA.xMax > rectB.xMin;
            bool overlapsY = rectA.yMin < rectB.yMax && rectA.yMax > rectB.yMin;

            Assert.That(
                overlapsX && overlapsY,
                Is.False,
                $"{a.name} ({rectA}) y {b.name} ({rectB}) no deben solaparse dentro de {space.name}.");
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

        private static void WithSceneSingle(string scenePath, Action<Scene> assertions)
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                assertions(scene);
            }
            finally
            {
                if (previousSetup != null && previousSetup.Any(s => !string.IsNullOrEmpty(s.path)))
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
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
