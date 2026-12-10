using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Herramienta de auditoría en modo solo lectura para inspeccionar botones, sliders, toggles,
    /// <see cref="InputSystemUIInputModule"/> y navegación de tarjetas de pausa en escenas.
    /// </summary>
    public static class UiButtonFeedbackAuditTool
    {
        private static readonly string[] TargetScenes =
        {
            "Assets/Scenes/MainMenuScene.unity",
            "Assets/Scenes/CaceresCampusIntegrated.unity"
        };

        private const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";
        private const string InputActionsAssetPath = "Assets/InputSystem_Actions.inputactions";

        private static readonly string[] PauseTicketButtonNames =
        {
            "Btn_Resume",
            "Btn_Help",
            "Btn_Settings",
            "Btn_Restart",
            "Btn_Abandon"
        };

        private static readonly string[] PauseSettingsControlNames =
        {
            "Row_MasterVolume_Slider",
            "Row_MusicVolume_Slider",
            "Row_SfxVolume_Slider",
            "Row_MouseCameraSensitivity_Slider",
            "Row_GamepadCameraSensitivity_Slider",
            "Row_InverseSteering_Toggle"
        };

        [Serializable]
        private sealed class ApplyReport
        {
            public string themeAsset;
            public string inputActionsAsset;
            public List<SceneApplySummary> scenes = new List<SceneApplySummary>();
        }

        [Serializable]
        private sealed class SceneApplySummary
        {
            public string scenePath;
            public int duplicateHoverAnimatorsRemoved;
            public int hoverAnimatorsAdded;
            public int focusRingsAdded;
            public int focusRingsConfigured;
            public int explicitNavTicketButtonsConfigured;
            public int explicitNavSettingsControlsConfigured;
            public int inputModulesUpdated;
            public bool saved;
        }

        [Serializable]
        private sealed class AuditReport
        {
            public List<SceneAudit> scenes = new List<SceneAudit>();
        }

        [Serializable]
        private sealed class SceneAudit
        {
            public string scenePath;
            public ButtonAuditSummary buttons = new ButtonAuditSummary();
            public List<SelectableFocusEntry> sliders = new List<SelectableFocusEntry>();
            public List<SelectableFocusEntry> toggles = new List<SelectableFocusEntry>();
            public List<InputModuleEntry> inputModules = new List<InputModuleEntry>();
            public PauseCardNavigationAudit pauseCardNavigation = new PauseCardNavigationAudit();
        }

        [Serializable]
        private sealed class ButtonAuditSummary
        {
            public int totalCount;
            public int themedOnlyCount;
            public int hoverAnimatorOnlyCount;
            public List<ButtonEntry> both = new List<ButtonEntry>();
            public List<ButtonEntry> none = new List<ButtonEntry>();
        }

        [Serializable]
        private sealed class ButtonEntry
        {
            public string path;
            public bool interactable;
        }

        [Serializable]
        private sealed class SelectableFocusEntry
        {
            public string path;
            public bool interactable;
            public bool hasUiSelectableFocusRing;
        }

        [Serializable]
        private sealed class InputModuleEntry
        {
            public string path;
            public float moveRepeatDelay;
            public float moveRepeatRate;
            public string actionsAsset;
            public string moveActionName;
        }

        [Serializable]
        private sealed class PauseCardNavigationAudit
        {
            public bool foundCardPauseTicket;
            public List<NavigationEntry> pauseTicketButtons = new List<NavigationEntry>();
            public bool foundCardPauseSettings;
            public List<NavigationEntry> pauseSettingsControls = new List<NavigationEntry>();
        }

        [Serializable]
        private sealed class NavigationEntry
        {
            public string path;
            public string controlType;
            public bool interactable;
            public string navigationMode;
        }

        /// <summary>
        /// Aplica feedback de botones (<see cref="UiButtonHoverAnimator"/> sin duplicar con <see cref="ThemedButton"/>),
        /// anillos de foco (<see cref="UiSelectableFocusRing"/>) en sliders/toggles, navegación explícita en pausa
        /// y configuración de <c>InputSystemUIInputModule</c> en las escenas objetivo, guardándolas en disco.
        /// </summary>
        public static string ApplyButtonFeedbackAndGamepadNavigationToScenes(string argsJson = null)
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            if (theme == null)
            {
                theme = CampusUiThemeAsset.Resolve(null);
            }

            UnityEngine.Object inputActionsAsset = AssetDatabase.LoadMainAssetAtPath(InputActionsAssetPath);
            UnityEngine.Object[] allInputAssets = AssetDatabase.LoadAllAssetsAtPath(InputActionsAssetPath);

            ApplyReport report = new ApplyReport
            {
                themeAsset = theme != null ? theme.name : "null",
                inputActionsAsset = inputActionsAsset != null ? inputActionsAsset.name : "null"
            };

            for (int i = 0; i < TargetScenes.Length; i++)
            {
                string scenePath = TargetScenes[i];
                Scene existingScene = SceneManager.GetSceneByPath(scenePath);
                bool wasLoaded = existingScene.IsValid() && existingScene.isLoaded;
                Scene scene = wasLoaded
                    ? existingScene
                    : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

                try
                {
                    SceneApplySummary summary = ApplyToScene(scene, scenePath, theme, inputActionsAsset, allInputAssets);
                    EditorSceneManager.MarkSceneDirty(scene);
                    summary.saved = EditorSceneManager.SaveScene(scene);
                    report.scenes.Add(summary);
                }
                finally
                {
                    if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }

            return JsonUtility.ToJson(report, true);
        }

        /// <summary>
        /// Sincroniza de forma quirúrgica en las escenas objetivo la exclusión de navegación por mando
        /// (<see cref="Navigation.Mode.None"/>) en todos los botones Atrás/Volver y <see cref="Scrollbar"/>,
        /// además de excluir <c>Btn_SettingsBack</c> de la cadena explícita de <c>Card_PauseSettings</c>.
        /// </summary>
        public static void SyncGamepadNavigationAndBackExclusionsInScenes(string argsJson = null)
        {
            for (int i = 0; i < TargetScenes.Length; i++)
            {
                string scenePath = TargetScenes[i];
                Scene existingScene = SceneManager.GetSceneByPath(scenePath);
                bool wasLoaded = existingScene.IsValid() && existingScene.isLoaded;
                Scene scene = wasLoaded
                    ? existingScene
                    : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

                try
                {
                    bool changed = false;
                    GameObject[] roots = scene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        GameObject root = roots[r];

                        Button[] buttons = root.GetComponentsInChildren<Button>(true);
                        for (int b = 0; b < buttons.Length; b++)
                        {
                            Button button = buttons[b];
                            if (button != null && IsBackOrReturnButtonName(button.name))
                            {
                                if (SetNavigationNone(button))
                                {
                                    changed = true;
                                }
                            }
                        }

                        Scrollbar[] scrollbars = root.GetComponentsInChildren<Scrollbar>(true);
                        for (int s = 0; s < scrollbars.Length; s++)
                        {
                            if (SetNavigationNone(scrollbars[s]))
                            {
                                changed = true;
                            }
                        }

                        Transform settingsCard = FindDescendantByName(root.transform, "Card_PauseSettings");
                        if (settingsCard != null)
                        {
                            if (ConfigureExplicitVerticalNavigation(settingsCard, PauseSettingsControlNames) > 0)
                            {
                                changed = true;
                            }
                        }
                    }

                    if (changed)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                    }
                }
                finally
                {
                    if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
        }

        private static bool IsBackOrReturnButtonName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return name.StartsWith("Btn_", StringComparison.OrdinalIgnoreCase) &&
                   name.EndsWith("Back", StringComparison.OrdinalIgnoreCase);
        }

        private static bool SetNavigationNone(Selectable selectable)
        {
            if (selectable == null)
            {
                return false;
            }

            Navigation nav = selectable.navigation;
            if (nav.mode == Navigation.Mode.None)
            {
                return false;
            }

            nav.mode = Navigation.Mode.None;
            selectable.navigation = nav;
            EditorUtility.SetDirty(selectable);
            return true;
        }

        private static SceneApplySummary ApplyToScene(
            Scene scene,
            string scenePath,
            CampusUiThemeAsset theme,
            UnityEngine.Object inputActionsAsset,
            UnityEngine.Object[] allInputAssets)
        {
            SceneApplySummary summary = new SceneApplySummary
            {
                scenePath = scenePath
            };

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject root = roots[r];

                Button[] buttons = root.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button btn = buttons[i];
                    if (!btn.interactable)
                    {
                        continue;
                    }

                    ThemedButton themed = btn.GetComponent<ThemedButton>();
                    UiButtonHoverAnimator hover = btn.GetComponent<UiButtonHoverAnimator>();

                    if (themed != null && hover != null)
                    {
                        UnityEngine.Object.DestroyImmediate(hover);
                        summary.duplicateHoverAnimatorsRemoved++;
                    }
                    else if (themed == null && hover == null)
                    {
                        UiButtonHoverAnimator added = btn.gameObject.AddComponent<UiButtonHoverAnimator>();
                        added.Configure(theme);
                        summary.hoverAnimatorsAdded++;
                    }
                }

                Slider[] sliders = root.GetComponentsInChildren<Slider>(true);
                for (int i = 0; i < sliders.Length; i++)
                {
                    Slider slider = sliders[i];
                    if (!slider.interactable)
                    {
                        continue;
                    }

                    ApplyFocusRing(slider.gameObject, theme, summary);
                }

                Toggle[] toggles = root.GetComponentsInChildren<Toggle>(true);
                for (int i = 0; i < toggles.Length; i++)
                {
                    Toggle toggle = toggles[i];
                    if (!toggle.interactable)
                    {
                        continue;
                    }

                    ApplyFocusRing(toggle.gameObject, theme, summary);
                }

                Transform cardTicket = FindDescendantByName(root.transform, "Card_PauseTicket");
                if (cardTicket != null)
                {
                    summary.explicitNavTicketButtonsConfigured += ConfigureExplicitVerticalNavigation(
                        cardTicket,
                        PauseTicketButtonNames);
                }

                Transform cardSettings = FindDescendantByName(root.transform, "Card_PauseSettings");
                if (cardSettings != null)
                {
                    summary.explicitNavSettingsControlsConfigured += ConfigureExplicitVerticalNavigation(
                        cardSettings,
                        PauseSettingsControlNames);
                }

                BaseInputModule[] modules = root.GetComponentsInChildren<BaseInputModule>(true);
                for (int i = 0; i < modules.Length; i++)
                {
                    BaseInputModule module = modules[i];
                    if (module.GetType().Name != "InputSystemUIInputModule")
                    {
                        continue;
                    }

                    ConfigureInputSystemUiModule(module, inputActionsAsset, allInputAssets);
                    summary.inputModulesUpdated++;
                }
            }

            return summary;
        }

        private static void ApplyFocusRing(GameObject go, CampusUiThemeAsset theme, SceneApplySummary summary)
        {
            UiSelectableFocusRing ring = go.GetComponent<UiSelectableFocusRing>();
            if (ring == null)
            {
                ring = go.AddComponent<UiSelectableFocusRing>();
                summary.focusRingsAdded++;
            }

            ring.Configure(theme);
            summary.focusRingsConfigured++;
        }

        private static int ConfigureExplicitVerticalNavigation(Transform container, string[] orderedNames)
        {
            List<Selectable> selectables = new List<Selectable>(orderedNames.Length);
            for (int i = 0; i < orderedNames.Length; i++)
            {
                Transform target = FindDescendantByName(container, orderedNames[i]);
                if (target == null)
                {
                    continue;
                }

                Selectable sel = target.GetComponent<Selectable>();
                if (sel != null)
                {
                    selectables.Add(sel);
                }
            }

            int count = selectables.Count;
            if (count == 0)
            {
                return 0;
            }

            for (int i = 0; i < count; i++)
            {
                Selectable current = selectables[i];
                Navigation nav = current.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = selectables[(i - 1 + count) % count];
                nav.selectOnDown = selectables[(i + 1) % count];
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
                current.navigation = nav;
                EditorUtility.SetDirty(current);
            }

            return count;
        }

        private static void ConfigureInputSystemUiModule(
            BaseInputModule module,
            UnityEngine.Object inputActionsAsset,
            UnityEngine.Object[] allInputAssets)
        {
            SerializedObject so = new SerializedObject(module);

            SerializedProperty delayProp = so.FindProperty("m_MoveRepeatDelay");
            if (delayProp != null)
            {
                delayProp.floatValue = 0.35f;
            }

            SerializedProperty rateProp = so.FindProperty("m_MoveRepeatRate");
            if (rateProp != null)
            {
                rateProp.floatValue = 0.12f;
            }

            if (inputActionsAsset != null)
            {
                SerializedProperty assetProp = so.FindProperty("m_ActionsAsset");
                if (assetProp != null)
                {
                    assetProp.objectReferenceValue = inputActionsAsset;
                }
            }

            AssignActionReference(so, "m_MoveAction", allInputAssets, "UI/Navigate");
            AssignActionReference(so, "m_SubmitAction", allInputAssets, "UI/Submit");
            AssignActionReference(so, "m_CancelAction", allInputAssets, "UI/Cancel");
            AssignActionReference(so, "m_PointAction", allInputAssets, "UI/Point");
            AssignActionReference(so, "m_LeftClickAction", allInputAssets, "UI/Click");
            AssignActionReference(so, "m_ScrollWheelAction", allInputAssets, "UI/ScrollWheel");

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(module);
        }

        private static void AssignActionReference(
            SerializedObject so,
            string propertyName,
            UnityEngine.Object[] allInputAssets,
            string actionPath)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                return;
            }

            UnityEngine.Object actionRef = FindActionReference(allInputAssets, actionPath);
            if (actionRef != null)
            {
                prop.objectReferenceValue = actionRef;
            }
        }

        private static UnityEngine.Object FindActionReference(UnityEngine.Object[] allInputAssets, string actionPath)
        {
            if (allInputAssets == null)
            {
                return null;
            }

            for (int i = 0; i < allInputAssets.Length; i++)
            {
                UnityEngine.Object obj = allInputAssets[i];
                if (obj == null || obj.GetType().Name != "InputActionReference")
                {
                    continue;
                }

                if (string.Equals(obj.name, actionPath, StringComparison.Ordinal))
                {
                    return obj;
                }

                PropertyInfo actionProp = obj.GetType().GetProperty("action");
                object actionObj = actionProp != null ? actionProp.GetValue(obj) : null;
                if (actionObj == null)
                {
                    continue;
                }

                PropertyInfo mapProp = actionObj.GetType().GetProperty("actionMap");
                object mapObj = mapProp != null ? mapProp.GetValue(actionObj) : null;
                PropertyInfo mapNameProp = mapObj != null ? mapObj.GetType().GetProperty("name") : null;
                PropertyInfo actionNameProp = actionObj.GetType().GetProperty("name");

                string mapName = mapNameProp != null ? mapNameProp.GetValue(mapObj) as string : null;
                string actionName = actionNameProp != null ? actionNameProp.GetValue(actionObj) as string : null;

                if (!string.IsNullOrEmpty(mapName) && !string.IsNullOrEmpty(actionName)
                    && string.Equals(mapName + "/" + actionName, actionPath, StringComparison.Ordinal))
                {
                    return obj;
                }
            }

            return null;
        }

        /// <summary>
        /// Audita <c>MainMenuScene.unity</c> y <c>CaceresCampusIntegrated.unity</c> en modo solo lectura
        /// sin guardar ni modificar ninguna escena.
        /// </summary>
        public static string AuditButtonsInScenes(string argsJson = null)
        {
            AuditReport report = new AuditReport();

            for (int i = 0; i < TargetScenes.Length; i++)
            {
                string scenePath = TargetScenes[i];
                Scene existingScene = SceneManager.GetSceneByPath(scenePath);
                bool wasLoaded = existingScene.IsValid() && existingScene.isLoaded;
                Scene scene = wasLoaded
                    ? existingScene
                    : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

                try
                {
                    report.scenes.Add(AuditScene(scene, scenePath));
                }
                finally
                {
                    if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }

            return JsonUtility.ToJson(report, true);
        }

        private static SceneAudit AuditScene(Scene scene, string scenePath)
        {
            SceneAudit audit = new SceneAudit
            {
                scenePath = scenePath
            };

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject root = roots[r];

                Button[] buttons = root.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button btn = buttons[i];
                    audit.buttons.totalCount++;

                    bool hasThemed = btn.GetComponent<ThemedButton>() != null;
                    bool hasHover = btn.GetComponent<UiButtonHoverAnimator>() != null;

                    if (hasThemed && hasHover)
                    {
                        audit.buttons.both.Add(new ButtonEntry
                        {
                            path = GetHierarchyPath(btn.transform),
                            interactable = btn.interactable
                        });
                    }
                    else if (hasThemed)
                    {
                        audit.buttons.themedOnlyCount++;
                    }
                    else if (hasHover)
                    {
                        audit.buttons.hoverAnimatorOnlyCount++;
                    }
                    else
                    {
                        audit.buttons.none.Add(new ButtonEntry
                        {
                            path = GetHierarchyPath(btn.transform),
                            interactable = btn.interactable
                        });
                    }
                }

                Slider[] sliders = root.GetComponentsInChildren<Slider>(true);
                for (int i = 0; i < sliders.Length; i++)
                {
                    Slider slider = sliders[i];
                    audit.sliders.Add(new SelectableFocusEntry
                    {
                        path = GetHierarchyPath(slider.transform),
                        interactable = slider.interactable,
                        hasUiSelectableFocusRing = slider.GetComponent("UiSelectableFocusRing") != null
                    });
                }

                Toggle[] toggles = root.GetComponentsInChildren<Toggle>(true);
                for (int i = 0; i < toggles.Length; i++)
                {
                    Toggle toggle = toggles[i];
                    audit.toggles.Add(new SelectableFocusEntry
                    {
                        path = GetHierarchyPath(toggle.transform),
                        interactable = toggle.interactable,
                        hasUiSelectableFocusRing = toggle.GetComponent("UiSelectableFocusRing") != null
                    });
                }

                BaseInputModule[] modules = root.GetComponentsInChildren<BaseInputModule>(true);
                for (int i = 0; i < modules.Length; i++)
                {
                    BaseInputModule module = modules[i];
                    if (module.GetType().Name != "InputSystemUIInputModule")
                    {
                        continue;
                    }

                    SerializedObject so = new SerializedObject(module);
                    SerializedProperty delayProp = so.FindProperty("m_MoveRepeatDelay");
                    SerializedProperty rateProp = so.FindProperty("m_MoveRepeatRate");
                    SerializedProperty assetProp = so.FindProperty("m_ActionsAsset");
                    SerializedProperty moveProp = so.FindProperty("m_MoveAction") ?? so.FindProperty("m_Move");

                    string moveActionName = "null";
                    if (moveProp != null && moveProp.objectReferenceValue != null)
                    {
                        UnityEngine.Object moveRef = moveProp.objectReferenceValue;
                        PropertyInfo actionProp = moveRef.GetType().GetProperty("action");
                        object actionObj = actionProp != null ? actionProp.GetValue(moveRef) : null;
                        if (actionObj != null)
                        {
                            PropertyInfo nameProp = actionObj.GetType().GetProperty("name");
                            moveActionName = nameProp != null ? nameProp.GetValue(actionObj) as string : moveRef.name;
                        }
                        else
                        {
                            moveActionName = moveRef.name;
                        }
                    }

                    audit.inputModules.Add(new InputModuleEntry
                    {
                        path = GetHierarchyPath(module.transform),
                        moveRepeatDelay = delayProp != null ? delayProp.floatValue : -1f,
                        moveRepeatRate = rateProp != null ? rateProp.floatValue : -1f,
                        actionsAsset = assetProp != null && assetProp.objectReferenceValue != null
                            ? assetProp.objectReferenceValue.name
                            : "null",
                        moveActionName = moveActionName
                    });
                }

                Transform cardTicket = FindDescendantByName(root.transform, "Card_PauseTicket");
                if (cardTicket != null)
                {
                    audit.pauseCardNavigation.foundCardPauseTicket = true;
                    Button[] ticketButtons = cardTicket.GetComponentsInChildren<Button>(true);
                    for (int i = 0; i < ticketButtons.Length; i++)
                    {
                        Button btn = ticketButtons[i];
                        audit.pauseCardNavigation.pauseTicketButtons.Add(new NavigationEntry
                        {
                            path = GetHierarchyPath(btn.transform),
                            controlType = nameof(Button),
                            interactable = btn.interactable,
                            navigationMode = btn.navigation.mode.ToString()
                        });
                    }
                }

                Transform cardSettings = FindDescendantByName(root.transform, "Card_PauseSettings");
                if (cardSettings != null)
                {
                    audit.pauseCardNavigation.foundCardPauseSettings = true;
                    Selectable[] settingsSelectables = cardSettings.GetComponentsInChildren<Selectable>(true);
                    for (int i = 0; i < settingsSelectables.Length; i++)
                    {
                        Selectable sel = settingsSelectables[i];
                        audit.pauseCardNavigation.pauseSettingsControls.Add(new NavigationEntry
                        {
                            path = GetHierarchyPath(sel.transform),
                            controlType = sel.GetType().Name,
                            interactable = sel.interactable,
                            navigationMode = sel.navigation.mode.ToString()
                        });
                    }
                }
            }

            return audit;
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root.name == targetName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDescendantByName(root.GetChild(i), targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static string GetHierarchyPath(Transform target)
        {
            if (target == null)
            {
                return string.Empty;
            }

            string path = target.name;
            Transform current = target.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }

            return path;
        }
    }
}
