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

        public const string CircleFile = "hud-circle.png";
        public const string CircleRingFile = "hud-circle-ring.png";
        public const string DoorsClosedFile = "bus-doors-closed.png";
        public const string DoorsOpenFile = "bus-doors-open.png";
        public const string FaceHappyFile = "stress-face-happy.png";
        public const string FaceNeutralFile = "stress-face-neutral.png";
        public const string FaceStressedFile = "stress-face-stressed.png";
        public const string PassengerFile = "hud-passenger.png";
        public const string HornFile = "hud-horn.png";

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
            HornFile
        };

        [MenuItem("CampusBusDriver/UI/Generate Circular HUD Icons")]
        public static void GenerateAllIconsMenu()
        {
            EnsureIconsGenerated(forceRegenerate: true);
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
            string assetPath = GetAssetPath(fileName);
            if (!forceRegenerate && File.Exists(assetPath))
            {
                return false;
            }

            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float sdf = sdfEvaluator(px, py);
                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * Size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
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
    }
}
