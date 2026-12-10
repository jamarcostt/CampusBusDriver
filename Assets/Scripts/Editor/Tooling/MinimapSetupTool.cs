using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Configura el minimapa (cámara cenital + RenderTexture + panel UI en el HUD) en la escena activa.
    /// </summary>
    public static class MinimapSetupTool
    {
        private const string RenderTexturePath = "Assets/Settings/MinimapRT.renderTexture";

        public static string SetupMinimapInActiveScene(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Canvas en la escena.\"}";
            }

            BusController bus = Object.FindFirstObjectByType<BusController>();

            // 1. RenderTexture persistente en Assets/Settings
            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RenderTexturePath);
            if (rt == null)
            {
                rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
                {
                    name = "MinimapRT",
                    filterMode = FilterMode.Bilinear,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                AssetDatabase.CreateAsset(rt, RenderTexturePath);
                AssetDatabase.SaveAssets();
            }
            else if (rt.width != 256 || rt.height != 256 || rt.useMipMap || rt.autoGenerateMips)
            {
                rt.Release();
                rt.width = 256;
                rt.height = 256;
                rt.useMipMap = false;
                rt.autoGenerateMips = false;
                rt.Create();
                EditorUtility.SetDirty(rt);
                AssetDatabase.SaveAssets();
            }

            // 2. Cámara cenital ortográfica
            GameObject existingCam = GameObject.Find("MinimapCamera");
            if (existingCam != null)
            {
                Object.DestroyImmediate(existingCam);
            }

            GameObject camGo = new GameObject("MinimapCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 95f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.17f, 0.21f, 1f);
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.useOcclusionCulling = false;
            cam.depth = -10f;
            cam.targetTexture = rt;
            cam.enabled = false;

            int cullingMask = cam.cullingMask;
            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.DecorSmall, out int decorSmallLayer))
            {
                cullingMask &= ~(1 << decorSmallLayer);
            }
            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.Pedestrian, out int pedestrianLayer))
            {
                cullingMask &= ~(1 << pedestrianLayer);
            }
            cam.cullingMask = cullingMask;

            UniversalAdditionalCameraData uacd = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (uacd == null)
            {
                uacd = camGo.AddComponent<UniversalAdditionalCameraData>();
            }
            uacd.renderShadows = false;
            uacd.renderPostProcessing = false;
            uacd.requiresDepthOption = CameraOverrideOption.Off;
            uacd.requiresColorOption = CameraOverrideOption.Off;

            if (bus != null)
            {
                Vector3 bp = bus.transform.position;
                camGo.transform.position = new Vector3(bp.x, bp.y + 160f, bp.z);
                camGo.transform.rotation = Quaternion.Euler(90f, bus.transform.eulerAngles.y, 0f);
            }
            else
            {
                camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // 3. Panel UI en esquina inferior izquierda del Canvas
            Transform oldPanel = canvas.transform.Find("Panel_Minimap");
            if (oldPanel != null)
            {
                Object.DestroyImmediate(oldPanel.gameObject);
            }

            GameObject panelGo = new GameObject("Panel_Minimap");
            panelGo.transform.SetParent(canvas.transform, false);

            RectTransform panelRt = panelGo.AddComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0f, 0f);
            panelRt.pivot = new Vector2(0f, 0f);
            panelRt.anchoredPosition = new Vector2(24f, 24f);
            panelRt.sizeDelta = new Vector2(260f, 260f);

            Canvas panelCanvas = panelGo.AddComponent<Canvas>();
            panelCanvas.overrideSorting = false;

            Image frameImg = panelGo.AddComponent<Image>();
            frameImg.color = new Color(0.08f, 0.10f, 0.14f, 0.92f);
            frameImg.raycastTarget = false;

            // RawImage interior con la RenderTexture
            GameObject mapGo = new GameObject("MinimapImage");
            mapGo.transform.SetParent(panelGo.transform, false);

            RectTransform mapRt = mapGo.AddComponent<RectTransform>();
            mapRt.anchorMin = Vector2.zero;
            mapRt.anchorMax = Vector2.one;
            mapRt.offsetMin = new Vector2(6f, 6f);
            mapRt.offsetMax = new Vector2(-6f, -6f);

            RawImage rawImage = mapGo.AddComponent<RawImage>();
            rawImage.texture = rt;
            rawImage.raycastTarget = false;
            mapGo.AddComponent<RectMask2D>();

            // Contenedor de marcadores de paradas
            GameObject markersGo = new GameObject("StopMarkers");
            markersGo.transform.SetParent(mapGo.transform, false);

            RectTransform markersRt = markersGo.AddComponent<RectTransform>();
            markersRt.anchorMin = Vector2.zero;
            markersRt.anchorMax = Vector2.one;
            markersRt.offsetMin = Vector2.zero;
            markersRt.offsetMax = Vector2.zero;

            // Icono central del autobús
            GameObject playerGo = new GameObject("PlayerIcon");
            playerGo.transform.SetParent(mapGo.transform, false);

            RectTransform playerRt = playerGo.AddComponent<RectTransform>();
            playerRt.anchorMin = new Vector2(0.5f, 0.5f);
            playerRt.anchorMax = new Vector2(0.5f, 0.5f);
            playerRt.pivot = new Vector2(0.5f, 0.5f);
            playerRt.anchoredPosition = Vector2.zero;
            playerRt.sizeDelta = new Vector2(18f, 18f);

            Image playerImg = playerGo.AddComponent<Image>();
            playerImg.color = Color.white;
            playerImg.raycastTarget = false;

            // 4. Vincular MinimapController
            MinimapController controller = panelGo.AddComponent<MinimapController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("_target").objectReferenceValue = bus != null ? bus.transform : null;
            so.FindProperty("_minimapCamera").objectReferenceValue = cam;
            so.FindProperty("_cameraHeight").floatValue = 160f;
            so.FindProperty("_orthographicSize").floatValue = 95f;
            so.FindProperty("_rotateWithTarget").boolValue = true;
            so.FindProperty("_mapImage").objectReferenceValue = rawImage;
            so.FindProperty("_playerIcon").objectReferenceValue = playerRt;
            so.FindProperty("_markersContainer").objectReferenceValue = markersRt;
            so.FindProperty("_renderTexture").objectReferenceValue = rt;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return $"{{\"status\":\"success\",\"scene\":\"{scene.path}\",\"renderTexture\":\"{RenderTexturePath}\"}}";
        }
    }
}
