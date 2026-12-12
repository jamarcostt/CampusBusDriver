using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Genera sprites vectoriales anti-aliased (128x128) en Assets/UI/Icons/ para los indicadores
    /// circulares del HUD (INT-10, INT-11, JUG-27) y configura su TextureImporter como Sprite (2D and UI).
    /// </summary>
    public static class HudIconGenerator
    {
        public const string IconsFolder = "Assets/UI/Icons";
        private const int Size = 128;
        private const int ClockSpriteSize = 256;
        private const int ClockTicksSpriteSize = 512;
        private const int TrendTriangleSpriteSize = 32;

        public const string CircleFile = "hud-circle.png";
        public const string CircleRingFile = "hud-circle-ring.png";
        public const string DoorsClosedFile = "bus-doors-closed.png";
        public const string DoorsOpenFile = "bus-doors-open.png";
        public const string FaceHappyFile = "stress-face-happy.png";
        public const string FaceNeutralFile = "stress-face-neutral.png";
        public const string FaceStressedFile = "stress-face-stressed.png";
        public const string PassengerFile = "hud-passenger.png";
        public const string HornFile = "hud-horn.png";
        public const string SpeedLimiterFile = "hud-speed-limiter.png";
        public const string CoopSwitchFile = "hud-coop-switch.png";
        public const string CoopSplitScreenFile = "hud-coop-splitscreen.png";
        public const string CoopLanFile = "hud-coop-lan.png";

        public const string ClockDialFile = "hud-clock-dial.png";
        public const string ClockTicksFile = "hud-clock-ticks.png";
        public const string ClockBezelFile = "hud-clock-bezel.png";
        public const string ClockSectorFile = "hud-clock-sector.png";
        public const string ClockMarkerLineFile = "hud-clock-marker-line.png";
        public const string ClockHandFile = "hud-clock-hand.png";
        public const string ClockHourHandFile = "hud-clock-hour-hand.png";
        public const string ClockMinuteHandFile = "hud-clock-minute-hand.png";
        public const string ClockPivotFile = "hud-clock-pivot.png";
        public const string TrendTriangleFile = "hud-trend-triangle.png";
        public const string GamepadSquareFile = "hud-gamepad-square.png";
        public const string GamepadTriangleFile = "hud-gamepad-triangle.png";
        public const string GamepadCrossFile = "hud-gamepad-cross.png";
        public const string GamepadDpadUpFile = "hud-gamepad-dpad-up.png";

        private static readonly string[] RequiredIcons =
        {
            CircleFile,
            CircleRingFile,
            DoorsClosedFile,
            DoorsOpenFile,
            FaceHappyFile,
            FaceNeutralFile,
            FaceStressedFile,
            PassengerFile,
            HornFile,
            SpeedLimiterFile,
            CoopSwitchFile,
            CoopSplitScreenFile,
            CoopLanFile,
            ClockDialFile,
            ClockTicksFile,
            ClockBezelFile,
            ClockSectorFile,
            ClockMarkerLineFile,
            ClockHandFile,
            ClockHourHandFile,
            ClockMinuteHandFile,
            ClockPivotFile,
            TrendTriangleFile,
            GamepadSquareFile,
            GamepadTriangleFile,
            GamepadCrossFile,
            GamepadDpadUpFile
        };

        [MenuItem("CampusBusDriver/UI/Generate Circular HUD Icons")]
        public static void GenerateAllIconsMenu()
        {
            GenerateAllIcons();
        }

        public static void GenerateAllIcons()
        {
            EnsureIconsGenerated(forceRegenerate: true);
        }

        public static string RegenerateGamepadButtonIconsOnly(string argsJson = null)
        {
            if (!Directory.Exists(IconsFolder))
            {
                Directory.CreateDirectory(IconsFolder);
            }

            WriteIfNeeded(GamepadSquareFile, forceRegenerate: true, RenderGamepadSquare);
            WriteIfNeeded(GamepadTriangleFile, forceRegenerate: true, RenderGamepadTriangle);
            WriteIfNeeded(GamepadCrossFile, forceRegenerate: true, RenderGamepadCross);

            AssetDatabase.Refresh();
            EnsureSpriteImporter(GetAssetPath(GamepadSquareFile));
            EnsureSpriteImporter(GetAssetPath(GamepadTriangleFile));
            EnsureSpriteImporter(GetAssetPath(GamepadCrossFile));

            return "{\"ok\":true,\"regenerated\":[\"hud-gamepad-square.png\",\"hud-gamepad-triangle.png\",\"hud-gamepad-cross.png\"]}";
        }

        public static string EnsureCoopSwitchIconGenerated(string argsJson = null)
        {
            if (!Directory.Exists(IconsFolder))
            {
                Directory.CreateDirectory(IconsFolder);
            }

            WriteIfNeeded(CoopSwitchFile, Size, forceRegenerate: true, RenderCoopSwitchArrows);
            AssetDatabase.Refresh();
            EnsureSpriteImporter(GetAssetPath(CoopSwitchFile));

            return $"{{\"ok\":true,\"file\":\"{CoopSwitchFile}\",\"path\":\"{GetAssetPath(CoopSwitchFile)}\"}}";
        }

        public static string EnsureCoopLanIconsGenerated(string argsJson = null)
        {
            if (!Directory.Exists(IconsFolder))
            {
                Directory.CreateDirectory(IconsFolder);
            }

            WriteIfNeeded(CoopSplitScreenFile, Size, forceRegenerate: true, RenderCoopSplitScreen);
            WriteIfNeeded(CoopLanFile, Size, forceRegenerate: true, RenderCoopLan);

            AssetDatabase.Refresh();
            EnsureSpriteImporter(GetAssetPath(CoopSplitScreenFile));
            EnsureSpriteImporter(GetAssetPath(CoopLanFile));

            return "{\"ok\":true,\"files\":[\"hud-coop-splitscreen.png\",\"hud-coop-lan.png\"]}";
        }

        public static void EnsureIconsGenerated(bool forceRegenerate = false)
        {
            if (!Directory.Exists(IconsFolder))
            {
                Directory.CreateDirectory(IconsFolder);
            }

            bool anyWritten = false;
            anyWritten |= WriteIfNeeded(CircleFile, forceRegenerate, RenderSolidCircle);
            anyWritten |= WriteIfNeeded(CircleRingFile, forceRegenerate, RenderCircleRing);
            anyWritten |= WriteIfNeeded(DoorsClosedFile, forceRegenerate, RenderDoorsClosed);
            anyWritten |= WriteIfNeeded(DoorsOpenFile, forceRegenerate, RenderDoorsOpen);
            anyWritten |= WriteIfNeeded(FaceHappyFile, forceRegenerate, RenderFaceHappy);
            anyWritten |= WriteIfNeeded(FaceNeutralFile, forceRegenerate, RenderFaceNeutral);
            anyWritten |= WriteIfNeeded(FaceStressedFile, forceRegenerate, RenderFaceStressed);
            anyWritten |= WriteIfNeeded(PassengerFile, forceRegenerate, RenderPassenger);
            anyWritten |= WriteIfNeeded(HornFile, forceRegenerate, RenderHorn);
            anyWritten |= WriteIfNeeded(SpeedLimiterFile, forceRegenerate, RenderSpeedLimiter);
            anyWritten |= WriteIfNeeded(CoopSwitchFile, Size, forceRegenerate, RenderCoopSwitchArrows);
            anyWritten |= WriteIfNeeded(CoopSplitScreenFile, Size, forceRegenerate, RenderCoopSplitScreen);
            anyWritten |= WriteIfNeeded(CoopLanFile, Size, forceRegenerate, RenderCoopLan);
            anyWritten |= WriteIfNeeded(ClockDialFile, ClockSpriteSize, forceRegenerate, RenderClockDial);
            anyWritten |= WriteIfNeeded(ClockTicksFile, ClockTicksSpriteSize, forceRegenerate, RenderClockTicks);
            anyWritten |= WriteIfNeeded(ClockBezelFile, ClockSpriteSize, forceRegenerate, RenderClockBezel);
            anyWritten |= WriteIfNeeded(ClockSectorFile, ClockSpriteSize, forceRegenerate, RenderClockSector);
            anyWritten |= WriteIfNeeded(ClockMarkerLineFile, ClockSpriteSize, forceRegenerate, RenderClockMarkerLine);
            anyWritten |= WriteIfNeeded(ClockHandFile, ClockSpriteSize, forceRegenerate, RenderClockHand);
            anyWritten |= WriteIfNeeded(ClockHourHandFile, ClockSpriteSize, forceRegenerate, RenderClockHourHand);
            anyWritten |= WriteIfNeeded(ClockMinuteHandFile, ClockSpriteSize, forceRegenerate, RenderClockMinuteHand);
            anyWritten |= WriteIfNeeded(ClockPivotFile, ClockSpriteSize, forceRegenerate, RenderClockPivot);
            anyWritten |= WriteIfNeeded(TrendTriangleFile, TrendTriangleSpriteSize, forceRegenerate, RenderTrendTriangle);
            anyWritten |= WriteIfNeeded(GamepadSquareFile, forceRegenerate, RenderGamepadSquare);
            anyWritten |= WriteIfNeeded(GamepadTriangleFile, forceRegenerate, RenderGamepadTriangle);
            anyWritten |= WriteIfNeeded(GamepadCrossFile, forceRegenerate, RenderGamepadCross);
            anyWritten |= WriteRgbaIfNeeded(GamepadDpadUpFile, Size, forceRegenerate, RenderGamepadDpadUp);

            if (anyWritten)
            {
                AssetDatabase.Refresh();
            }

            foreach (string fileName in RequiredIcons)
            {
                EnsureSpriteImporter(GetAssetPath(fileName));
            }
        }

        public static Sprite LoadIcon(string fileName)
        {
            EnsureIconsGenerated(forceRegenerate: false);
            return AssetDatabase.LoadAssetAtPath<Sprite>(GetAssetPath(fileName));
        }

        public static string GetAssetPath(string fileName)
        {
            return $"{IconsFolder}/{fileName}";
        }

        private static bool WriteIfNeeded(string fileName, bool forceRegenerate, Func<float, float, float> sdfEvaluator)
        {
            return WriteIfNeeded(fileName, Size, forceRegenerate, sdfEvaluator);
        }

        private static bool WriteIfNeeded(string fileName, int size, bool forceRegenerate, Func<float, float, float> sdfEvaluator)
        {
            string assetPath = GetAssetPath(fileName);
            if (!forceRegenerate && File.Exists(assetPath))
            {
                return false;
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float sdf = sdfEvaluator(px, py);
                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(assetPath, pngBytes);
            return true;
        }

        private static bool WriteRgbaIfNeeded(string fileName, int size, bool forceRegenerate, Func<float, float, Color32> rgbaEvaluator)
        {
            string assetPath = GetAssetPath(fileName);
            if (!forceRegenerate && File.Exists(assetPath))
            {
                return false;
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    pixels[y * size + x] = rgbaEvaluator(px, py);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(assetPath, pngBytes);
            return true;
        }

        private static bool WriteIfNeeded(string fileName, int size, bool forceRegenerate, Func<Color32[]> pixelGenerator)
        {
            string assetPath = GetAssetPath(fileName);
            if (!forceRegenerate && File.Exists(assetPath))
            {
                return false;
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixelGenerator());
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(assetPath, pngBytes);
            return true;
        }

        private static void EnsureSpriteImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }

            if (importer == null)
            {
                return;
            }

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }

            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        // =====================================================================
        // SDF Evaluators (px, py in [0..128], y=0 at bottom, y=128 at top)
        // =====================================================================

        private static float RenderSolidCircle(float x, float y)
        {
            return SdfCircle(x, y, 64f, 64f, 60f);
        }

        private static float RenderCircleRing(float x, float y)
        {
            float outer = SdfCircle(x, y, 64f, 64f, 61f);
            float inner = SdfCircle(x, y, 64f, 64f, 55f);
            return Mathf.Max(outer, -inner);
        }

        private static float RenderDoorsClosed(float x, float y)
        {
            // Puertas dobles de autobús cerradas:
            // Dintel superior + dos hojas verticales claramente separadas por un hueco central,
            // cada hoja con ventanilla superior, panel inferior y manilla vertical junto al cierre.
            float topLintel = SdfRoundedBox(x - 64f, y - 107f, 41f, 4.5f, 2f);

            // Hoja izquierda (x: 24..60, y: 20..102)
            float leftLeaf = SdfRoundedBox(x - 42f, y - 61f, 18f, 40f, 4f);
            float leftWindow = SdfRoundedBox(x - 42f, y - 80f, 11f, 13f, 2.5f);
            float leftHandle = SdfRoundedBox(x - 53f, y - 47f, 2.5f, 8f, 1.2f);
            float leftDoor = Mathf.Max(leftLeaf, -Mathf.Min(leftWindow, leftHandle));

            // Hoja derecha (x: 68..104, y: 20..102)
            float rightLeaf = SdfRoundedBox(x - 86f, y - 61f, 18f, 40f, 4f);
            float rightWindow = SdfRoundedBox(x - 86f, y - 80f, 11f, 13f, 2.5f);
            float rightHandle = SdfRoundedBox(x - 75f, y - 47f, 2.5f, 8f, 1.2f);
            float rightDoor = Mathf.Max(rightLeaf, -Mathf.Min(rightWindow, rightHandle));

            return Mathf.Min(topLintel, Mathf.Min(leftDoor, rightDoor));
        }

        private static float RenderDoorsOpen(float x, float y)
        {
            // Puertas dobles de autobús abiertas:
            // Marco superior/inferior + dos hojas estrechas plegadas a izquierda y derecha dejando amplio vano central.
            float frameOuter = SdfRoundedBox(x - 64f, y - 64f, 44f, 46f, 8f);
            float centerOpening = SdfRoundedBox(x - 64f, y - 64f, 20f, 36f, 2f);
            float baseFrame = Mathf.Max(frameOuter, -centerOpening);

            // Hojas plegadas en los extremos izquierdo y derecho con ventanita vertical
            float leftLeaf = SdfRoundedBox(x - 29f, y - 64f, 9f, 42f, 3f);
            float rightLeaf = SdfRoundedBox(x - 99f, y - 64f, 9f, 42f, 3f);
            float leftLeafWin = SdfRoundedBox(x - 29f, y - 80f, 4.5f, 12f, 1.5f);
            float rightLeafWin = SdfRoundedBox(x - 99f, y - 80f, 4.5f, 12f, 1.5f);

            float leaves = Mathf.Min(
                Mathf.Max(leftLeaf, -leftLeafWin),
                Mathf.Max(rightLeaf, -rightLeafWin));

            return Mathf.Min(baseFrame, leaves);
        }

        private static float RenderFaceHappy(float x, float y)
        {
            float leftEye = SdfCircle(x, y, 45f, 78f, 7.0f);
            float rightEye = SdfCircle(x, y, 83f, 78f, 7.0f);

            // Arco de sonrisa grueso centrado en (64, 62), radio 24, de -142° a -38°
            float smile = SdfArc(x - 64f, y - 62f, 24f, -142f * Mathf.Deg2Rad, -38f * Mathf.Deg2Rad, 5.2f);

            return Mathf.Min(Mathf.Min(leftEye, rightEye), smile);
        }

        private static float RenderFaceNeutral(float x, float y)
        {
            float leftEye = SdfCircle(x, y, 45f, 78f, 7.0f);
            float rightEye = SdfCircle(x, y, 83f, 78f, 7.0f);
            float mouth = SdfSegment(x, y, 40f, 46f, 88f, 46f) - 5.2f;

            return Mathf.Min(Mathf.Min(leftEye, rightEye), mouth);
        }

        private static float RenderFaceStressed(float x, float y)
        {
            // Cejas fruncidas gruesas
            float leftBrow = SdfSegment(x, y, 33f, 90f, 56f, 79f) - 4.8f;
            float rightBrow = SdfSegment(x, y, 95f, 90f, 72f, 79f) - 4.8f;

            // Ojos
            float leftEye = SdfCircle(x, y, 46f, 70f, 6.8f);
            float rightEye = SdfCircle(x, y, 82f, 70f, 6.8f);

            // Boca en zigzag gruesa
            float z1 = SdfSegment(x, y, 36f, 42f, 49f, 53f) - 4.8f;
            float z2 = SdfSegment(x, y, 49f, 53f, 64f, 40f) - 4.8f;
            float z3 = SdfSegment(x, y, 64f, 40f, 79f, 53f) - 4.8f;
            float z4 = SdfSegment(x, y, 79f, 53f, 92f, 42f) - 4.8f;
            float zigzag = Mathf.Min(Mathf.Min(z1, z2), Mathf.Min(z3, z4));

            // Gota de sudor arriba a la derecha
            float dropBase = SdfCircle(x, y, 98f, 93f, 5.8f);
            float dropTip = SdfSegment(x, y, 98f, 94f, 98f, 108f) - 3.0f;
            float sweat = Mathf.Min(dropBase, dropTip);

            float d = Mathf.Min(leftBrow, rightBrow);
            d = Mathf.Min(d, Mathf.Min(leftEye, rightEye));
            d = Mathf.Min(d, zigzag);
            d = Mathf.Min(d, sweat);
            return d;
        }

        private static float RenderPassenger(float x, float y)
        {
            // Silueta de peatón de cuerpo entero: cabeza + torso + brazos + piernas
            float head = SdfCircle(x, y, 64f, 98f, 11.5f);
            float torso = SdfRoundedBox(x - 64f, y - 66f, 12.5f, 17f, 6f);
            float leftArm = SdfSegment(x, y, 51f, 77f, 47f, 52f) - 4.2f;
            float rightArm = SdfSegment(x, y, 77f, 77f, 81f, 52f) - 4.2f;
            float leftLeg = SdfSegment(x, y, 57.5f, 52f, 57.5f, 22f) - 4.8f;
            float rightLeg = SdfSegment(x, y, 70.5f, 52f, 70.5f, 22f) - 4.8f;

            float d = Mathf.Min(head, torso);
            d = Mathf.Min(d, Mathf.Min(leftArm, rightArm));
            d = Mathf.Min(d, Mathf.Min(leftLeg, rightLeg));
            return d;
        }

        private static float RenderHorn(float x, float y)
        {
            const float centerY = 67f;

            // Boquilla vertical a la izquierda
            float mouthpiece = SdfRoundedBox(x - 20f, y - centerY, 3.6f, 9.5f, 2.4f);

            // Tubo horizontal principal
            float tube = SdfRoundedBox(x - 40f, y - centerY, 20f, 4.4f, 2.2f);

            // Pabellón acampanado hacia la derecha (x: 48..106)
            float t = Mathf.Clamp01((x - 48f) / 58f);
            float flareHalfH = 4.4f + 22.6f * Mathf.Pow(t, 2.2f);
            float bellDx = Mathf.Max(48f - x, x - 106f);
            float bellDy = Mathf.Abs(y - centerY) - flareHalfH;
            float bellBody = Mathf.Sqrt(Mathf.Max(bellDx, 0f) * Mathf.Max(bellDx, 0f) +
                                        Mathf.Max(bellDy, 0f) * Mathf.Max(bellDy, 0f)) +
                             Mathf.Min(Mathf.Max(bellDx, bellDy), 0f) - 1.5f;
            float bellLip = SdfRoundedBox(x - 106f, y - centerY, 3.5f, 27.5f, 3.2f);
            float bell = Mathf.Min(bellBody, bellLip);

            // Asa inferior curva/redondeada bajo el tubo
            float handleOuter = SdfRoundedBox(x - 50f, y - (centerY - 12.5f), 19f, 11.5f, 11f);
            float handleInner = SdfRoundedBox(x - 50f, y - (centerY - 12.5f), 13.5f, 6.2f, 5.8f);
            float handle = Mathf.Max(handleOuter, -handleInner);

            float d = Mathf.Min(mouthpiece, tube);
            d = Mathf.Min(d, bell);
            d = Mathf.Min(d, handle);
            return d;
        }

        private static float RenderSpeedLimiter(float x, float y)
        {
            // Señal/dial de limitador de velocidad: arco superior graduado + marcas radiales + aguja de límite
            // Deja el centro libre para el número de límite (ej. "50").
            const float cx = 64f;
            const float cy = 64f;
            float px = x - cx;
            float py = y - cy;

            // Arco superior de velocímetro (-25° a 205°, radio 46, grosor 7 px)
            float dialArc = SdfArc(px, py, 46f, -25f * Mathf.Deg2Rad, 205f * Mathf.Deg2Rad, 3.5f);

            // Marcas radiales de escala en el arco (5 marcas entre 165° y 15°)
            float ticks = float.MaxValue;
            float[] tickAnglesDeg = { 165f, 127.5f, 90f, 52.5f, 15f };
            for (int i = 0; i < tickAnglesDeg.Length; i++)
            {
                float rad = tickAnglesDeg[i] * Mathf.Deg2Rad;
                float cos = Mathf.Cos(rad);
                float sin = Mathf.Sin(rad);
                float ax = cx + cos * 37f;
                float ay = cy + sin * 37f;
                float bx = cx + cos * 45f;
                float by = cy + sin * 45f;
                float tick = SdfSegment(x, y, ax, ay, bx, by) - 2.2f;
                if (tick < ticks)
                {
                    ticks = tick;
                }
            }

            // Aguja/puntero triangular de límite apuntando a 45° en el borde del arco
            float needleRad = 45f * Mathf.Deg2Rad;
            float nCos = Mathf.Cos(needleRad);
            float nSin = Mathf.Sin(needleRad);
            float perpX = -nSin;
            float perpY = nCos;
            float tipX = cx + nCos * 35f;
            float tipY = cy + nSin * 35f;
            float baseCenterX = cx + nCos * 54f;
            float baseCenterY = cy + nSin * 54f;
            float needle = SdfTriangle(
                x, y,
                baseCenterX + perpX * 6.5f, baseCenterY + perpY * 6.5f,
                baseCenterX - perpX * 6.5f, baseCenterY - perpY * 6.5f,
                tipX, tipY);

            return Mathf.Min(dialArc, Mathf.Min(ticks, needle));
        }

        private static Color32[] RenderCoopSwitchArrows()
        {
            Color32[] pixels = new Color32[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    // Flecha superior apuntando a la derecha.
                    float topShaft = SdfRoundedBox(px - 58f, py - 84f, 26f, 6f, 2f);
                    float topHead = SdfTriangle(px, py, 78f, 66f, 78f, 102f, 104f, 84f);
                    float topArrow = Mathf.Min(topShaft, topHead);

                    // Flecha inferior apuntando a la izquierda.
                    float bottomShaft = SdfRoundedBox(px - 70f, py - 44f, 26f, 6f, 2f);
                    float bottomHead = SdfTriangle(px, py, 50f, 26f, 50f, 62f, 24f, 44f);
                    float bottomArrow = Mathf.Min(bottomShaft, bottomHead);

                    float distance = Mathf.Min(topArrow, bottomArrow);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - distance) * 255f);
                    pixels[y * Size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            return pixels;
        }

        // =====================================================================
        // Coop Mode Icons
        // =====================================================================

        private static float RenderCoopSplitScreen(float x, float y)
        {
            // Dos pantallas verticales separadas y tres trazos bajo ellas.
            float leftScreen = SdfRoundedBox(x - 40f, y - 76f, 20f, 28f, 4f);
            float rightScreen = SdfRoundedBox(x - 88f, y - 76f, 20f, 28f, 4f);

            float leftDash = SdfRoundedBox(x - 40f, y - 34f, 14f, 3.5f, 1.7f);
            float rightDash = SdfRoundedBox(x - 88f, y - 34f, 14f, 3.5f, 1.7f);
            float baseDash = SdfRoundedBox(x - 64f, y - 18f, 28f, 3.5f, 1.7f);

            float d = Mathf.Min(leftScreen, rightScreen);
            d = Mathf.Min(d, Mathf.Min(leftDash, rightDash));
            return Mathf.Min(d, baseDash);
        }

        private static float RenderCoopLan(float x, float y)
        {
            // Nodo superior lleno conectado a dos nodos inferiores huecos.
            float topNode = SdfCircle(x, y, 64f, 100f, 10f);

            float leftOuter = SdfCircle(x, y, 36f, 30f, 14f);
            float leftInner = SdfCircle(x, y, 36f, 30f, 9.5f);
            float leftNode = Mathf.Max(leftOuter, -leftInner);

            float rightOuter = SdfCircle(x, y, 92f, 30f, 14f);
            float rightInner = SdfCircle(x, y, 92f, 30f, 9.5f);
            float rightNode = Mathf.Max(rightOuter, -rightInner);

            float leftLink = SdfSegment(x, y, 58f, 94f, 40f, 42f) - 3.2f;
            float rightLink = SdfSegment(x, y, 70f, 94f, 88f, 42f) - 3.2f;

            float d = Mathf.Min(topNode, leftNode);
            d = Mathf.Min(d, rightNode);
            d = Mathf.Min(d, Mathf.Min(leftLink, rightLink));
            return d;
        }

        // =====================================================================
        // Analog Shift Clock SDF Evaluators
        // =====================================================================

        private static float RenderClockDial(float x, float y)
        {
            const float half = ClockSpriteSize * 0.5f;
            return SdfCircle(x, y, half, half, half * 0.96f);
        }

        private static float RenderClockBezel(float x, float y)
        {
            const float half = ClockSpriteSize * 0.5f;
            float outer = SdfCircle(x, y, half, half, half * 0.98f);
            float inner = SdfCircle(x, y, half, half, half * 0.89f);
            return Mathf.Max(outer, -inner);
        }

        private static float RenderClockSector(float x, float y)
        {
            const float half = ClockSpriteSize * 0.5f;
            return SdfCircle(x, y, half, half, half * 0.905f);
        }

        private static float RenderClockTicks(float x, float y)
        {
            const float half = ClockTicksSpriteSize * 0.5f;
            float dx = x - half;
            float dy = y - half;
            float distFromCenter = Mathf.Sqrt(dx * dx + dy * dy);
            float outerRadius = half * 0.88f;

            // Descartar rápidamente píxeles lejos del anillo de marcas
            if (distFromCenter < half * 0.68f || distFromCenter > half * 0.92f)
            {
                return 10f;
            }

            // Ángulo horario en [0, 360) con 0° arriba (12 en punto)
            float angleDeg = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
            if (angleDeg < 0f)
            {
                angleDeg += 360f;
            }

            // Evaluar la marca más cercana (y vecinas por seguridad en bordes)
            const int totalTicks = 72;
            const float stepDeg = 5f;
            int nearestIndex = Mathf.RoundToInt(angleDeg / stepDeg) % totalTicks;
            float bestDist = float.MaxValue;

            for (int offset = -1; offset <= 1; offset++)
            {
                int idx = (nearestIndex + offset + totalTicks) % totalTicks;
                float tickAngleRad = idx * stepDeg * Mathf.Deg2Rad;
                float dirX = Mathf.Sin(tickAngleRad);
                float dirY = Mathf.Cos(tickAngleRad);

                bool isCardinal = (idx % 18) == 0; // cada 90° (12, 3, 6, 9)
                bool isHour = (idx % 6) == 0;      // cada 30° (horas)

                float innerRadius = isCardinal
                    ? half * 0.74f
                    : (isHour ? half * 0.765f : half * 0.815f);
                float halfThickness = isCardinal
                    ? 4.2f
                    : (isHour ? 3.2f : 2.1f);

                float ax = half + dirX * innerRadius;
                float ay = half + dirY * innerRadius;
                float bx = half + dirX * outerRadius;
                float by = half + dirY * outerRadius;

                float segDist = SdfSegment(x, y, ax, ay, bx, by) - halfThickness;
                if (segDist < bestDist)
                {
                    bestDist = segDist;
                }
            }

            return bestDist;
        }

        private static float RenderClockMarkerLine(float x, float y)
        {
            // Línea radial vertical centrada a las 12 en punto para inicio y fin de jornada
            const float half = ClockSpriteSize * 0.5f;
            float startY = half + half * 0.70f;
            float endY = half + half * 0.985f;
            return SdfSegment(x, y, half, startY, half, endY) - 3.6f;
        }

        private static float RenderClockHand(float x, float y)
        {
            // Aguja apuntando hacia las 12 en punto, emergiendo del borde del eje central
            const float half = ClockSpriteSize * 0.5f;
            float startY = half + half * 0.065f;
            float endY = half + half * 0.77f;
            return SdfSegment(x, y, half, startY, half, endY) - 4.2f;
        }

        private static float RenderClockHourHand(float x, float y)
        {
            // Manecilla horaria fina con cabeza de flecha estrecha, emergiendo del borde exterior del anillo central
            return RenderArrowHand(
                x,
                y,
                startRatio: 0.100f,
                endRatio: 0.44f,
                halfThickness: 4.0f,
                arrowHalfWidth: 4.0f * 1.7f,
                arrowLength: 15.0f);
        }

        private static float RenderClockMinuteHand(float x, float y)
        {
            // Manecilla minutera larga y fina con cabeza de flecha estrecha, emergiendo del borde exterior del anillo central
            return RenderArrowHand(
                x,
                y,
                startRatio: 0.088f,
                endRatio: 0.77f,
                halfThickness: 2.4f,
                arrowHalfWidth: 2.4f * 1.85f,
                arrowLength: 13.0f);
        }

        private static float RenderArrowHand(
            float x,
            float y,
            float startRatio,
            float endRatio,
            float halfThickness,
            float arrowHalfWidth,
            float arrowLength)
        {
            const float half = ClockSpriteSize * 0.5f;
            float startY = half + half * startRatio;
            float endY = half + half * endRatio;
            float arrowBaseY = endY - arrowLength;

            float shaft = SdfSegment(x, y, half, startY, half, arrowBaseY + 1.5f) - halfThickness;
            float head = SdfTriangle(
                x,
                y,
                half - arrowHalfWidth,
                arrowBaseY,
                half + arrowHalfWidth,
                arrowBaseY,
                half,
                endY);

            return Mathf.Min(shaft, head);
        }

        private static float RenderClockPivot(float x, float y)
        {
            const float half = ClockSpriteSize * 0.5f;
            float outer = SdfCircle(x, y, half, half, half * 0.72f);
            float inner = SdfCircle(x, y, half, half, half * 0.42f);
            return Mathf.Max(outer, -inner);
        }

        // =====================================================================
        // SDF Primitives
        // =====================================================================

        private static float SdfCircle(float x, float y, float cx, float cy, float radius)
        {
            float dx = x - cx;
            float dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        private static float SdfRoundedBox(float px, float py, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(px) - (halfW - radius);
            float qy = Mathf.Abs(py) - (halfH - radius);
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - radius;
        }

        private static float SdfSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-6f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float SdfArc(float px, float py, float radius, float startAngleRad, float endAngleRad, float halfThickness)
        {
            float angle = Mathf.Atan2(py, px);
            if (angle >= startAngleRad && angle <= endAngleRad)
            {
                float distToCircle = Mathf.Abs(Mathf.Sqrt(px * px + py * py) - radius);
                return distToCircle - halfThickness;
            }

            float sx = Mathf.Cos(startAngleRad) * radius;
            float sy = Mathf.Sin(startAngleRad) * radius;
            float ex = Mathf.Cos(endAngleRad) * radius;
            float ey = Mathf.Sin(endAngleRad) * radius;

            float dStart = Mathf.Sqrt((px - sx) * (px - sx) + (py - sy) * (py - sy));
            float dEnd = Mathf.Sqrt((px - ex) * (px - ex) + (py - ey) * (py - ey));
            return Mathf.Min(dStart, dEnd) - halfThickness;
        }

        private static float SdfTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float e0x = bx - ax;
            float e0y = by - ay;
            float e1x = cx - bx;
            float e1y = cy - by;
            float e2x = ax - cx;
            float e2y = ay - cy;

            float v0x = px - ax;
            float v0y = py - ay;
            float v1x = px - bx;
            float v1y = py - by;
            float v2x = px - cx;
            float v2y = py - cy;

            float t0 = Mathf.Clamp01((v0x * e0x + v0y * e0y) / (e0x * e0x + e0y * e0y));
            float t1 = Mathf.Clamp01((v1x * e1x + v1y * e1y) / (e1x * e1x + e1y * e1y));
            float t2 = Mathf.Clamp01((v2x * e2x + v2y * e2y) / (e2x * e2x + e2y * e2y));

            float pq0x = v0x - e0x * t0;
            float pq0y = v0y - e0y * t0;
            float pq1x = v1x - e1x * t1;
            float pq1y = v1y - e1y * t1;
            float pq2x = v2x - e2x * t2;
            float pq2y = v2y - e2y * t2;

            float s = Mathf.Sign(e0x * e2y - e0y * e2x);
            float d0 = pq0x * pq0x + pq0y * pq0y;
            float d1 = pq1x * pq1x + pq1y * pq1y;
            float d2 = pq2x * pq2x + pq2y * pq2y;

            float c0 = s * (v0x * e0y - v0y * e0x);
            float c1 = s * (v1x * e1y - v1y * e1x);
            float c2 = s * (v2x * e2y - v2y * e2x);

            float minD = Mathf.Min(d0, Mathf.Min(d1, d2));
            float minC = Mathf.Min(c0, Mathf.Min(c1, c2));
            return -Mathf.Sqrt(minD) * Mathf.Sign(minC);
        }

        private static float RenderTrendTriangle(float x, float y)
        {
            // Triángulo equilátero centrado en 32x32 apuntando arriba, con esquinas suavizadas (r = 1px).
            // Lado = 22px, altura = 22 * sqrt(3)/2 = 19.05256px.
            return SdfTriangle(x, y, 5f, 7f, 27f, 7f, 16f, 26.05256f) - 1.0f;
        }

        private static float RenderGamepadSquare(float x, float y)
        {
            // Cuadrado hueco centrado en 128x128 (88x88 px, grosor de trazo 18 px).
            float outer = SdfRoundedBox(x - 64f, y - 64f, 44f, 44f, 4f);
            float inner = SdfRoundedBox(x - 64f, y - 64f, 26f, 26f, 2f);
            return Mathf.Max(outer, -inner);
        }

        private static float RenderGamepadTriangle(float x, float y)
        {
            // Triángulo equilátero hueco ampliado (lado 100 px, altura ~92.6 px con redondeo, grosor 17.5 px)
            // centrado visualmente en 128x128 para igualar el peso óptico de Cuadrado y Cruz.
            const float side = 100f;
            const float height = side * 0.8660254f; // 86.60254 px
            float ax = 64f - side * 0.5f;           // 14f
            float ay = 64f - height * 0.5f;         // 20.69873f
            float bx = 64f + side * 0.5f;           // 114f
            float by = ay;
            float cx = 64f;
            float cy = ay + height;                 // 107.30127f

            float d = SdfTriangle(x, y, ax, ay, bx, by, cx, cy);
            return Mathf.Max(d - 3.0f, -(d + 14.5f));
        }

        private static float RenderGamepadCross(float x, float y)
        {
            // Equis centrada en (64, 64) (caja 88x88 px, grosor de trazo 18 px).
            float diag1 = SdfSegment(x, y, 29f, 29f, 99f, 99f) - 9.0f;
            float diag2 = SdfSegment(x, y, 29f, 99f, 99f, 29f) - 9.0f;
            return Mathf.Min(diag1, diag2);
        }

        private static Color32 RenderGamepadDpadUp(float x, float y)
        {
            // Cruceta de 4 flechas pentagonales estilo DualShock apuntando hacia el centro (64, 64).
            float dx = x - 64f;
            float dy = y - 64f;

            float sdfTop = SdfDpadArrow(dx, dy);
            float sdfBottom = SdfDpadArrow(dx, -dy);
            float sdfRight = SdfDpadArrow(dy, dx);
            float sdfLeft = SdfDpadArrow(dy, -dx);

            float alphaTop = Mathf.Clamp01(0.5f - sdfTop);
            if (alphaTop > 0f)
            {
                return new Color32(245, 166, 35, (byte)Mathf.RoundToInt(alphaTop * 255f));
            }

            float sdfOthers = Mathf.Min(sdfBottom, Mathf.Min(sdfLeft, sdfRight));
            float alphaOthers = Mathf.Clamp01(0.5f - sdfOthers);
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alphaOthers * 255f));
        }

        private static float SdfDpadArrow(float lx, float ly)
        {
            float body = SdfRoundedBox(lx, ly - 41f, 16f, 13f, 2f);
            float tip = SdfTriangle(lx, ly, -16f, 28.5f, 16f, 28.5f, 0f, 14f);
            return Mathf.Min(body, tip) - 1.5f;
        }
    }
}
