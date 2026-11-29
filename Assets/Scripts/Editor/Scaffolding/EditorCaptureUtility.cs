using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Utilidad de captura determinista en EditMode (1920x1080) compatible con Canvas ScreenSpaceOverlay.
    /// </summary>
    public static class EditorCaptureUtility
    {
        private const int DefaultWidth = 1920;
        private const int DefaultHeight = 1080;

        private readonly struct CanvasSnapshot
        {
            public readonly Canvas Canvas;
            public readonly RenderMode RenderMode;
            public readonly Camera WorldCamera;
            public readonly float PlaneDistance;

            public CanvasSnapshot(Canvas canvas)
            {
                Canvas = canvas;
                RenderMode = canvas.renderMode;
                WorldCamera = canvas.worldCamera;
                PlaneDistance = canvas.planeDistance;
            }

            public void Restore()
            {
                if (Canvas == null)
                {
                    return;
                }

                Canvas.renderMode = RenderMode;
                Canvas.worldCamera = WorldCamera;
                Canvas.planeDistance = PlaneDistance;
            }
        }

        public static string CaptureGameView(string outputRelativePath)
        {
            return CaptureGameViewInternal(outputRelativePath, DefaultWidth, DefaultHeight);
        }

        public static void CaptureGameView(string outputRelativePath, int width, int height)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "El ancho de captura debe ser mayor que cero.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "El alto de captura debe ser mayor que cero.");
            }

            CaptureGameViewInternal(outputRelativePath, width, height);
        }

        private static string CaptureGameViewInternal(string outputRelativePath, int width, int height)
        {
            if (string.IsNullOrWhiteSpace(outputRelativePath))
            {
                throw new ArgumentException("La ruta de salida no puede estar vacia.", nameof(outputRelativePath));
            }

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? Directory.GetCurrentDirectory();
            string resolvedPath = Path.IsPathRooted(outputRelativePath)
                ? outputRelativePath
                : Path.Combine(projectRoot, outputRelativePath);

            string outputDirectory = Path.GetDirectoryName(resolvedPath);
            if (!string.IsNullOrEmpty(outputDirectory) && !Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            Camera targetCamera = Camera.main;
            if (targetCamera == null)
            {
                targetCamera = UnityEngine.Object.FindAnyObjectByType<Camera>();
            }

            GameObject tempCamGo = null;
            if (targetCamera == null)
            {
                tempCamGo = new GameObject("TempCaptureCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                targetCamera = tempCamGo.AddComponent<Camera>();
                targetCamera.orthographic = true;
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = Color.black;
            }

            RenderTexture previousTargetTexture = targetCamera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            bool hadCustomAspect = false;

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>();
            var snapshots = new List<CanvasSnapshot>(canvases.Length);

            RenderTexture rt = null;
            RenderTexture ldrRt = null;
            Texture2D captureTex = null;

            try
            {
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas canvas = canvases[i];
                    if (canvas == null || !canvas.isActiveAndEnabled)
                    {
                        continue;
                    }

                    snapshots.Add(new CanvasSnapshot(canvas));
                    if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = targetCamera;
                        canvas.planeDistance = 1f;
                    }
                }

                bool supportsHdr = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR);
                rt = supportsHdr
                    ? new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
                    : new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.antiAliasing = 1;
                rt.Create();

                targetCamera.targetTexture = rt;
                targetCamera.aspect = width / (float)height;
                hadCustomAspect = true;

                Canvas.ForceUpdateCanvases();
                targetCamera.Render();

                RenderTexture readSource = rt;
                if (supportsHdr)
                {
                    ldrRt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    ldrRt.Create();
                    Graphics.Blit(rt, ldrRt);
                    readSource = ldrRt;
                }

                RenderTexture.active = readSource;
                captureTex = new Texture2D(width, height, TextureFormat.RGB24, false);
                captureTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                captureTex.Apply(false, false);

                byte[] pngData = captureTex.EncodeToPNG();
                File.WriteAllBytes(resolvedPath, pngData);
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (targetCamera != null)
                {
                    targetCamera.targetTexture = previousTargetTexture;
                    if (hadCustomAspect)
                    {
                        targetCamera.ResetAspect();
                    }
                }

                for (int i = 0; i < snapshots.Count; i++)
                {
                    snapshots[i].Restore();
                }

                Canvas.ForceUpdateCanvases();

                if (captureTex != null)
                {
                    UnityEngine.Object.DestroyImmediate(captureTex);
                }

                if (ldrRt != null)
                {
                    ldrRt.Release();
                    UnityEngine.Object.DestroyImmediate(ldrRt);
                }

                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                if (tempCamGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(tempCamGo);
                }
            }

            return resolvedPath.Replace('\\', '/');
        }
    }
}
