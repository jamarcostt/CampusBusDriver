using System;
using System.Collections.Generic;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Herramienta quirúrgica para aplicar el pulido visual del menú principal en MainMenuScene
    /// sin reconstruir la escena y preservando el audio, las tarjetas limpias y el diagrama de controles.
    /// </summary>
    public static class MainMenuPolishSyncTool
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";
        private const string StarIconPath = "Assets/UI/Icons/star.png";
        private const int AnnualCellCount = 35;
        private const int NextShiftModifierRowCount = 4;

        [Serializable]
        private sealed class PatchReport
        {
            public string scenePath;
            public bool updatedHubBottomShade;
            public bool updatedBusDragZoneSensitivity;
            public bool updatedNextShiftSummary;
            public int removedPreviousModifierContainers;
            public bool createdNextShiftModifiersContainer;
            public bool wiredMainMenuUiController;
            public int updatedAnnualCellHoursCount;
            public bool saved;
        }

        /// <summary>
        /// Aplica quirúrgicamente los ajustes de pulido visual del menú principal sobre <c>MainMenuScene.unity</c>.
        /// </summary>
        public static string ApplyTask040SurgicalMainMenuPatch(string argsJson = null)
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(
                AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath));
            Sprite starIcon = AssetDatabase.LoadAssetAtPath<Sprite>(StarIconPath);

            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            PatchReport report = new PatchReport
            {
                scenePath = MainMenuScenePath
            };

            report.updatedHubBottomShade = PatchHubBottomShade(scene);
            report.updatedBusDragZoneSensitivity = PatchBusDragZone(scene);

            if (PatchNextShiftBrief(scene, theme, starIcon, out int removedContainers,
                out RectTransform modifiersContainer, out GameObject[] modifierRows,
                out Image[] modifierIcons, out TMP_Text[] modifierLabels))
            {
                report.updatedNextShiftSummary = true;
                report.removedPreviousModifierContainers = removedContainers;
                report.createdNextShiftModifiersContainer = modifiersContainer != null;
                report.wiredMainMenuUiController = WireMainMenuUiController(
                    scene, modifiersContainer, modifierRows, modifierIcons, modifierLabels);
            }

            report.updatedAnnualCellHoursCount = PatchAnnualCalendarCells(scene, theme);

            EditorSceneManager.MarkSceneDirty(scene);
            report.saved = EditorSceneManager.SaveScene(scene);

            return JsonUtility.ToJson(report, true);
        }

        private static bool PatchHubBottomShade(Scene scene)
        {
            Transform shadeTransform = FindFirstInSceneByName(scene, "Panel_HubBottomShade");
            if (shadeTransform == null || !shadeTransform.TryGetComponent(out RectTransform rt))
            {
                return false;
            }

            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0.32f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(960f, 0f);
            EditorUtility.SetDirty(rt);

            if (shadeTransform.TryGetComponent(out Image shadeImage))
            {
                Sprite fadeSprite = CampusBusDriver.Editor.Scaffolding.MainMenuSceneBuilder.EnsureHubBottomShadeFadeSprite(forceRegenerate: true);
                if (fadeSprite != null)
                {
                    shadeImage.sprite = fadeSprite;
                    shadeImage.type = Image.Type.Simple;
                    shadeImage.preserveAspect = false;
                    EditorUtility.SetDirty(shadeImage);
                }
            }

            return true;
        }

        private static bool PatchBusDragZone(Scene scene)
        {
            BusShowcaseDragZone dragZone = FindFirstComponentInScene<BusShowcaseDragZone>(scene);
            if (dragZone == null)
            {
                return false;
            }

            SerializedObject so = new SerializedObject(dragZone);
            SerializedProperty sensitivityProp = so.FindProperty("_sensitivity");
            if (sensitivityProp == null)
            {
                return false;
            }

            sensitivityProp.floatValue = 0.20f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dragZone);
            return true;
        }

        private static bool PatchNextShiftBrief(
            Scene scene,
            CampusUiThemeAsset theme,
            Sprite starIcon,
            out int removedContainers,
            out RectTransform containerRt,
            out GameObject[] rows,
            out Image[] icons,
            out TMP_Text[] labels)
        {
            removedContainers = 0;
            containerRt = null;
            rows = null;
            icons = null;
            labels = null;

            Transform cardTransform = FindFirstInSceneByName(scene, "Card_NextShiftBrief");
            if (cardTransform == null)
            {
                return false;
            }

            Transform summaryTransform = cardTransform.Find("Text_NextShiftSummary");
            if (summaryTransform == null || !summaryTransform.TryGetComponent(out TextMeshProUGUI summaryText))
            {
                return false;
            }

            RectTransform summaryRt = summaryText.rectTransform;
            summaryRt.anchoredPosition = new Vector2(24f, -104f);
            summaryRt.sizeDelta = new Vector2(-48f, 54f);
            summaryText.enableAutoSizing = true;
            summaryText.fontSizeMin = 24f;
            summaryText.fontSizeMax = 44f;
            summaryText.textWrappingMode = TextWrappingModes.NoWrap;
            EditorUtility.SetDirty(summaryRt);
            EditorUtility.SetDirty(summaryText);

            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < cardTransform.childCount; i++)
            {
                Transform child = cardTransform.GetChild(i);
                if (child.name == "Container_NextShiftModifiers")
                {
                    toDestroy.Add(child.gameObject);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                Object.DestroyImmediate(toDestroy[i]);
                removedContainers++;
            }

            GameObject containerGo = new GameObject("Container_NextShiftModifiers", typeof(RectTransform));
            containerGo.transform.SetParent(cardTransform, false);
            containerRt = containerGo.GetComponent<RectTransform>();
            containerRt.anchorMin = new Vector2(0f, 1f);
            containerRt.anchorMax = new Vector2(1f, 1f);
            containerRt.pivot = new Vector2(0f, 1f);
            containerRt.anchoredPosition = new Vector2(24f, -168f);
            containerRt.sizeDelta = new Vector2(-48f, 152f);

            rows = new GameObject[NextShiftModifierRowCount];
            icons = new Image[NextShiftModifierRowCount];
            labels = new TMP_Text[NextShiftModifierRowCount];

            TMP_FontAsset bodyFont = theme.GetFont(TextRole.Body);

            for (int i = 0; i < NextShiftModifierRowCount; i++)
            {
                GameObject rowGo = new GameObject($"Row_NextShiftModifier_{i}", typeof(RectTransform));
                rowGo.transform.SetParent(containerRt, false);
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.anchorMin = new Vector2(0f, 1f);
                rowRt.anchorMax = new Vector2(1f, 1f);
                rowRt.pivot = new Vector2(0f, 1f);
                rowRt.anchoredPosition = new Vector2(0f, -i * 36f);
                rowRt.sizeDelta = new Vector2(0f, 32f);
                rows[i] = rowGo;

                GameObject iconGo = new GameObject("Icon_Modifier", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(rowGo.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(22f, 22f);

                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = starIcon;
                iconImg.color = theme.InkMuted;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                icons[i] = iconImg;

                GameObject titleGo = new GameObject("Text_ModifierTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                titleGo.transform.SetParent(rowGo.transform, false);
                RectTransform titleRt = titleGo.GetComponent<RectTransform>();
                titleRt.anchorMin = new Vector2(0f, 0.5f);
                titleRt.anchorMax = new Vector2(1f, 0.5f);
                titleRt.pivot = new Vector2(0f, 0.5f);
                titleRt.anchoredPosition = new Vector2(34f, 0f);
                titleRt.sizeDelta = new Vector2(-34f, 32f);

                TextMeshProUGUI titleText = titleGo.GetComponent<TextMeshProUGUI>();
                if (bodyFont != null)
                {
                    titleText.font = bodyFont;
                }
                titleText.text = string.Empty;
                titleText.fontSize = Mathf.Max(theme.MinTextSize, 18f);
                titleText.fontStyle = FontStyles.Normal;
                titleText.alignment = TextAlignmentOptions.MidlineLeft;
                titleText.color = theme.InkDark;
                titleText.textWrappingMode = TextWrappingModes.NoWrap;
                titleText.overflowMode = TextOverflowModes.Ellipsis;
                titleText.raycastTarget = false;
                labels[i] = titleText;
            }

            EditorUtility.SetDirty(containerGo);
            return true;
        }

        private static bool WireMainMenuUiController(
            Scene scene,
            RectTransform modifiersContainer,
            GameObject[] modifierRows,
            Image[] modifierIcons,
            TMP_Text[] modifierLabels)
        {
            MainMenuUIController controller = FindFirstComponentInScene<MainMenuUIController>(scene);
            if (controller == null)
            {
                return false;
            }

            SerializedObject so = new SerializedObject(controller);
            SerializedProperty containerProp = so.FindProperty("_nextShiftModifiersContainer");
            if (containerProp != null)
            {
                containerProp.objectReferenceValue = modifiersContainer;
            }

            AssignObjectArray(so.FindProperty("_nextShiftModifierRows"), modifierRows);
            AssignObjectArray(so.FindProperty("_nextShiftModifierIcons"), modifierIcons);
            AssignObjectArray(so.FindProperty("_nextShiftModifierLabels"), modifierLabels);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            return true;
        }

        private static int PatchAnnualCalendarCells(Scene scene, CampusUiThemeAsset theme)
        {
            Transform calendarModal = FindFirstInSceneByName(scene, "Panel_AnnualCalendarModal");
            if (calendarModal == null)
            {
                return 0;
            }

            int updatedCount = 0;
            for (int i = 0; i < AnnualCellCount; i++)
            {
                Transform cellTransform = FindInHierarchyByName(calendarModal, $"AnnualDayCell_{i}");
                if (cellTransform == null)
                {
                    continue;
                }

                Transform hoursTransform = cellTransform.Find("Text_CellHours");
                if (hoursTransform == null || !hoursTransform.TryGetComponent(out TextMeshProUGUI hoursText))
                {
                    continue;
                }

                RectTransform rt = hoursText.rectTransform;
                rt.sizeDelta = new Vector2(116f, rt.sizeDelta.y);
                hoursText.enableAutoSizing = false;
                hoursText.fontSize = theme.MinTextSize;
                hoursText.fontSizeMin = theme.MinTextSize;
                hoursText.fontSizeMax = theme.MinTextSize;

                EditorUtility.SetDirty(rt);
                EditorUtility.SetDirty(hoursText);
                updatedCount++;
            }

            return updatedCount;
        }

        private static void AssignObjectArray<T>(SerializedProperty prop, T[] items) where T : Object
        {
            if (prop == null)
            {
                return;
            }

            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static Transform FindFirstInSceneByName(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindInHierarchyByName(roots[i].transform, objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindInHierarchyByName(Transform parent, string objectName)
        {
            if (parent.name == objectName)
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindInHierarchyByName(parent.GetChild(i), objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static T FindFirstComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
