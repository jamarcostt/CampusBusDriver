using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CampusBusDriver.Editor.Tooling
{
    public static class UiFixesSyncTool
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string CaceresScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        public static string ApplyTask045UiFixesToScenes(string argsJson = null)
        {
            string dialResult = CampusUiAssetPipeline.RegenerateSpeedometerDialTextureOnly();

            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            theme = CampusUiThemeAsset.Resolve(theme);

            int mainMenuButtonsUpdated = 0;
            bool mainMenuSaved = false;
            Scene mainMenuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (mainMenuScene.IsValid())
            {
                mainMenuButtonsUpdated += ConfigureHoverOnlyOnSceneObject(mainMenuScene, "Btn_OpenAnnualCalendar", theme) ? 1 : 0;
                mainMenuButtonsUpdated += ConfigureHoverOnlyOnSceneObject(mainMenuScene, "Btn_ExitToProfiles", theme) ? 1 : 0;
                mainMenuSaved = EditorSceneManager.SaveScene(mainMenuScene);
            }

            bool speedLimiterUpdated = false;
            int pauseButtonsUpdated = 0;
            int pauseAudioCopied = 0;
            bool caceresSaved = false;
            Scene caceresScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);
            if (caceresScene.IsValid())
            {
                speedLimiterUpdated = FixSpeedLimiterValueText(caceresScene);

                Transform cardPauseTicket = FindTransformByPathOrName(caceresScene, "Panel_PauseMenu/Card_PauseTicket", "Card_PauseTicket");
                if (cardPauseTicket != null)
                {
                    Transform resumeTf = cardPauseTicket.Find("Btn_Resume");
                    ThemedButton resumeThemedBtn = resumeTf != null ? resumeTf.GetComponent<ThemedButton>() : null;

                    string[] pauseButtonNames = { "Btn_Help", "Btn_Settings", "Btn_Restart" };
                    foreach (string btnName in pauseButtonNames)
                    {
                        Transform btnTf = cardPauseTicket.Find(btnName);
                        if (btnTf == null)
                        {
                            continue;
                        }

                        ThemedButton themedBtn = btnTf.GetComponent<ThemedButton>()
                            ?? btnTf.gameObject.AddComponent<ThemedButton>();
                        themedBtn.ConfigureHoverOnly(theme);

                        if (resumeThemedBtn != null && CopyThemedButtonAudio(resumeThemedBtn, themedBtn))
                        {
                            pauseAudioCopied++;
                        }

                        EditorUtility.SetDirty(themedBtn);
                        EditorUtility.SetDirty(btnTf.gameObject);
                        pauseButtonsUpdated++;
                    }
                }

                caceresSaved = EditorSceneManager.SaveScene(caceresScene);
            }

            AssetDatabase.SaveAssets();

            return $"{{\"ok\":true,\"dial\":{dialResult},\"mainMenuSaved\":{(mainMenuSaved ? "true" : "false")},\"mainMenuButtonsUpdated\":{mainMenuButtonsUpdated},\"caceresSaved\":{(caceresSaved ? "true" : "false")},\"speedLimiterUpdated\":{(speedLimiterUpdated ? "true" : "false")},\"pauseButtonsUpdated\":{pauseButtonsUpdated},\"pauseAudioCopied\":{pauseAudioCopied}}}";
        }

        public static string ApplyTask046CorrectionsToScenes(string argsJson = null)
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            theme = CampusUiThemeAsset.Resolve(theme);

            int mainMenuButtonsUpdated = 0;
            bool mainMenuSaved = false;
            Scene mainMenuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (mainMenuScene.IsValid())
            {
                Transform annualTf = FindTransformByName(mainMenuScene, "Btn_OpenAnnualCalendar");
                if (annualTf != null)
                {
                    DestroyComponentIfExists<ThemedButton>(annualTf.gameObject);
                    UiButtonHoverAnimator hoverAnim = annualTf.GetComponent<UiButtonHoverAnimator>()
                        ?? annualTf.gameObject.AddComponent<UiButtonHoverAnimator>();
                    hoverAnim.Configure(theme);

                    Image img = annualTf.GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = new Color(0.15294118f, 0.14117648f, 0.1254902f, 1f);
                        EditorUtility.SetDirty(img);
                    }

                    Outline outline = annualTf.GetComponent<Outline>();
                    if (outline != null)
                    {
                        outline.enabled = true;
                        outline.effectColor = theme.OffDutyGrey;
                        EditorUtility.SetDirty(outline);
                    }

                    Button btn = annualTf.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.transition = Selectable.Transition.ColorTint;
                        ColorBlock colors = btn.colors;
                        colors.normalColor = new Color(1f, 1f, 1f, 1f);
                        colors.highlightedColor = new Color(0.9937255f, 0.9441569f, 0.86196077f, 1f);
                        colors.pressedColor = new Color(0.8403922f, 0.8352157f, 0.8283137f, 1f);
                        colors.selectedColor = new Color(1f, 1f, 1f, 1f);
                        colors.disabledColor = new Color(0.16470589f, 0.14901961f, 0.13333334f, 0.72156864f);
                        colors.colorMultiplier = 1f;
                        colors.fadeDuration = theme.HoverTransitionSeconds;
                        btn.colors = colors;
                        EditorUtility.SetDirty(btn);
                    }

                    TMP_Text tmp = annualTf.GetComponentInChildren<TMP_Text>(true);
                    if (tmp != null)
                    {
                        tmp.color = new Color(0.9607843f, 0.6509804f, 0.13725491f, 1f);
                        tmp.fontSize = 24f;
                        EditorUtility.SetDirty(tmp);
                    }

                    EditorUtility.SetDirty(hoverAnim);
                    EditorUtility.SetDirty(annualTf.gameObject);
                    mainMenuButtonsUpdated++;
                }

                Transform exitTf = FindTransformByName(mainMenuScene, "Btn_ExitToProfiles");
                if (exitTf != null)
                {
                    DestroyComponentIfExists<ThemedButton>(exitTf.gameObject);
                    UiButtonHoverAnimator hoverAnim = exitTf.GetComponent<UiButtonHoverAnimator>()
                        ?? exitTf.gameObject.AddComponent<UiButtonHoverAnimator>();
                    hoverAnim.Configure(theme);

                    Button btn = exitTf.GetComponent<Button>();
                    if (btn != null)
                    {
                        ColorBlock colors = btn.colors;
                        colors.normalColor = Color.clear;
                        colors.highlightedColor = Color.clear;
                        colors.pressedColor = Color.clear;
                        colors.selectedColor = Color.clear;
                        colors.disabledColor = Color.clear;
                        colors.colorMultiplier = 1f;
                        btn.colors = colors;
                        EditorUtility.SetDirty(btn);
                    }

                    TMP_Text tmp = exitTf.GetComponentInChildren<TMP_Text>(true);
                    if (tmp != null)
                    {
                        tmp.fontSize = 18f;
                        tmp.color = new Color(0.95686275f, 0.9372549f, 0.9019608f, 1f);
                        EditorUtility.SetDirty(tmp);
                    }

                    EditorUtility.SetDirty(hoverAnim);
                    EditorUtility.SetDirty(exitTf.gameObject);
                    mainMenuButtonsUpdated++;
                }

                mainMenuSaved = EditorSceneManager.SaveScene(mainMenuScene);
            }

            int pauseButtonsUpdated = 0;
            bool shiftInfoUpdated = false;
            bool caceresSaved = false;
            Scene caceresScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);
            if (caceresScene.IsValid())
            {
                Transform cardPauseTicket = FindTransformByPathOrName(caceresScene, "Panel_PauseMenu/Card_PauseTicket", "Card_PauseTicket");
                if (cardPauseTicket != null)
                {
                    Transform resumeTf = cardPauseTicket.Find("Btn_Resume");
                    ExtractButtonAudio(resumeTf, out AudioSource audioSource, out AudioClip hoverClip, out AudioClip clickClip);

                    (string name, LabelTone tone)[] pauseButtons =
                    {
                        ("Btn_Help", LabelTone.Amber),
                        ("Btn_Settings", LabelTone.OnPaper),
                        ("Btn_Restart", LabelTone.Alert)
                    };

                    Color disabledColor = new Color(0.43137255f, 0.40392157f, 0.37254903f, 1f);
                    foreach ((string btnName, LabelTone tone) in pauseButtons)
                    {
                        Transform btnTf = cardPauseTicket.Find(btnName);
                        if (btnTf == null)
                        {
                            continue;
                        }

                        DestroyComponentIfExists<ThemedButton>(btnTf.gameObject);
                        UiButtonHoverAnimator hoverAnim = btnTf.GetComponent<UiButtonHoverAnimator>()
                            ?? btnTf.gameObject.AddComponent<UiButtonHoverAnimator>();
                        hoverAnim.Configure(theme, audioSource, hoverClip, clickClip);

                        Color accent = theme.GetLabelColor(tone);

                        Image img = btnTf.GetComponent<Image>();
                        if (img != null)
                        {
                            img.color = Color.white;
                            EditorUtility.SetDirty(img);
                        }

                        Outline outline = btnTf.GetComponent<Outline>();
                        if (outline != null)
                        {
                            outline.enabled = true;
                            outline.effectColor = accent;
                            EditorUtility.SetDirty(outline);
                        }

                        Button btn = btnTf.GetComponent<Button>();
                        if (btn != null)
                        {
                            btn.transition = Selectable.Transition.ColorTint;
                            ColorBlock colors = btn.colors;
                            colors.normalColor = accent;
                            colors.highlightedColor = Color.Lerp(accent, Color.white, 0.22f);
                            colors.pressedColor = Color.Lerp(accent, Color.black, 0.20f);
                            colors.selectedColor = accent;
                            colors.disabledColor = disabledColor;
                            colors.colorMultiplier = 1f;
                            colors.fadeDuration = theme.HoverTransitionSeconds;
                            btn.colors = colors;
                            EditorUtility.SetDirty(btn);
                        }

                        TMP_Text tmp = btnTf.GetComponentInChildren<TMP_Text>(true);
                        if (tmp != null)
                        {
                            tmp.color = accent;
                            EditorUtility.SetDirty(tmp);
                        }

                        EditorUtility.SetDirty(hoverAnim);
                        EditorUtility.SetDirty(btnTf.gameObject);
                        pauseButtonsUpdated++;
                    }
                }

                Transform canvasHud = FindTransformByName(caceresScene, "Canvas_HUD");
                if (canvasHud != null)
                {
                    GameObject shiftInfoGo = DrivingHudScaffoldBuilder.EnsureShiftInfoPanelInHud(canvasHud, theme);
                    shiftInfoUpdated = shiftInfoGo != null;
                    EnsureHudSubCanvases(canvasHud);
                }

                caceresSaved = EditorSceneManager.SaveScene(caceresScene);
            }

            AssetDatabase.SaveAssets();

            return $"{{\"ok\":true,\"mainMenuSaved\":{(mainMenuSaved ? "true" : "false")},\"mainMenuButtonsUpdated\":{mainMenuButtonsUpdated},\"caceresSaved\":{(caceresSaved ? "true" : "false")},\"pauseButtonsUpdated\":{pauseButtonsUpdated},\"shiftInfoUpdated\":{(shiftInfoUpdated ? "true" : "false")}}}";
        }

        private static readonly string[] SubCanvasPanelNames =
        {
            "Panel_Minimap",
            "Panel_ShiftClock",
            "Panel_RepositionNotification",
            "Panel_ShiftInfo"
        };

        /// <summary>
        /// Punto de entrada sin parámetros para Unity batchmode (-executeMethod).
        /// </summary>
        public static void PatchIntegratedHudSubCanvasesBatch()
        {
            string result = PatchIntegratedHudSubCanvases();
            Debug.Log($"[UiFixesSyncTool] PatchIntegratedHudSubCanvasesBatch: {result}");
        }

        /// <summary>
        /// Parchea quirúrgicamente los 4 sub-Canvases del HUD en CaceresCampusIntegrated.unity
        /// sin reconstruir Canvas_HUD completo.
        /// </summary>
        public static string PatchIntegratedHudSubCanvases(string argsJson = null)
        {
            if (!System.IO.File.Exists(CaceresScenePath))
            {
                return "{\"ok\":false,\"error\":\"CaceresCampusIntegrated.unity not found\"}";
            }

            Scene caceresScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);
            if (!caceresScene.IsValid() || !caceresScene.isLoaded)
            {
                return "{\"ok\":false,\"error\":\"CaceresCampusIntegrated.unity not found\"}";
            }

            Transform canvasHud = FindTransformByPathOrName(caceresScene, "Canvas_HUD", "Canvas_HUD");
            if (canvasHud == null)
            {
                return "{\"ok\":false,\"error\":\"Canvas_HUD not found\"}";
            }

            int patchedCount = EnsureHudSubCanvases(canvasHud);
            bool saved = EditorSceneManager.SaveScene(caceresScene);
            return $"{{\"ok\":true,\"patchedCount\":{patchedCount},\"saved\":{(saved ? "true" : "false")}}}";
        }

        private static int EnsureHudSubCanvases(Transform canvasHud)
        {
            if (canvasHud == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < SubCanvasPanelNames.Length; i++)
            {
                Transform panelTf = canvasHud.Find(SubCanvasPanelNames[i]);
                if (panelTf == null)
                {
                    continue;
                }

                GameObject panelGo = panelTf.gameObject;
                Canvas subCanvas = panelGo.GetComponent<Canvas>();
                if (subCanvas == null)
                {
                    subCanvas = panelGo.AddComponent<Canvas>();
                }

                subCanvas.overrideSorting = false;
                DestroyComponentIfExists<GraphicRaycaster>(panelGo);
                EditorUtility.SetDirty(panelGo);
                count++;
            }

            return count;
        }

        private static void DestroyComponentIfExists<T>(GameObject target) where T : Component
        {
            if (target == null)
            {
                return;
            }

            T existing = target.GetComponent<T>();
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }
        }

        private static void ExtractButtonAudio(
            Transform sourceTf,
            out AudioSource audioSource,
            out AudioClip hoverClip,
            out AudioClip clickClip)
        {
            audioSource = null;
            hoverClip = null;
            clickClip = null;
            if (sourceTf == null)
            {
                return;
            }

            Component sourceComp = (Component)sourceTf.GetComponent<UiButtonHoverAnimator>()
                ?? sourceTf.GetComponent<ThemedButton>();
            if (sourceComp == null)
            {
                return;
            }

            var so = new SerializedObject(sourceComp);
            audioSource = so.FindProperty("_audioSource")?.objectReferenceValue as AudioSource;
            hoverClip = so.FindProperty("_hoverClip")?.objectReferenceValue as AudioClip;
            clickClip = so.FindProperty("_clickClip")?.objectReferenceValue as AudioClip;
        }

        private static bool ConfigureHoverOnlyOnSceneObject(Scene scene, string objectName, CampusUiThemeAsset theme)
        {
            Transform target = FindTransformByName(scene, objectName);
            if (target == null)
            {
                return false;
            }

            ThemedButton themedBtn = target.GetComponent<ThemedButton>()
                ?? target.gameObject.AddComponent<ThemedButton>();
            themedBtn.ConfigureHoverOnly(theme);
            EditorUtility.SetDirty(themedBtn);
            EditorUtility.SetDirty(target.gameObject);
            return true;
        }

        private static bool FixSpeedLimiterValueText(Scene scene)
        {
            Transform valueTf = FindTransformByPathOrName(
                scene,
                "Canvas_HUD/Panel_StatusIndicators/Indicator_SpeedLimiter/Text_SpeedLimiterValue",
                null);

            if (valueTf == null)
            {
                Transform indicatorTf = FindTransformByName(scene, "Indicator_SpeedLimiter");
                if (indicatorTf != null)
                {
                    valueTf = indicatorTf.Find("Text_SpeedLimiterValue");
                }
            }

            if (valueTf == null)
            {
                return false;
            }

            RectTransform rt = valueTf.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.sizeDelta = new Vector2(48f, 28f);
                EditorUtility.SetDirty(rt);
            }

            TMP_Text tmpText = valueTf.GetComponent<TMP_Text>();
            if (tmpText != null)
            {
                tmpText.enableAutoSizing = true;
                tmpText.fontSizeMin = 15f;
                tmpText.fontSizeMax = 24f;
                tmpText.textWrappingMode = TextWrappingModes.NoWrap;
                EditorUtility.SetDirty(tmpText);
            }

            EditorUtility.SetDirty(valueTf.gameObject);
            return rt != null && tmpText != null;
        }

        private static bool CopyThemedButtonAudio(ThemedButton source, ThemedButton destination)
        {
            if (source == null || destination == null)
            {
                return false;
            }

            var srcSo = new SerializedObject(source);
            var dstSo = new SerializedObject(destination);

            bool copiedAny = false;
            string[] audioProps = { "_audioSource", "_hoverClip", "_clickClip" };
            foreach (string propName in audioProps)
            {
                SerializedProperty srcProp = srcSo.FindProperty(propName);
                SerializedProperty dstProp = dstSo.FindProperty(propName);
                if (srcProp != null && dstProp != null && srcProp.objectReferenceValue != null)
                {
                    dstProp.objectReferenceValue = srcProp.objectReferenceValue;
                    copiedAny = true;
                }
            }

            if (copiedAny)
            {
                dstSo.ApplyModifiedPropertiesWithoutUndo();
            }

            return copiedAny;
        }

        private static Transform FindTransformByPathOrName(Scene scene, string relativePath, string fallbackName)
        {
            if (!string.IsNullOrEmpty(relativePath))
            {
                string[] segments = relativePath.Split('/');
                if (segments.Length > 0)
                {
                    Transform current = FindTransformByName(scene, segments[0]);
                    for (int i = 1; i < segments.Length && current != null; i++)
                    {
                        current = current.Find(segments[i]);
                    }

                    if (current != null)
                    {
                        return current;
                    }
                }
            }

            return string.IsNullOrEmpty(fallbackName) ? null : FindTransformByName(scene, fallbackName);
        }

        private static Transform FindTransformByName(Scene scene, string targetName)
        {
            var queue = new Queue<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                queue.Enqueue(root.transform);
            }

            while (queue.Count > 0)
            {
                Transform current = queue.Dequeue();
                if (string.Equals(current.name, targetName, StringComparison.Ordinal))
                {
                    return current;
                }

                for (int i = 0; i < current.childCount; i++)
                {
                    queue.Enqueue(current.GetChild(i));
                }
            }

            return null;
        }

        public static string EnsureAbandonButtonHoverInIntegratedScene(string argsJson = null)
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(
                AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath));
            Scene caceresScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);

            Transform resumeTf = FindTransformByPathOrName(
                caceresScene,
                "Canvas_HUD/Panel_PauseMenu/Card_PauseTicket/Btn_Resume",
                "Btn_Resume");
            ExtractButtonAudio(resumeTf, out AudioSource resumeAudio, out AudioClip resumeHover, out AudioClip resumeClick);

            Transform abandonTf = FindTransformByPathOrName(
                caceresScene,
                "Canvas_HUD/Panel_PauseMenu/Card_PauseTicket/Btn_Abandon",
                "Btn_Abandon");
            if (abandonTf == null)
            {
                return "{\"ok\":false,\"error\":\"Btn_Abandon not found\"}";
            }

            ThemedButton existingThemed = abandonTf.GetComponent<ThemedButton>();
            if (existingThemed != null)
            {
                UnityEngine.Object.DestroyImmediate(existingThemed);
            }

            UiButtonHoverAnimator hoverAnimator = abandonTf.GetComponent<UiButtonHoverAnimator>()
                ?? abandonTf.gameObject.AddComponent<UiButtonHoverAnimator>();
            hoverAnimator.Configure(theme, resumeAudio, resumeHover, resumeClick);
            EditorUtility.SetDirty(hoverAnimator);
            EditorUtility.SetDirty(abandonTf.gameObject);

            bool saved = EditorSceneManager.SaveScene(caceresScene);
            return $"{{\"ok\":true,\"saved\":{(saved ? "true" : "false")}}}";
        }

        public static string SyncGamepadHudPromptsInIntegratedScene(string argsJson = null)
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(
                AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath));

            Scene activeScene = SceneManager.GetActiveScene();
            Scene caceresScene = activeScene.IsValid() && string.Equals(activeScene.path, CaceresScenePath, StringComparison.Ordinal)
                ? activeScene
                : EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);

            if (!caceresScene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open CaceresCampusIntegrated.unity\"}";
            }

            Transform hudRoot = FindTransformByPathOrName(caceresScene, "Canvas_HUD", "Canvas_HUD");
            if (hudRoot == null)
            {
                return "{\"ok\":false,\"error\":\"Canvas_HUD not found\"}";
            }

            DrivingHudScaffoldBuilder.EnsureGamepadHudPromptsInHud(hudRoot, theme);
            EditorSceneManager.MarkSceneDirty(caceresScene);
            bool saved = EditorSceneManager.SaveScene(caceresScene);

            return $"{{\"ok\":true,\"saved\":{(saved ? "true" : "false")},\"hud\":\"{EscapeJson(GetHierarchyPath(hudRoot))}\"}}";
        }

        public static string ApplyTask047StartScreenFixesToScene(string argsJson = null)
        {
            Scene mainMenuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (!mainMenuScene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open MainMenuScene.unity\"}";
            }

            Transform startPanel = FindTransformByName(mainMenuScene, "Panel_StartScreen");
            if (startPanel == null)
            {
                return "{\"ok\":false,\"error\":\"Panel_StartScreen not found\"}";
            }

            bool subtitleDestroyed = false;
            Transform subtitleTf = startPanel.Find("Text_StartSubtitle");
            if (subtitleTf != null)
            {
                UnityEngine.Object.DestroyImmediate(subtitleTf.gameObject);
                subtitleDestroyed = true;
            }

            bool controllerCleared = false;
            foreach (GameObject root in mainMenuScene.GetRootGameObjects())
            {
                MainMenuUIController controller = root.GetComponentInChildren<MainMenuUIController>(true);
                if (controller != null)
                {
                    SerializedObject controllerSo = new SerializedObject(controller);
                    SerializedProperty subtitleProp = controllerSo.FindProperty("_startSubtitleText");
                    if (subtitleProp != null && subtitleProp.objectReferenceValue != null)
                    {
                        subtitleProp.objectReferenceValue = null;
                        controllerSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(controller);
                        controllerCleared = true;
                    }
                    break;
                }
            }

            bool ledMoved = false;
            Transform ledTf = startPanel.Find("Panel_StartLed");
            if (ledTf != null && ledTf.TryGetComponent<RectTransform>(out RectTransform ledRt))
            {
                ledRt.anchoredPosition = new Vector2(120f, -525f);
                EditorUtility.SetDirty(ledRt);
                EditorUtility.SetDirty(ledTf.gameObject);
                ledMoved = true;
            }

            bool ctaMoved = false;
            Transform ctaTf = startPanel.Find("Card_StartCta");
            if (ctaTf != null && ctaTf.TryGetComponent<RectTransform>(out RectTransform ctaRt))
            {
                ctaRt.anchoredPosition = new Vector2(120f, -705f);
                EditorUtility.SetDirty(ctaRt);
                EditorUtility.SetDirty(ctaTf.gameObject);
                ctaMoved = true;
            }

            bool saved = EditorSceneManager.SaveScene(mainMenuScene);
            AssetDatabase.SaveAssets();

            return $"{{\"ok\":true,\"saved\":{(saved ? "true" : "false")},\"subtitleDestroyed\":{(subtitleDestroyed ? "true" : "false")},\"controllerCleared\":{(controllerCleared ? "true" : "false")},\"ledMoved\":{(ledMoved ? "true" : "false")},\"ctaMoved\":{(ctaMoved ? "true" : "false")}}}";
        }

        [Serializable]
        private sealed class SpeedLimiterAuditArgs
        {
            public bool dryRun = true;
        }

        public static string AuditAndFixSpeedLimiterInIntegratedScene(string argsJson = null)
        {
            const string trafficAssetPath = "Assets/Data/Traffic/CaceresTrafficNetwork.asset";

            bool dryRun = true;
            if (!string.IsNullOrWhiteSpace(argsJson))
            {
                try
                {
                    SpeedLimiterAuditArgs parsed = JsonUtility.FromJson<SpeedLimiterAuditArgs>(argsJson);
                    if (parsed != null)
                    {
                        dryRun = parsed.dryRun;
                    }
                }
                catch
                {
                    dryRun = true;
                }
            }

            Scene caceresScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);
            if (!caceresScene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open CaceresCampusIntegrated.unity\"}";
            }

            DrivingHUDController hudController = FindComponentInScene<DrivingHUDController>(caceresScene);
            ShiftSessionController sessionController = FindComponentInScene<ShiftSessionController>(caceresScene);
            BusController sceneBusController = FindComponentInScene<BusController>(caceresScene);
            TrafficNetworkSceneAnchor networkAnchor = FindComponentInScene<TrafficNetworkSceneAnchor>(caceresScene);
            TrafficNetworkAsset defaultTrafficAsset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(trafficAssetPath);

            Transform indicatorTf = FindTransformByPathOrName(
                caceresScene,
                "Canvas_HUD/Panel_StatusIndicators/Indicator_SpeedLimiter",
                "Indicator_SpeedLimiter");

            var indicatorTmpTexts = new List<string>();
            if (indicatorTf != null)
            {
                TMP_Text[] tmps = indicatorTf.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    indicatorTmpTexts.Add(GetHierarchyPath(tmps[i].transform));
                }
            }

            bool hudFound = hudController != null;
            bool valueTextBound = false;
            string valueTextPath = "";
            bool bgImageBound = false;
            string bgImagePath = "";
            bool alertRingBound = false;
            string alertRingPath = "";
            bool hudSessionBound = false;

            var fixedFields = new List<string>();

            if (hudController != null)
            {
                var hudSo = new SerializedObject(hudController);
                SerializedProperty valueTextProp = hudSo.FindProperty("_speedLimiterValueText");
                SerializedProperty bgImageProp = hudSo.FindProperty("_speedLimiterBgImage");
                SerializedProperty alertRingProp = hudSo.FindProperty("_speedLimiterAlertRingImage");
                SerializedProperty hudSessionProp = hudSo.FindProperty("_sessionController");

                if (!dryRun)
                {
                    bool hudModified = false;

                    Transform expectedValueTf = indicatorTf != null ? indicatorTf.Find("Text_SpeedLimiterValue") : null;
                    TMP_Text expectedValueTmp = expectedValueTf != null ? expectedValueTf.GetComponent<TMP_Text>() : null;
                    if (expectedValueTmp != null && valueTextProp != null && valueTextProp.objectReferenceValue != expectedValueTmp)
                    {
                        valueTextProp.objectReferenceValue = expectedValueTmp;
                        fixedFields.Add("DrivingHUDController._speedLimiterValueText");
                        hudModified = true;
                    }

                    Transform expectedBgTf = indicatorTf != null ? indicatorTf.Find("Img_SpeedLimiterBg") : null;
                    Image expectedBgImg = expectedBgTf != null ? expectedBgTf.GetComponent<Image>() : null;
                    if (expectedBgImg != null && bgImageProp != null && bgImageProp.objectReferenceValue == null)
                    {
                        bgImageProp.objectReferenceValue = expectedBgImg;
                        fixedFields.Add("DrivingHUDController._speedLimiterBgImage");
                        hudModified = true;
                    }

                    Transform expectedRingTf = indicatorTf != null ? indicatorTf.Find("Img_SpeedLimiterAlertRing") : null;
                    Image expectedRingImg = expectedRingTf != null ? expectedRingTf.GetComponent<Image>() : null;
                    if (expectedRingImg != null && alertRingProp != null && alertRingProp.objectReferenceValue == null)
                    {
                        alertRingProp.objectReferenceValue = expectedRingImg;
                        fixedFields.Add("DrivingHUDController._speedLimiterAlertRingImage");
                        hudModified = true;
                    }

                    if (sessionController != null && hudSessionProp != null && hudSessionProp.objectReferenceValue == null)
                    {
                        hudSessionProp.objectReferenceValue = sessionController;
                        fixedFields.Add("DrivingHUDController._sessionController");
                        hudModified = true;
                    }

                    if (hudModified)
                    {
                        hudSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(hudController);
                    }
                }

                TMP_Text boundValueText = valueTextProp != null ? valueTextProp.objectReferenceValue as TMP_Text : null;
                Image boundBgImage = bgImageProp != null ? bgImageProp.objectReferenceValue as Image : null;
                Image boundAlertRing = alertRingProp != null ? alertRingProp.objectReferenceValue as Image : null;
                ShiftSessionController boundHudSession = hudSessionProp != null ? hudSessionProp.objectReferenceValue as ShiftSessionController : null;

                valueTextBound = boundValueText != null;
                valueTextPath = boundValueText != null ? GetHierarchyPath(boundValueText.transform) : "";
                bgImageBound = boundBgImage != null;
                bgImagePath = boundBgImage != null ? GetHierarchyPath(boundBgImage.transform) : "";
                alertRingBound = boundAlertRing != null;
                alertRingPath = boundAlertRing != null ? GetHierarchyPath(boundAlertRing.transform) : "";
                hudSessionBound = boundHudSession != null;
            }

            bool sessionFound = sessionController != null;
            bool trafficAssetAssigned = false;
            string trafficAssetPathInSession = "";
            bool anchorFound = networkAnchor != null;
            bool anchorHasAsset = networkAnchor != null && networkAnchor.NetworkAsset != null;
            string anchorAssetPath = anchorHasAsset ? AssetDatabase.GetAssetPath(networkAnchor.NetworkAsset) : "";
            string overrideDailyEventId = "";
            int daySeed = 0;
            bool sessionBusBound = false;
            string sessionBusPath = "";
            TrafficNetworkAsset effectiveTrafficAsset = null;

            if (sessionController != null)
            {
                var sessionSo = new SerializedObject(sessionController);
                SerializedProperty trafficProp = sessionSo.FindProperty("_trafficNetworkAsset");
                SerializedProperty overrideEventProp = sessionSo.FindProperty("_overrideDailyEventId");
                SerializedProperty daySeedProp = sessionSo.FindProperty("_daySeed");
                SerializedProperty busProp = sessionSo.FindProperty("_busController");

                if (!dryRun)
                {
                    bool sessionModified = false;
                    TrafficNetworkAsset fallbackAsset = networkAnchor != null && networkAnchor.NetworkAsset != null
                        ? networkAnchor.NetworkAsset
                        : defaultTrafficAsset;

                    if (fallbackAsset != null && trafficProp != null && trafficProp.objectReferenceValue == null)
                    {
                        trafficProp.objectReferenceValue = fallbackAsset;
                        fixedFields.Add("ShiftSessionController._trafficNetworkAsset");
                        sessionModified = true;
                    }

                    if (sceneBusController != null && busProp != null && busProp.objectReferenceValue == null)
                    {
                        busProp.objectReferenceValue = sceneBusController;
                        fixedFields.Add("ShiftSessionController._busController");
                        sessionModified = true;
                    }

                    if (sessionModified)
                    {
                        sessionSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(sessionController);
                    }
                }

                TrafficNetworkAsset boundTraffic = trafficProp != null ? trafficProp.objectReferenceValue as TrafficNetworkAsset : null;
                BusController boundBus = busProp != null ? busProp.objectReferenceValue as BusController : null;

                trafficAssetAssigned = boundTraffic != null;
                trafficAssetPathInSession = boundTraffic != null ? AssetDatabase.GetAssetPath(boundTraffic) : "";
                overrideDailyEventId = overrideEventProp != null ? (overrideEventProp.stringValue ?? "") : "";
                daySeed = daySeedProp != null ? daySeedProp.intValue : 0;
                sessionBusBound = boundBus != null;
                sessionBusPath = boundBus != null ? GetHierarchyPath(boundBus.transform) : "";
                effectiveTrafficAsset = boundTraffic != null
                    ? boundTraffic
                    : (networkAnchor != null && networkAnchor.NetworkAsset != null ? networkAnchor.NetworkAsset : defaultTrafficAsset);
            }

            BusController busForSpawn = sceneBusController;
            if (sessionController != null)
            {
                var sessionSoRead = new SerializedObject(sessionController);
                BusController boundBus = sessionSoRead.FindProperty("_busController")?.objectReferenceValue as BusController;
                if (boundBus != null)
                {
                    busForSpawn = boundBus;
                }
            }

            float dailyEventSpeedOffsetKmh = 0f;
            string resolvedDailyEventId = "";
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();
            if (!string.IsNullOrWhiteSpace(overrideDailyEventId) &&
                catalog.TryGetById(overrideDailyEventId, out DailyEventDefinition overriddenEvent))
            {
                dailyEventSpeedOffsetKmh = (float)overriddenEvent.SpeedLimitOffsetKmh;
                resolvedDailyEventId = overriddenEvent.Id;
            }
            else
            {
                DailyEventDefinition selectedEvent = catalog.SelectForDay(daySeed);
                dailyEventSpeedOffsetKmh = (float)selectedEvent.SpeedLimitOffsetKmh;
                resolvedDailyEventId = selectedEvent.Id;
            }

            bool hasBusSpawn = busForSpawn != null;
            Vector3 spawnPos = hasBusSpawn ? busForSpawn.transform.position : Vector3.zero;
            Vector3 spawnFwd = hasBusSpawn ? busForSpawn.transform.forward : Vector3.forward;
            RoadSpeedLimitSample spawnSample = new RoadSpeedLimitSample(50f, 55f, false);

            if (effectiveTrafficAsset != null && hasBusSpawn)
            {
                IReadOnlyList<TrafficLaneDefinition> lanes = effectiveTrafficAsset.ToCoreGraph().Lanes;
                var resolver = new BusRoadSpeedLimitResolver(lanes, 50f);
                spawnSample = resolver.Resolve(
                    spawnPos.x,
                    spawnPos.z,
                    spawnFwd.x,
                    spawnFwd.z,
                    dailyEventSpeedOffsetKmh,
                    50f);
            }

            TrafficNetworkAsset assetToInspect = defaultTrafficAsset != null ? defaultTrafficAsset : effectiveTrafficAsset;
            var speedCounts = new SortedDictionary<int, int>();
            int totalLanes = 0;
            if (assetToInspect != null)
            {
                IReadOnlyList<TrafficLaneDefinition> lanes = assetToInspect.ToCoreGraph().Lanes;
                totalLanes = lanes.Count;
                for (int i = 0; i < lanes.Count; i++)
                {
                    int roundedSpeed = Mathf.RoundToInt(lanes[i].Spec.SpeedLimitKmh);
                    if (speedCounts.TryGetValue(roundedSpeed, out int count))
                    {
                        speedCounts[roundedSpeed] = count + 1;
                    }
                    else
                    {
                        speedCounts[roundedSpeed] = 1;
                    }
                }
            }

            bool sceneSaved = false;
            if (!dryRun && fixedFields.Count > 0)
            {
                sceneSaved = EditorSceneManager.SaveScene(caceresScene);
                AssetDatabase.SaveAssets();
            }

            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"ok\":true");
            sb.Append(",\"dryRun\":").Append(dryRun ? "true" : "false");
            sb.Append(",\"sceneSaved\":").Append(sceneSaved ? "true" : "false");
            sb.Append(",\"fixedFields\":").Append(ToJsonStringArray(fixedFields));

            sb.Append(",\"drivingHud\":{");
            sb.Append("\"found\":").Append(hudFound ? "true" : "false");
            sb.Append(",\"speedLimiterValueTextBound\":").Append(valueTextBound ? "true" : "false");
            sb.Append(",\"speedLimiterValueTextPath\":\"").Append(EscapeJson(valueTextPath)).Append('"');
            sb.Append(",\"speedLimiterBgImageBound\":").Append(bgImageBound ? "true" : "false");
            sb.Append(",\"speedLimiterBgImagePath\":\"").Append(EscapeJson(bgImagePath)).Append('"');
            sb.Append(",\"speedLimiterAlertRingImageBound\":").Append(alertRingBound ? "true" : "false");
            sb.Append(",\"speedLimiterAlertRingImagePath\":\"").Append(EscapeJson(alertRingPath)).Append('"');
            sb.Append(",\"sessionControllerBound\":").Append(hudSessionBound ? "true" : "false");
            sb.Append(",\"indicatorSpeedLimiterFound\":").Append(indicatorTf != null ? "true" : "false");
            sb.Append(",\"indicatorTmpTextCount\":").Append(indicatorTmpTexts.Count);
            sb.Append(",\"indicatorTmpTextPaths\":").Append(ToJsonStringArray(indicatorTmpTexts));
            sb.Append('}');

            sb.Append(",\"shiftSession\":{");
            sb.Append("\"found\":").Append(sessionFound ? "true" : "false");
            sb.Append(",\"trafficNetworkAssetAssigned\":").Append(trafficAssetAssigned ? "true" : "false");
            sb.Append(",\"trafficNetworkAssetPath\":\"").Append(EscapeJson(trafficAssetPathInSession)).Append('"');
            sb.Append(",\"trafficNetworkSceneAnchorFound\":").Append(anchorFound ? "true" : "false");
            sb.Append(",\"anchorHasNetworkAsset\":").Append(anchorHasAsset ? "true" : "false");
            sb.Append(",\"anchorNetworkAssetPath\":\"").Append(EscapeJson(anchorAssetPath)).Append('"');
            sb.Append(",\"overrideDailyEventId\":\"").Append(EscapeJson(overrideDailyEventId)).Append('"');
            sb.Append(",\"daySeed\":").Append(daySeed);
            sb.Append(",\"resolvedDailyEventId\":\"").Append(EscapeJson(resolvedDailyEventId)).Append('"');
            sb.Append(",\"dailyEventSpeedOffsetKmh\":").Append(dailyEventSpeedOffsetKmh.ToString("0.##", CultureInfo.InvariantCulture));
            sb.Append(",\"busControllerBound\":").Append(sessionBusBound ? "true" : "false");
            sb.Append(",\"busControllerPath\":\"").Append(EscapeJson(sessionBusPath)).Append('"');
            sb.Append('}');

            sb.Append(",\"spawnSpeedResolution\":{");
            sb.Append("\"hasBusSpawn\":").Append(hasBusSpawn ? "true" : "false");
            sb.Append(",\"busObjectPath\":\"").Append(EscapeJson(busForSpawn != null ? GetHierarchyPath(busForSpawn.transform) : "")).Append('"');
            sb.Append(",\"spawnPosition\":{\"x\":").Append(spawnPos.x.ToString("0.###", CultureInfo.InvariantCulture))
              .Append(",\"y\":").Append(spawnPos.y.ToString("0.###", CultureInfo.InvariantCulture))
              .Append(",\"z\":").Append(spawnPos.z.ToString("0.###", CultureInfo.InvariantCulture)).Append('}');
            sb.Append(",\"spawnForward\":{\"x\":").Append(spawnFwd.x.ToString("0.###", CultureInfo.InvariantCulture))
              .Append(",\"y\":").Append(spawnFwd.y.ToString("0.###", CultureInfo.InvariantCulture))
              .Append(",\"z\":").Append(spawnFwd.z.ToString("0.###", CultureInfo.InvariantCulture)).Append('}');
            sb.Append(",\"matchedRoadLane\":").Append(spawnSample.MatchedRoadLane ? "true" : "false");
            sb.Append(",\"baseLimitKmh\":").Append(spawnSample.BaseLimitKmh.ToString("0.##", CultureInfo.InvariantCulture));
            sb.Append(",\"effectiveLimitKmh\":").Append(spawnSample.EffectiveLimitKmh.ToString("0.##", CultureInfo.InvariantCulture));
            sb.Append('}');

            sb.Append(",\"trafficNetworkDistribution\":{");
            sb.Append("\"assetPath\":\"").Append(EscapeJson(assetToInspect != null ? AssetDatabase.GetAssetPath(assetToInspect) : "")).Append('"');
            sb.Append(",\"totalLanes\":").Append(totalLanes);
            sb.Append(",\"speedLimitCounts\":{");
            bool firstSpeed = true;
            foreach (KeyValuePair<int, int> kv in speedCounts)
            {
                if (!firstSpeed)
                {
                    sb.Append(',');
                }
                firstSpeed = false;
                sb.Append('"').Append(kv.Key).Append("\":").Append(kv.Value);
            }
            sb.Append('}');
            sb.Append('}');

            sb.Append('}');
            return sb.ToString();
        }

        public static string ApplyTask065FixesToScenes(string argsJson = null)
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            theme = CampusUiThemeAsset.Resolve(theme);

            bool mainMenuSaved = false;
            int kpiUpdated = 0;
            bool nextShiftCardUpdated = false;
            bool profileInputUpdated = false;
            bool annualBorderUpdated = false;

            Scene mainMenuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (mainMenuScene.IsValid())
            {
                MainMenuUIController menuController = FindComponentInScene<MainMenuUIController>(mainMenuScene);
                SerializedObject menuSo = menuController != null ? new SerializedObject(menuController) : null;

                Transform annualTf = FindTransformByName(mainMenuScene, "Btn_OpenAnnualCalendar");
                if (annualTf != null)
                {
                    Outline outline = annualTf.GetComponent<Outline>();
                    if (outline != null)
                    {
                        outline.enabled = true;
                        outline.effectColor = theme.OffDutyGrey;
                        EditorUtility.SetDirty(outline);
                        annualBorderUpdated = true;
                    }
                }

                Transform nextShiftTf = FindTransformByName(mainMenuScene, "Card_NextShiftBrief");
                if (nextShiftTf != null)
                {
                    GameObject nextShiftGo = nextShiftTf.gameObject;
                    Image cardBg = nextShiftGo.GetComponent<Image>();
                    if (cardBg != null)
                    {
                        cardBg.raycastTarget = true;
                        EditorUtility.SetDirty(cardBg);
                    }

                    Button nextShiftBtn = nextShiftGo.GetComponent<Button>() ?? nextShiftGo.AddComponent<Button>();
                    nextShiftBtn.targetGraphic = cardBg;
                    nextShiftBtn.transition = Selectable.Transition.ColorTint;
                    ColorBlock colors = nextShiftBtn.colors;
                    colors.normalColor = Color.white;
                    colors.highlightedColor = Color.Lerp(Color.white, theme.BusGreenSoft, 0.14f);
                    colors.pressedColor = Color.Lerp(Color.white, theme.PaperBorder, 0.22f);
                    colors.selectedColor = Color.white;
                    colors.disabledColor = theme.ButtonDisabledBackground;
                    colors.colorMultiplier = 1f;
                    colors.fadeDuration = theme.HoverTransitionSeconds;
                    nextShiftBtn.colors = colors;
                    EditorUtility.SetDirty(nextShiftBtn);

                    UiButtonHoverAnimator hoverAnim = nextShiftGo.GetComponent<UiButtonHoverAnimator>()
                        ?? nextShiftGo.AddComponent<UiButtonHoverAnimator>();
                    hoverAnim.Configure(theme);
                    EditorUtility.SetDirty(hoverAnim);

                    Graphic[] graphics = nextShiftGo.GetComponentsInChildren<Graphic>(true);
                    for (int g = 0; g < graphics.Length; g++)
                    {
                        if (graphics[g] != null && graphics[g].gameObject != nextShiftGo)
                        {
                            graphics[g].raycastTarget = false;
                            EditorUtility.SetDirty(graphics[g]);
                        }
                    }

                    if (menuSo != null)
                    {
                        SerializedProperty prop = menuSo.FindProperty("_nextShiftCardButton");
                        if (prop != null)
                        {
                            prop.objectReferenceValue = nextShiftBtn;
                        }
                    }

                    EditorUtility.SetDirty(nextShiftGo);
                    nextShiftCardUpdated = true;
                }

                string[] kpiNames =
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

                var kpiSelectables = new Selectable[kpiNames.Length];
                for (int i = 0; i < kpiNames.Length; i++)
                {
                    Transform kpiTf = FindTransformByName(mainMenuScene, kpiNames[i]);
                    if (kpiTf == null)
                    {
                        continue;
                    }

                    Selectable selectable = kpiTf.GetComponent<Selectable>() ?? kpiTf.gameObject.AddComponent<Selectable>();
                    selectable.transition = Selectable.Transition.None;
                    selectable.interactable = true;
                    Navigation nav = selectable.navigation;
                    nav.mode = Navigation.Mode.Automatic;
                    selectable.navigation = nav;
                    EditorUtility.SetDirty(selectable);

                    UiSelectableFocusRing focusRing = kpiTf.GetComponent<UiSelectableFocusRing>()
                        ?? kpiTf.gameObject.AddComponent<UiSelectableFocusRing>();
                    focusRing.Configure(theme);
                    EditorUtility.SetDirty(focusRing);
                    EditorUtility.SetDirty(kpiTf.gameObject);

                    kpiSelectables[i] = selectable;
                    kpiUpdated++;
                }

                if (menuSo != null)
                {
                    SerializedProperty kpiArrayProp = menuSo.FindProperty("_statsKpiSelectables");
                    if (kpiArrayProp != null)
                    {
                        kpiArrayProp.arraySize = kpiSelectables.Length;
                        for (int i = 0; i < kpiSelectables.Length; i++)
                        {
                            kpiArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = kpiSelectables[i];
                        }
                    }
                }

                Transform profileInputTf = FindTransformByName(mainMenuScene, "Input_ProfileName");
                if (profileInputTf != null)
                {
                    if (profileInputTf.GetComponent<GamepadFriendlyInputField>() == null)
                    {
                        profileInputTf.gameObject.AddComponent<GamepadFriendlyInputField>();
                    }

                    UiSelectableFocusRing focusRing = profileInputTf.GetComponent<UiSelectableFocusRing>()
                        ?? profileInputTf.gameObject.AddComponent<UiSelectableFocusRing>();
                    focusRing.Configure(theme);
                    EditorUtility.SetDirty(focusRing);
                    EditorUtility.SetDirty(profileInputTf.gameObject);
                    profileInputUpdated = true;
                }

                if (menuSo != null)
                {
                    menuSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(menuController);
                }

                mainMenuSaved = EditorSceneManager.SaveScene(mainMenuScene);
            }

            bool caceresSaved = false;
            bool shiftInfoUpdated = false;
            Scene caceresScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Single);
            if (caceresScene.IsValid())
            {
                Transform shiftInfoTf = FindTransformByName(caceresScene, "Panel_ShiftInfo");
                if (shiftInfoTf != null)
                {
                    RectTransform panelRt = shiftInfoTf.GetComponent<RectTransform>();
                    if (panelRt != null)
                    {
                        panelRt.sizeDelta = new Vector2(320f, 104f);
                        EditorUtility.SetDirty(panelRt);
                    }

                    Transform repRowTf = shiftInfoTf.Find("Row_InfoReputation");
                    if (repRowTf != null)
                    {
                        RectTransform repRowRt = repRowTf.GetComponent<RectTransform>();
                        if (repRowRt != null)
                        {
                            repRowRt.anchoredPosition = new Vector2(0f, -64f);
                            repRowRt.sizeDelta = new Vector2(320f, 34f);
                            EditorUtility.SetDirty(repRowRt);
                        }

                        Transform repIndexTf = repRowTf.Find("Text_InfoReputationIndex");
                        if (repIndexTf != null)
                        {
                            RectTransform repIndexRt = repIndexTf.GetComponent<RectTransform>();
                            if (repIndexRt != null)
                            {
                                repIndexRt.anchoredPosition = new Vector2(22f, 0f);
                                repIndexRt.sizeDelta = new Vector2(298f, 34f);
                                EditorUtility.SetDirty(repIndexRt);
                            }
                        }
                    }

                    TextMeshProUGUI[] labels = shiftInfoTf.GetComponentsInChildren<TextMeshProUGUI>(true);
                    for (int i = 0; i < labels.Length; i++)
                    {
                        if (labels[i] != null)
                        {
                            labels[i].overflowMode = TextOverflowModes.Overflow;
                            labels[i].extraPadding = true;
                            labels[i].margin = new Vector4(2f, 2f, 0f, 2f);
                            EditorUtility.SetDirty(labels[i]);
                        }
                    }

                    EditorUtility.SetDirty(shiftInfoTf.gameObject);
                    shiftInfoUpdated = true;
                }

                caceresSaved = EditorSceneManager.SaveScene(caceresScene);
            }

            AssetDatabase.SaveAssets();

            return $"{{\"ok\":true,\"mainMenuSaved\":{(mainMenuSaved ? "true" : "false")},\"annualBorderUpdated\":{(annualBorderUpdated ? "true" : "false")},\"nextShiftCardUpdated\":{(nextShiftCardUpdated ? "true" : "false")},\"kpiUpdated\":{kpiUpdated},\"profileInputUpdated\":{(profileInputUpdated ? "true" : "false")},\"caceresSaved\":{(caceresSaved ? "true" : "false")},\"shiftInfoUpdated\":{(shiftInfoUpdated ? "true" : "false")}}}";
        }

        /// <summary>
        /// Parche quirúrgico de MainMenuScene: elimina Btn_HeaderBack, reajusta el bloque
        /// izquierdo de Panel_Header a x=28 y normaliza el ScrollRect de Logros.
        /// No reconstruye la escena ni toca música, trofeos o briefings.
        /// </summary>
        public static string ApplyTask068MainMenuFixes(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open MainMenuScene.unity\"}";
            }

            int removedBack = 0;
            bool controllerCleared = false;
            int repositioned = 0;

            Transform header = FindTransformByName(scene, "Panel_Header");
            if (header != null)
            {
                Transform back = header.Find("Btn_HeaderBack");
                if (back != null)
                {
                    UnityEngine.Object.DestroyImmediate(back.gameObject);
                    removedBack++;
                }

                repositioned += SetHeaderChildLayout(header, "Icon_HeaderUser", new Vector2(28f, 0f), new Vector2(36f, 36f));
                repositioned += SetHeaderChildLayout(header, "Text_HeaderDriverName", new Vector2(74f, 12f), new Vector2(260f, 30f));
                repositioned += SetHeaderChildLayout(header, "Text_HeaderSchedule", new Vector2(74f, -13f), new Vector2(260f, 24f));
                repositioned += SetHeaderChildLayout(header, "Badge_HeaderReputation", new Vector2(352f, 0f), new Vector2(190f, 44f));
                repositioned += SetHeaderChildLayout(header, "Badge_HeaderBalance", new Vector2(556f, 0f), new Vector2(270f, 44f));

                // Cualquier badge adicional de la mitad izquierda (p. ej. estrellas totales)
                // se reubica tras el saldo con 14 px de margen, sin invadir la zona derecha.
                float extraX = 556f + 270f + 14f;
                for (int i = 0; i < header.childCount; i++)
                {
                    Transform child = header.GetChild(i);
                    RectTransform rt = child as RectTransform;
                    if (rt == null) continue;
                    if (IsKnownHeaderLeftChild(child.name)) continue;
                    if (!child.name.StartsWith("Badge_", StringComparison.Ordinal)) continue;
                    if (rt.anchorMin.x > 0.4f || rt.anchoredPosition.x > 940f) continue;

                    Vector2 size = rt.sizeDelta;
                    if (size.x <= 1f || size.y <= 1f) size = new Vector2(190f, 44f);
                    rt.anchoredPosition = new Vector2(extraX, 0f);
                    rt.sizeDelta = size;
                    EditorUtility.SetDirty(rt);
                    extraX += size.x + 14f;
                    repositioned++;
                }

                EditorUtility.SetDirty(header.gameObject);
            }

            MainMenuUIController controller = FindComponentInScene<MainMenuUIController>(scene);
            if (controller != null)
            {
                var so = new SerializedObject(controller);
                SerializedProperty hubBackProp = so.FindProperty("_hubBackButton");
                if (hubBackProp != null)
                {
                    hubBackProp.objectReferenceValue = null;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    controllerCleared = true;
                }
                EditorUtility.SetDirty(controller);
            }

            bool scrollConfigured = false;
            int scrollbarsFixed = 0;
            Transform achievements = FindTransformByName(scene, "Panel_AchievementsModal");
            if (achievements != null)
            {
                ScrollRect scroll = achievements.GetComponentInChildren<ScrollRect>(true);
                if (scroll != null)
                {
                    scroll.vertical = true;
                    scroll.horizontal = false;
                    scroll.movementType = ScrollRect.MovementType.Clamped;
                    scroll.enabled = true;

                    if (scroll.content != null)
                    {
                        VerticalLayoutGroup layout = scroll.content.GetComponent<VerticalLayoutGroup>();
                        ContentSizeFitter fitter = scroll.content.GetComponent<ContentSizeFitter>();
                        if (fitter == null && layout != null)
                        {
                            fitter = scroll.content.gameObject.AddComponent<ContentSizeFitter>();
                        }

                        if (fitter != null)
                        {
                            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                            EditorUtility.SetDirty(fitter);
                        }
                    }

                    Scrollbar[] scrollbars = achievements.GetComponentsInChildren<Scrollbar>(true);
                    for (int i = 0; i < scrollbars.Length; i++)
                    {
                        Scrollbar bar = scrollbars[i];
                        Navigation nav = bar.navigation;
                        nav.mode = Navigation.Mode.None;
                        bar.navigation = nav;
                        EditorUtility.SetDirty(bar);
                        scrollbarsFixed++;
                    }

                    EditorUtility.SetDirty(scroll);
                    scrollConfigured = true;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);

            return $"{{\"ok\":true,\"saved\":{(saved ? "true" : "false")},\"removedBack\":{removedBack},\"controllerCleared\":{(controllerCleared ? "true" : "false")},\"repositioned\":{repositioned},\"scrollConfigured\":{(scrollConfigured ? "true" : "false")},\"scrollbarsFixed\":{scrollbarsFixed}}}";
        }

        private static int SetHeaderChildLayout(Transform header, string name, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            Transform child = header.Find(name);
            if (child == null) return 0;

            RectTransform rt = child as RectTransform;
            if (rt == null) return 0;

            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;
            EditorUtility.SetDirty(rt);
            return 1;
        }

        private static bool IsKnownHeaderLeftChild(string name)
        {
            return string.Equals(name, "Btn_HeaderBack", StringComparison.Ordinal) ||
                   string.Equals(name, "Icon_HeaderUser", StringComparison.Ordinal) ||
                   string.Equals(name, "Text_HeaderDriverName", StringComparison.Ordinal) ||
                   string.Equals(name, "Text_HeaderSchedule", StringComparison.Ordinal) ||
                   string.Equals(name, "Badge_HeaderReputation", StringComparison.Ordinal) ||
                   string.Equals(name, "Badge_HeaderBalance", StringComparison.Ordinal);
        }

        /// <summary>
        /// Auditoría de solo lectura de la barra superior del garaje y del ScrollRect de Logros.
        /// </summary>
        public static string AuditTask068MainMenu(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open MainMenuScene.unity\"}";
            }

            var sb = new StringBuilder(2048);
            sb.Append("{");
            sb.Append($"\"ok\":true,\"scenePath\":\"{EscapeJson(MainMenuScenePath)}\",");

            Transform header = FindTransformByName(scene, "Panel_Header");
            sb.Append("\"panelHeader\":");
            if (header == null)
            {
                sb.Append("{\"exists\":false},");
            }
            else
            {
                sb.Append("{\"exists\":true,");
                sb.Append($"\"activeSelf\":{(header.gameObject.activeSelf ? "true" : "false")},");
                sb.Append($"\"childCount\":{header.childCount},");
                sb.Append("\"children\":[");
                for (int i = 0; i < header.childCount; i++)
                {
                    Transform child = header.GetChild(i);
                    RectTransform rt = child as RectTransform;
                    if (i > 0) sb.Append(",");
                    sb.Append("{");
                    sb.Append($"\"name\":\"{EscapeJson(child.name)}\",");
                    sb.Append($"\"activeSelf\":{(child.gameObject.activeSelf ? "true" : "false")},");
                    if (rt != null)
                    {
                        sb.Append($"\"anchoredPosition\":[{rt.anchoredPosition.x.ToString("R", CultureInfo.InvariantCulture)},{rt.anchoredPosition.y.ToString("R", CultureInfo.InvariantCulture)}],");
                        sb.Append($"\"sizeDelta\":[{rt.sizeDelta.x.ToString("R", CultureInfo.InvariantCulture)},{rt.sizeDelta.y.ToString("R", CultureInfo.InvariantCulture)}],");
                        sb.Append($"\"anchorMin\":[{rt.anchorMin.x.ToString("R", CultureInfo.InvariantCulture)},{rt.anchorMin.y.ToString("R", CultureInfo.InvariantCulture)}],");
                        sb.Append($"\"anchorMax\":[{rt.anchorMax.x.ToString("R", CultureInfo.InvariantCulture)},{rt.anchorMax.y.ToString("R", CultureInfo.InvariantCulture)}],");
                        sb.Append($"\"pivot\":[{rt.pivot.x.ToString("R", CultureInfo.InvariantCulture)},{rt.pivot.y.ToString("R", CultureInfo.InvariantCulture)}]");
                    }
                    else
                    {
                        sb.Append("\"hasRectTransform\":false");
                    }
                    sb.Append("}");
                }
                sb.Append("]},");
            }

            MainMenuUIController controller = FindComponentInScene<MainMenuUIController>(scene);
            sb.Append($"\"mainMenuControllerFound\":{(controller != null ? "true" : "false")},");

            Transform achievements = FindTransformByName(scene, "Panel_AchievementsModal");
            sb.Append("\"panelAchievementsModal\":");
            if (achievements == null)
            {
                sb.Append("{\"exists\":false}");
            }
            else
            {
                ScrollRect scroll = achievements.GetComponentInChildren<ScrollRect>(true);
                sb.Append("{\"exists\":true,");
                if (scroll != null)
                {
                    RectTransform viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
                    RectTransform content = scroll.content;
                    float viewportH = viewport != null ? viewport.rect.height : -1f;
                    float contentH = content != null ? content.rect.height : -1f;
                    ContentSizeFitter fitter = content != null ? content.GetComponent<ContentSizeFitter>() : null;
                    sb.Append($"\"scrollRect\":\"{EscapeJson(GetHierarchyPath(scroll.transform))}\",");
                    sb.Append($"\"vertical\":{(scroll.vertical ? "true" : "false")},");
                    sb.Append($"\"horizontal\":{(scroll.horizontal ? "true" : "false")},");
                    sb.Append($"\"movementType\":\"{EscapeJson(scroll.movementType.ToString())}\",");
                    sb.Append($"\"viewportHeight\":{viewportH.ToString("R", CultureInfo.InvariantCulture)},");
                    sb.Append($"\"contentHeight\":{contentH.ToString("R", CultureInfo.InvariantCulture)},");
                    sb.Append($"\"contentFitter\":\"{(fitter != null ? EscapeJson(fitter.verticalFit.ToString()) : "none")}\",");

                    Scrollbar[] scrollbars = achievements.GetComponentsInChildren<Scrollbar>(true);
                    sb.Append($"\"scrollbarCount\":{scrollbars.Length},");
                    sb.Append("\"scrollbars\":[");
                    for (int i = 0; i < scrollbars.Length; i++)
                    {
                        if (i > 0) sb.Append(",");
                        Scrollbar bar = scrollbars[i];
                        sb.Append("{");
                        sb.Append($"\"name\":\"{EscapeJson(bar.gameObject.name)}\",");
                        sb.Append($"\"navigationMode\":\"{EscapeJson(bar.navigation.mode.ToString())}\",");
                        sb.Append($"\"activeSelf\":{(bar.gameObject.activeSelf ? "true" : "false")}");
                        sb.Append("}");
                    }
                    sb.Append("]");
                }
                else
                {
                    sb.Append("\"scrollRect\":null");
                }
                sb.Append("}");
            }
            sb.Append("}");
            return sb.ToString();
        }

        /// <summary>
        /// Parche quirúrgico de MainMenuScene: rediseña Btn_PlayShift, elimina su subtítulo
        /// y crea/actualiza Btn_ToggleCoopMode como selector de jornada individual/cooperativa.
        /// No reconstruye la escena ni toca otros paneles.
        /// </summary>
        public static string ApplyTask070CoopButtonToMainMenu(string argsJson = null)
        {
            string iconResult = HudIconGenerator.EnsureCoopSwitchIconGenerated();
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(
                AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath));

            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open MainMenuScene.unity\"}";
            }

            Transform playShift = FindTransformByName(scene, "Btn_PlayShift");
            if (playShift == null)
            {
                return "{\"ok\":false,\"error\":\"Btn_PlayShift not found\"}";
            }

            if (playShift is RectTransform playShiftRt)
            {
                playShiftRt.anchoredPosition = new Vector2(1400f, -500f);
                playShiftRt.sizeDelta = new Vector2(460f, 162f);
                EditorUtility.SetDirty(playShiftRt);
            }

            bool subtitleDestroyed = false;
            Transform subtitle = playShift.Find("Text_PlayShiftSubtitle");
            if (subtitle != null)
            {
                UnityEngine.Object.DestroyImmediate(subtitle.gameObject);
                subtitleDestroyed = true;
            }

            bool iconUpdated = false;
            Transform playIconTf = playShift.Find("Icon_PlayShift");
            if (playIconTf is RectTransform playIconRt)
            {
                playIconRt.anchorMin = new Vector2(1f, 0.5f);
                playIconRt.anchorMax = new Vector2(1f, 0.5f);
                playIconRt.pivot = new Vector2(1f, 0.5f);
                playIconRt.anchoredPosition = new Vector2(-38f, 0f);
                playIconRt.sizeDelta = new Vector2(48f, 48f);
                EditorUtility.SetDirty(playIconRt);
                iconUpdated = true;
            }

            bool titleUpdated = false;
            Transform titleTf = playShift.Find("Text_PlayShiftTitle");
            TextMeshProUGUI titleTmp = titleTf != null ? titleTf.GetComponent<TextMeshProUGUI>() : null;
            if (titleTf is RectTransform titleRt && titleTmp != null)
            {
                titleRt.anchorMin = new Vector2(0f, 0.5f);
                titleRt.anchorMax = new Vector2(0f, 0.5f);
                titleRt.pivot = new Vector2(0f, 0.5f);
                titleRt.anchoredPosition = new Vector2(34f, 0f);
                titleRt.sizeDelta = new Vector2(310f, 110f);
                titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
                titleTmp.fontSize = 36f;
                titleTmp.text = "COMENZAR\nJORNADA";
                EditorUtility.SetDirty(titleRt);
                EditorUtility.SetDirty(titleTmp);
                titleUpdated = true;
            }

            Sprite coopSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                HudIconGenerator.GetAssetPath(HudIconGenerator.CoopSwitchFile));

            Transform parent = playShift.parent;
            Transform existingToggle = parent != null ? parent.Find("Btn_ToggleCoopMode") : null;
            bool created = existingToggle == null;
            GameObject toggleGo;
            if (created)
            {
                toggleGo = new GameObject(
                    "Btn_ToggleCoopMode",
                    typeof(RectTransform),
                    typeof(Image),
                    typeof(Button));
                if (parent != null)
                {
                    toggleGo.transform.SetParent(parent, false);
                }
            }
            else
            {
                toggleGo = existingToggle.gameObject;
            }

            RectTransform toggleRt = toggleGo.GetComponent<RectTransform>();
            if (toggleRt == null)
            {
                toggleRt = toggleGo.AddComponent<RectTransform>();
            }

            toggleRt.anchorMin = new Vector2(0f, 1f);
            toggleRt.anchorMax = new Vector2(0f, 1f);
            toggleRt.pivot = new Vector2(0f, 1f);
            toggleRt.anchoredPosition = new Vector2(1400f, -674f);
            toggleRt.sizeDelta = new Vector2(460f, 56f);
            toggleRt.localScale = Vector3.one;

            Image toggleBg = toggleGo.GetComponent<Image>();
            if (toggleBg == null)
            {
                toggleBg = toggleGo.AddComponent<Image>();
            }

            toggleBg.raycastTarget = true;

            Button toggleBtn = toggleGo.GetComponent<Button>();
            if (toggleBtn == null)
            {
                toggleBtn = toggleGo.AddComponent<Button>();
            }

            toggleBtn.targetGraphic = toggleBg;
            CampusUiTheme.ApplyButtonRole(toggleBtn, ButtonRole.Primary, theme);
            ApplyCoopButtonNeutralTint(toggleBtn);
            toggleBg.color = theme.BusGreen;

            Outline toggleOutline = toggleGo.GetComponent<Outline>();
            if (toggleOutline == null)
            {
                toggleOutline = toggleGo.AddComponent<Outline>();
            }

            toggleOutline.enabled = false;
            toggleOutline.effectColor = Color.white;
            toggleOutline.effectDistance = new Vector2(2.5f, -2.5f);

            Transform iconTf = toggleGo.transform.Find("Icon_ToggleCoopMode");
            GameObject toggleIconGo;
            if (iconTf == null)
            {
                toggleIconGo = new GameObject(
                    "Icon_ToggleCoopMode",
                    typeof(RectTransform),
                    typeof(Image));
                toggleIconGo.transform.SetParent(toggleGo.transform, false);
            }
            else
            {
                toggleIconGo = iconTf.gameObject;
            }

            RectTransform toggleIconRt = toggleIconGo.GetComponent<RectTransform>();
            if (toggleIconRt == null)
            {
                toggleIconRt = toggleIconGo.AddComponent<RectTransform>();
            }

            toggleIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            toggleIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            toggleIconRt.pivot = new Vector2(0.5f, 0.5f);
            toggleIconRt.anchoredPosition = Vector2.zero;
            toggleIconRt.sizeDelta = new Vector2(34f, 34f);

            Image toggleIcon = toggleIconGo.GetComponent<Image>();
            if (toggleIcon == null)
            {
                toggleIcon = toggleIconGo.AddComponent<Image>();
            }

            if (coopSprite != null)
            {
                toggleIcon.sprite = coopSprite;
            }

            toggleIcon.color = theme.TextOnDark;
            toggleIcon.preserveAspect = true;
            toggleIcon.raycastTarget = false;

            toggleGo.transform.SetSiblingIndex(playShift.GetSiblingIndex() + 1);

            UiButtonHoverAnimator playHoverAnim = playShift.GetComponent<UiButtonHoverAnimator>()
                ?? playShift.gameObject.AddComponent<UiButtonHoverAnimator>();
            playHoverAnim.Configure(theme);

            UiButtonHoverAnimator toggleHoverAnim = toggleGo.GetComponent<UiButtonHoverAnimator>()
                ?? toggleGo.AddComponent<UiButtonHoverAnimator>();
            toggleHoverAnim.Configure(theme);

            LinkHoverPartnersSerialized(playHoverAnim, toggleHoverAnim);
            LinkHoverPartnersSerialized(toggleHoverAnim, playHoverAnim);

            EditorUtility.SetDirty(toggleRt);
            EditorUtility.SetDirty(toggleBg);
            EditorUtility.SetDirty(toggleBtn);
            EditorUtility.SetDirty(toggleOutline);
            EditorUtility.SetDirty(toggleIconRt);
            EditorUtility.SetDirty(toggleIcon);
            EditorUtility.SetDirty(toggleGo);

            bool controllerUpdated = false;
            MainMenuUIController controller = FindComponentInScene<MainMenuUIController>(scene);
            if (controller != null)
            {
                var menuSo = new SerializedObject(controller);
                AssignSceneObjectProperty(menuSo, "_playShiftTitleText", titleTmp);
                AssignSceneObjectProperty(menuSo, "_toggleCoopModeButton", toggleBtn);
                AssignSceneObjectProperty(menuSo, "_toggleCoopModeBackground", toggleBg);
                AssignSceneObjectProperty(menuSo, "_toggleCoopModeOutline", toggleOutline);
                AssignSceneObjectProperty(menuSo, "_toggleCoopModeIcon", toggleIcon);
                menuSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);
                controllerUpdated = true;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            return $"{{\"ok\":true,\"saved\":{(saved ? "true" : "false")},\"created\":{(created ? "true" : "false")},\"subtitleDestroyed\":{(subtitleDestroyed ? "true" : "false")},\"iconUpdated\":{(iconUpdated ? "true" : "false")},\"titleUpdated\":{(titleUpdated ? "true" : "false")},\"controllerUpdated\":{(controllerUpdated ? "true" : "false")},\"icon\":{iconResult}}}";
        }

        public static string ApplyTask078LanMenuToMainMenu(string argsJson = null)
        {
            string iconResult = HudIconGenerator.EnsureCoopLanIconsGenerated();

            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                return "{\"ok\":false,\"error\":\"Failed to open MainMenuScene.unity\"}";
            }

            string sceneResult = MainMenuSceneBuilder.ApplyTask078LanMenuUi(scene);
            if (sceneResult.IndexOf("\"ok\":false", StringComparison.Ordinal) >= 0)
            {
                return $"{{\"ok\":false,\"icons\":{iconResult},\"scene\":{sceneResult}}}";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            return $"{{\"ok\":true,\"saved\":{(saved ? "true" : "false")},\"icons\":{iconResult},\"scene\":{sceneResult}}}";
        }

        private static void ApplyCoopButtonNeutralTint(Button button)
        {
            if (button == null)
            {
                return;
            }

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            button.colors = colors;
        }

        private static void LinkHoverPartnersSerialized(UiButtonHoverAnimator source, UiButtonHoverAnimator partner)
        {
            if (source == null || partner == null)
            {
                return;
            }

            source.SetLinkedHoverPartner(partner);

            var so = new SerializedObject(source);
            SerializedProperty prop = so.FindProperty("_linkedHoverPartner");
            if (prop != null)
            {
                prop.objectReferenceValue = partner;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AssignSceneObjectProperty(SerializedObject so, string propertyName, UnityEngine.Object value)
        {
            if (so == null)
            {
                return;
            }

            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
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
                return "";
            }

            var parts = new Stack<string>();
            Transform current = target;
            while (current != null)
            {
                parts.Push(current.name);
                current = current.parent;
            }

            return string.Join("/", parts);
        }

        private static string ToJsonStringArray(IReadOnlyList<string> items)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }
                sb.Append('"').Append(EscapeJson(items[i])).Append('"');
            }
            sb.Append(']');
            return sb.ToString();
        }

        private static string EscapeJson(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }

            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
