using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CampusBusDriver.Runtime.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Pipeline automatizado de provision de recursos UI (TMP, licencias, 26 iconos, skins 9-Slice,
    /// patron LED, 5 fuentes SDF con soporte espanol completo y CampusUiTheme.asset).
    /// </summary>
    public static class CampusUiAssetPipeline
    {
        public const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";
        public const string IconsRootDir = "Assets/UI/Icons";
        public const string TexturesDir = "Assets/UI/Textures";
        public const string GamepadSilhouettePath = TexturesDir + "/Tex_Controls_GamepadSilhouette.png";
        public const string SdfFontsDir = "Assets/UI/Fonts/SDF";
        public const string LicensesDir = "Assets/UI/Fonts/Licencias";
        public const string ReferenceDir = "Assets/UI/Reference";

        private readonly struct SkinSpec
        {
            public readonly string FileName;
            public readonly int Size;
            public readonly float Radius;
            public readonly Vector4 Border;
            public readonly SkinStyle Style;

            public SkinSpec(string fileName, int size, float radius, Vector4 border, SkinStyle style)
            {
                FileName = fileName;
                Size = size;
                Radius = radius;
                Border = border;
                Style = style;
            }
        }

        private enum SkinStyle
        {
            FlatRounded,
            GraniteGrain,
            PaperGrain,
            ButtonBevel,
            OutlineBorder,
            LedRecessed,
            SealRing,
            DashedBorder
        }

        private readonly struct FontSpec
        {
            public readonly string SourceTtfPath;
            public readonly string OutputAssetPath;
            public readonly string ThemePropertyName;

            public FontSpec(string sourceTtfPath, string outputAssetPath, string themePropertyName)
            {
                SourceTtfPath = sourceTtfPath;
                OutputAssetPath = outputAssetPath;
                ThemePropertyName = themePropertyName;
            }
        }

        private static readonly SkinSpec[] SystemSkins =
        {
            new SkinSpec("Tex_Panel_9Slice.png", 96, 4f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.GraniteGrain),
            new SkinSpec("Tex_Card_9Slice.png", 96, 3f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.GraniteGrain),
            new SkinSpec("Tex_Paper_9Slice.png", 128, 2f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.PaperGrain),
            new SkinSpec("Tex_Button_9Slice.png", 96, 2f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.ButtonBevel),
            new SkinSpec("Tex_OutlineButton_9Slice.png", 96, 2f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.OutlineBorder),
            new SkinSpec("Tex_Pill_9Slice.png", 64, 30f, new Vector4(30f, 30f, 30f, 30f), SkinStyle.FlatRounded),
            new SkinSpec("Tex_LedHousing_9Slice.png", 96, 3f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.LedRecessed),
            new SkinSpec("Tex_SealRing.png", 128, 0f, Vector4.zero, SkinStyle.SealRing),
            new SkinSpec("Tex_DashedBorder_9Slice.png", 64, 4f, new Vector4(10f, 10f, 10f, 10f), SkinStyle.DashedBorder)
        };

        private static readonly FontSpec[] RequiredFonts =
        {
            new FontSpec(
                "Assets/UI/Fonts/Barlow/Barlow-Regular.ttf",
                SdfFontsDir + "/Barlow-Regular SDF.asset",
                "bodyRegularFont"),
            new FontSpec(
                "Assets/UI/Fonts/Barlow/Barlow-Medium.ttf",
                SdfFontsDir + "/Barlow-Medium SDF.asset",
                "bodyMediumFont"),
            new FontSpec(
                "Assets/UI/Fonts/BarlowCondensed/BarlowCondensed-SemiBold.ttf",
                SdfFontsDir + "/BarlowCondensed-SemiBold SDF.asset",
                "headingSemiBoldFont"),
            new FontSpec(
                "Assets/UI/Fonts/BarlowCondensed/BarlowCondensed-Bold.ttf",
                SdfFontsDir + "/BarlowCondensed-Bold SDF.asset",
                "headingBoldFont"),
            new FontSpec(
                "Assets/UI/Fonts/Doto/static/Doto_Rounded-Bold.ttf",
                SdfFontsDir + "/Doto_Rounded-Bold SDF.asset",
                "ledMatrixFont")
        };

        [MenuItem("CampusBusDriver/UI/Run Phase 1 Asset Pipeline")]
        public static void RunPhase1AssetPipelineMenu()
        {
            string summary = RunPhase1AssetPipeline();
            Debug.Log(summary);
        }

        public static string RunPhase1AssetPipeline()
        {
            EnsureTmpEssentialResources();
            EnsureFolder(LicensesDir);
            EnsureFolder(ReferenceDir);
            EnsureFolder(TexturesDir);
            EnsureFolder(SdfFontsDir);
            EnsureFolder("Assets/UI/Theme");

            MoveLicenseFiles();

            int iconCount = ImportAllIcons();
            Dictionary<string, Sprite> skins = GenerateAndImportSystemSkins();
            Sprite ledDotPattern = GenerateAndImportLedDotPattern();
            if (ledDotPattern != null)
            {
                skins["Tex_LedDotMatrix.png"] = ledDotPattern;
            }

            GenerateAndImportSpeedometerSprites(skins);

            Dictionary<string, TMP_FontAsset> fonts = GenerateSdfFonts();
            CampusUiThemeAsset theme = CreateOrUpdateThemeAsset(skins, fonts);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            return $"[CampusUiAssetPipeline] Pipeline completado: {iconCount} iconos, {skins.Count} skins 9-Slice, {fonts.Count} fuentes SDF, tema en '{AssetDatabase.GetAssetPath(theme)}'.";
        }

        private static void EnsureTmpEssentialResources()
        {
            const string tmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
            if (File.Exists(tmpSettingsPath) || AssetDatabase.LoadAssetAtPath<TMP_Settings>(tmpSettingsPath) != null)
            {
                return;
            }

            string packageCachePath = Path.GetFullPath("Library/PackageCache");
            if (!Directory.Exists(packageCachePath))
            {
                Debug.LogWarning("[CampusUiAssetPipeline] No se encontro Library/PackageCache para importar TMP Essential Resources.");
                return;
            }

            string[] uguiDirs = Directory.GetDirectories(packageCachePath, "com.unity.ugui*");
            foreach (string uguiDir in uguiDirs)
            {
                string candidate = Path.Combine(uguiDir, "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(candidate))
                {
                    UnityEditor.AssetPackage.Package.Import(candidate, false);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return;
                }
            }

            Debug.LogWarning("[CampusUiAssetPipeline] No se encontro TMP Essential Resources.unitypackage en PackageCache.");
        }

        private static void MoveLicenseFiles()
        {
            MoveAssetIfExists(
                "Assets/UI/Fonts/BarlowCondensed/OFL.txt",
                LicensesDir + "/OFL-Barlow.txt");
            MoveAssetIfExists(
                "Assets/UI/Fonts/Doto/OFL.txt",
                LicensesDir + "/OFL-Doto.txt");
        }

        private static void MoveAssetIfExists(string sourcePath, string destinationPath)
        {
            if (!File.Exists(sourcePath) || File.Exists(destinationPath))
            {
                return;
            }

            string error = AssetDatabase.MoveAsset(sourcePath, destinationPath);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogWarning($"[CampusUiAssetPipeline] Error moviendo '{sourcePath}' -> '{destinationPath}': {error}");
            }
        }

        private static int ImportAllIcons()
        {
            if (!Directory.Exists(IconsRootDir))
            {
                return 0;
            }

            string[] pngFiles = Directory.GetFiles(IconsRootDir, "*.png", SearchOption.AllDirectories);
            int count = 0;

            foreach (string rawPath in pngFiles)
            {
                string assetPath = NormalizeAssetPath(rawPath);
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    continue;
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

                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    dirty = true;
                }

                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    dirty = true;
                }

                if (importer.filterMode != FilterMode.Bilinear)
                {
                    importer.filterMode = FilterMode.Bilinear;
                    dirty = true;
                }

                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    dirty = true;
                }

                if (!Mathf.Approximately(importer.spritePixelsPerUnit, 100f))
                {
                    importer.spritePixelsPerUnit = 100f;
                    dirty = true;
                }

                if (importer.wrapMode != TextureWrapMode.Clamp)
                {
                    importer.wrapMode = TextureWrapMode.Clamp;
                    dirty = true;
                }

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                if (settings.spriteMeshType != SpriteMeshType.FullRect)
                {
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    dirty = true;
                }

                if (settings.spriteAlignment != (int)SpriteAlignment.Center)
                {
                    settings.spriteAlignment = (int)SpriteAlignment.Center;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                }

                count++;
            }

            return count;
        }

        private static Dictionary<string, Sprite> GenerateAndImportSystemSkins()
        {
            var result = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

            foreach (SkinSpec spec in SystemSkins)
            {
                string assetPath = $"{TexturesDir}/{spec.FileName}";
                Texture2D texture = BuildSkinTexture(spec);
                byte[] pngBytes = texture.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(texture);

                File.WriteAllBytes(assetPath, pngBytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spriteBorder = spec.Border;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.alphaIsTransparency = true;
                    importer.spritePixelsPerUnit = 100f;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                }

                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sprite != null)
                {
                    result[spec.FileName] = sprite;
                }
            }

            return result;
        }

        private static Sprite GenerateAndImportLedDotPattern()
        {
            const int size = 16;
            const string fileName = "Tex_LedDotMatrix.png";
            string assetPath = $"{TexturesDir}/{fileName}";

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float center = size * 0.5f;
            float dotRadius = 4.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - center;
                    float dy = (y + 0.5f) - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.Clamp01(1f - (dist / dotRadius));
                    float alpha = Mathf.Lerp(0.06f, 0.95f, t * t);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(220, 185, 130, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            byte[] pngBytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);

            File.WriteAllBytes(assetPath, pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = Vector4.zero;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = 100f;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void GenerateAndImportSpeedometerSprites(Dictionary<string, Sprite> skins)
        {
            const int size = 512;
            const string dialFileName = "Tex_Speedo_Dial.png";
            const string arcFileName = "Tex_Speedo_ArcMask.png";

            const float center = size * 0.5f;
            const float dialOuterRadius = 248f;
            const float ringCenterRadius = 245.5f;
            const float arcInnerRadius = 172f;
            const float arcOuterRadius = 204f;
            const float tickInnerRadius = 220f;
            const float tickOuterRadius = 234f;
            const float tickHalfWidth = 2.0f;
            const float startAngleDeg = 60f;
            const float endAngleDeg = 300f;
            const int tickCount = 13;

            var dialTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var arcTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var dialPixels = new Color32[size * size];
            var arcPixels = new Color32[size * size];

            Color dialBgColor = new Color(0x11 / 255f, 0x11 / 255f, 0x13 / 255f, 0.94f);
            Color outerRingColor = new Color(0x2E / 255f, 0x2E / 255f, 0x32 / 255f, 1f);
            Color trackColor = new Color(0x22 / 255f, 0x22 / 255f, 0x25 / 255f, 1f);
            Color tickColor = new Color(0x7A / 255f, 0x7A / 255f, 0x80 / 255f, 1f);

            var tickDirs = new Vector2[tickCount];
            for (int i = 0; i < tickCount; i++)
            {
                float deg = Mathf.Lerp(startAngleDeg, endAngleDeg, i / (float)(tickCount - 1));
                float rad = deg * Mathf.Deg2Rad;
                tickDirs[i] = new Vector2(-Mathf.Sin(rad), -Mathf.Cos(rad));
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - center;
                    float dy = (y + 0.5f) - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    float cwDeg = Mathf.Atan2(-dx, -dy) * Mathf.Rad2Deg;
                    if (cwDeg < 0f)
                    {
                        cwDeg += 360f;
                    }

                    // Arco exacto de 240 grados (60..300 CW desde abajo) compartido por pista y mascara
                    float radialDist = Mathf.Max(arcInnerRadius - r, r - arcOuterRadius);
                    float radialCoverage = Mathf.Clamp01(0.5f - radialDist);
                    float startDistPx = (cwDeg - startAngleDeg) * Mathf.Deg2Rad * r;
                    float endDistPx = (endAngleDeg - cwDeg) * Mathf.Deg2Rad * r;
                    float angularCoverage = Mathf.Clamp01(Mathf.Min(startDistPx, endDistPx));
                    float arcAlpha = radialCoverage * angularCoverage;

                    int idx = y * size + x;
                    arcPixels[idx] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(arcAlpha * 255f));

                    // Fondo circular del dial
                    float dialCoverage = Mathf.Clamp01(dialOuterRadius - r);
                    if (dialCoverage <= 0f)
                    {
                        dialPixels[idx] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color pixel = dialBgColor;
                    pixel.a *= dialCoverage;

                    // Anillo exterior sutil
                    float ringCoverage = Mathf.Clamp01(1.35f - Mathf.Abs(r - ringCenterRadius)) * dialCoverage;
                    if (ringCoverage > 0f)
                    {
                        pixel = Color.Lerp(pixel, new Color(outerRingColor.r, outerRingColor.g, outerRingColor.b, pixel.a), ringCoverage * 0.85f);
                    }

                    // Pista oscura del arco
                    if (arcAlpha > 0f)
                    {
                        pixel = Color.Lerp(pixel, new Color(trackColor.r, trackColor.g, trackColor.b, Mathf.Max(pixel.a, 0.96f)), arcAlpha);
                    }

                    // 13 marcas radiales equidistantes
                    if (r >= tickInnerRadius - 1.5f && r <= tickOuterRadius + 1.5f)
                    {
                        float tickCoverage = 0f;
                        float tickRadialCov = Mathf.Clamp01(0.5f - Mathf.Max(tickInnerRadius - r, r - tickOuterRadius));
                        if (tickRadialCov > 0f)
                        {
                            for (int i = 0; i < tickCount; i++)
                            {
                                Vector2 dir = tickDirs[i];
                                float proj = dx * dir.x + dy * dir.y;
                                if (proj <= 0f)
                                {
                                    continue;
                                }

                                float perp = Mathf.Abs(dx * -dir.y + dy * dir.x);
                                float perpCov = Mathf.Clamp01(tickHalfWidth + 0.5f - perp);
                                tickCoverage = Mathf.Max(tickCoverage, perpCov * tickRadialCov);
                            }
                        }

                        if (tickCoverage > 0f)
                        {
                            pixel = Color.Lerp(pixel, new Color(tickColor.r, tickColor.g, tickColor.b, pixel.a), tickCoverage * 0.9f);
                        }
                    }

                    dialPixels[idx] = (Color32)pixel;
                }
            }

            dialTex.SetPixels32(dialPixels);
            dialTex.Apply(false, false);
            arcTex.SetPixels32(arcPixels);
            arcTex.Apply(false, false);

            Sprite dialSprite = SaveAndImportSpriteTexture(dialTex, $"{TexturesDir}/{dialFileName}");
            Sprite arcSprite = SaveAndImportSpriteTexture(arcTex, $"{TexturesDir}/{arcFileName}");

            UnityEngine.Object.DestroyImmediate(dialTex);
            UnityEngine.Object.DestroyImmediate(arcTex);

            if (dialSprite != null)
            {
                skins[dialFileName] = dialSprite;
            }

            if (arcSprite != null)
            {
                skins[arcFileName] = arcSprite;
            }
        }

        public static string RegenerateSpeedometerDialTextureOnly()
        {
            EnsureFolder(TexturesDir);
            var skins = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            GenerateAndImportSpeedometerSprites(skins);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"{{\"ok\":true,\"regenerated\":{skins.Count},\"dial\":\"{TexturesDir}/Tex_Speedo_Dial.png\",\"arc\":\"{TexturesDir}/Tex_Speedo_ArcMask.png\"}}";
        }

        private static Sprite SaveAndImportSpriteTexture(Texture2D texture, string assetPath)
        {
            byte[] pngBytes = texture.EncodeToPNG();
            File.WriteAllBytes(assetPath, pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = Vector4.zero;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = 100f;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Texture2D BuildSkinTexture(SkinSpec spec)
        {
            int size = spec.Size;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            if (spec.Style == SkinStyle.SealRing)
            {
                float center = size * 0.5f;
                float outerRadius = size * 0.42f;
                float innerRadius = size * 0.34f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) - center;
                        float dy = (y + 0.5f) - center;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);

                        float outerRingAlpha = Mathf.Clamp01(2.2f - Mathf.Abs(dist - outerRadius));
                        float innerRingAlpha = Mathf.Clamp01(1.3f - Mathf.Abs(dist - innerRadius)) * 0.75f;
                        float alpha = Mathf.Clamp01(Mathf.Max(outerRingAlpha, innerRingAlpha));
                        byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, a);
                    }
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                return texture;
            }

            if (spec.Style == SkinStyle.DashedBorder)
            {
                float center = size * 0.5f;
                float halfExtent = size * 0.5f - 1f;
                float cornerRadius = Mathf.Min(spec.Radius, halfExtent);
                const float strokeWidth = 3f;
                const float dashPeriod = 8f;
                const float dashOnLength = 4.5f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float cx = (x + 0.5f) - center;
                        float cy = (y + 0.5f) - center;
                        float qx = Mathf.Abs(cx) - (halfExtent - cornerRadius);
                        float qy = Mathf.Abs(cy) - (halfExtent - cornerRadius);
                        float dx = Mathf.Max(qx, 0f);
                        float dy = Mathf.Max(qy, 0f);
                        float sdf = Mathf.Sqrt(dx * dx + dy * dy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - cornerRadius;

                        float outerCoverage = Mathf.Clamp01(0.5f - sdf);
                        float innerCoverage = Mathf.Clamp01(0.5f - (sdf + strokeWidth));
                        float bandAlpha = Mathf.Clamp01(outerCoverage - innerCoverage);

                        float distLeft = x + 0.5f;
                        float distRight = size - (x + 0.5f);
                        float distBottom = y + 0.5f;
                        float distTop = size - (y + 0.5f);
                        float nearestEdge = Mathf.Min(
                            Mathf.Min(distLeft, distRight),
                            Mathf.Min(distBottom, distTop));
                        float edgeCoord = (nearestEdge == distLeft || nearestEdge == distRight)
                            ? y + 0.5f
                            : x + 0.5f;

                        float phase = Mathf.Repeat(edgeCoord, dashPeriod);
                        float dashCoverage = Mathf.Clamp01(dashOnLength - phase + 0.5f);

                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(bandAlpha * dashCoverage) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, a);
                    }
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                return texture;
            }

            float half = size * 0.5f - 1f;
            float radius = Mathf.Min(spec.Radius, half);

            for (int y = 0; y < size; y++)
            {
                float vNorm = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float uNorm = x / (float)(size - 1);
                    float qx = Mathf.Abs((x + 0.5f) - size * 0.5f) - (half - radius);
                    float qy = Mathf.Abs((y + 0.5f) - size * 0.5f) - (half - radius);
                    float dx = Mathf.Max(qx, 0f);
                    float dy = Mathf.Max(qy, 0f);
                    float sdf = Mathf.Sqrt(dx * dx + dy * dy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - sdf);

                    float lum = 1f;
                    if (spec.Style == SkinStyle.OutlineBorder)
                    {
                        float strokeAlpha = Mathf.Clamp01(0.5f - sdf) * Mathf.Clamp01(sdf + 2.5f);
                        byte bc = 255;
                        byte ba = (byte)Mathf.RoundToInt(strokeAlpha * 255f);
                        pixels[y * size + x] = new Color32(bc, bc, bc, ba);
                        continue;
                    }

                    if (spec.Style == SkinStyle.GraniteGrain)
                    {
                        float nFine = DeterministicNoise(x, y);
                        float edgeShade = Mathf.Clamp01(-sdf / 6f);
                        lum = Mathf.Lerp(0.95f, 1f, edgeShade) + (nFine - 0.5f) * 0.045f;
                    }
                    else if (spec.Style == SkinStyle.PaperGrain)
                    {
                        float grain = DeterministicNoise(x, y) * 0.035f;
                        float edgeShade = Mathf.Clamp01(-sdf / 10f);
                        lum = Mathf.Lerp(0.95f, 1f, edgeShade) - grain;
                    }
                    else if (spec.Style == SkinStyle.ButtonBevel)
                    {
                        lum = Mathf.Lerp(0.94f, 1f, vNorm);
                        if (vNorm > 0.88f)
                        {
                            lum = Mathf.Min(1f, lum + 0.03f);
                        }
                    }
                    else if (spec.Style == SkinStyle.LedRecessed)
                    {
                        float innerBevel = Mathf.Clamp01(-sdf / 8f);
                        lum = Mathf.Lerp(0.84f, 1f, innerBevel);
                        if (uNorm < 0.04f || uNorm > 0.96f)
                        {
                            lum *= 0.96f;
                        }
                    }

                    byte c = (byte)Mathf.RoundToInt(Mathf.Clamp01(lum) * 255f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static float DeterministicNoise(int x, int y)
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xFF) / 255f;
        }

        private static Dictionary<string, TMP_FontAsset> GenerateSdfFonts()
        {
            FontEngine.InitializeFontEngine();

            string requiredChars = BuildRequiredCharacterSet();
            const string extraChars = "\u00B7\u2014\u2192"; // middle dot, em dash, right arrow

            var fonts = new Dictionary<string, TMP_FontAsset>(StringComparer.Ordinal);

            foreach (FontSpec spec in RequiredFonts)
            {
                Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(spec.SourceTtfPath);
                if (sourceFont == null)
                {
                    Debug.LogWarning($"[CampusUiAssetPipeline] No se encontro la fuente origen '{spec.SourceTtfPath}'.");
                    continue;
                }

                TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(spec.OutputAssetPath);
                if (existing != null && (existing.atlasTexture == null || existing.material == null))
                {
                    AssetDatabase.DeleteAsset(spec.OutputAssetPath);
                    existing = null;
                }

                TMP_FontAsset fontAsset = existing;
                if (fontAsset == null)
                {
                    fontAsset = TMP_FontAsset.CreateFontAsset(
                        sourceFont,
                        60,
                        6,
                        GlyphRenderMode.SDFAA,
                        1024,
                        1024,
                        AtlasPopulationMode.Dynamic,
                        enableMultiAtlasSupport: false);

                    if (fontAsset == null)
                    {
                        Debug.LogWarning($"[CampusUiAssetPipeline] No se pudo crear TMP_FontAsset para '{spec.SourceTtfPath}'.");
                        continue;
                    }

                    string assetName = Path.GetFileNameWithoutExtension(spec.OutputAssetPath);
                    fontAsset.name = assetName;

                    fontAsset.TryAddCharacters(requiredChars, out string missing);
                    fontAsset.TryAddCharacters(extraChars, out _);
                    LogMissingCharactersIfAny(assetName, missing);

                    if (fontAsset.atlasTexture != null)
                    {
                        fontAsset.atlasTexture.name = assetName + " Atlas";
                    }

                    if (fontAsset.material != null)
                    {
                        if (fontAsset.material.shader == null)
                        {
                            fontAsset.material.shader = Shader.Find("TextMeshPro/Mobile/Distance Field")
                                ?? Shader.Find("TextMeshPro/Distance Field");
                        }

                        fontAsset.material.name = assetName + " Material";
                    }

                    AssetDatabase.CreateAsset(fontAsset, spec.OutputAssetPath);
                    if (fontAsset.atlasTexture != null)
                    {
                        AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
                    }

                    if (fontAsset.material != null)
                    {
                        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                    }
                }
                else
                {
                    fontAsset.TryAddCharacters(requiredChars, out string missing);
                    fontAsset.TryAddCharacters(extraChars, out _);
                    LogMissingCharactersIfAny(fontAsset.name, missing);
                }

                if (fontAsset.atlasTexture != null)
                {
                    EditorUtility.SetDirty(fontAsset.atlasTexture);
                }

                if (fontAsset.material != null)
                {
                    if (spec.ThemePropertyName == "ledMatrixFont")
                    {
                        ConfigureLedGlowMaterial(fontAsset.material);
                    }

                    EditorUtility.SetDirty(fontAsset.material);
                }

                EditorUtility.SetDirty(fontAsset);
                fonts[spec.ThemePropertyName] = fontAsset;
            }

            return fonts;
        }

        private static void ConfigureLedGlowMaterial(Material mat)
        {
            if (mat == null)
            {
                return;
            }

            Shader fullSdfShader = Shader.Find("TextMeshPro/Distance Field");
            if (fullSdfShader != null && mat.shader != fullSdfShader)
            {
                mat.shader = fullSdfShader;
            }

            mat.EnableKeyword("GLOW_ON");
            if (mat.HasProperty("_GlowColor"))
            {
                mat.SetColor("_GlowColor", new Color(0.9607843f, 0.6509804f, 0.1372549f, 0.70f));
            }

            if (mat.HasProperty("_GlowOffset"))
            {
                mat.SetFloat("_GlowOffset", 0f);
            }

            if (mat.HasProperty("_GlowInner"))
            {
                mat.SetFloat("_GlowInner", 0.08f);
            }

            if (mat.HasProperty("_GlowOuter"))
            {
                mat.SetFloat("_GlowOuter", 0.45f);
            }

            if (mat.HasProperty("_GlowPower"))
            {
                mat.SetFloat("_GlowPower", 0.55f);
            }
        }

        private static string BuildRequiredCharacterSet()
        {
            var sb = new StringBuilder(128);
            for (int c = 32; c <= 126; c++)
            {
                sb.Append((char)c);
            }

            sb.Append("áéíóúÁÉÍÓÚüÜñÑ¿¡€");
            return sb.ToString();
        }

        private static void LogMissingCharactersIfAny(string fontName, string missing)
        {
            if (!string.IsNullOrEmpty(missing))
            {
                Debug.Log($"[CampusUiAssetPipeline] '{fontName}' no incluye en su TTF los glifos: '{missing}'.");
            }
        }

        private static CampusUiThemeAsset CreateOrUpdateThemeAsset(
            Dictionary<string, Sprite> skins,
            Dictionary<string, TMP_FontAsset> fonts)
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<CampusUiThemeAsset>();
                theme.ResetToDefaults();
                AssetDatabase.CreateAsset(theme, ThemeAssetPath);
            }
            else
            {
                theme.ResetToDefaults();
            }

            var so = new SerializedObject(theme);

            foreach (KeyValuePair<string, TMP_FontAsset> pair in fonts)
            {
                SerializedProperty prop = so.FindProperty(pair.Key);
                if (prop != null)
                {
                    prop.objectReferenceValue = pair.Value;
                }
            }

            AssignSpriteProperty(so, "panelSkin", skins, "Tex_Panel_9Slice.png");
            AssignSpriteProperty(so, "cardSkin", skins, "Tex_Card_9Slice.png");
            AssignSpriteProperty(so, "paperSkin", skins, "Tex_Paper_9Slice.png");
            AssignSpriteProperty(so, "buttonSkin", skins, "Tex_Button_9Slice.png");
            AssignSpriteProperty(so, "outlineButtonSkin", skins, "Tex_OutlineButton_9Slice.png");
            AssignSpriteProperty(so, "pillSkin", skins, "Tex_Pill_9Slice.png");
            AssignSpriteProperty(so, "ledHousingSkin", skins, "Tex_LedHousing_9Slice.png");
            AssignSpriteProperty(so, "sealRingSprite", skins, "Tex_SealRing.png");
            AssignSpriteProperty(so, "ledDotPatternSprite", skins, "Tex_LedDotMatrix.png");
            AssignSpriteProperty(so, "dashedOutlineSkin", skins, "Tex_DashedBorder_9Slice.png");
            AssignSpriteProperty(so, "_speedoDialSprite", skins, "Tex_Speedo_Dial.png");
            AssignSpriteProperty(so, "_speedoArcSprite", skins, "Tex_Speedo_ArcMask.png");

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(theme);
            return theme;
        }

        private static void AssignSpriteProperty(
            SerializedObject so,
            string propertyName,
            Dictionary<string, Sprite> skins,
            string fileName)
        {
            if (!skins.TryGetValue(fileName, out Sprite sprite))
            {
                return;
            }

            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = sprite;
            }
        }

        public static string RegenerateGamepadSilhouetteOnly(string argsJson = null)
        {
            EnsureFolder(TexturesDir);
            Sprite sprite = GenerateAndImportGamepadSilhouetteSprite();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return sprite != null
                ? $"OK: {GamepadSilhouettePath} ({sprite.rect.width}x{sprite.rect.height})"
                : $"ERROR: Failed to generate {GamepadSilhouettePath}";
        }

        public static Sprite GenerateAndImportGamepadSilhouetteSprite()
        {
            EnsureFolder(TexturesDir);

            const int width = 512;
            const int height = 360;
            const string assetPath = GamepadSilhouettePath;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];

            Color bodyColor = new Color(0x23 / 255f, 0x21 / 255f, 0x1E / 255f, 1f);
            Color accentDarkColor = new Color(0x4A / 255f, 0x46 / 255f, 0x40 / 255f, 1f);
            Color lightControlColor = new Color(0xE5 / 255f, 0xE0 / 255f, 0xD5 / 255f, 1f);

            const float centerX = width * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);

                    // Gatillos superiores (L/R)
                    float dTriggerL = SdRoundedBox(p - new Vector2(128f, 323f), new Vector2(29f, 11f), 10f);
                    float dTriggerR = SdRoundedBox(p - new Vector2(384f, 323f), new Vector2(29f, 11f), 10f);
                    float dTriggers = Mathf.Min(dTriggerL, dTriggerR);

                    // Cuerpo principal: caja central + grips ergonómicos suavizados
                    float dCenter = SdRoundedBox(p - new Vector2(centerX, 227f), new Vector2(176f, 97f), 48f);
                    float dGripL = SdUnevenCapsule(p, new Vector2(126f, 232f), new Vector2(88f, 68f), 62f, 52f);
                    float dGripR = SdUnevenCapsule(p, new Vector2(386f, 232f), new Vector2(424f, 68f), 62f, 52f);
                    float dBody = SmoothMin(dCenter, Mathf.Min(dGripL, dGripR), 22f);

                    float aTriggers = Mathf.Clamp01(0.6f - dTriggers);
                    float aBody = Mathf.Clamp01(0.6f - dBody);
                    float outAlpha = Mathf.Max(aTriggers, aBody);

                    if (outAlpha <= 0f)
                    {
                        pixels[y * width + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col = accentDarkColor;
                    col = Color.Lerp(col, bodyColor, aBody);

                    // Cruceta izquierda (D-Pad)
                    float dDpadH = SdRoundedBox(p - new Vector2(128f, 242f), new Vector2(30f, 10f), 2f);
                    float dDpadV = SdRoundedBox(p - new Vector2(128f, 242f), new Vector2(10f, 30f), 2f);
                    float dDpad = Mathf.Min(dDpadH, dDpadV);
                    float aDpad = Mathf.Clamp01(0.6f - dDpad) * aBody;
                    col = Color.Lerp(col, lightControlColor, aDpad);

                    // Botones centrales '-' y '▶'
                    float dMinus = SdRoundedBox(p - new Vector2(222f, 256f), new Vector2(13f, 5f), 2.5f);
                    float dPlay = SdTriangleRight(p - new Vector2(292f, 256f), 24f, 20f) - 1.5f;
                    float dCenterBtns = Mathf.Min(dMinus, dPlay);
                    float aCenterBtns = Mathf.Clamp01(0.6f - dCenterBtns) * aBody;
                    col = Color.Lerp(col, lightControlColor, aCenterBtns);

                    // 4 botones en rombo (derecha)
                    float dBtnN = Vector2.Distance(p, new Vector2(382f, 276f)) - 15.5f;
                    float dBtnS = Vector2.Distance(p, new Vector2(382f, 208f)) - 15.5f;
                    float dBtnW = Vector2.Distance(p, new Vector2(348f, 242f)) - 15.5f;
                    float dBtnE = Vector2.Distance(p, new Vector2(416f, 242f)) - 15.5f;
                    float dFaceBtns = Mathf.Min(Mathf.Min(dBtnN, dBtnS), Mathf.Min(dBtnW, dBtnE));
                    float aFaceBtns = Mathf.Clamp01(0.6f - dFaceBtns) * aBody;
                    col = Color.Lerp(col, lightControlColor, aFaceBtns);

                    // 2 sticks inferiores (aro oscuro + centro claro)
                    float dStickL = Vector2.Distance(p, new Vector2(192f, 166f));
                    float dStickR = Vector2.Distance(p, new Vector2(320f, 166f));
                    float dStickMin = Mathf.Min(dStickL, dStickR);
                    float aStickRing = Mathf.Clamp01(0.6f - (dStickMin - 31f)) * aBody;
                    float aStickCap = Mathf.Clamp01(0.6f - (dStickMin - 18.5f)) * aBody;
                    col = Color.Lerp(col, accentDarkColor, aStickRing);
                    col = Color.Lerp(col, lightControlColor, aStickCap);

                    col.a = outAlpha;
                    pixels[y * width + x] = (Color32)col;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            byte[] pngBytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);

            File.WriteAllBytes(assetPath, pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = Vector4.zero;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = 100f;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static float SdRoundedBox(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize + new Vector2(radius, radius);
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + Vector2.Max(q, Vector2.zero).magnitude - radius;
        }

        private static float SdUnevenCapsule(Vector2 p, Vector2 pa, Vector2 pb, float r1, float r2)
        {
            Vector2 ba = pb - pa;
            float l2 = Vector2.Dot(ba, ba);
            if (l2 < 1e-5f)
            {
                return Vector2.Distance(p, pa) - Mathf.Max(r1, r2);
            }

            float rr = r1 - r2;
            float a2 = l2 - rr * rr;
            float il2 = 1f / l2;

            Vector2 paP = p - pa;
            float y = Vector2.Dot(paP, ba);
            float z = y - l2;
            Vector2 xVec = paP * l2 - ba * y;
            float x2 = Vector2.Dot(xVec, xVec);
            float y2 = y * y * l2;
            float z2 = z * z * l2;

            float k = Mathf.Sign(rr) * rr * rr * x2;
            if (Mathf.Sign(z) * a2 * z2 > k)
            {
                return Mathf.Sqrt(x2 + z2) * il2 - r2;
            }
            if (Mathf.Sign(y) * a2 * y2 < k)
            {
                return Mathf.Sqrt(x2 + y2) * il2 - r1;
            }
            return (Mathf.Sqrt(x2 * a2 * il2) + y * rr) * il2 - r1;
        }

        private static float SdTriangleRight(Vector2 p, float width, float height)
        {
            Vector2 a = new Vector2(-width * 0.5f, -height * 0.5f);
            Vector2 b = new Vector2(width * 0.5f, 0f);
            Vector2 c = new Vector2(-width * 0.5f, height * 0.5f);

            Vector2 e0 = b - a, v0 = p - a;
            Vector2 e1 = c - b, v1 = p - b;
            Vector2 e2 = a - c, v2 = p - c;

            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));

            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));

            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static void EnsureFolder(string folderPath)
        {
            string normalized = NormalizeAssetPath(folderPath).TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static string NormalizeAssetPath(string path)
        {
            return path.Replace('\\', '/');
        }
    }
}
