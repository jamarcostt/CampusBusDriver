using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Environment;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Factoría compartida de Editor para el acabado visual estilizado (Phase 2):
    /// perfiles URP Volume sin SSAO, materiales StylizedFlatLit / Skybox / Cristal,
    /// helpers de cámara y la jerarquía procedural detallada del autobús compartida
    /// entre <see cref="MainMenuSceneBuilder"/> y <see cref="CaceresSceneBuilder"/>.
    /// </summary>
    public static class CampusVisualEnvironmentFactory
    {
        public const string SettingsDir = "Assets/Settings";
        public const string GarageVolumeProfilePath = "Assets/Settings/GarageVolumeProfile.asset";
        public const string CaceresVolumeProfilePath = "Assets/Settings/CaceresVolumeProfile.asset";

        public const string EnvironmentMaterialsDir = "Assets/Materials/Environment";
        public const string GarageMaterialsDir = "Assets/Materials/Garage";
        public const string BusMaterialsDir = "Assets/Materials/Bus";

        public const string CaceresSkyboxMaterialPath = "Assets/Materials/Environment/Mat_Caceres_Skybox.mat";
        public const string BusGlassMaterialPath = "Assets/Materials/Bus/Mat_Bus_Glass.mat";
        public const string StreetLampEmissiveMaterialPath = "Assets/Materials/Environment/Mat_StreetLamp_Emissive.mat";
        public const string StreetLampGroundGlowTexturePath = "Assets/Materials/Environment/Tex_StreetLamp_Glow.png";
        public const string StreetLampGroundGlowMaterialPath = "Assets/Materials/Environment/Mat_StreetLamp_GroundGlow.mat";

        public const string StylizedLitShaderName = "CampusBusDriver/StylizedFlatLit";
        public const string CaceresSkyboxShaderName = "CampusBusDriver/CaceresGradientSkybox";

        /// <summary>Color de horizonte compartido entre el skybox de Cáceres y la niebla lineal.</summary>
        public static readonly Color CaceresHorizonColor = new Color(0.92f, 0.85f, 0.72f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int FlatShadingId = Shader.PropertyToID("_FlatShading");
        private static readonly int ToonThresholdId = Shader.PropertyToID("_ToonThreshold");
        private static readonly int ToonSmoothnessId = Shader.PropertyToID("_ToonSmoothness");
        private static readonly int SpecularStrengthId = Shader.PropertyToID("_SpecularStrength");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int HeightGradStrengthId = Shader.PropertyToID("_HeightGradStrength");
        private static readonly int UseObjectSpaceHeightId = Shader.PropertyToID("_UseObjectSpaceHeight");
        private static readonly int HeightMinId = Shader.PropertyToID("_HeightMin");
        private static readonly int HeightMaxId = Shader.PropertyToID("_HeightMax");
        private static readonly int HeightBottomColorId = Shader.PropertyToID("_HeightBottomColor");
        private static readonly int HeightTopColorId = Shader.PropertyToID("_HeightTopColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// Parámetros de configuración para materiales basados en <c>CampusBusDriver/StylizedFlatLit</c>.
        /// </summary>
        public struct StylizedMaterialConfig
        {
            public Color BaseColor;
            public Color ShadowTint;
            public float FlatShading;
            public float ToonThreshold;
            public float ToonSmoothness;
            public float SpecularStrength;
            public float Smoothness;
            public float RimStrength;
            public Color RimColor;
            public float HeightGradStrength;
            public bool UseObjectSpaceHeight;
            public float HeightMin;
            public float HeightMax;
            public Color HeightBottomColor;
            public Color HeightTopColor;
            public Color EmissionColor;

            public static StylizedMaterialConfig CreateDefault(Color baseColor)
            {
                return new StylizedMaterialConfig
                {
                    BaseColor = baseColor,
                    ShadowTint = new Color(0.42f, 0.39f, 0.40f, 1f),
                    FlatShading = 0.88f,
                    ToonThreshold = 0.12f,
                    ToonSmoothness = 0.14f,
                    SpecularStrength = 0.08f,
                    Smoothness = 24f,
                    RimStrength = 0.10f,
                    RimColor = new Color(1.0f, 0.94f, 0.82f, 1f),
                    HeightGradStrength = 0f,
                    UseObjectSpaceHeight = false,
                    HeightMin = 0f,
                    HeightMax = 25f,
                    HeightBottomColor = new Color(0.68f, 0.62f, 0.54f, 1f),
                    HeightTopColor = new Color(1.08f, 1.05f, 1.00f, 1f),
                    EmissionColor = Color.black
                };
            }
        }

        /// <summary>
        /// Conjunto de materiales reutilizables del autobús detallado.
        /// </summary>
        public sealed class BusMaterialSet
        {
            public Material Body;
            public Material Accent;
            public Material Glass;
            public Material DarkTrim;
            public Material Interior;
            public Material SeatFabric;
            public Material Tire;
            public Material Rim;
            public Material HeadlightEmissive;
            public Material TaillightEmissive;
            public Material AmberEmissive;
            public Material Plate;
            public Material RoofAcBody;
            public Material DoorIndicator;
        }

        /// <summary>
        /// Referencias devueltas al construir la jerarquía visual del autobús.
        /// </summary>
        public sealed class BusVisualBuildResult
        {
            public GameObject VisualChassis;
            public Renderer[] PaintRenderers;
            public Renderer[] SecondaryPaintRenderers;
            public Transform FrontDoorPanel;
            public Transform RearDoorPanel;
            public Renderer DoorIndicatorRenderer;
            public Transform AccessoryMount;
            public Transform WheelFL;
            public Transform WheelFR;
            public Transform WheelRL;
            public Transform WheelRR;
        }

        public static VolumeProfile GetOrCreateGarageVolumeProfile()
        {
            return GetOrCreateVolumeProfile(
                GarageVolumeProfilePath,
                bloomThreshold: 0.95f,
                bloomIntensity: 0.28f,
                bloomScatter: 0.55f,
                postExposure: 0.05f,
                contrast: 8f,
                colorFilter: new Color(1.0f, 0.985f, 0.955f, 1f),
                saturation: 8f,
                vignetteIntensity: 0.16f,
                vignetteSmoothness: 0.35f);
        }

        public static VolumeProfile GetOrCreateCaceresVolumeProfile()
        {
            return GetOrCreateVolumeProfile(
                CaceresVolumeProfilePath,
                bloomThreshold: 1.0f,
                bloomIntensity: 0.22f,
                bloomScatter: 0.52f,
                postExposure: 0.08f,
                contrast: 10f,
                colorFilter: new Color(1.0f, 0.98f, 0.94f, 1f),
                saturation: 10f,
                vignetteIntensity: 0.12f,
                vignetteSmoothness: 0.32f);
        }

        private static VolumeProfile GetOrCreateVolumeProfile(
            string assetPath,
            float bloomThreshold,
            float bloomIntensity,
            float bloomScatter,
            float postExposure,
            float contrast,
            Color colorFilter,
            float saturation,
            float vignetteIntensity,
            float vignetteSmoothness)
        {
            EnsureDirectoryExists(Path.GetDirectoryName(assetPath));

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(assetPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, assetPath);
            }

            // Garantiza que NO exista Ambient Occlusion / SSAO ni componentes ajenos en el perfil
            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                VolumeComponent comp = profile.components[i];
                if (comp == null)
                {
                    profile.components.RemoveAt(i);
                    continue;
                }

                bool isAllowed =
                    comp is Tonemapping ||
                    comp is Bloom ||
                    comp is ColorAdjustments ||
                    comp is Vignette;

                if (!isAllowed)
                {
                    profile.components.RemoveAt(i);
                    if (AssetDatabase.Contains(comp))
                    {
                        AssetDatabase.RemoveObjectFromAsset(comp);
                    }
                    UnityEngine.Object.DestroyImmediate(comp);
                }
            }

            Tonemapping tonemapping = GetOrAddVolumeComponent<Tonemapping>(profile);
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);
            EditorUtility.SetDirty(tonemapping);

            Bloom bloom = GetOrAddVolumeComponent<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.Override(bloomThreshold);
            bloom.intensity.Override(bloomIntensity);
            bloom.scatter.Override(bloomScatter);
            bloom.highQualityFiltering.Override(false);
            EditorUtility.SetDirty(bloom);

            ColorAdjustments colorAdjustments = GetOrAddVolumeComponent<ColorAdjustments>(profile);
            colorAdjustments.active = true;
            colorAdjustments.postExposure.Override(postExposure);
            colorAdjustments.contrast.Override(contrast);
            colorAdjustments.colorFilter.Override(colorFilter);
            colorAdjustments.saturation.Override(saturation);
            EditorUtility.SetDirty(colorAdjustments);

            Vignette vignette = GetOrAddVolumeComponent<Vignette>(profile);
            vignette.active = true;
            vignette.color.Override(new Color(0.08f, 0.06f, 0.05f, 1f));
            vignette.intensity.Override(vignetteIntensity);
            vignette.smoothness.Override(vignetteSmoothness);
            vignette.rounded.Override(false);
            EditorUtility.SetDirty(vignette);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T GetOrAddVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component) || component == null)
            {
                component = profile.Add<T>(true);
            }

            component.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            if (!AssetDatabase.Contains(component))
            {
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            return component;
        }

        /// <summary>
        /// Crea un GameObject con un <see cref="Volume"/> global enlazado al perfil indicado.
        /// </summary>
        public static Volume CreatePostProcessVolume(string name, VolumeProfile profile)
        {
            GameObject volumeGo = new GameObject(string.IsNullOrEmpty(name) ? "PostProcessVolume" : name);
            Volume volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            return volume;
        }

        /// <summary>
        /// Habilita el post-procesado URP en la cámara indicada.
        /// </summary>
        public static void EnableCameraPostProcessing(Camera cam)
        {
            if (cam == null)
            {
                return;
            }

            UniversalAdditionalCameraData cameraData = cam.GetUniversalAdditionalCameraData();
            if (cameraData != null)
            {
                cameraData.renderPostProcessing = true;
            }
        }

        /// <summary>
        /// Crea o actualiza el material del skybox degradado de Cáceres.
        /// </summary>
        public static Material GetOrCreateCaceresSkyboxMaterial()
        {
            EnsureDirectoryExists(EnvironmentMaterialsDir);
            Shader skyboxShader = Shader.Find(CaceresSkyboxShaderName)
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Hidden/InternalErrorShader");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaceresSkyboxMaterialPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(skyboxShader) { name = "Mat_Caceres_Skybox" };
            }
            else if (skyboxShader != null && mat.shader != skyboxShader)
            {
                mat.shader = skyboxShader;
            }

            if (mat.HasProperty("_ZenithColor")) mat.SetColor("_ZenithColor", new Color(0.29f, 0.49f, 0.72f, 1f));
            if (mat.HasProperty("_HorizonColor")) mat.SetColor("_HorizonColor", CaceresHorizonColor);
            if (mat.HasProperty("_NadirColor")) mat.SetColor("_NadirColor", new Color(0.32f, 0.29f, 0.25f, 1f));
            if (mat.HasProperty("_HorizonSharpness")) mat.SetFloat("_HorizonSharpness", 4.2f);
            if (mat.HasProperty("_SunColor")) mat.SetColor("_SunColor", new Color(1.0f, 0.92f, 0.74f, 1f));
            if (mat.HasProperty("_SunGlowSize")) mat.SetFloat("_SunGlowSize", 20f);
            if (mat.HasProperty("_SunIntensity")) mat.SetFloat("_SunIntensity", 0.48f);

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, CaceresSkyboxMaterialPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        /// <summary>
        /// Crea o actualiza un material real en disco usando <c>CampusBusDriver/StylizedFlatLit</c>.
        /// </summary>
        public static Material GetOrCreateStylizedMaterial(string directory, string name, Color baseColor)
        {
            return GetOrCreateStylizedMaterial(directory, name, StylizedMaterialConfig.CreateDefault(baseColor));
        }

        /// <summary>
        /// Crea o actualiza un material real en disco usando <c>CampusBusDriver/StylizedFlatLit</c> con configuración completa.
        /// </summary>
        public static Material GetOrCreateStylizedMaterial(string directory, string name, StylizedMaterialConfig config)
        {
            EnsureDirectoryExists(directory);
            string assetPath = $"{directory}/{name}.mat";

            Shader stylizedShader = Shader.Find(StylizedLitShaderName)
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Hidden/InternalErrorShader");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(stylizedShader) { name = name };
            }
            else if (stylizedShader != null && mat.shader != stylizedShader)
            {
                mat.shader = stylizedShader;
            }

            ApplyStylizedProperties(mat, config);

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static void ApplyStylizedProperties(Material mat, StylizedMaterialConfig config)
        {
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, config.BaseColor);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, config.BaseColor);
            if (mat.HasProperty(ShadowTintId)) mat.SetColor(ShadowTintId, config.ShadowTint);
            if (mat.HasProperty(FlatShadingId)) mat.SetFloat(FlatShadingId, config.FlatShading);
            if (mat.HasProperty(ToonThresholdId)) mat.SetFloat(ToonThresholdId, config.ToonThreshold);
            if (mat.HasProperty(ToonSmoothnessId)) mat.SetFloat(ToonSmoothnessId, config.ToonSmoothness);
            if (mat.HasProperty(SpecularStrengthId)) mat.SetFloat(SpecularStrengthId, config.SpecularStrength);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, config.Smoothness);
            if (mat.HasProperty(RimStrengthId)) mat.SetFloat(RimStrengthId, config.RimStrength);
            if (mat.HasProperty(RimColorId)) mat.SetColor(RimColorId, config.RimColor);
            if (mat.HasProperty(HeightGradStrengthId)) mat.SetFloat(HeightGradStrengthId, config.HeightGradStrength);
            if (mat.HasProperty(UseObjectSpaceHeightId)) mat.SetFloat(UseObjectSpaceHeightId, config.UseObjectSpaceHeight ? 1f : 0f);
            if (mat.HasProperty(HeightMinId)) mat.SetFloat(HeightMinId, config.HeightMin);
            if (mat.HasProperty(HeightMaxId)) mat.SetFloat(HeightMaxId, config.HeightMax);
            if (mat.HasProperty(HeightBottomColorId)) mat.SetColor(HeightBottomColorId, config.HeightBottomColor);
            if (mat.HasProperty(HeightTopColorId)) mat.SetColor(HeightTopColorId, config.HeightTopColor);
            if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, config.EmissionColor);
        }

        /// <summary>
        /// Crea o actualiza <c>Assets/Materials/Bus/Mat_Bus_Glass.mat</c> con URP Lit Transparent real.
        /// </summary>
        public static Material GetOrCreateBusGlassMaterial()
        {
            EnsureDirectoryExists(BusMaterialsDir);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Hidden/InternalErrorShader");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(BusGlassMaterialPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(urpLit) { name = "Mat_Bus_Glass" };
            }
            else if (urpLit != null && mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            Color glassTint = new Color(0.16f, 0.28f, 0.34f, 0.54f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", glassTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", glassTint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.12f);

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHATEST_ON");

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, BusGlassMaterialPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        /// <summary>
        /// Garantiza todos los materiales del autobús en <c>Assets/Materials/Bus/</c>.
        /// </summary>
        public static BusMaterialSet EnsureBusMaterials()
        {
            var bodyCfg = StylizedMaterialConfig.CreateDefault(new Color32(0x2A, 0x7B, 0x50, 255));
            bodyCfg.ShadowTint = new Color(0.38f, 0.42f, 0.40f, 1f);
            bodyCfg.FlatShading = 0.85f;
            bodyCfg.SpecularStrength = 0.16f;
            bodyCfg.Smoothness = 36f;
            bodyCfg.RimStrength = 0.14f;

            var accentCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xED, 0xE6, 0xD6, 255));
            accentCfg.SpecularStrength = 0.14f;
            accentCfg.Smoothness = 30f;

            var darkTrimCfg = StylizedMaterialConfig.CreateDefault(new Color32(0x22, 0x21, 0x20, 255));
            darkTrimCfg.ShadowTint = new Color(0.32f, 0.32f, 0.34f, 1f);
            darkTrimCfg.SpecularStrength = 0.10f;
            darkTrimCfg.RimStrength = 0.06f;

            var interiorCfg = StylizedMaterialConfig.CreateDefault(new Color32(0x36, 0x33, 0x30, 255));
            interiorCfg.SpecularStrength = 0.03f;
            interiorCfg.RimStrength = 0.02f;

            var seatCfg = StylizedMaterialConfig.CreateDefault(new Color32(0x34, 0x57, 0x4A, 255));
            seatCfg.SpecularStrength = 0.04f;
            seatCfg.RimStrength = 0.05f;

            var tireCfg = StylizedMaterialConfig.CreateDefault(new Color32(0x1A, 0x1A, 0x1B, 255));
            tireCfg.ShadowTint = new Color(0.28f, 0.28f, 0.30f, 1f);
            tireCfg.SpecularStrength = 0.04f;
            tireCfg.RimStrength = 0.05f;

            var rimCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xC4, 0xC8, 0xCC, 255));
            rimCfg.FlatShading = 0.55f;
            rimCfg.SpecularStrength = 0.55f;
            rimCfg.Smoothness = 48f;
            rimCfg.RimStrength = 0.16f;

            var headlightCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xFF, 0xF5, 0xDC, 255));
            headlightCfg.EmissionColor = new Color(2.4f, 2.15f, 1.65f, 1f);
            headlightCfg.SpecularStrength = 0.35f;

            var taillightCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xB8, 0x22, 0x22, 255));
            taillightCfg.EmissionColor = new Color(2.2f, 0.25f, 0.20f, 1f);

            var amberCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xF5, 0xA6, 0x23, 255));
            amberCfg.EmissionColor = new Color(2.1f, 1.25f, 0.15f, 1f);

            var plateCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xEA, 0xE8, 0xE0, 255));
            plateCfg.SpecularStrength = 0.06f;

            var acCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xDC, 0xD7, 0xCD, 255));
            acCfg.SpecularStrength = 0.10f;

            var indicatorCfg = StylizedMaterialConfig.CreateDefault(new Color32(0xE8, 0x28, 0x28, 255));
            indicatorCfg.EmissionColor = new Color(0.35f, 0.12f, 0.10f, 1f);

            return new BusMaterialSet
            {
                Body = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Body", bodyCfg),
                Accent = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Accent", accentCfg),
                Glass = GetOrCreateBusGlassMaterial(),
                DarkTrim = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_DarkTrim", darkTrimCfg),
                Interior = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Interior", interiorCfg),
                SeatFabric = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_SeatFabric", seatCfg),
                Tire = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Tire", tireCfg),
                Rim = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Rim", rimCfg),
                HeadlightEmissive = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Headlight_Emissive", headlightCfg),
                TaillightEmissive = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Taillight_Emissive", taillightCfg),
                AmberEmissive = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Amber_Emissive", amberCfg),
                Plate = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_Plate", plateCfg),
                RoofAcBody = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_RoofAc", acCfg),
                DoorIndicator = GetOrCreateStylizedMaterial(BusMaterialsDir, "Mat_Bus_DoorIndicator", indicatorCfg)
            };
        }

        /// <summary>
        /// Construye la jerarquía visual detallada del autobús dentro del volumen 2.05 x 2.45 x 8.20,
        /// compartida por el garaje del menú y la escena de conducción de Cáceres.
        /// Todas las primitivas visuales carecen de Collider para no alterar físicas ni conteos de escena.
        /// </summary>
        public static BusVisualBuildResult BuildBusVisualHierarchy(
            Transform busRoot,
            BusMaterialSet materials,
            Transform existingWheelFL = null,
            Transform existingWheelFR = null,
            Transform existingWheelRL = null,
            Transform existingWheelRR = null)
        {
            if (busRoot == null)
            {
                throw new ArgumentNullException(nameof(busRoot));
            }

            if (materials == null)
            {
                materials = EnsureBusMaterials();
            }

            var primaryPaintRenderers = new List<Renderer>(12);
            var secondaryPaintRenderers = new List<Renderer>(8);

            // 1. Chasis inferior hasta la cintura (obligatorio como índice [0] de _paintRenderers)
            GameObject visualChassis = CreateVisualPart(
                busRoot, "VisualChassis", PrimitiveType.Cube,
                new Vector3(0f, 0.82f, 0f), new Vector3(2.05f, 1.22f, 8.20f), materials.Body);
            primaryPaintRenderers.Add(visualChassis.GetComponent<Renderer>());

            // 2. Techo, cabeceros y pilares que enmarcan la zona acristalada
            GameObject roofDeck = CreateVisualPart(
                busRoot, "RoofDeck", PrimitiveType.Cube,
                new Vector3(0f, 2.45f, 0f), new Vector3(2.05f, 0.18f, 8.20f), materials.Body);
            primaryPaintRenderers.Add(roofDeck.GetComponent<Renderer>());

            GameObject frontHeader = CreateVisualPart(
                busRoot, "FrontHeaderPanel", PrimitiveType.Cube,
                new Vector3(0f, 2.26f, 4.05f), new Vector3(2.04f, 0.22f, 0.10f), materials.Body);
            primaryPaintRenderers.Add(frontHeader.GetComponent<Renderer>());

            GameObject rearHeader = CreateVisualPart(
                busRoot, "RearHeaderPanel", PrimitiveType.Cube,
                new Vector3(0f, 2.26f, -4.05f), new Vector3(2.04f, 0.22f, 0.10f), materials.Body);
            primaryPaintRenderers.Add(rearHeader.GetComponent<Renderer>());

            string[] pillarNames = { "Pillar_FL", "Pillar_FR", "Pillar_ML", "Pillar_MR", "Pillar_RL", "Pillar_RR" };
            Vector3[] pillarPositions =
            {
                new Vector3(-0.985f, 1.895f, 4.02f),
                new Vector3( 0.985f, 1.895f, 4.02f),
                new Vector3(-0.985f, 1.895f, 0.25f),
                new Vector3( 0.985f, 1.895f, 0.25f),
                new Vector3(-0.985f, 1.895f,-4.00f),
                new Vector3( 0.985f, 1.895f,-4.00f)
            };
            Vector3[] pillarScales =
            {
                new Vector3(0.08f, 0.93f, 0.16f),
                new Vector3(0.08f, 0.93f, 0.16f),
                new Vector3(0.08f, 0.93f, 0.22f),
                new Vector3(0.08f, 0.93f, 0.22f),
                new Vector3(0.08f, 0.93f, 0.20f),
                new Vector3(0.08f, 0.93f, 0.20f)
            };

            for (int i = 0; i < pillarNames.Length; i++)
            {
                GameObject pillar = CreateVisualPart(
                    busRoot, pillarNames[i], PrimitiveType.Cube,
                    pillarPositions[i], pillarScales[i], materials.Body);
                primaryPaintRenderers.Add(pillar.GetComponent<Renderer>());
            }

            // Montantes oscuros intermedios en las ventanas laterales
            CreateVisualPart(busRoot, "WindowMullion_L1", PrimitiveType.Cube,
                new Vector3(-1.002f, 1.895f, 2.15f), new Vector3(0.05f, 0.91f, 0.08f), materials.DarkTrim);
            CreateVisualPart(busRoot, "WindowMullion_L2", PrimitiveType.Cube,
                new Vector3(-1.002f, 1.895f, -1.88f), new Vector3(0.05f, 0.91f, 0.08f), materials.DarkTrim);
            CreateVisualPart(busRoot, "WindowMullion_R1", PrimitiveType.Cube,
                new Vector3(1.002f, 1.895f, -0.59f), new Vector3(0.05f, 0.91f, 0.08f), materials.DarkTrim);

            // 3. Franjas secundarias (_secondaryPaintRenderers)
            secondaryPaintRenderers.Add(CreateVisualPart(
                busRoot, "AccentStripe_Left", PrimitiveType.Cube,
                new Vector3(-1.030f, 1.33f, 0f), new Vector3(0.015f, 0.14f, 8.16f), materials.Accent).GetComponent<Renderer>());
            secondaryPaintRenderers.Add(CreateVisualPart(
                busRoot, "AccentStripe_Right_Front", PrimitiveType.Cube,
                new Vector3(1.029f, 1.33f, 3.58f), new Vector3(0.012f, 0.14f, 1.00f), materials.Accent).GetComponent<Renderer>());
            secondaryPaintRenderers.Add(CreateVisualPart(
                busRoot, "AccentStripe_Right_Mid", PrimitiveType.Cube,
                new Vector3(1.029f, 1.33f, 0.40f), new Vector3(0.012f, 0.14f, 3.44f), materials.Accent).GetComponent<Renderer>());
            secondaryPaintRenderers.Add(CreateVisualPart(
                busRoot, "AccentStripe_Right_Rear", PrimitiveType.Cube,
                new Vector3(1.029f, 1.33f, -3.18f), new Vector3(0.012f, 0.14f, 1.80f), materials.Accent).GetComponent<Renderer>());
            secondaryPaintRenderers.Add(CreateVisualPart(
                busRoot, "AccentStripe_Front", PrimitiveType.Cube,
                new Vector3(0f, 1.24f, 4.108f), new Vector3(1.96f, 0.16f, 0.018f), materials.Accent).GetComponent<Renderer>());
            secondaryPaintRenderers.Add(CreateVisualPart(
                busRoot, "AccentStripe_Rear", PrimitiveType.Cube,
                new Vector3(0f, 1.33f, -4.108f), new Vector3(1.96f, 0.14f, 0.018f), materials.Accent).GetComponent<Renderer>());

            // 4. Interior estilizado visible a través del acristalamiento
            Transform interiorRoot = new GameObject("Interior").transform;
            interiorRoot.SetParent(busRoot, false);

            CreateVisualPart(interiorRoot, "InteriorFloor", PrimitiveType.Cube,
                new Vector3(0f, 1.435f, 0f), new Vector3(1.92f, 0.02f, 7.90f), materials.Interior, castShadows: false);
            CreateVisualPart(interiorRoot, "Driver_Dashboard", PrimitiveType.Cube,
                new Vector3(-0.38f, 1.56f, 3.74f), new Vector3(1.05f, 0.24f, 0.42f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(interiorRoot, "Driver_InstrumentHood", PrimitiveType.Cube,
                new Vector3(-0.52f, 1.70f, 3.76f), new Vector3(0.48f, 0.09f, 0.24f), materials.DarkTrim, castShadows: false);

            GameObject steeringColumn = CreateVisualPart(interiorRoot, "Driver_SteeringColumn", PrimitiveType.Cylinder,
                new Vector3(-0.52f, 1.66f, 3.56f), new Vector3(0.06f, 0.24f, 0.06f), materials.DarkTrim, castShadows: false);
            steeringColumn.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);

            GameObject steeringWheel = CreateVisualPart(interiorRoot, "Driver_SteeringWheel", PrimitiveType.Cylinder,
                new Vector3(-0.52f, 1.79f, 3.45f), new Vector3(0.38f, 0.025f, 0.38f), materials.DarkTrim, castShadows: false);
            steeringWheel.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);

            CreateVisualPart(interiorRoot, "Driver_SeatBack", PrimitiveType.Cube,
                new Vector3(-0.52f, 1.72f, 3.04f), new Vector3(0.44f, 0.56f, 0.10f), materials.SeatFabric, castShadows: false);

            float[] leftSeatZ = { 2.05f, 1.05f, 0.05f, -1.15f, -2.35f, -3.45f };
            for (int i = 0; i < leftSeatZ.Length; i++)
            {
                CreatePassengerSeat(interiorRoot, $"PassengerSeat_L{i + 1}", new Vector3(-0.62f, 1.44f, leftSeatZ[i]), materials);
            }

            float[] rightSeatZ = { 1.35f, 0.35f, -0.65f, -2.95f };
            for (int i = 0; i < rightSeatZ.Length; i++)
            {
                CreatePassengerSeat(interiorRoot, $"PassengerSeat_R{i + 1}", new Vector3(0.62f, 1.44f, rightSeatZ[i]), materials);
            }

            // 5. Cristales transparentes (parabrisas, luna trasera y paños laterales)
            CreateVisualPart(busRoot, "FrontWindshield", PrimitiveType.Cube,
                new Vector3(0f, 1.79f, 4.04f), new Vector3(1.88f, 0.72f, 0.04f), materials.Glass, castShadows: false);
            CreateVisualPart(busRoot, "RearWindow", PrimitiveType.Cube,
                new Vector3(0f, 1.79f, -4.04f), new Vector3(1.88f, 0.72f, 0.04f), materials.Glass, castShadows: false);

            CreateVisualPart(busRoot, "LeftWindow_Front", PrimitiveType.Cube,
                new Vector3(-1.005f, 1.895f, 2.15f), new Vector3(0.03f, 0.91f, 3.58f), materials.Glass, castShadows: false);
            CreateVisualPart(busRoot, "LeftWindow_Rear", PrimitiveType.Cube,
                new Vector3(-1.005f, 1.895f, -1.88f), new Vector3(0.03f, 0.91f, 4.04f), materials.Glass, castShadows: false);

            CreateVisualPart(busRoot, "RightWindow_Front", PrimitiveType.Cube,
                new Vector3(1.005f, 1.895f, 3.51f), new Vector3(0.03f, 0.91f, 0.86f), materials.Glass, castShadows: false);
            CreateVisualPart(busRoot, "RightWindow_MidA", PrimitiveType.Cube,
                new Vector3(1.005f, 1.895f, 1.24f), new Vector3(0.03f, 0.91f, 1.76f), materials.Glass, castShadows: false);
            CreateVisualPart(busRoot, "RightWindow_MidB", PrimitiveType.Cube,
                new Vector3(1.005f, 1.895f, -0.59f), new Vector3(0.03f, 0.91f, 1.46f), materials.Glass, castShadows: false);
            CreateVisualPart(busRoot, "RightWindow_Rear", PrimitiveType.Cube,
                new Vector3(1.005f, 1.895f, -3.09f), new Vector3(0.03f, 0.91f, 1.62f), materials.Glass, castShadows: false);

            // 6. Puertas deslizantes con cristal hijo + indicador luminoso
            Transform frontDoorPanel = CreateDoorPanelWithGlass(busRoot, "FrontDoorPanel", new Vector3(1.035f, 1.25f, 2.60f), materials);
            Transform rearDoorPanel = CreateDoorPanelWithGlass(busRoot, "RearDoorPanel", new Vector3(1.035f, 1.25f, -1.80f), materials);

            GameObject doorIndicator = CreateVisualPart(
                busRoot, "DoorIndicatorLight", PrimitiveType.Sphere,
                new Vector3(1.07f, 2.38f, 2.60f), new Vector3(0.22f, 0.22f, 0.22f), materials.DoorIndicator, castShadows: false);
            Renderer doorIndicatorRenderer = doorIndicator.GetComponent<Renderer>();

            // 7. Detalles exteriores: parachoques, matrículas, LED frontal, A/C techo, faros, pilotos y espejos
            CreateVisualPart(busRoot, "FrontBumper", PrimitiveType.Cube,
                new Vector3(0f, 0.34f, 4.11f), new Vector3(2.06f, 0.24f, 0.10f), materials.DarkTrim);
            CreateVisualPart(busRoot, "RearBumper", PrimitiveType.Cube,
                new Vector3(0f, 0.34f, -4.11f), new Vector3(2.06f, 0.24f, 0.10f), materials.DarkTrim);

            CreateVisualPart(busRoot, "FrontPlate", PrimitiveType.Cube,
                new Vector3(0f, 0.35f, 4.165f), new Vector3(0.52f, 0.12f, 0.015f), materials.Plate, castShadows: false);
            CreateVisualPart(busRoot, "RearPlate", PrimitiveType.Cube,
                new Vector3(0f, 0.54f, -4.115f), new Vector3(0.52f, 0.12f, 0.015f), materials.Plate, castShadows: false);

            CreateVisualPart(busRoot, "FrontLedHousing", PrimitiveType.Cube,
                new Vector3(0f, 2.26f, 4.102f), new Vector3(1.38f, 0.16f, 0.025f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(busRoot, "FrontLedAmberStrip", PrimitiveType.Cube,
                new Vector3(0f, 2.26f, 4.116f), new Vector3(1.26f, 0.10f, 0.01f), materials.AmberEmissive, castShadows: false);

            CreateVisualPart(busRoot, "RoofAcUnit", PrimitiveType.Cube,
                new Vector3(0f, 2.59f, -0.35f), new Vector3(1.38f, 0.12f, 2.20f), materials.RoofAcBody);
            CreateVisualPart(busRoot, "RoofAcGrille_Front", PrimitiveType.Cube,
                new Vector3(0f, 2.652f, 0.20f), new Vector3(1.06f, 0.02f, 0.72f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(busRoot, "RoofAcGrille_Rear", PrimitiveType.Cube,
                new Vector3(0f, 2.652f, -0.90f), new Vector3(1.06f, 0.02f, 0.72f), materials.DarkTrim, castShadows: false);

            // Faros e intermitentes delanteros
            CreateVisualPart(busRoot, "Headlight_L", PrimitiveType.Cube,
                new Vector3(-0.76f, 0.56f, 4.108f), new Vector3(0.28f, 0.16f, 0.03f), materials.HeadlightEmissive, castShadows: false);
            CreateVisualPart(busRoot, "Headlight_R", PrimitiveType.Cube,
                new Vector3( 0.76f, 0.56f, 4.108f), new Vector3(0.28f, 0.16f, 0.03f), materials.HeadlightEmissive, castShadows: false);
            CreateVisualPart(busRoot, "TurnSignal_FL", PrimitiveType.Cube,
                new Vector3(-0.95f, 0.56f, 4.108f), new Vector3(0.10f, 0.14f, 0.03f), materials.AmberEmissive, castShadows: false);
            CreateVisualPart(busRoot, "TurnSignal_FR", PrimitiveType.Cube,
                new Vector3( 0.95f, 0.56f, 4.108f), new Vector3(0.10f, 0.14f, 0.03f), materials.AmberEmissive, castShadows: false);

            // Pilotos traseros y tercera luz de freno
            CreateVisualPart(busRoot, "Taillight_L", PrimitiveType.Cube,
                new Vector3(-0.80f, 0.64f, -4.108f), new Vector3(0.26f, 0.18f, 0.03f), materials.TaillightEmissive, castShadows: false);
            CreateVisualPart(busRoot, "Taillight_R", PrimitiveType.Cube,
                new Vector3( 0.80f, 0.64f, -4.108f), new Vector3(0.26f, 0.18f, 0.03f), materials.TaillightEmissive, castShadows: false);
            CreateVisualPart(busRoot, "TurnSignal_RL", PrimitiveType.Cube,
                new Vector3(-0.96f, 0.80f, -4.108f), new Vector3(0.10f, 0.14f, 0.03f), materials.AmberEmissive, castShadows: false);
            CreateVisualPart(busRoot, "TurnSignal_RR", PrimitiveType.Cube,
                new Vector3( 0.96f, 0.80f, -4.108f), new Vector3(0.10f, 0.14f, 0.03f), materials.AmberEmissive, castShadows: false);
            CreateVisualPart(busRoot, "RearHighBrakeLight", PrimitiveType.Cube,
                new Vector3(0f, 2.26f, -4.105f), new Vector3(0.56f, 0.06f, 0.02f), materials.TaillightEmissive, castShadows: false);

            // Espejos retrovisores exteriores
            CreateVisualPart(busRoot, "MirrorArm_L", PrimitiveType.Cube,
                new Vector3(-1.07f, 1.88f, 3.98f), new Vector3(0.12f, 0.04f, 0.16f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(busRoot, "MirrorHead_L", PrimitiveType.Cube,
                new Vector3(-1.13f, 1.76f, 4.04f), new Vector3(0.06f, 0.28f, 0.14f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(busRoot, "MirrorArm_R", PrimitiveType.Cube,
                new Vector3( 1.07f, 1.88f, 3.98f), new Vector3(0.12f, 0.04f, 0.16f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(busRoot, "MirrorHead_R", PrimitiveType.Cube,
                new Vector3( 1.13f, 1.76f, 4.04f), new Vector3(0.06f, 0.28f, 0.14f), materials.DarkTrim, castShadows: false);

            // 8. Ruedas con neumático + llanta y tapacubos metálicos
            Transform wheelFL = PopulateWheelVisuals(busRoot, existingWheelFL, "Wheel_FL", new Vector3(-0.98f, 0.45f, 2.45f), materials);
            Transform wheelFR = PopulateWheelVisuals(busRoot, existingWheelFR, "Wheel_FR", new Vector3( 0.98f, 0.45f, 2.45f), materials);
            Transform wheelRL = PopulateWheelVisuals(busRoot, existingWheelRL, "Wheel_RL", new Vector3(-0.98f, 0.45f,-2.45f), materials);
            Transform wheelRR = PopulateWheelVisuals(busRoot, existingWheelRR, "Wheel_RR", new Vector3( 0.98f, 0.45f,-2.45f), materials);

            // 9. Punto de montaje para cosméticos
            Transform accessoryMount = busRoot.Find("AccessoryMount");
            if (accessoryMount == null)
            {
                GameObject mountGo = new GameObject("AccessoryMount");
                mountGo.transform.SetParent(busRoot, false);
                accessoryMount = mountGo.transform;
            }

            return new BusVisualBuildResult
            {
                VisualChassis = visualChassis,
                PaintRenderers = primaryPaintRenderers.ToArray(),
                SecondaryPaintRenderers = secondaryPaintRenderers.ToArray(),
                FrontDoorPanel = frontDoorPanel,
                RearDoorPanel = rearDoorPanel,
                DoorIndicatorRenderer = doorIndicatorRenderer,
                AccessoryMount = accessoryMount,
                WheelFL = wheelFL,
                WheelFR = wheelFR,
                WheelRL = wheelRL,
                WheelRR = wheelRR
            };
        }

        private static Transform CreateDoorPanelWithGlass(
            Transform parent,
            string name,
            Vector3 localPos,
            BusMaterialSet materials)
        {
            GameObject doorRoot = new GameObject(name);
            doorRoot.transform.SetParent(parent, false);
            doorRoot.transform.localPosition = localPos;
            doorRoot.transform.localRotation = Quaternion.identity;
            doorRoot.transform.localScale = Vector3.one;

            CreateVisualPart(doorRoot.transform, "DoorLowerPanel", PrimitiveType.Cube,
                new Vector3(0f, -0.45f, 0f), new Vector3(0.06f, 0.94f, 0.88f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(doorRoot.transform, "DoorGlassPane", PrimitiveType.Cube,
                new Vector3(0f, 0.45f, 0f), new Vector3(0.035f, 0.86f, 0.80f), materials.Glass, castShadows: false);
            CreateVisualPart(doorRoot.transform, "DoorFrameTop", PrimitiveType.Cube,
                new Vector3(0f, 0.90f, 0f), new Vector3(0.06f, 0.05f, 0.88f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(doorRoot.transform, "DoorFrameFront", PrimitiveType.Cube,
                new Vector3(0f, 0.45f, 0.415f), new Vector3(0.06f, 0.86f, 0.05f), materials.DarkTrim, castShadows: false);
            CreateVisualPart(doorRoot.transform, "DoorFrameRear", PrimitiveType.Cube,
                new Vector3(0f, 0.45f, -0.415f), new Vector3(0.06f, 0.86f, 0.05f), materials.DarkTrim, castShadows: false);

            return doorRoot.transform;
        }

        private static void CreatePassengerSeat(
            Transform parent,
            string name,
            Vector3 localPos,
            BusMaterialSet materials)
        {
            GameObject seatGo = new GameObject(name);
            seatGo.transform.SetParent(parent, false);
            seatGo.transform.localPosition = localPos;

            CreateVisualPart(seatGo.transform, "Cushion", PrimitiveType.Cube,
                new Vector3(0f, 0.05f, 0f), new Vector3(0.54f, 0.09f, 0.40f), materials.SeatFabric, castShadows: false);
            CreateVisualPart(seatGo.transform, "Backrest", PrimitiveType.Cube,
                new Vector3(0f, 0.24f, -0.16f), new Vector3(0.54f, 0.38f, 0.08f), materials.SeatFabric, castShadows: false);
        }

        private static Transform PopulateWheelVisuals(
            Transform busRoot,
            Transform existingWheel,
            string name,
            Vector3 localPos,
            BusMaterialSet materials)
        {
            Transform wheelTransform = existingWheel;
            if (wheelTransform == null)
            {
                GameObject wheelGo = new GameObject(name);
                wheelGo.transform.SetParent(busRoot, false);
                wheelGo.transform.localPosition = localPos;
                wheelTransform = wheelGo.transform;
            }

            GameObject tire = CreateVisualPart(
                wheelTransform, "VisualWheel", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.82f, 0.20f, 0.82f), materials.Tire);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            GameObject rim = CreateVisualPart(
                wheelTransform, "WheelRim", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.48f, 0.215f, 0.48f), materials.Rim, castShadows: false);
            rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            GameObject hubCap = CreateVisualPart(
                wheelTransform, "WheelHubCap", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.20f, 0.23f, 0.20f), materials.Rim, castShadows: false);
            hubCap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            return wheelTransform;
        }

        private static GameObject CreateVisualPart(
            Transform parent,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }

                if (!castShadows)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            return go;
        }

        /// <summary>
        /// Captura una vista panorámica en la escena de Cáceres activa sin guardar cambios en disco.
        /// </summary>
        public static string CaptureCaceresOverviewAndVerifyQuality()
        {
            Camera cam = Camera.main;
            GameObject bus = GameObject.Find("CampusBus");
            Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if (cam == null || bus == null)
            {
                return "missing_camera_or_bus";
            }

            Vector3 savedPos = cam.transform.position;
            Quaternion savedRot = cam.transform.rotation;
            bool savedCanvas = canvas != null && canvas.gameObject.activeSelf;
            int savedQuality = QualitySettings.GetQualityLevel();

            try
            {
                if (canvas != null)
                {
                    canvas.gameObject.SetActive(false);
                }

                // Encuadre 3/4 elevado mirando por la avenida abierta hacia edificios, cielo y horizonte
                Vector3 focus = bus.transform.position + new Vector3(0f, 1.8f, 0f);
                Vector3 viewDir = (-bus.transform.forward * 10.5f) + (bus.transform.right * -4.2f) + new Vector3(0f, 3.8f, 0f);
                cam.transform.position = focus + viewDir;
                cam.transform.LookAt(focus + bus.transform.forward * 12f + new Vector3(0f, 3.2f, 0f));

                int pcIdx = Array.FindIndex(QualitySettings.names, n => n.IndexOf("PC", StringComparison.OrdinalIgnoreCase) >= 0);

                if (pcIdx >= 0)
                {
                    QualitySettings.SetQualityLevel(pcIdx, applyExpensiveChanges: true);
                }
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase2_Caceres_Panoramica_PC.png");

                return $"captured_pc={pcIdx}";
            }
            finally
            {
                QualitySettings.SetQualityLevel(savedQuality, applyExpensiveChanges: true);
                if (canvas != null)
                {
                    canvas.gameObject.SetActive(savedCanvas);
                }
                cam.transform.position = savedPos;
                cam.transform.rotation = savedRot;
            }
        }

        /// <summary>
        /// Asegura en <c>Assets/Scenes/CaceresCampusIntegrated.unity</c> los componentes
        /// <see cref="BusHeadlightsController"/> en <c>CampusBus</c> y <see cref="DayNightLightingController"/>
        /// en <c>DayNightLighting</c>, manteniendo <c>Ref_Trafico</c> inactivo y guardando la escena.
        /// </summary>
        public static string EnsureDayNightLightingInActiveScene(string argsJson = null)
        {
            const string targetScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.Equals(activeScene.path, targetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                activeScene = EditorSceneManager.OpenScene(targetScenePath, OpenSceneMode.Single);
            }

            GameObject busGo = GameObject.Find("CampusBus");
            if (busGo == null)
            {
                return "missing_CampusBus";
            }

            BusHeadlightsController headlights = busGo.GetComponent<BusHeadlightsController>();
            if (headlights == null)
            {
                headlights = Undo.AddComponent<BusHeadlightsController>(busGo);
            }

            headlights.EnsureHeadlightsCreated();
            headlights.SetNightFactor(0f);
            EditorUtility.SetDirty(headlights);
            if (headlights.LeftSpotLight != null) EditorUtility.SetDirty(headlights.LeftSpotLight);
            if (headlights.RightSpotLight != null) EditorUtility.SetDirty(headlights.RightSpotLight);

            GameObject lightingGo = GameObject.Find("DayNightLighting");
            if (lightingGo == null)
            {
                lightingGo = new GameObject("DayNightLighting");
                Undo.RegisterCreatedObjectUndo(lightingGo, "Create DayNightLighting");
            }

            DayNightLightingController dayNight = lightingGo.GetComponent<DayNightLightingController>();
            if (dayNight == null)
            {
                dayNight = Undo.AddComponent<DayNightLightingController>(lightingGo);
            }

            ShiftSessionController sessionController = UnityEngine.Object.FindAnyObjectByType<ShiftSessionController>();
            Light sunLight = RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional
                ? RenderSettings.sun
                : FindMainDirectionalLight();
            Material skyboxMaterial = AssetDatabase.LoadAssetAtPath<Material>(CaceresSkyboxMaterialPath)
                ?? RenderSettings.skybox;
            GameObject volumeGo = GameObject.Find("Caceres_PostProcessVolume");
            Volume globalVolume = volumeGo != null
                ? volumeGo.GetComponent<Volume>()
                : UnityEngine.Object.FindAnyObjectByType<Volume>();

            StreetLightPoolController streetLightPool =
                lightingGo.GetComponentInChildren<StreetLightPoolController>(true)
                ?? UnityEngine.Object.FindAnyObjectByType<StreetLightPoolController>(FindObjectsInactive.Include);

            SerializedObject so = new SerializedObject(dayNight);
            so.FindProperty("_sessionController").objectReferenceValue = sessionController;
            so.FindProperty("_sunLight").objectReferenceValue = sunLight;
            so.FindProperty("_skyboxTemplateMaterial").objectReferenceValue = skyboxMaterial;
            so.FindProperty("_globalVolume").objectReferenceValue = globalVolume;
            so.FindProperty("_busHeadlights").objectReferenceValue = headlights;
            so.FindProperty("_streetLightPool").objectReferenceValue = streetLightPool;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dayNight);

            GameObject refTrafico = GameObject.Find("Ref_Trafico");
            if (refTrafico != null && refTrafico.activeSelf)
            {
                refTrafico.SetActive(false);
                EditorUtility.SetDirty(refTrafico);
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            bool saved = EditorSceneManager.SaveScene(activeScene);

            return $"ok|scene={activeScene.path}|saved={saved}|sun={(sunLight != null ? sunLight.name : "null")}|skybox={(skyboxMaterial != null ? skyboxMaterial.name : "null")}|volume={(globalVolume != null ? globalVolume.name : "null")}|session={(sessionController != null ? sessionController.name : "null")}";
        }

        /// <summary>
        /// Crea o actualiza el material emisivo compartido para las luminarias de las farolas urbanas.
        /// </summary>
        public static Material EnsureStreetLampEmissiveMaterial()
        {
            EnsureDirectoryExists(EnvironmentMaterialsDir);

            Shader shader = Shader.Find(StylizedLitShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(StreetLampEmissiveMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, StreetLampEmissiveMaterialPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty(BaseColorId))
            {
                mat.SetColor(BaseColorId, new Color(0.95f, 0.92f, 0.85f, 1f));
            }
            if (mat.HasProperty(ColorId))
            {
                mat.SetColor(ColorId, new Color(0.95f, 0.92f, 0.85f, 1f));
            }
            if (mat.HasProperty(ShadowTintId))
            {
                mat.SetColor(ShadowTintId, new Color(0.55f, 0.56f, 0.62f, 1f));
            }
            if (mat.HasProperty(EmissionColorId))
            {
                mat.SetColor(EmissionColorId, Color.black);
            }

            mat.EnableKeyword("_EMISSION");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Genera la textura radial suave 64x64 y el material transparente aditivo para los halos en suelo.
        /// </summary>
        public static Material EnsureStreetLampGroundGlowMaterial()
        {
            EnsureDirectoryExists(EnvironmentMaterialsDir);

            Texture2D glowTex = EnsureStreetLampGroundGlowTexture();

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(StreetLampGroundGlowMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, StreetLampGroundGlowMaterialPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (glowTex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", glowTex);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", glowTex);
                }
            }

            Color initialColor = new Color(1.0f, 0.84f, 0.56f, 0f);
            if (mat.HasProperty(BaseColorId))
            {
                mat.SetColor(BaseColorId, initialColor);
            }
            if (mat.HasProperty(ColorId))
            {
                mat.SetColor(ColorId, initialColor);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D EnsureStreetLampGroundGlowTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: false);
            Color[] pixels = new Color[size * size];
            float center = (size - 1) * 0.5f;
            float invRadius = 1f / center;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) * invRadius;
                    float dy = (y - center) * invRadius;
                    float r = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float t = Mathf.Clamp01(1f - r);
                    float alpha = t * t * (3f - (2f * t)) * t;
                    pixels[(y * size) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(StreetLampGroundGlowTexturePath, png);
            AssetDatabase.ImportAsset(StreetLampGroundGlowTexturePath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(StreetLampGroundGlowTexturePath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.wrapMode != TextureWrapMode.Clamp)
                {
                    importer.wrapMode = TextureWrapMode.Clamp;
                    changed = true;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    changed = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }
                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(StreetLampGroundGlowTexturePath);
        }

        private static Light FindMainDirectionalLight()
        {
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    return lights[i];
                }
            }

            return null;
        }

        private static void EnsureDirectoryExists(string path)
        {
            if (!string.IsNullOrEmpty(path) && !Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
        }
    }
}
