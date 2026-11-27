using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Tuning;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Generador procedural de la escena 3D de garaje y menú principal (UI 2.0: TMP SDF,
    /// skins 9-Slice, iconos Phosphor Bold, CampusUiThemeAsset, Hub compacto y Calendario Anual INT-08).
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string GarageMaterialsDir = "Assets/Materials/Garage";

        private sealed class GarageMaterialSet
        {
            public Material Asphalt;
            public Material FloorMarking;
            public Material Platform;
            public Material PlatformTrim;
            public Material Wall;
            public Material WallDado;
            public Material Beam;
            public Material WindowGlow;
            public Material LightEmissive;
            public Material Wood;
            public Material Metal;
            public Material ToolRed;
            public Material ConeOrange;
        }

        private const float LeftColumnX = 28f;
        private const float LeftColumnWidth = 840f;
        private const float HeaderHeight = 76f;
        private const float ModalTopOffset = -92f;
        private const float ModalBottomMargin = 28f;

        private static readonly string[] UpgradeDisplayTitles =
        {
            "Manejo",
            "Velocidad",
            "Aceleración",
            "Puertas",
            "Comodidad",
            "Claxon"
        };

        private static readonly string[] UpgradeSubtitles =
        {
            "Giro y estabilidad en curvas",
            "Velocidad punta en recta",
            "Par motor y salida en parada",
            "Apertura y cierre rápido",
            "Confort y tolerancia del pasaje",
            "Alcance y recarga del claxon"
        };

        private static readonly string[] DayCodes =
        {
            "LUN", "MAR", "MIÉ", "JUE", "VIE", "SÁB", "DOM"
        };

        private static readonly string[] ShortMonthNames =
        {
            "Ene", "Feb", "Mar", "Abr", "May", "Jun",
            "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"
        };

        [MenuItem("CampusBusDriver/Build Main Menu Scene")]
        public static string BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CampusUiThemeAsset theme = LoadOrCreateThemeAsset();

            // 1. Materiales estilizados de cocheras municipales y autobús detallado
            GarageMaterialSet garageMats = EnsureGarageMaterials();
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials = CampusVisualEnvironmentFactory.EnsureBusMaterials();

            // 2. Iluminación cálida de cochera + VolumeProfile (sin SSAO en Volume)
            SetupLighting();

            // 3. Escenario 3D de las cocheras municipales, plataforma y props de taller
            CreateGarageEnvironment(garageMats, busMaterials);

            // 4. Autobús 3D de exhibición compartido con interiores, cristales y luces emisivas
            GarageBusShowcaseController showcaseController = CreateShowcaseBus(busMaterials);

            // 5. Cámara 3/4 enfocada encuadrando íntegramente el autobús en el área derecha visible
            CreateShowcaseCamera(theme);

            // 6. CareerManager enlazado a TuningProfile si existe
            CareerManager careerManager = CreateCareerManager();

            // 7. EventSystem + Canvas UI con CampusUiThemeAsset, TMP SDF, skins 9-Slice e iconos Phosphor Bold
            CreateEventSystem();
            BuildMainMenuCanvas(careerManager, showcaseController, theme);

            // 8. Guardar escena y registrar en EditorBuildSettings
            EnsureDirectoryExists("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureBuildSettingsScenes();

            string resultJson = $"{{\"status\":\"success\",\"scene\":\"{ScenePath}\",\"buildIndex\":0}}";
            Debug.Log($"[MainMenuSceneBuilder] Escena de Menú Principal y Garaje UI 2.0 construida en {ScenePath}");
            return resultJson;
        }

        private static GarageMaterialSet EnsureGarageMaterials()
        {
            var asphaltCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x42, 0x3F, 0x3A, 255));
            asphaltCfg.ShadowTint = new Color(0.55f, 0.52f, 0.49f, 1f);
            asphaltCfg.FlatShading = 0.72f;
            asphaltCfg.SpecularStrength = 0.10f;
            asphaltCfg.Smoothness = 22f;
            asphaltCfg.RimStrength = 0.04f;

            var markingCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xE6, 0xA9, 0x28, 255));
            markingCfg.SpecularStrength = 0.04f;
            markingCfg.RimStrength = 0.02f;

            var platformCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x3D, 0x39, 0x34, 255));
            platformCfg.FlatShading = 0.78f;
            platformCfg.SpecularStrength = 0.14f;
            platformCfg.Smoothness = 30f;

            var platformTrimCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xC8, 0x8A, 0x36, 255));
            platformTrimCfg.EmissionColor = new Color(1.05f, 0.65f, 0.12f, 1f);
            platformTrimCfg.SpecularStrength = 0.25f;

            var wallCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x7D, 0x71, 0x60, 255));
            wallCfg.ShadowTint = new Color(0.46f, 0.41f, 0.37f, 1f);
            wallCfg.FlatShading = 0.90f;
            wallCfg.HeightGradStrength = 0.22f;
            wallCfg.UseObjectSpaceHeight = true;
            wallCfg.HeightMin = -0.5f;
            wallCfg.HeightMax = 0.5f;
            wallCfg.HeightBottomColor = new Color(0.76f, 0.70f, 0.62f, 1f);
            wallCfg.HeightTopColor = new Color(1.06f, 1.02f, 0.95f, 1f);

            var dadoCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x23, 0x6B, 0x43, 255));
            dadoCfg.ShadowTint = new Color(0.32f, 0.38f, 0.34f, 1f);
            dadoCfg.FlatShading = 0.85f;
            dadoCfg.SpecularStrength = 0.08f;

            var beamCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x2F, 0x2C, 0x28, 255));
            beamCfg.ShadowTint = new Color(0.34f, 0.32f, 0.31f, 1f);
            beamCfg.SpecularStrength = 0.12f;

            var windowGlowCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xFF, 0xE6, 0xB8, 255));
            windowGlowCfg.EmissionColor = new Color(1.30f, 1.10f, 0.82f, 1f);
            windowGlowCfg.SpecularStrength = 0.20f;

            var lightEmissiveCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xFF, 0xF2, 0xD0, 255));
            lightEmissiveCfg.EmissionColor = new Color(2.15f, 1.80f, 1.25f, 1f);

            var woodCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x8A, 0x5E, 0x3B, 255));
            woodCfg.ShadowTint = new Color(0.45f, 0.36f, 0.30f, 1f);
            woodCfg.SpecularStrength = 0.06f;

            var metalCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x6E, 0x73, 0x78, 255));
            metalCfg.FlatShading = 0.70f;
            metalCfg.SpecularStrength = 0.42f;
            metalCfg.Smoothness = 42f;

            var toolRedCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xC9, 0x3B, 0x3B, 255));
            toolRedCfg.ShadowTint = new Color(0.45f, 0.26f, 0.26f, 1f);
            toolRedCfg.SpecularStrength = 0.22f;

            var coneCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xE8, 0x6F, 0x24, 255));
            coneCfg.SpecularStrength = 0.12f;

            return new GarageMaterialSet
            {
                Asphalt = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Asphalt", asphaltCfg),
                FloorMarking = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_FloorMarking", markingCfg),
                Platform = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Platform", platformCfg),
                PlatformTrim = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_PlatformTrim", platformTrimCfg),
                Wall = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Wall", wallCfg),
                WallDado = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_WallDado", dadoCfg),
                Beam = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Beam", beamCfg),
                WindowGlow = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_WindowGlow", windowGlowCfg),
                LightEmissive = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_LightEmissive", lightEmissiveCfg),
                Wood = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Wood", woodCfg),
                Metal = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_Metal", metalCfg),
                ToolRed = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_ToolRed", toolRedCfg),
                ConeOrange = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(GarageMaterialsDir, "Mat_Garage_ConeOrange", coneCfg)
            };
        }

        private static void SetupLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.44f, 0.38f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.36f, 0.31f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.18f, 1f);
            RenderSettings.fog = false;

            GameObject dirLightGo = new GameObject("Directional Light");
            Light dirLight = dirLightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.25f;
            dirLight.color = new Color(1.0f, 0.94f, 0.84f);
            dirLight.shadows = LightShadows.Soft;
            dirLightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            GameObject warmKeyGo = new GameObject("Garage_KeyLight");
            Light warmKey = warmKeyGo.AddComponent<Light>();
            warmKey.type = LightType.Point;
            warmKey.range = 28f;
            warmKey.intensity = 32f;
            warmKey.color = new Color(1.0f, 0.89f, 0.72f);
            warmKey.shadows = LightShadows.None;
            warmKeyGo.transform.position = new Vector3(4.5f, 6.5f, 4.5f);

            GameObject rimLightGo = new GameObject("Garage_RimLight");
            Light rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.range = 26f;
            rimLight.intensity = 18f;
            rimLight.color = new Color(0.74f, 0.86f, 1.0f);
            rimLight.shadows = LightShadows.None;
            rimLightGo.transform.position = new Vector3(-5.0f, 5.2f, -6.0f);

            GameObject fillLightGo = new GameObject("Garage_FillLight");
            Light fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.range = 24f;
            fillLight.intensity = 16f;
            fillLight.color = new Color(0.95f, 0.90f, 0.82f);
            fillLight.shadows = LightShadows.None;
            fillLightGo.transform.position = new Vector3(-5.5f, 3.8f, 6.5f);

            VolumeProfile garageProfile = CampusVisualEnvironmentFactory.GetOrCreateGarageVolumeProfile();
            CampusVisualEnvironmentFactory.CreatePostProcessVolume("Garage_PostProcessVolume", garageProfile);
        }

        private static void CreateGarageEnvironment(
            GarageMaterialSet mats,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject envRoot = new GameObject("Garage_Environment");

            // 1. Suelo de asfalto/hormigón + marcas viales amarillas de plaza de cochera
            CreateStaticPrimitive(envRoot.transform, "Garage_Floor_Asphalt", PrimitiveType.Cube,
                new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), mats.Asphalt);

            CreateFloorMarkings(envRoot.transform, mats.FloorMarking);

            // 2. Plataforma giratoria de granito con anillo ámbar emisivo sutil
            CreateStaticPrimitive(envRoot.transform, "Showcase_Platform", PrimitiveType.Cylinder,
                new Vector3(0f, 0.125f, 0f), new Vector3(11.5f, 0.125f, 11.5f), mats.Platform);

            GameObject trimGo = CreateStaticPrimitive(envRoot.transform, "Showcase_PlatformTrim", PrimitiveType.Cylinder,
                new Vector3(0f, 0.04f, 0f), new Vector3(12.0f, 0.04f, 12.0f), mats.PlatformTrim);
            DisableShadowCasting(trimGo);

            // 3. Paredes trasera y lateral en piedra cálida con zócalo verde municipal
            GameObject backWallDado = CreateStaticPrimitive(envRoot.transform, "Hangar_BackWall_Dado", PrimitiveType.Cube,
                new Vector3(0f, 0.9f, -14f), new Vector3(32f, 1.8f, 0.8f), mats.WallDado);
            GameObject backWallDivider = CreateStaticPrimitive(envRoot.transform, "Hangar_BackWall_Trim", PrimitiveType.Cube,
                new Vector3(0f, 1.84f, -13.94f), new Vector3(32f, 0.10f, 0.86f), mats.Beam);
            GameObject backWall = CreateStaticPrimitive(envRoot.transform, "Hangar_BackWall", PrimitiveType.Cube,
                new Vector3(0f, 5.45f, -14f), new Vector3(32f, 7.2f, 0.8f), mats.Wall);
            DisableShadowCasting(backWallDado);
            DisableShadowCasting(backWallDivider);
            DisableShadowCasting(backWall);

            GameObject leftWallDado = CreateStaticPrimitive(envRoot.transform, "Hangar_LeftWall_Dado", PrimitiveType.Cube,
                new Vector3(-16f, 0.9f, 0f), new Vector3(0.8f, 1.8f, 28f), mats.WallDado);
            GameObject leftWallDivider = CreateStaticPrimitive(envRoot.transform, "Hangar_LeftWall_Trim", PrimitiveType.Cube,
                new Vector3(-15.94f, 1.84f, 0f), new Vector3(0.86f, 0.10f, 28f), mats.Beam);
            GameObject leftWall = CreateStaticPrimitive(envRoot.transform, "Hangar_LeftWall", PrimitiveType.Cube,
                new Vector3(-16f, 5.45f, 0f), new Vector3(0.8f, 7.2f, 28f), mats.Wall);
            DisableShadowCasting(leftWallDado);
            DisableShadowCasting(leftWallDivider);
            DisableShadowCasting(leftWall);

            // 4. Ventanales altos translúcidos/emisivos de luz cálida en ambas paredes
            float[] backWindowX = { -9.5f, -3.2f, 3.2f, 9.5f };
            for (int i = 0; i < backWindowX.Length; i++)
            {
                CreateClerestoryWindow(
                    envRoot.transform, $"Hangar_BackWindow_{i + 1}",
                    new Vector3(backWindowX[i], 6.45f, -13.56f),
                    new Vector3(4.6f, 1.8f, 0.08f),
                    mats.WindowGlow, mats.Beam, isBackWall: true);
            }

            float[] leftWindowZ = { -9.5f, -3.2f, 3.2f, 9.5f };
            for (int i = 0; i < leftWindowZ.Length; i++)
            {
                CreateClerestoryWindow(
                    envRoot.transform, $"Hangar_LeftWindow_{i + 1}",
                    new Vector3(-15.56f, 6.45f, leftWindowZ[i]),
                    new Vector3(0.08f, 1.8f, 4.6f),
                    mats.WindowGlow, mats.Beam, isBackWall: false);
            }

            // 5. Pilares estructurales, cerchas de techo, correas y luminarias colgantes
            float[] archZPositions = { -10f, -2f, 6f };
            for (int i = 0; i < archZPositions.Length; i++)
            {
                float z = archZPositions[i];
                GameObject pLeft = CreateStaticPrimitive(envRoot.transform, $"Hangar_PillarLeft_{i + 1}", PrimitiveType.Cube,
                    new Vector3(-12.5f, 4.5f, z), new Vector3(0.85f, 9f, 0.85f), mats.Beam);
                GameObject pRight = CreateStaticPrimitive(envRoot.transform, $"Hangar_PillarRight_{i + 1}", PrimitiveType.Cube,
                    new Vector3(13.5f, 4.5f, z), new Vector3(0.85f, 9f, 0.85f), mats.Beam);
                GameObject roofBeam = CreateStaticPrimitive(envRoot.transform, $"Hangar_RoofBeam_{i + 1}", PrimitiveType.Cube,
                    new Vector3(0.5f, 8.75f, z), new Vector3(27f, 0.55f, 0.80f), mats.Beam);
                GameObject trussLowerChord = CreateStaticPrimitive(envRoot.transform, $"Hangar_TrussChord_{i + 1}", PrimitiveType.Cube,
                    new Vector3(0.5f, 7.95f, z), new Vector3(25.2f, 0.22f, 0.35f), mats.Beam);

                DisableShadowCasting(pLeft);
                DisableShadowCasting(pRight);
                DisableShadowCasting(roofBeam);
                DisableShadowCasting(trussLowerChord);

                float[] strutX = { -9f, -4.5f, 0f, 4.5f, 9f };
                for (int s = 0; s < strutX.Length; s++)
                {
                    GameObject strut = CreateStaticPrimitive(envRoot.transform, $"Hangar_TrussStrut_{i + 1}_{s + 1}", PrimitiveType.Cube,
                        new Vector3(strutX[s], 8.35f, z), new Vector3(0.18f, 0.72f, 0.24f), mats.Beam);
                    DisableShadowCasting(strut);
                }

                // Luminarias colgantes bajo las cerchas
                CreateOverheadLamp(envRoot.transform, $"Hangar_Lamp_{i + 1}_L", new Vector3(-4.2f, 7.55f, z), mats);
                CreateOverheadLamp(envRoot.transform, $"Hangar_Lamp_{i + 1}_R", new Vector3(4.2f, 7.55f, z), mats);
            }

            float[] purlinX = { -8f, 0f, 8f };
            for (int i = 0; i < purlinX.Length; i++)
            {
                GameObject purlin = CreateStaticPrimitive(envRoot.transform, $"Hangar_RoofPurlin_{i + 1}", PrimitiveType.Cube,
                    new Vector3(purlinX[i], 9.05f, -2f), new Vector3(0.32f, 0.28f, 26f), mats.Beam);
                DisableShadowCasting(purlin);
            }

            GameObject roofSlab = CreateStaticPrimitive(envRoot.transform, "Hangar_RoofSlab", PrimitiveType.Cube,
                new Vector3(0f, 9.35f, -1f), new Vector3(34f, 0.3f, 30f), mats.Beam);
            DisableShadowCasting(roofSlab);

            // 6. Props reales de cochera (visibles en el encuadre sin tapar el autobús ni proyectar sombras intrusivas)
            CreateWorkbench(envRoot.transform, new Vector3(-1.4f, 0f, -12.6f), mats);
            CreateToolCart(envRoot.transform, new Vector3(4.2f, 0f, -10.8f), Quaternion.Euler(0f, -24f, 0f), mats, busMaterials);
            CreateWorkshopShelving(envRoot.transform, new Vector3(8.2f, 0f, -11.4f), mats, busMaterials);

            Vector3[] conePositions =
            {
                new Vector3(-11.3f, 0f, -10.0f),
                new Vector3(-11.3f, 0f, -2.0f),
                new Vector3( 12.2f, 0f, -10.0f),
                new Vector3( 12.2f, 0f, -2.0f)
            };
            for (int i = 0; i < conePositions.Length; i++)
            {
                CreateSafetyBollard(envRoot.transform, $"Garage_Bollard_{i + 1}", conePositions[i], mats, busMaterials.Plate);
            }
        }

        private static void CreateFloorMarkings(Transform parent, Material markingMat)
        {
            GameObject markingsRoot = new GameObject("Garage_FloorMarkings");
            markingsRoot.transform.SetParent(parent, false);

            // Marco rectangular de la plaza principal alrededor de la plataforma
            CreateMarkingStrip(markingsRoot.transform, "BayLine_Left", new Vector3(-7.3f, 0.008f, 0f), new Vector3(0.18f, 0.015f, 17.5f), markingMat);
            CreateMarkingStrip(markingsRoot.transform, "BayLine_Right", new Vector3(7.3f, 0.008f, 0f), new Vector3(0.18f, 0.015f, 17.5f), markingMat);
            CreateMarkingStrip(markingsRoot.transform, "BayLine_Back", new Vector3(0f, 0.008f, -8.75f), new Vector3(14.78f, 0.015f, 0.18f), markingMat);

            // Líneas discontinuas de acceso frontal (+Z)
            for (int i = 0; i < 4; i++)
            {
                float z = 8.4f + i * 2.4f;
                CreateMarkingStrip(markingsRoot.transform, $"LaneDash_L_{i + 1}", new Vector3(-7.3f, 0.008f, z), new Vector3(0.16f, 0.015f, 1.3f), markingMat);
                CreateMarkingStrip(markingsRoot.transform, $"LaneDash_R_{i + 1}", new Vector3(7.3f, 0.008f, z), new Vector3(0.16f, 0.015f, 1.3f), markingMat);
            }

            // Marcas cardinales alrededor de la plataforma giratoria
            Vector3[] tickPositions =
            {
                new Vector3(-6.45f, 0.008f, 0f),
                new Vector3( 6.45f, 0.008f, 0f),
                new Vector3(0f, 0.008f, -6.45f),
                new Vector3(0f, 0.008f,  6.45f)
            };
            Vector3[] tickScales =
            {
                new Vector3(0.65f, 0.015f, 0.22f),
                new Vector3(0.65f, 0.015f, 0.22f),
                new Vector3(0.22f, 0.015f, 0.65f),
                new Vector3(0.22f, 0.015f, 0.65f)
            };
            for (int i = 0; i < tickPositions.Length; i++)
            {
                CreateMarkingStrip(markingsRoot.transform, $"PlatformTick_{i + 1}", tickPositions[i], tickScales[i], markingMat);
            }
        }

        private static void CreateMarkingStrip(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = CreateStaticPrimitive(parent, name, PrimitiveType.Cube, pos, scale, mat, keepCollider: false);
            DisableShadowCasting(go);
        }

        private static void CreateClerestoryWindow(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 scale,
            Material glowMat,
            Material frameMat,
            bool isBackWall)
        {
            GameObject win = CreateStaticPrimitive(parent, name, PrimitiveType.Cube, pos, scale, glowMat, keepCollider: false);
            DisableShadowCasting(win);

            Vector3 barScale = isBackWall
                ? new Vector3(0.10f, scale.y + 0.08f, scale.z + 0.04f)
                : new Vector3(scale.x + 0.04f, scale.y + 0.08f, 0.10f);
            GameObject mullion = CreateStaticPrimitive(parent, $"{name}_Mullion", PrimitiveType.Cube, pos, barScale, frameMat, keepCollider: false);
            DisableShadowCasting(mullion);
        }

        private static void CreateOverheadLamp(Transform parent, string name, Vector3 pos, GarageMaterialSet mats)
        {
            GameObject lampGo = new GameObject(name);
            lampGo.transform.SetParent(parent, false);
            lampGo.transform.localPosition = pos;

            GameObject rod = CreateStaticPrimitive(lampGo.transform, "SuspensionRod", PrimitiveType.Cube,
                new Vector3(0f, 0.35f, 0f), new Vector3(0.06f, 0.70f, 0.06f), mats.Beam, keepCollider: false);
            GameObject hood = CreateStaticPrimitive(lampGo.transform, "LampHood", PrimitiveType.Cube,
                Vector3.zero, new Vector3(1.45f, 0.14f, 0.42f), mats.Beam, keepCollider: false);
            GameObject bulb = CreateStaticPrimitive(lampGo.transform, "LampBulb", PrimitiveType.Cube,
                new Vector3(0f, -0.07f, 0f), new Vector3(1.25f, 0.05f, 0.28f), mats.LightEmissive, keepCollider: false);

            DisableShadowCasting(rod);
            DisableShadowCasting(hood);
            DisableShadowCasting(bulb);
        }

        private static void CreateWorkbench(Transform parent, Vector3 pos, GarageMaterialSet mats)
        {
            GameObject benchRoot = new GameObject("Garage_Workbench");
            benchRoot.transform.SetParent(parent, false);
            benchRoot.transform.localPosition = pos;

            GameObject top = CreateStaticPrimitive(benchRoot.transform, "BenchTop", PrimitiveType.Cube,
                new Vector3(0f, 0.92f, 0f), new Vector3(3.2f, 0.10f, 0.95f), mats.Wood, keepCollider: false);
            GameObject shelf = CreateStaticPrimitive(benchRoot.transform, "BenchLowerShelf", PrimitiveType.Cube,
                new Vector3(0f, 0.30f, 0f), new Vector3(3.0f, 0.06f, 0.85f), mats.Metal, keepCollider: false);
            GameObject pegboard = CreateStaticPrimitive(benchRoot.transform, "ToolPegboard", PrimitiveType.Cube,
                new Vector3(0f, 1.75f, -0.45f), new Vector3(3.0f, 1.10f, 0.06f), mats.Beam, keepCollider: false);
            GameObject vise = CreateStaticPrimitive(benchRoot.transform, "BenchVise", PrimitiveType.Cube,
                new Vector3(1.05f, 1.05f, 0.25f), new Vector3(0.24f, 0.18f, 0.30f), mats.ToolRed, keepCollider: false);

            DisableShadowCasting(top);
            DisableShadowCasting(shelf);
            DisableShadowCasting(pegboard);
            DisableShadowCasting(vise);

            float[] legX = { -1.42f, 1.42f };
            float[] legZ = { -0.38f, 0.38f };
            for (int ix = 0; ix < legX.Length; ix++)
            {
                for (int iz = 0; iz < legZ.Length; iz++)
                {
                    GameObject leg = CreateStaticPrimitive(benchRoot.transform, $"Leg_{ix}_{iz}", PrimitiveType.Cube,
                        new Vector3(legX[ix], 0.45f, legZ[iz]), new Vector3(0.10f, 0.90f, 0.10f), mats.Metal, keepCollider: false);
                    DisableShadowCasting(leg);
                }
            }

            // Siluetas de llaves/herramientas colgadas en el panel
            for (int t = 0; t < 5; t++)
            {
                float x = -1.0f + t * 0.50f;
                GameObject tool = CreateStaticPrimitive(benchRoot.transform, $"WallTool_{t + 1}", PrimitiveType.Cube,
                    new Vector3(x, 1.78f, -0.40f), new Vector3(0.08f, 0.48f - (t % 2) * 0.12f, 0.03f), mats.Metal, keepCollider: false);
                DisableShadowCasting(tool);
            }
        }

        private static void CreateToolCart(
            Transform parent,
            Vector3 pos,
            Quaternion rot,
            GarageMaterialSet mats,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject cartRoot = new GameObject("Garage_ToolCart");
            cartRoot.transform.SetParent(parent, false);
            cartRoot.transform.localPosition = pos;
            cartRoot.transform.localRotation = rot;

            GameObject body = CreateStaticPrimitive(cartRoot.transform, "CartBody", PrimitiveType.Cube,
                new Vector3(0f, 0.56f, 0f), new Vector3(1.05f, 0.82f, 0.60f), mats.ToolRed, keepCollider: false);
            GameObject topMat = CreateStaticPrimitive(cartRoot.transform, "CartTopMat", PrimitiveType.Cube,
                new Vector3(0f, 0.985f, 0f), new Vector3(1.02f, 0.03f, 0.58f), mats.Beam, keepCollider: false);
            GameObject handle = CreateStaticPrimitive(cartRoot.transform, "CartHandle", PrimitiveType.Cube,
                new Vector3(0.60f, 0.92f, 0f), new Vector3(0.16f, 0.06f, 0.54f), mats.Metal, keepCollider: false);
            DisableShadowCasting(body);
            DisableShadowCasting(topMat);
            DisableShadowCasting(handle);

            for (int d = 0; d < 4; d++)
            {
                float dy = 0.28f + d * 0.18f;
                GameObject drawer = CreateStaticPrimitive(cartRoot.transform, $"Drawer_{d + 1}", PrimitiveType.Cube,
                    new Vector3(0f, dy, 0.305f), new Vector3(0.90f, 0.12f, 0.02f), mats.Metal, keepCollider: false);
                DisableShadowCasting(drawer);
            }

            Vector3[] wheelOffsets =
            {
                new Vector3(-0.40f, 0.08f, -0.22f),
                new Vector3( 0.40f, 0.08f, -0.22f),
                new Vector3(-0.40f, 0.08f,  0.22f),
                new Vector3( 0.40f, 0.08f,  0.22f)
            };
            for (int w = 0; w < wheelOffsets.Length; w++)
            {
                GameObject caster = CreateStaticPrimitive(cartRoot.transform, $"CartWheel_{w + 1}", PrimitiveType.Cylinder,
                    wheelOffsets[w], new Vector3(0.16f, 0.05f, 0.16f), busMaterials.Tire, keepCollider: false);
                caster.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                DisableShadowCasting(caster);
            }
        }

        private static void CreateWorkshopShelving(
            Transform parent,
            Vector3 pos,
            GarageMaterialSet mats,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject shelfRoot = new GameObject("Garage_ShelvingUnit");
            shelfRoot.transform.SetParent(parent, false);
            shelfRoot.transform.localPosition = pos;

            float[] postX = { -0.45f, 0.45f };
            float[] postZ = { -1.65f, 1.65f };
            for (int ix = 0; ix < postX.Length; ix++)
            {
                for (int iz = 0; iz < postZ.Length; iz++)
                {
                    GameObject post = CreateStaticPrimitive(shelfRoot.transform, $"ShelfPost_{ix}_{iz}", PrimitiveType.Cube,
                        new Vector3(postX[ix], 1.35f, postZ[iz]), new Vector3(0.08f, 2.70f, 0.08f), mats.Metal, keepCollider: false);
                    DisableShadowCasting(post);
                }
            }

            float[] shelfY = { 0.25f, 1.30f, 2.35f };
            for (int s = 0; s < shelfY.Length; s++)
            {
                GameObject deck = CreateStaticPrimitive(shelfRoot.transform, $"ShelfDeck_{s + 1}", PrimitiveType.Cube,
                    new Vector3(0f, shelfY[s], 0f), new Vector3(0.95f, 0.06f, 3.35f), mats.Metal, keepCollider: false);
                DisableShadowCasting(deck);
            }

            // Bidones sobre el suelo y estantería
            GameObject drum1 = CreateStaticPrimitive(shelfRoot.transform, "OilDrum_Green", PrimitiveType.Cylinder,
                new Vector3(0.95f, 0.52f, -1.05f), new Vector3(0.64f, 0.52f, 0.64f), mats.WallDado, keepCollider: false);
            GameObject drum2 = CreateStaticPrimitive(shelfRoot.transform, "OilDrum_Amber", PrimitiveType.Cylinder,
                new Vector3(0.95f, 0.52f, -0.25f), new Vector3(0.64f, 0.52f, 0.64f), mats.FloorMarking, keepCollider: false);
            DisableShadowCasting(drum1);
            DisableShadowCasting(drum2);

            // Neumáticos apilados junto a la estantería
            for (int t = 0; t < 3; t++)
            {
                float ty = 0.14f + t * 0.28f;
                GameObject spareTire = CreateStaticPrimitive(shelfRoot.transform, $"StackedTire_{t + 1}", PrimitiveType.Cylinder,
                    new Vector3(0.98f, ty, 0.85f), new Vector3(0.84f, 0.13f, 0.84f), busMaterials.Tire, keepCollider: false);
                GameObject spareRim = CreateStaticPrimitive(shelfRoot.transform, $"StackedRim_{t + 1}", PrimitiveType.Cylinder,
                    new Vector3(0.98f, ty, 0.85f), new Vector3(0.46f, 0.14f, 0.46f), busMaterials.Rim, keepCollider: false);
                DisableShadowCasting(spareTire);
                DisableShadowCasting(spareRim);
            }
        }

        private static void CreateSafetyBollard(Transform parent, string name, Vector3 pos, GarageMaterialSet mats, Material stripeMat)
        {
            GameObject bollardRoot = new GameObject(name);
            bollardRoot.transform.SetParent(parent, false);
            bollardRoot.transform.localPosition = pos;

            GameObject basePlate = CreateStaticPrimitive(bollardRoot.transform, "Base", PrimitiveType.Cylinder,
                new Vector3(0f, 0.03f, 0f), new Vector3(0.46f, 0.03f, 0.46f), mats.Beam, keepCollider: false);
            GameObject post = CreateStaticPrimitive(bollardRoot.transform, "Post", PrimitiveType.Cylinder,
                new Vector3(0f, 0.45f, 0f), new Vector3(0.20f, 0.42f, 0.20f), mats.ConeOrange, keepCollider: false);
            GameObject band = CreateStaticPrimitive(bollardRoot.transform, "ReflectiveBand", PrimitiveType.Cylinder,
                new Vector3(0f, 0.62f, 0f), new Vector3(0.21f, 0.08f, 0.21f), stripeMat, keepCollider: false);

            DisableShadowCasting(basePlate);
            DisableShadowCasting(post);
            DisableShadowCasting(band);
        }

        private static void DisableShadowCasting(GameObject go)
        {
            if (go != null && go.TryGetComponent(out Renderer rend))
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static GarageBusShowcaseController CreateShowcaseBus(CampusVisualEnvironmentFactory.BusMaterialSet busMaterials)
        {
            GameObject showcaseRoot = new GameObject("ShowcaseBusRoot");
            showcaseRoot.transform.position = new Vector3(0f, 0.25f, 0f);
            showcaseRoot.transform.rotation = Quaternion.Euler(0f, -15f, 0f);

            GameObject busGo = new GameObject("ShowcaseBus");
            busGo.transform.SetParent(showcaseRoot.transform, false);

            CampusVisualEnvironmentFactory.BusVisualBuildResult busVisuals =
                CampusVisualEnvironmentFactory.BuildBusVisualHierarchy(busGo.transform, busMaterials);

            BusCosmeticsVisualizer cosmeticsVisualizer = busGo.AddComponent<BusCosmeticsVisualizer>();
            cosmeticsVisualizer.ConfigureVisuals(
                busVisuals.PaintRenderers,
                busVisuals.AccessoryMount,
                busVisuals.SecondaryPaintRenderers);

            SerializedObject cosmeticsSo = new SerializedObject(cosmeticsVisualizer);
            AssignObjectArray(cosmeticsSo.FindProperty("_paintRenderers"), busVisuals.PaintRenderers);
            AssignObjectArray(cosmeticsSo.FindProperty("_secondaryPaintRenderers"), busVisuals.SecondaryPaintRenderers);
            cosmeticsSo.FindProperty("_accessoryMount").objectReferenceValue = busVisuals.AccessoryMount;
            cosmeticsSo.ApplyModifiedPropertiesWithoutUndo();

            GarageBusShowcaseController showcaseController = showcaseRoot.AddComponent<GarageBusShowcaseController>();
            showcaseController.Configure(cosmeticsVisualizer, showcaseRoot.transform, 18f);
            SerializedObject showcaseSo = new SerializedObject(showcaseController);
            showcaseSo.FindProperty("_cosmeticsVisualizer").objectReferenceValue = cosmeticsVisualizer;
            showcaseSo.FindProperty("_showcaseRoot").objectReferenceValue = showcaseRoot.transform;
            showcaseSo.FindProperty("_rotateSpeedDegreesPerSecond").floatValue = 18f;
            showcaseSo.FindProperty("_rotateInPlayMode").boolValue = true;
            showcaseSo.ApplyModifiedPropertiesWithoutUndo();

            return showcaseController;
        }

        private static void CreateShowcaseCamera(CampusUiThemeAsset theme)
        {
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.SurfaceBase;
            cameraGo.AddComponent<AudioListener>();
            CampusVisualEnvironmentFactory.EnableCameraPostProcessing(cam);

            // Encuadre 3/4 completo en el área derecha visible (53%..91% horizontal) sin recorte
            cameraGo.transform.position = new Vector3(11.2f, 4.8f, 12.2f);
            cameraGo.transform.LookAt(new Vector3(3.74f, 1.65f, -3.43f));
        }

        private static CareerManager CreateCareerManager()
        {
            GameObject managerGo = new GameObject("CareerManager");
            CareerManager careerManager = managerGo.AddComponent<CareerManager>();

            string[] tuningGuids = AssetDatabase.FindAssets("t:TuningProfile");
            if (tuningGuids != null && tuningGuids.Length > 0)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(tuningGuids[0]);
                TuningProfile profile = AssetDatabase.LoadAssetAtPath<TuningProfile>(assetPath);
                if (profile != null)
                {
                    SerializedObject so = new SerializedObject(careerManager);
                    so.FindProperty("_tuningProfile").objectReferenceValue = profile;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            return careerManager;
        }

        private static void CreateEventSystem()
        {
            GameObject eventSystemGo = new GameObject("EventSystem", typeof(EventSystem));
            Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null)
            {
                eventSystemGo.AddComponent(inputModuleType);
            }
            else
            {
                eventSystemGo.AddComponent<StandaloneInputModule>();
            }
        }

        private static void BuildMainMenuCanvas(
            CareerManager careerManager,
            GarageBusShowcaseController showcaseController,
            CampusUiThemeAsset theme)
        {
            GameObject canvasGo = new GameObject(
                "Canvas_MainMenu",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Sprite panelSkin = theme.PanelSkin;
            Sprite cardSkin = theme.CardSkin;
            Sprite buttonSkin = theme.ButtonSkin;
            Sprite pillSkin = theme.PillSkin;
            Sprite progressSkin = theme.LedHousingSkin != null ? theme.LedHousingSkin : theme.PillSkin;
            Sprite swatchSkin = theme.PillSkin;

            Sprite iconUser = LoadIconSprite("user.png");
            Sprite iconStar = LoadIconSprite("star.png");
            Sprite iconCoin = LoadIconSprite("currency-eur.png");
            Sprite iconChart = LoadIconSprite("chart-bar.png");
            Sprite iconGear = LoadIconSprite("gear.png");
            Sprite iconExit = LoadIconSprite("sign-out.png");
            Sprite iconBus = LoadIconSprite("bus.png");
            Sprite iconPlay = LoadIconSprite("play.png");
            Sprite iconTrash = LoadIconSprite("trash.png");
            Sprite iconCalendar = LoadIconSprite("calendar-blank.png");
            Sprite iconClock = LoadIconSprite("clock.png");
            Sprite iconWrench = LoadIconSprite("wrench.png");
            Sprite iconCustomize = LoadIconSprite("storefront.png");
            Sprite iconBack = LoadIconSprite("arrow-left.png");
            Sprite iconWarning = LoadIconSprite("warning.png");
            Sprite iconLock = LoadIconSprite("lock.png");
            Sprite iconCheck = LoadIconSprite("star.png");

            // =========================================================
            // BARRA SUPERIOR ESTANDARIZADA (76 px, columna izq x=28..868)
            // =========================================================
            GameObject headerPanel = CreateSkinnedBorderedPanel(
                canvasGo.transform,
                "Panel_Header",
                panelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, HeaderHeight),
                1.4f);

            // Bloque Conductor (x = 28, ancho 350 -> 28..378)
            CreateIconImage(
                headerPanel.transform,
                "Icon_HeaderUser",
                iconUser,
                theme.OchreAccent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(36f, 36f));

            TextMeshProUGUI headerDriverNameText = CreateText(
                headerPanel.transform,
                "Text_HeaderDriverName",
                "Conductor",
                21f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(74f, 12f), new Vector2(304f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI headerScheduleText = CreateText(
                headerPanel.transform,
                "Text_HeaderSchedule",
                "Sem 1/52 · Lunes · Jor 1/260",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(74f, -13f), new Vector2(304f, 24f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // Pill Reputación (x = 394, ancho 190 -> 394..584)
            GameObject repBadge = CreateSkinnedBorderedPanel(
                headerPanel.transform,
                "Badge_HeaderReputation",
                pillSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(394f, 0f), new Vector2(190f, 44f), 1.2f);
            CreateIconImage(
                repBadge.transform,
                "Icon_RepStar",
                iconStar,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(22f, 22f));
            TextMeshProUGUI headerRepText = CreateText(
                repBadge.transform,
                "Text_HeaderReputation",
                "50.0",
                20f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(-60f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // Pill Saldo (x = 598, ancho 270 -> 598..868 alineado al borde derecho del Hub)
            GameObject balanceBadge = CreateSkinnedBorderedPanel(
                headerPanel.transform,
                "Badge_HeaderBalance",
                pillSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(598f, 0f), new Vector2(270f, 44f), 1.2f);
            CreateIconImage(
                balanceBadge.transform,
                "Icon_BalanceCoin",
                iconCoin,
                theme.BusGreenSoft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(22f, 22f));
            TextMeshProUGUI headerBalanceText = CreateText(
                balanceBadge.transform,
                "Text_HeaderBalance",
                "0.00 €",
                20f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.BusGreenSoft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(-60f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // Bloque derecho Header (margen -28 px)
            Button navStatsBtn = CreateIconButton(
                headerPanel.transform, "Btn_NavStats", "Estadísticas", iconChart,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-386f, 0f), new Vector2(182f, 46f), ButtonRole.Neutral, 18f);

            Button navSettingsBtn = CreateIconButton(
                headerPanel.transform, "Btn_NavSettings", "Configuración", iconGear,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-176f, 0f), new Vector2(196f, 46f), ButtonRole.Neutral, 18f);

            Button exitToProfilesBtn = CreateIconButton(
                headerPanel.transform, "Btn_ExitToProfiles", "Salir", iconExit,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(134f, 46f), ButtonRole.Danger, 18f);

            // =========================================================
            // PANTALLA 1: GESTIÓN DE PERFILES / GUARDADOS (x=28..868)
            // =========================================================
            GameObject profilesPanel = CreateSkinnedBorderedPanel(
                canvasGo.transform,
                "Panel_ProfilesScreen",
                panelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                1.5f);
            SetStretchOffsets(profilesPanel, LeftColumnX, 28f, LeftColumnX + LeftColumnWidth, -28f);

            GameObject profilesTopBar = CreateSkinnedBorderedPanel(
                profilesPanel.transform,
                "Panel_ProfilesTopBar",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(-44f, 76f), 1.2f);

            CreateIconImage(
                profilesTopBar.transform,
                "Icon_AppLogo",
                iconBus,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), new Vector2(40f, 40f));

            CreateText(
                profilesTopBar.transform,
                "Text_AppBrandTitle",
                "CAMPUS BUS DRIVER · CÁCERES",
                23f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(74f, 11f), new Vector2(520f, 32f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateText(
                profilesTopBar.transform,
                "Text_AppBrandSubtitle",
                "Selecciona o crea un perfil de conductor",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(74f, -14f), new Vector2(460f, 24f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            Button profilesSettingsBtn = CreateIconButton(
                profilesTopBar.transform, "Btn_ProfilesSettings", "Ajustes", iconGear,
                buttonSkin, theme,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-16f, 0f), new Vector2(150f, 46f), ButtonRole.Neutral, 18f);

            GameObject newProfileCard = CreateSkinnedBorderedPanel(
                profilesPanel.transform,
                "Card_NewProfile",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(-44f, 106f), 1.2f);

            CreateText(
                newProfileCard.transform,
                "Text_NewProfileLabel",
                "NUEVA PARTIDA",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -10f), new Vector2(260f, 24f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TMP_InputField profileInput = CreateInputField(
                newProfileCard.transform,
                "Input_ProfileName",
                "Nombre del conductor...",
                cardSkin,
                theme,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(18f, 16f), new Vector2(-268f, 48f));

            Button createProfileBtn = CreateIconButton(
                newProfileCard.transform,
                "Btn_CreateProfile",
                "+ Nueva Partida",
                iconPlay,
                buttonSkin, theme,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-18f, 16f), new Vector2(220f, 48f),
                ButtonRole.Primary,
                18f);

            TextMeshProUGUI profilesFeedbackText = CreateText(
                profilesPanel.transform,
                "Text_ProfilesFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -226f), new Vector2(-48f, 26f),
                theme,
                FontStyles.Italic);

            CreateText(
                profilesPanel.transform,
                "Text_SavedProfilesHeading",
                "PERFILES GUARDADOS",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -258f), new Vector2(-48f, 24f),
                theme,
                FontStyles.Bold);

            const int maxProfileSlots = 4;
            GameObject[] profileCardContainers = new GameObject[maxProfileSlots];
            Button[] profileSelectButtons = new Button[maxProfileSlots];
            Button[] profileDeleteButtons = new Button[maxProfileSlots];
            TextMeshProUGUI[] profileCardNameTexts = new TextMeshProUGUI[maxProfileSlots];
            TextMeshProUGUI[] profileCardSubtitleTexts = new TextMeshProUGUI[maxProfileSlots];
            TextMeshProUGUI[] profileCardRepTexts = new TextMeshProUGUI[maxProfileSlots];
            TextMeshProUGUI[] profileCardBalanceTexts = new TextMeshProUGUI[maxProfileSlots];

            for (int i = 0; i < maxProfileSlots; i++)
            {
                float y = -288f - (i * 128f);
                GameObject card = CreateSkinnedBorderedPanel(
                    profilesPanel.transform,
                    $"Card_ProfileSlot_{i}",
                    cardSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y), new Vector2(-44f, 114f), 1.3f);

                CreateIconImage(
                    card.transform,
                    "Icon_ProfileUser",
                    iconUser,
                    theme.OchreAccent,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(18f, 0f), new Vector2(40f, 40f));

                profileCardNameTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileName_{i}",
                    $"Conductor {i + 1}",
                    21f,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(74f, -12f), new Vector2(360f, 30f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                profileCardSubtitleTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileSubtitle_{i}",
                    "Sem 1 · Jor 0/260",
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(74f, -45f), new Vector2(300f, 24f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap);

                CreateIconImage(
                    card.transform,
                    "Icon_ProfileRep",
                    iconStar,
                    theme.SignalAmber,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(74f, 15f), new Vector2(18f, 18f));
                profileCardRepTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileRep_{i}",
                    "50.0",
                    theme.MinTextSize,
                    TextRole.Data,
                    TextAlignmentOptions.MidlineLeft,
                    theme.SignalAmber,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(98f, 12f), new Vector2(76f, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                CreateIconImage(
                    card.transform,
                    "Icon_ProfileCoin",
                    iconCoin,
                    theme.BusGreenSoft,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(184f, 15f), new Vector2(18f, 18f));
                profileCardBalanceTexts[i] = CreateText(
                    card.transform,
                    $"Text_ProfileBalance_{i}",
                    "0 €",
                    theme.MinTextSize,
                    TextRole.Data,
                    TextAlignmentOptions.MidlineLeft,
                    theme.BusGreenSoft,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(208f, 12f), new Vector2(140f, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                Button loadBtn = CreateButton(
                    card.transform,
                    $"Btn_ProfileSlot_{i}",
                    "Cargar",
                    buttonSkin, theme,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-78f, 0f), new Vector2(132f, 48f),
                    ButtonRole.Secondary,
                    18f);

                Button deleteBtn = CreateIconOnlyButton(
                    card.transform,
                    $"Btn_DeleteProfile_{i}",
                    iconTrash,
                    buttonSkin, theme,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-16f, 0f), new Vector2(50f, 48f),
                    ButtonRole.Danger,
                    22f);

                profileCardContainers[i] = card;
                profileSelectButtons[i] = loadBtn;
                profileDeleteButtons[i] = deleteBtn;
            }

            // =========================================================
            // PANTALLA 2: HUB COMPACTO SIN HUECOS MUERTOS (Panel_GameHub)
            // Ancho 840 px, anclado arriba en y=-92, altura justa 802 px
            // =========================================================
            GameObject hubPanel = CreateSkinnedBorderedPanel(
                canvasGo.transform,
                "Panel_GameHub",
                panelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(LeftColumnX, ModalTopOffset), new Vector2(LeftColumnWidth, 802f), 1.5f);

            // 1. Cabecera del Hub (54 px, y = -18 -> -72)
            GameObject hubHeaderRow = new GameObject("Header_Hub", typeof(RectTransform));
            hubHeaderRow.transform.SetParent(hubPanel.transform, false);
            RectTransform hubHeaderRt = hubHeaderRow.GetComponent<RectTransform>();
            hubHeaderRt.anchorMin = new Vector2(0f, 1f);
            hubHeaderRt.anchorMax = new Vector2(0f, 1f);
            hubHeaderRt.pivot = new Vector2(0f, 1f);
            hubHeaderRt.anchoredPosition = new Vector2(22f, -18f);
            hubHeaderRt.sizeDelta = new Vector2(796f, 54f);

            CreateIconImage(
                hubHeaderRow.transform,
                "Icon_HubBus",
                iconBus,
                theme.SignalAmber,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(32f, 32f));

            CreateText(
                hubHeaderRow.transform,
                "Text_HubTitle",
                "GARAJE PRINCIPAL · LÍNEA CAMPUS",
                23f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(540f, 36f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject hubPeriodBadge = CreateSkinnedBorderedPanel(
                hubHeaderRow.transform,
                "Badge_HubPeriod",
                pillSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(198f, 38f), 1.2f);
            TextMeshProUGUI hubPeriodPillText = CreateText(
                hubPeriodBadge.transform,
                "Text_HubPeriod",
                "Enero · Año 1",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.OchreAccent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-16f, -4f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // 2. Card_WeeklyCalendar (352 px, y = -86 -> -438)
            GameObject calendarCard = CreateSkinnedBorderedPanel(
                hubPanel.transform,
                "Card_WeeklyCalendar",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -86f), new Vector2(796f, 352f), 1.4f);

            CreateIconImage(
                calendarCard.transform,
                "Icon_CalendarHeader",
                iconCalendar,
                theme.CalendarCurrentAccent,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -18f), new Vector2(24f, 24f));

            TextMeshProUGUI calendarHeaderTitleText = CreateText(
                calendarCard.transform,
                "Text_CalendarHeaderTitle",
                "Enero · Año 1 · SEMANA 1/52",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(48f, -15f), new Vector2(360f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI calendarSeasonProgressText = CreateText(
                calendarCard.transform,
                "Text_CalendarSeasonProgress",
                "Jor 1 / 260",
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.OchreAccent,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-240f, -15f), new Vector2(150f, 30f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Button openAnnualCalendarBtn = CreateIconButton(
                calendarCard.transform,
                "Btn_OpenAnnualCalendar",
                "Ver Año Completo",
                iconCalendar,
                buttonSkin, theme,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -12f), new Vector2(214f, 38f),
                ButtonRole.Secondary,
                18f);

            // 7 viñetas interactivas LUN..DOM
            Button[] calendarDayButtons = new Button[DayCodes.Length];
            Image[] calendarDayBgs = new Image[DayCodes.Length];
            Outline[] calendarDayOutlines = new Outline[DayCodes.Length];
            TextMeshProUGUI[] calendarDayCodeTexts = new TextMeshProUGUI[DayCodes.Length];
            TextMeshProUGUI[] calendarDayShiftTexts = new TextMeshProUGUI[DayCodes.Length];
            TextMeshProUGUI[] calendarDayHoursTexts = new TextMeshProUGUI[DayCodes.Length];
            Image[] calendarDayStatusIcons = new Image[DayCodes.Length];
            GameObject[] calendarDayTodayBadges = new GameObject[DayCodes.Length];

            const float tileWidth = 102f;
            const float tileGap = 8f;
            const float tileStartX = 17f;
            for (int i = 0; i < DayCodes.Length; i++)
            {
                float x = tileStartX + i * (tileWidth + tileGap);
                GameObject tileGo = new GameObject($"DayTile_{DayCodes[i]}", typeof(RectTransform), typeof(Image), typeof(Button));
                tileGo.transform.SetParent(calendarCard.transform, false);

                RectTransform tileRt = tileGo.GetComponent<RectTransform>();
                tileRt.anchorMin = new Vector2(0f, 1f);
                tileRt.anchorMax = new Vector2(0f, 1f);
                tileRt.pivot = new Vector2(0f, 1f);
                tileRt.anchoredPosition = new Vector2(x, -60f);
                tileRt.sizeDelta = new Vector2(tileWidth, 176f);

                Image tileImg = tileGo.GetComponent<Image>();
                CampusUiTheme.ApplyImageSkin(tileImg, cardSkin, theme.SurfaceElevated);
                tileImg.raycastTarget = true;

                Outline tileOutline = CampusUiTheme.ApplyBorder(tileGo, theme.BorderGranite, 1.4f);

                Button tileBtn = tileGo.GetComponent<Button>();
                tileBtn.transition = Selectable.Transition.None;

                TextMeshProUGUI codeText = CreateText(
                    tileGo.transform,
                    "Text_DayCode",
                    DayCodes[i],
                    19f,
                    TextRole.Title,
                    TextAlignmentOptions.Center,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f), new Vector2(-8f, 28f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                TextMeshProUGUI shiftText = CreateText(
                    tileGo.transform,
                    "Text_DayShift",
                    i < 5 ? $"J.{i + 1}" : "DESC",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -40f), new Vector2(-8f, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                TextMeshProUGUI hoursText = CreateText(
                    tileGo.transform,
                    "Text_DayHours",
                    i < 5 ? "09-12" : "DESC",
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.Center,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -66f), new Vector2(-8f, 24f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap);

                GameObject todayBadge = CreateSkinnedPanel(
                    tileGo.transform,
                    "Badge_Today",
                    pillSkin,
                    theme.CalendarCurrentAccent,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 8f), new Vector2(64f, 24f));
                todayBadge.GetComponent<Image>().raycastTarget = false;
                CreateText(
                    todayBadge.transform,
                    "Text_Today",
                    "HOY",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.InkDark,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero,
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
                todayBadge.SetActive(false);

                Image statusIcon = CreateIconImage(
                    tileGo.transform,
                    "Icon_DayStatus",
                    iconCheck,
                    theme.CalendarCompletedText,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 38f), new Vector2(22f, 22f));
                statusIcon.enabled = false;

                calendarDayButtons[i] = tileBtn;
                calendarDayBgs[i] = tileImg;
                calendarDayOutlines[i] = tileOutline;
                calendarDayCodeTexts[i] = codeText;
                calendarDayShiftTexts[i] = shiftText;
                calendarDayHoursTexts[i] = hoursText;
                calendarDayStatusIcons[i] = statusIcon;
                calendarDayTodayBadges[i] = todayBadge;
            }

            // Franja inferior del calendario semanal
            GameObject detailStrip = CreateSkinnedBorderedPanel(
                calendarCard.transform,
                "Panel_CalendarDetailStrip",
                cardSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(-32f, 88f), 1.2f);

            Image calendarDetailIcon = CreateIconImage(
                detailStrip.transform,
                "Icon_CalendarDetail",
                iconCalendar,
                theme.CalendarCurrentAccent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(28f, 28f));

            TextMeshProUGUI calendarDetailTitleText = CreateText(
                detailStrip.transform,
                "Text_CalendarDetailTitle",
                "Lunes (Jornada 1) · Jornada Normal [HOY]",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -14f), new Vector2(-74f, 26f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI calendarDetailChipsText = CreateText(
                detailStrip.transform,
                "Text_CalendarDetailChips",
                "Servicio estándar · Sin modificadores especiales",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(58f, 14f), new Vector2(-74f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // 3. Card_NextShiftBrief (148 px, y = -452 -> -600): 2 tarjetas redondeadas lado a lado
            GameObject briefRow = new GameObject("Card_NextShiftBrief", typeof(RectTransform));
            briefRow.transform.SetParent(hubPanel.transform, false);
            RectTransform briefRt = briefRow.GetComponent<RectTransform>();
            briefRt.anchorMin = new Vector2(0f, 1f);
            briefRt.anchorMax = new Vector2(0f, 1f);
            briefRt.pivot = new Vector2(0f, 1f);
            briefRt.anchoredPosition = new Vector2(22f, -452f);
            briefRt.sizeDelta = new Vector2(796f, 148f);

            GameObject nextShiftCard = CreateSkinnedBorderedPanel(
                briefRow.transform,
                "Card_NextShift",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(391f, 148f), 1.3f);

            CreateIconImage(
                nextShiftCard.transform,
                "Icon_NextShiftClock",
                iconClock,
                theme.OchreAccent,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -16f), new Vector2(22f, 22f));

            CreateText(
                nextShiftCard.transform,
                "Text_NextShiftHeading",
                "PRÓXIMO TURNO",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -15f), new Vector2(-60f, 24f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI nextShiftSummaryText = CreateText(
                nextShiftCard.transform,
                "Text_NextShiftSummary",
                "09:00 - 12:00 · 6 paradas",
                22f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -52f), new Vector2(-32f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI nextShiftEventText = CreateText(
                nextShiftCard.transform,
                "Text_NextShiftEvent",
                "Jor 1/260 · Jornada Normal",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(16f, 18f), new Vector2(-32f, 28f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            GameObject equippedBusCard = CreateSkinnedBorderedPanel(
                briefRow.transform,
                "Card_EquippedBus",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(391f, 148f), 1.3f);

            CreateIconImage(
                equippedBusCard.transform,
                "Icon_EquippedBus",
                iconBus,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -16f), new Vector2(22f, 22f));

            CreateText(
                equippedBusCard.transform,
                "Text_EquippedBusHeading",
                "AUTOBÚS ACTUAL",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -15f), new Vector2(-60f, 24f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject hubSwatchGo = CreateSkinnedBorderedPanel(
                equippedBusCard.transform,
                "Img_HubPaintSwatch",
                swatchSkin,
                theme.BusGreen,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -54f), new Vector2(44f, 44f), 1.4f, Image.Type.Sliced);
            Image hubPaintSwatchImage = hubSwatchGo.GetComponent<Image>();
            hubPaintSwatchImage.raycastTarget = false;

            GameObject hubSwatchSecGo = CreateSkinnedPanel(
                hubSwatchGo.transform,
                "Img_HubPaintSwatchSecondary",
                swatchSkin,
                theme.SignalAmber,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(2f, -2f), new Vector2(18f, 18f), Image.Type.Sliced);
            Image hubPaintSwatchSecondaryImage = hubSwatchSecGo.GetComponent<Image>();
            hubPaintSwatchSecondaryImage.raycastTarget = false;

            TextMeshProUGUI equippedBusSummaryText = CreateText(
                equippedBusCard.transform,
                "Text_EquippedBusSummary",
                "Verde Campus Cáceres · Sin Accesorio",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(72f, -52f), new Vector2(-86f, 44f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI hubUpgradeTotalText = CreateText(
                equippedBusCard.transform,
                "Text_HubUpgradeTotal",
                "Mejoras instaladas: 0 / 30",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(72f, 18f), new Vector2(-86f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // 4. Fila de botones (72 px, y = -614 -> -686)
            Button navCustomizeBtn = CreateIconButton(
                hubPanel.transform,
                "Btn_NavCustomize",
                "Personalizar Autobús",
                iconCustomize,
                buttonSkin, theme,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -614f), new Vector2(391f, 72f),
                ButtonRole.Secondary,
                18f);

            Button navShopBtn = CreateIconButton(
                hubPanel.transform,
                "Btn_NavShop",
                "Tienda de Mejoras",
                iconWrench,
                buttonSkin, theme,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-22f, -614f), new Vector2(391f, 72f),
                ButtonRole.Secondary,
                18f);

            // 5. CTA Protagonista (82 px, y = -700 -> -782)
            Button playShiftBtn = CreateIconButton(
                hubPanel.transform,
                "Btn_PlayShift",
                "COMENZAR JORNADA (CÁCERES)",
                iconPlay,
                buttonSkin, theme,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -700f), new Vector2(796f, 82f),
                ButtonRole.Primary,
                24f);

            // =========================================================
            // SUBVENTANA 1: TIENDA DE MEJORAS (Panel_UpgradesModal)
            // =========================================================
            GameObject shopPanel = CreateLeftModalPanel(canvasGo.transform, "Panel_UpgradesModal", panelSkin, theme);
            Button shopBackBtn = CreateModalHeader(
                shopPanel.transform,
                "TIENDA DE MEJORAS",
                iconWrench,
                theme.OchreAccent,
                iconBack,
                iconCoin,
                theme,
                out TextMeshProUGUI upgradesBalanceText);

            TextMeshProUGUI upgradesFeedbackText = CreateText(
                shopPanel.transform,
                "Text_UpgradesFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(-44f, 26f),
                theme,
                FontStyles.Italic);

            Button[] upgradeButtons = new Button[UpgradeDisplayTitles.Length];
            TextMeshProUGUI[] upgradeButtonLabels = new TextMeshProUGUI[UpgradeDisplayTitles.Length];
            TextMeshProUGUI[] upgradeCardLevelTexts = new TextMeshProUGUI[UpgradeDisplayTitles.Length];
            Image[] upgradeLevelBlockImages = new Image[UpgradeDisplayTitles.Length * 5];

            for (int i = 0; i < UpgradeDisplayTitles.Length; i++)
            {
                float y = -112f - (i * 134f);
                GameObject card = CreateSkinnedBorderedPanel(
                    shopPanel.transform,
                    $"Card_Upgrade_{i}",
                    cardSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y), new Vector2(-44f, 118f), 1.3f);

                CreateIconImage(
                    card.transform,
                    "Icon_Upgrade",
                    iconWrench,
                    theme.OchreAccent,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(18f, -18f), new Vector2(28f, 28f));

                CreateText(
                    card.transform,
                    $"Text_UpgradeTitle_{i}",
                    UpgradeDisplayTitles[i],
                    20f,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(56f, -14f), new Vector2(210f, 28f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                CreateText(
                    card.transform,
                    $"Text_UpgradeDesc_{i}",
                    UpgradeSubtitles[i],
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(270f, -14f), new Vector2(338f, 28f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap);

                for (int b = 0; b < 5; b++)
                {
                    float bx = 56f + b * 68f;
                    GameObject blockGo = CreateSkinnedPanel(
                        card.transform,
                        $"LevelBlock_{i}_{b}",
                        progressSkin,
                        theme.ProgressTrackBackground,
                        new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(bx, 20f), new Vector2(60f, 16f));
                    Image blockImg = blockGo.GetComponent<Image>();
                    blockImg.raycastTarget = false;
                    CampusUiTheme.ApplyBorder(blockGo, theme.BorderGranite, 1f);
                    upgradeLevelBlockImages[(i * 5) + b] = blockImg;
                }

                upgradeCardLevelTexts[i] = CreateText(
                    card.transform,
                    $"Text_UpgradeLevel_{i}",
                    "Nv 0/5",
                    theme.MinTextSize,
                    TextRole.Data,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(408f, 16f), new Vector2(96f, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                Button buyBtn = CreateButton(
                    card.transform,
                    $"Btn_Upgrade_{i}",
                    "200 €",
                    buttonSkin, theme,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-18f, 0f), new Vector2(148f, 52f),
                    ButtonRole.Secondary,
                    19f);

                upgradeButtons[i] = buyBtn;
                upgradeButtonLabels[i] = buyBtn.GetComponentInChildren<TextMeshProUGUI>();
            }

            GarageShopUI garageShopUI = canvasGo.AddComponent<GarageShopUI>();
            SerializedObject shopUiSo = new SerializedObject(garageShopUI);
            shopUiSo.FindProperty("_theme").objectReferenceValue = theme;
            shopUiSo.FindProperty("_balanceText").objectReferenceValue = upgradesBalanceText;
            shopUiSo.FindProperty("_statusFeedbackText").objectReferenceValue = upgradesFeedbackText;
            shopUiSo.ApplyModifiedPropertiesWithoutUndo();

            // =========================================================
            // SUBVENTANA 2: PERSONALIZAR AUTOBÚS (Panel_CustomizeModal)
            // =========================================================
            GameObject customizePanel = CreateLeftModalPanel(canvasGo.transform, "Panel_CustomizeModal", panelSkin, theme);
            Button customizeBackBtn = CreateModalHeader(
                customizePanel.transform,
                "PERSONALIZAR AUTOBÚS",
                iconCustomize,
                theme.SignalAmber,
                iconBack,
                iconCoin,
                theme,
                out TextMeshProUGUI customizeBalanceText);

            TextMeshProUGUI customizeFeedbackText = CreateText(
                customizePanel.transform,
                "Text_CustomizeFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(-44f, 26f),
                theme,
                FontStyles.Italic);

            IReadOnlyList<CosmeticItemDefinition> catalogItems = CosmeticCatalog.CreateDefault().Items;
            var paints = new List<CosmeticItemDefinition>();
            var accessories = new List<CosmeticItemDefinition>();
            for (int i = 0; i < catalogItems.Count; i++)
            {
                if (catalogItems[i].Category == CosmeticCategory.BusPaint)
                {
                    paints.Add(catalogItems[i]);
                }
                else
                {
                    accessories.Add(catalogItems[i]);
                }
            }

            int totalCosmetics = paints.Count + accessories.Count;
            Button[] cosmeticButtons = new Button[totalCosmetics];
            TextMeshProUGUI[] cosmeticButtonLabels = new TextMeshProUGUI[totalCosmetics];
            string[] cosmeticItemIds = new string[totalCosmetics];
            Image[] paintSwatchPrimary = new Image[totalCosmetics];
            Image[] paintSwatchSecondary = new Image[totalCosmetics];

            CreateText(
                customizePanel.transform,
                "Text_PaintsSectionHeading",
                "PINTURAS DE CARROCERÍA",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -114f), new Vector2(-44f, 24f),
                theme,
                FontStyles.Bold);

            int cosIdx = 0;
            for (int p = 0; p < paints.Count; p++)
            {
                CosmeticItemDefinition item = paints[p];
                int col = p % 2;
                int row = p / 2;
                float x = 22f + col * 405f;
                float y = -146f - row * 144f;

                GameObject card = CreateSkinnedBorderedPanel(
                    customizePanel.transform,
                    $"Card_Paint_{item.Id}",
                    cardSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(391f, 130f), 1.3f);

                GameObject swatchPrimaryGo = CreateSkinnedBorderedPanel(
                    card.transform,
                    "Swatch_Primary",
                    swatchSkin,
                    new Color(item.PrimaryColor.R, item.PrimaryColor.G, item.PrimaryColor.B, item.PrimaryColor.A),
                    theme.BorderGranite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f, -16f), new Vector2(48f, 48f), 1.4f, Image.Type.Sliced);
                Image primarySwatch = swatchPrimaryGo.GetComponent<Image>();
                primarySwatch.raycastTarget = false;

                GameObject swatchSecondaryGo = CreateSkinnedPanel(
                    swatchPrimaryGo.transform,
                    "Swatch_Secondary",
                    swatchSkin,
                    new Color(item.SecondaryColor.R, item.SecondaryColor.G, item.SecondaryColor.B, item.SecondaryColor.A),
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(2f, -2f), new Vector2(18f, 18f), Image.Type.Sliced);
                Image secondarySwatch = swatchSecondaryGo.GetComponent<Image>();
                secondarySwatch.raycastTarget = false;

                CreateText(
                    card.transform,
                    $"Text_CosmeticTitle_{item.Id}",
                    item.DisplayName,
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(76f, -16f), new Vector2(-92f, 46f),
                    theme,
                    FontStyles.Bold);

                Button actionBtn = CreateButton(
                    card.transform,
                    $"Btn_Cosmetic_{item.Id}",
                    item.DisplayName,
                    buttonSkin, theme,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 14f), new Vector2(359f, 42f),
                    ButtonRole.Secondary,
                    18f);

                cosmeticItemIds[cosIdx] = item.Id;
                cosmeticButtons[cosIdx] = actionBtn;
                cosmeticButtonLabels[cosIdx] = actionBtn.GetComponentInChildren<TextMeshProUGUI>();
                paintSwatchPrimary[cosIdx] = primarySwatch;
                paintSwatchSecondary[cosIdx] = secondarySwatch;
                cosIdx++;
            }

            CreateText(
                customizePanel.transform,
                "Text_AccessoriesSectionHeading",
                "ACCESORIOS EXTERIORES",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -450f), new Vector2(-44f, 24f),
                theme,
                FontStyles.Bold);

            for (int a = 0; a < accessories.Count; a++)
            {
                CosmeticItemDefinition item = accessories[a];
                int col = a % 2;
                int row = a / 2;
                float x = 22f + col * 405f;
                float y = -482f - row * 144f;

                GameObject card = CreateSkinnedBorderedPanel(
                    customizePanel.transform,
                    $"Card_Accessory_{item.Id}",
                    cardSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(391f, 130f), 1.3f);

                CreateIconImage(
                    card.transform,
                    "Icon_Accessory",
                    a == 0 ? iconBus : iconStar,
                    a == 0 ? theme.TextMutedOnDark : theme.SignalAmber,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(18f, -20f), new Vector2(36f, 36f));

                CreateText(
                    card.transform,
                    $"Text_CosmeticTitle_{item.Id}",
                    item.DisplayName,
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(68f, -16f), new Vector2(-84f, 46f),
                    theme,
                    FontStyles.Bold);

                Button actionBtn = CreateButton(
                    card.transform,
                    $"Btn_Cosmetic_{item.Id}",
                    item.DisplayName,
                    buttonSkin, theme,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 14f), new Vector2(359f, 42f),
                    ButtonRole.Secondary,
                    18f);

                cosmeticItemIds[cosIdx] = item.Id;
                cosmeticButtons[cosIdx] = actionBtn;
                cosmeticButtonLabels[cosIdx] = actionBtn.GetComponentInChildren<TextMeshProUGUI>();
                cosIdx++;
            }

            // =========================================================
            // SUBVENTANA 3: ESTADÍSTICAS GLOBALES (Panel_StatsModal)
            // =========================================================
            GameObject statsPanel = CreateLeftModalPanel(canvasGo.transform, "Panel_StatsModal", panelSkin, theme);
            Button statsBackBtn = CreateModalHeader(
                statsPanel.transform,
                "ESTADÍSTICAS GLOBALES",
                iconChart,
                theme.OchreAccent,
                iconBack,
                null,
                theme,
                out _);

            TextMeshProUGUI statsHeaderSubtitle = CreateText(
                statsPanel.transform,
                "Text_StatsHeaderSubtitle",
                "Conductor · Temporada 52 semanas",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineRight,
                theme.TextMutedOnDark,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(280f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            var statsKpiValues = new TextMeshProUGUI[8];

            // KPI 0: Progreso de Temporada (con barra progressSkin)
            GameObject kpi1 = CreateKpiCard(statsPanel.transform, "KPI_SeasonProgress", 0, 0,
                "PROGRESO TEMPORADA", iconCalendar, theme.CalendarCurrentAccent,
                cardSkin, theme, out TextMeshProUGUI statProgressValueText, out _);
            statsKpiValues[0] = statProgressValueText;

            GameObject progTrack = CreateSkinnedPanel(
                kpi1.transform,
                "ProgressBar_Track",
                progressSkin,
                theme.ProgressTrackBackground,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(-36f, 16f));
            progTrack.GetComponent<Image>().raycastTarget = false;
            CampusUiTheme.ApplyBorder(progTrack, theme.BorderGranite, 1f);

            GameObject progFillGo = new GameObject("ProgressBar_Fill", typeof(RectTransform), typeof(Image));
            progFillGo.transform.SetParent(progTrack.transform, false);
            RectTransform progFillRt = progFillGo.GetComponent<RectTransform>();
            progFillRt.anchorMin = Vector2.zero;
            progFillRt.anchorMax = Vector2.one;
            progFillRt.offsetMin = Vector2.zero;
            progFillRt.offsetMax = Vector2.zero;
            Image statProgressBarFill = progFillGo.GetComponent<Image>();
            statProgressBarFill.sprite = progressSkin;
            statProgressBarFill.color = theme.BusGreenSoft;
            statProgressBarFill.type = Image.Type.Filled;
            statProgressBarFill.fillMethod = Image.FillMethod.Horizontal;
            statProgressBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            statProgressBarFill.fillAmount = 0f;
            statProgressBarFill.raycastTarget = false;

            // KPI 1: Jornadas Completadas
            CreateKpiCard(statsPanel.transform, "KPI_ShiftsCompleted", 1, 0,
                "JORNADAS COMPLETADAS", iconCheck, theme.BusGreenSoft,
                cardSkin, theme, out TextMeshProUGUI statCompletedValueText, out _);
            statsKpiValues[1] = statCompletedValueText;

            // KPI 2: Objetivos Cumplidos
            CreateKpiCard(statsPanel.transform, "KPI_ObjectivesMet", 0, 1,
                "OBJETIVOS CUMPLIDOS", iconStar, theme.SignalAmber,
                cardSkin, theme, out TextMeshProUGUI statObjectivesValueText, out _);
            statsKpiValues[2] = statObjectivesValueText;

            // KPI 3: Pasajeros Transportados
            CreateKpiCard(statsPanel.transform, "KPI_Passengers", 1, 1,
                "PASAJEROS TRANSPORTADOS", iconUser, theme.OchreAccent,
                cardSkin, theme, out TextMeshProUGUI statPassengersValueText, out _);
            statsKpiValues[3] = statPassengersValueText;

            // KPI 4: Ingresos Acumulados
            CreateKpiCard(statsPanel.transform, "KPI_Earnings", 0, 2,
                "INGRESOS ACUMULADOS", iconCoin, theme.BusGreenSoft,
                cardSkin, theme, out TextMeshProUGUI statEarningsValueText, out _);
            statsKpiValues[4] = statEarningsValueText;

            // KPI 5: Reputación (Actual + Barra de Rango Min/Current/Max)
            GameObject kpiRep = CreateKpiCard(statsPanel.transform, "KPI_Reputation", 1, 2,
                "REPUTACIÓN ACTUAL", iconStar, theme.SignalAmber,
                cardSkin, theme, out TextMeshProUGUI statReputationValueText, out TextMeshProUGUI statReputationRangeText, includeSubtext: true);
            statsKpiValues[5] = statReputationValueText;

            // Reacomoda subtexto ligeramente arriba de la barra de rango
            RectTransform repSubRt = statReputationRangeText.GetComponent<RectTransform>();
            repSubRt.anchoredPosition = new Vector2(20f, 36f);

            GameObject repTrack = CreateSkinnedPanel(
                kpiRep.transform,
                "RepRangeBar_Track",
                progressSkin,
                theme.ProgressTrackBackground,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(-36f, 14f));
            repTrack.GetComponent<Image>().raycastTarget = false;
            CampusUiTheme.ApplyBorder(repTrack, theme.BorderGranite, 1f);

            GameObject repCurrentGo = new GameObject("RepRangeBar_Current", typeof(RectTransform), typeof(Image));
            repCurrentGo.transform.SetParent(repTrack.transform, false);
            RectTransform repCurrentRt = repCurrentGo.GetComponent<RectTransform>();
            repCurrentRt.anchorMin = Vector2.zero;
            repCurrentRt.anchorMax = Vector2.one;
            repCurrentRt.offsetMin = Vector2.zero;
            repCurrentRt.offsetMax = Vector2.zero;
            Image statsRepCurrentBar = repCurrentGo.GetComponent<Image>();
            statsRepCurrentBar.sprite = progressSkin;
            statsRepCurrentBar.color = theme.SignalAmber;
            statsRepCurrentBar.type = Image.Type.Filled;
            statsRepCurrentBar.fillMethod = Image.FillMethod.Horizontal;
            statsRepCurrentBar.fillOrigin = (int)Image.OriginHorizontal.Left;
            statsRepCurrentBar.fillAmount = 0.5f;
            statsRepCurrentBar.raycastTarget = false;

            RectTransform statsRepMinMarker = CreateRangeMarker(repTrack.transform, "Marker_RepMin", theme.AlertRed, 0.5f);
            RectTransform statsRepMaxMarker = CreateRangeMarker(repTrack.transform, "Marker_RepMax", theme.BusGreenSoft, 0.5f);

            // KPI 6: Incidentes Totales
            CreateKpiCard(statsPanel.transform, "KPI_Incidents", 0, 3,
                "INCIDENTES TOTALES", iconWarning, theme.AlertRed,
                cardSkin, theme, out TextMeshProUGUI statIncidentsValueText, out _);
            statsKpiValues[6] = statIncidentsValueText;

            // KPI 7: Abandonos
            CreateKpiCard(statsPanel.transform, "KPI_Abandoned", 1, 3,
                "JORNADAS ABANDONADAS", iconExit, theme.AlertRed,
                cardSkin, theme, out TextMeshProUGUI statAbandonedValueText, out _);
            statsKpiValues[7] = statAbandonedValueText;

            // =========================================================
            // SUBVENTANA 4: CALENDARIO ANUAL INT-08 (Panel_AnnualCalendarModal)
            // =========================================================
            GameObject annualCalendarPanel = CreateLeftModalPanel(canvasGo.transform, "Panel_AnnualCalendarModal", panelSkin, theme);
            Button annualCalendarBackBtn = CreateModalHeader(
                annualCalendarPanel.transform,
                "CALENDARIO ANUAL · AÑO 1",
                iconCalendar,
                theme.CalendarCurrentAccent,
                iconBack,
                null,
                theme,
                out _,
                out TextMeshProUGUI annualCalendarTitleText);

            TextMeshProUGUI annualCalendarMonthSubtitleText = CreateText(
                annualCalendarPanel.transform,
                "Text_AnnualMonthSubtitle",
                "Enero · Semanas 1-5 · Mes en curso",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineRight,
                theme.OchreAccent,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-22f, -24f), new Vector2(280f, 26f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // Botonera 12 meses (2 filas x 6)
            Button[] annualMonthButtons = new Button[AnnualCalendarSchedule.MonthCount];
            Image[] annualMonthBackgrounds = new Image[AnnualCalendarSchedule.MonthCount];
            Outline[] annualMonthOutlines = new Outline[AnnualCalendarSchedule.MonthCount];

            for (int m = 0; m < AnnualCalendarSchedule.MonthCount; m++)
            {
                int col = m % 6;
                int row = m / 6;
                float x = 22f + col * (126f + 8f);
                float y = -86f - row * (38f + 8f);

                Button monthBtn = CreateButton(
                    annualCalendarPanel.transform,
                    $"Btn_AnnualMonth_{m + 1}",
                    ShortMonthNames[m],
                    buttonSkin, theme,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(126f, 38f),
                    ButtonRole.Neutral,
                    18f);
                Outline monthOutline = CampusUiTheme.ApplyBorder(monthBtn.gameObject, theme.BorderGranite, 1.2f);
                annualMonthButtons[m] = monthBtn;
                annualMonthBackgrounds[m] = monthBtn.GetComponent<Image>();
                annualMonthOutlines[m] = monthOutline;
            }

            // Cabecera LUN..DOM
            const float annualCellWidth = 106f;
            const float annualCellHeight = 108f;
            const float annualCellGap = 8f;
            const float annualGridStartX = 25f;

            for (int d = 0; d < DayCodes.Length; d++)
            {
                float x = annualGridStartX + d * (annualCellWidth + annualCellGap);
                CreateText(
                    annualCalendarPanel.transform,
                    $"Text_AnnualWeekday_{DayCodes[d]}",
                    DayCodes[d],
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    d < 5 ? theme.TextMutedOnDark : theme.CalendarWeekendText,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, -180f), new Vector2(annualCellWidth, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
            }

            // Cuadrícula 5x7 (35 casillas)
            const int annualCellCount = 35;
            GameObject[] annualDayCellContainers = new GameObject[annualCellCount];
            Button[] annualDayCellButtons = new Button[annualCellCount];
            Image[] annualDayCellBgs = new Image[annualCellCount];
            Outline[] annualDayCellOutlines = new Outline[annualCellCount];
            TextMeshProUGUI[] annualDayNumberTexts = new TextMeshProUGUI[annualCellCount];
            TextMeshProUGUI[] annualDayHoursTexts = new TextMeshProUGUI[annualCellCount];
            TextMeshProUGUI[] annualDayEventTexts = new TextMeshProUGUI[annualCellCount];
            Image[] annualDayEventIcons = new Image[annualCellCount];
            Image[] annualDayLockIcons = new Image[annualCellCount];
            GameObject[] annualDayTodayBadges = new GameObject[annualCellCount];

            for (int i = 0; i < annualCellCount; i++)
            {
                int col = i % 7;
                int row = i / 7;
                float x = annualGridStartX + col * (annualCellWidth + annualCellGap);
                float y = -210f - row * (annualCellHeight + annualCellGap);

                GameObject cellGo = new GameObject($"AnnualDayCell_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                cellGo.transform.SetParent(annualCalendarPanel.transform, false);

                RectTransform cellRt = cellGo.GetComponent<RectTransform>();
                cellRt.anchorMin = new Vector2(0f, 1f);
                cellRt.anchorMax = new Vector2(0f, 1f);
                cellRt.pivot = new Vector2(0f, 1f);
                cellRt.anchoredPosition = new Vector2(x, y);
                cellRt.sizeDelta = new Vector2(annualCellWidth, annualCellHeight);

                Image cellBg = cellGo.GetComponent<Image>();
                CampusUiTheme.ApplyImageSkin(cellBg, cardSkin, theme.SurfaceElevated);
                cellBg.raycastTarget = true;

                Outline cellOutline = CampusUiTheme.ApplyBorder(cellGo, theme.BorderGranite, 1.2f);
                Button cellBtn = cellGo.GetComponent<Button>();
                cellBtn.transition = Selectable.Transition.None;

                TextMeshProUGUI numText = CreateText(
                    cellGo.transform,
                    "Text_CellDayNumber",
                    (i + 1).ToString(),
                    theme.MinTextSize,
                    TextRole.Title,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextOnDark,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(9f, -6f), new Vector2(36f, 24f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                Image lockIcon = CreateIconImage(
                    cellGo.transform,
                    "Icon_CellLock",
                    iconLock,
                    theme.TextMutedOnDark,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-8f, -9f), new Vector2(16f, 16f));
                lockIcon.enabled = false;

                Image eventIcon = CreateIconImage(
                    cellGo.transform,
                    "Icon_CellEvent",
                    iconWarning,
                    theme.OchreAccent,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-28f, -9f), new Vector2(16f, 16f));
                eventIcon.enabled = false;

                GameObject cellTodayBadge = CreateSkinnedPanel(
                    cellGo.transform,
                    "Badge_CellToday",
                    pillSkin,
                    theme.CalendarCurrentAccent,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-6f, -6f), new Vector2(48f, 22f));
                cellTodayBadge.GetComponent<Image>().raycastTarget = false;
                CreateText(
                    cellTodayBadge.transform,
                    "Text_Today",
                    "HOY",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.Center,
                    theme.InkDark,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero,
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
                cellTodayBadge.SetActive(false);

                TextMeshProUGUI cellHoursText = CreateText(
                    cellGo.transform,
                    "Text_CellHours",
                    col < 5 ? "09-12" : "DESC",
                    theme.MinTextSize,
                    TextRole.Label,
                    TextAlignmentOptions.MidlineLeft,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(9f, -32f), new Vector2(-18f, 22f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);

                TextMeshProUGUI cellEventText = CreateText(
                    cellGo.transform,
                    "Text_CellEvent",
                    "Jornada Normal",
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.TopLeft,
                    theme.TextMutedOnDark,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(9f, 6f), new Vector2(-18f, 46f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.Normal,
                    TextOverflowModes.Truncate);

                annualDayCellContainers[i] = cellGo;
                annualDayCellButtons[i] = cellBtn;
                annualDayCellBgs[i] = cellBg;
                annualDayCellOutlines[i] = cellOutline;
                annualDayNumberTexts[i] = numText;
                annualDayHoursTexts[i] = cellHoursText;
                annualDayEventTexts[i] = cellEventText;
                annualDayEventIcons[i] = eventIcon;
                annualDayLockIcons[i] = lockIcon;
                annualDayTodayBadges[i] = cellTodayBadge;
            }

            // Tarjeta inferior del día seleccionado en Calendario Anual
            GameObject annualDetailStrip = CreateSkinnedBorderedPanel(
                annualCalendarPanel.transform,
                "Panel_AnnualDetailStrip",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(-44f, 138f), 1.3f);

            Image annualDetailIcon = CreateIconImage(
                annualDetailStrip.transform,
                "Icon_AnnualDetail",
                iconCalendar,
                theme.CalendarCurrentAccent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(36f, 36f));

            TextMeshProUGUI annualDetailDateText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailDate",
                "Enero · Día 1 (LUN) · Jornada 1/260 [HOY]",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(68f, -14f), new Vector2(-84f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Image annualDetailScheduleIcon = CreateIconImage(
                annualDetailStrip.transform,
                "Icon_AnnualDetailSchedule",
                iconClock,
                theme.BusGreenSoft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(68f, -50f), new Vector2(18f, 18f));

            TextMeshProUGUI annualDetailScheduleText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailSchedule",
                "Horario asignado: 09:00 - 12:00",
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.BusGreenSoft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(92f, -47f), new Vector2(-108f, 26f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI annualDetailEventText = CreateText(
                annualDetailStrip.transform,
                "Text_AnnualDetailEvent",
                "Servicio estándar · Sin modificadores especiales",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(68f, 12f), new Vector2(-84f, 44f),
                theme);

            // =========================================================
            // SUBVENTANA 5: CONFIGURACIÓN (Panel_SettingsModal)
            // =========================================================
            GameObject settingsPanel = CreateLeftModalPanel(canvasGo.transform, "Panel_SettingsModal", panelSkin, theme);
            Button settingsBackBtn = CreateModalHeader(
                settingsPanel.transform,
                "CONFIGURACIÓN",
                iconGear,
                theme.TextMutedOnDark,
                iconBack,
                null,
                theme,
                out _);

            Slider masterSlider = CreateLabeledSlider(settingsPanel.transform, "Slider_MasterVolume", "Volumen Maestro",
                0f, 1f, false, -110f, cardSkin, progressSkin, swatchSkin, theme, out TextMeshProUGUI masterValText);
            Slider musicSlider = CreateLabeledSlider(settingsPanel.transform, "Slider_MusicVolume", "Volumen Música",
                0f, 1f, false, -196f, cardSkin, progressSkin, swatchSkin, theme, out TextMeshProUGUI musicValText);
            Slider sfxSlider = CreateLabeledSlider(settingsPanel.transform, "Slider_SfxVolume", "Volumen Efectos",
                0f, 1f, false, -282f, cardSkin, progressSkin, swatchSkin, theme, out TextMeshProUGUI sfxValText);
            Slider sensSlider = CreateLabeledSlider(settingsPanel.transform, "Slider_CameraSensitivity", "Sensibilidad Cámara",
                0.25f, 3.0f, false, -368f, cardSkin, progressSkin, swatchSkin, theme, out TextMeshProUGUI sensValText);
            int maxQuality = QualitySettings.names != null ? Mathf.Max(0, QualitySettings.names.Length - 1) : 5;
            Slider qualitySlider = CreateLabeledSlider(settingsPanel.transform, "Slider_QualityLevel", "Calidad Gráfica",
                0f, maxQuality, true, -454f, cardSkin, progressSkin, swatchSkin, theme, out TextMeshProUGUI qualityValText);

            Toggle invertToggle = CreateToggleCard(settingsPanel.transform, "Toggle_InvertSteering", "Invertir Dirección",
                new Vector2(22f, -552f), new Vector2(391f, 64f), cardSkin, iconCheck, theme);
            Toggle fullScreenToggle = CreateToggleCard(settingsPanel.transform, "Toggle_FullScreen", "Pantalla Completa",
                new Vector2(427f, -552f), new Vector2(391f, 64f), cardSkin, iconCheck, theme);

            TextMeshProUGUI settingsSavedFeedbackText = CreateText(
                settingsPanel.transform,
                "Text_SettingsSavedFeedback",
                string.Empty,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.BusGreenSoft,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 118f), new Vector2(560f, 30f),
                theme,
                FontStyles.Bold);

            Button saveSettingsBtn = CreateIconButton(
                settingsPanel.transform,
                "Btn_SaveSettings",
                "Guardar y Aplicar",
                iconPlay,
                buttonSkin, theme,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 32f), new Vector2(420f, 68f),
                ButtonRole.Primary,
                20f);

            // =========================================================
            // CABLEADO COMPLETO HACIA MainMenuUIController
            // =========================================================
            MainMenuUIController menuController = canvasGo.AddComponent<MainMenuUIController>();
            SerializedObject menuSo = new SerializedObject(menuController);
            menuSo.FindProperty("_theme").objectReferenceValue = theme;
            menuSo.FindProperty("_careerManager").objectReferenceValue = careerManager;
            menuSo.FindProperty("_garageShopUI").objectReferenceValue = garageShopUI;
            menuSo.FindProperty("_showcaseController").objectReferenceValue = showcaseController;
            menuSo.FindProperty("_gameplaySceneName").stringValue = "CaceresCampusScene";

            menuSo.FindProperty("_headerPanel").objectReferenceValue = headerPanel;
            menuSo.FindProperty("_navShopButton").objectReferenceValue = navShopBtn;
            menuSo.FindProperty("_navCustomizeButton").objectReferenceValue = navCustomizeBtn;
            menuSo.FindProperty("_navStatsButton").objectReferenceValue = navStatsBtn;
            menuSo.FindProperty("_navSettingsButton").objectReferenceValue = navSettingsBtn;
            menuSo.FindProperty("_openAnnualCalendarButton").objectReferenceValue = openAnnualCalendarBtn;
            menuSo.FindProperty("_profilesSettingsButton").objectReferenceValue = profilesSettingsBtn;
            menuSo.FindProperty("_exitToProfilesButton").objectReferenceValue = exitToProfilesBtn;
            menuSo.FindProperty("_playShiftButton").objectReferenceValue = playShiftBtn;
            AssignObjectArray(
                menuSo.FindProperty("_backToHubButtons"),
                new[] { shopBackBtn, customizeBackBtn, statsBackBtn, annualCalendarBackBtn });
            menuSo.FindProperty("_settingsBackButton").objectReferenceValue = settingsBackBtn;

            menuSo.FindProperty("_profilesPanel").objectReferenceValue = profilesPanel;
            menuSo.FindProperty("_hubPanel").objectReferenceValue = hubPanel;
            menuSo.FindProperty("_shopPanel").objectReferenceValue = shopPanel;
            menuSo.FindProperty("_customizePanel").objectReferenceValue = customizePanel;
            menuSo.FindProperty("_statsPanel").objectReferenceValue = statsPanel;
            menuSo.FindProperty("_calendarPanel").objectReferenceValue = annualCalendarPanel;
            menuSo.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;

            // Header Badges
            menuSo.FindProperty("_headerDriverNameText").objectReferenceValue = headerDriverNameText;
            menuSo.FindProperty("_headerScheduleText").objectReferenceValue = headerScheduleText;
            menuSo.FindProperty("_headerReputationText").objectReferenceValue = headerRepText;
            menuSo.FindProperty("_headerBalanceText").objectReferenceValue = headerBalanceText;

            // Hub Compact & Next Shift Brief
            menuSo.FindProperty("_hubPeriodPillText").objectReferenceValue = hubPeriodPillText;
            menuSo.FindProperty("_nextShiftSummaryText").objectReferenceValue = nextShiftSummaryText;
            menuSo.FindProperty("_nextShiftEventText").objectReferenceValue = nextShiftEventText;
            menuSo.FindProperty("_equippedBusSummaryText").objectReferenceValue = equippedBusSummaryText;
            menuSo.FindProperty("_hubPaintSwatchImage").objectReferenceValue = hubPaintSwatchImage;
            menuSo.FindProperty("_hubPaintSwatchSecondaryImage").objectReferenceValue = hubPaintSwatchSecondaryImage;
            menuSo.FindProperty("_hubUpgradeTotalText").objectReferenceValue = hubUpgradeTotalText;

            // Profiles
            menuSo.FindProperty("_newProfileNameInput").objectReferenceValue = profileInput;
            menuSo.FindProperty("_createProfileButton").objectReferenceValue = createProfileBtn;
            menuSo.FindProperty("_profilesFeedbackText").objectReferenceValue = profilesFeedbackText;
            AssignObjectArray(menuSo.FindProperty("_profileCardContainers"), profileCardContainers);
            AssignObjectArray(menuSo.FindProperty("_profileSelectButtons"), profileSelectButtons);
            AssignObjectArray(menuSo.FindProperty("_profileDeleteButtons"), profileDeleteButtons);
            AssignObjectArray(menuSo.FindProperty("_profileCardNameTexts"), profileCardNameTexts);
            AssignObjectArray(menuSo.FindProperty("_profileCardSubtitleTexts"), profileCardSubtitleTexts);
            AssignObjectArray(menuSo.FindProperty("_profileCardReputationTexts"), profileCardRepTexts);
            AssignObjectArray(menuSo.FindProperty("_profileCardBalanceTexts"), profileCardBalanceTexts);

            // Digital Calendar in Hub
            menuSo.FindProperty("_calendarHeaderTitleText").objectReferenceValue = calendarHeaderTitleText;
            menuSo.FindProperty("_calendarSeasonProgressText").objectReferenceValue = calendarSeasonProgressText;
            AssignObjectArray(menuSo.FindProperty("_calendarDayButtons"), calendarDayButtons);
            AssignObjectArray(menuSo.FindProperty("_calendarDayBackgrounds"), calendarDayBgs);
            AssignObjectArray(menuSo.FindProperty("_calendarDayOutlines"), calendarDayOutlines);
            AssignObjectArray(menuSo.FindProperty("_calendarDayCodeTexts"), calendarDayCodeTexts);
            AssignObjectArray(menuSo.FindProperty("_calendarDayShiftTexts"), calendarDayShiftTexts);
            AssignObjectArray(menuSo.FindProperty("_calendarDayHoursTexts"), calendarDayHoursTexts);
            AssignObjectArray(menuSo.FindProperty("_calendarDayStatusIcons"), calendarDayStatusIcons);
            AssignObjectArray(menuSo.FindProperty("_calendarDayTodayBadges"), calendarDayTodayBadges);
            menuSo.FindProperty("_calendarDetailIcon").objectReferenceValue = calendarDetailIcon;
            menuSo.FindProperty("_calendarDetailTitleText").objectReferenceValue = calendarDetailTitleText;
            menuSo.FindProperty("_calendarDetailChipsText").objectReferenceValue = calendarDetailChipsText;
            menuSo.FindProperty("_iconCheckSprite").objectReferenceValue = iconCheck;
            menuSo.FindProperty("_iconWarningSprite").objectReferenceValue = iconWarning;
            menuSo.FindProperty("_iconCalendarSprite").objectReferenceValue = iconCalendar;
            menuSo.FindProperty("_iconLockSprite").objectReferenceValue = iconLock;
            menuSo.FindProperty("_iconClockSprite").objectReferenceValue = iconClock;

            // Annual Calendar Modal (INT-08)
            menuSo.FindProperty("_annualCalendarTitleText").objectReferenceValue = annualCalendarTitleText;
            menuSo.FindProperty("_annualCalendarMonthSubtitleText").objectReferenceValue = annualCalendarMonthSubtitleText;
            AssignObjectArray(menuSo.FindProperty("_annualMonthButtons"), annualMonthButtons);
            AssignObjectArray(menuSo.FindProperty("_annualMonthButtonBackgrounds"), annualMonthBackgrounds);
            AssignObjectArray(menuSo.FindProperty("_annualMonthButtonOutlines"), annualMonthOutlines);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellContainers"), annualDayCellContainers);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellButtons"), annualDayCellButtons);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellBackgrounds"), annualDayCellBgs);
            AssignObjectArray(menuSo.FindProperty("_annualDayCellOutlines"), annualDayCellOutlines);
            AssignObjectArray(menuSo.FindProperty("_annualDayNumberTexts"), annualDayNumberTexts);
            AssignObjectArray(menuSo.FindProperty("_annualDayHoursTexts"), annualDayHoursTexts);
            AssignObjectArray(menuSo.FindProperty("_annualDayEventTexts"), annualDayEventTexts);
            AssignObjectArray(menuSo.FindProperty("_annualDayEventIcons"), annualDayEventIcons);
            AssignObjectArray(menuSo.FindProperty("_annualDayLockIcons"), annualDayLockIcons);
            AssignObjectArray(menuSo.FindProperty("_annualDayTodayBadges"), annualDayTodayBadges);
            menuSo.FindProperty("_annualDetailIcon").objectReferenceValue = annualDetailIcon;
            menuSo.FindProperty("_annualDetailDateTitleText").objectReferenceValue = annualDetailDateText;
            menuSo.FindProperty("_annualDetailScheduleIcon").objectReferenceValue = annualDetailScheduleIcon;
            menuSo.FindProperty("_annualDetailScheduleText").objectReferenceValue = annualDetailScheduleText;
            menuSo.FindProperty("_annualDetailEventText").objectReferenceValue = annualDetailEventText;

            // Shop & Customize
            menuSo.FindProperty("_upgradesBalanceText").objectReferenceValue = upgradesBalanceText;
            menuSo.FindProperty("_upgradesFeedbackText").objectReferenceValue = upgradesFeedbackText;
            AssignObjectArray(menuSo.FindProperty("_upgradeButtonLabels"), upgradeButtonLabels);
            AssignObjectArray(menuSo.FindProperty("_upgradeButtons"), upgradeButtons);
            AssignObjectArray(menuSo.FindProperty("_upgradeCardLevelTexts"), upgradeCardLevelTexts);
            AssignObjectArray(menuSo.FindProperty("_upgradeLevelBlockImages"), upgradeLevelBlockImages);

            menuSo.FindProperty("_customizeBalanceText").objectReferenceValue = customizeBalanceText;
            menuSo.FindProperty("_customizeFeedbackText").objectReferenceValue = customizeFeedbackText;
            AssignObjectArray(menuSo.FindProperty("_cosmeticButtonLabels"), cosmeticButtonLabels);
            AssignObjectArray(menuSo.FindProperty("_cosmeticButtons"), cosmeticButtons);
            AssignStringArray(menuSo.FindProperty("_cosmeticItemIds"), cosmeticItemIds);
            AssignObjectArray(menuSo.FindProperty("_paintSwatchPrimaryImages"), paintSwatchPrimary);
            AssignObjectArray(menuSo.FindProperty("_paintSwatchSecondaryImages"), paintSwatchSecondary);

            // Stats KPI Cards & Visual Bars
            menuSo.FindProperty("_statsHeaderSubtitleText").objectReferenceValue = statsHeaderSubtitle;
            menuSo.FindProperty("_statProgressValueText").objectReferenceValue = statProgressValueText;
            menuSo.FindProperty("_statProgressBarFill").objectReferenceValue = statProgressBarFill;
            menuSo.FindProperty("_statsSeasonFillImage").objectReferenceValue = statProgressBarFill;
            menuSo.FindProperty("_statCompletedValueText").objectReferenceValue = statCompletedValueText;
            menuSo.FindProperty("_statObjectivesValueText").objectReferenceValue = statObjectivesValueText;
            menuSo.FindProperty("_statPassengersValueText").objectReferenceValue = statPassengersValueText;
            menuSo.FindProperty("_statEarningsValueText").objectReferenceValue = statEarningsValueText;
            menuSo.FindProperty("_statReputationValueText").objectReferenceValue = statReputationValueText;
            menuSo.FindProperty("_statReputationRangeText").objectReferenceValue = statReputationRangeText;
            menuSo.FindProperty("_statsRepMinMarker").objectReferenceValue = statsRepMinMarker;
            menuSo.FindProperty("_statsRepCurrentBar").objectReferenceValue = statsRepCurrentBar;
            menuSo.FindProperty("_statsRepMaxMarker").objectReferenceValue = statsRepMaxMarker;
            menuSo.FindProperty("_statIncidentsValueText").objectReferenceValue = statIncidentsValueText;
            menuSo.FindProperty("_statAbandonedValueText").objectReferenceValue = statAbandonedValueText;
            AssignObjectArray(menuSo.FindProperty("_statsKpiValues"), statsKpiValues);

            // Settings
            menuSo.FindProperty("_masterVolumeSlider").objectReferenceValue = masterSlider;
            menuSo.FindProperty("_musicVolumeSlider").objectReferenceValue = musicSlider;
            menuSo.FindProperty("_sfxVolumeSlider").objectReferenceValue = sfxSlider;
            menuSo.FindProperty("_cameraSensitivitySlider").objectReferenceValue = sensSlider;
            menuSo.FindProperty("_qualityLevelSlider").objectReferenceValue = qualitySlider;
            menuSo.FindProperty("_invertSteeringToggle").objectReferenceValue = invertToggle;
            menuSo.FindProperty("_fullScreenToggle").objectReferenceValue = fullScreenToggle;
            menuSo.FindProperty("_saveSettingsButton").objectReferenceValue = saveSettingsBtn;
            menuSo.FindProperty("_masterVolumeValueText").objectReferenceValue = masterValText;
            menuSo.FindProperty("_musicVolumeValueText").objectReferenceValue = musicValText;
            menuSo.FindProperty("_sfxVolumeValueText").objectReferenceValue = sfxValText;
            menuSo.FindProperty("_cameraSensitivityValueText").objectReferenceValue = sensValText;
            menuSo.FindProperty("_qualityLevelValueText").objectReferenceValue = qualityValText;
            menuSo.FindProperty("_settingsSavedFeedbackText").objectReferenceValue = settingsSavedFeedbackText;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            // Estado inicial limpio en edición
            headerPanel.SetActive(false);
            profilesPanel.SetActive(true);
            hubPanel.SetActive(false);
            shopPanel.SetActive(false);
            customizePanel.SetActive(false);
            statsPanel.SetActive(false);
            annualCalendarPanel.SetActive(false);
            settingsPanel.SetActive(false);
        }

        private static CampusUiThemeAsset LoadOrCreateThemeAsset()
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            if (theme == null)
            {
                CampusUiAssetPipeline.RunPhase1AssetPipeline();
                theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            }

            return CampusUiThemeAsset.Resolve(theme);
        }

        private static Sprite LoadIconSprite(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            string directPath = $"{CampusUiAssetPipeline.IconsRootDir}/{fileName}";
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(directPath);
            if (direct != null)
            {
                return direct;
            }

            string eventPath = $"{CampusUiAssetPipeline.IconsRootDir}/Events/{fileName}";
            return AssetDatabase.LoadAssetAtPath<Sprite>(eventPath);
        }

        private static GameObject CreateLeftModalPanel(Transform parent, string name, Sprite panelSkin, CampusUiThemeAsset theme)
        {
            GameObject panelGo = CreateSkinnedBorderedPanel(
                parent,
                name,
                panelSkin,
                theme.SurfaceBase,
                theme.BorderGranite,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                1.5f);
            SetStretchOffsets(panelGo, LeftColumnX, ModalBottomMargin, LeftColumnX + LeftColumnWidth, ModalTopOffset);
            return panelGo;
        }

        private static void SetStretchOffsets(GameObject go, float left, float bottom, float right, float top)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static Button CreateModalHeader(
            Transform parent,
            string title,
            Sprite sectionIcon,
            Color sectionIconColor,
            Sprite backIcon,
            Sprite coinIcon,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI balanceText)
        {
            return CreateModalHeader(parent, title, sectionIcon, sectionIconColor, backIcon, coinIcon, theme, out balanceText, out _);
        }

        private static Button CreateModalHeader(
            Transform parent,
            string title,
            Sprite sectionIcon,
            Color sectionIconColor,
            Sprite backIcon,
            Sprite coinIcon,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI balanceText,
            out TextMeshProUGUI titleText)
        {
            GameObject headerBar = CreatePanel(
                parent,
                "ModalHeader",
                theme.ModalHeaderOverlay,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 72f));
            headerBar.GetComponent<Image>().raycastTarget = false;

            Button backBtn = CreateIconButton(
                headerBar.transform,
                "Btn_Back",
                "Atrás",
                backIcon,
                theme.ButtonSkin, theme,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(22f, 0f), new Vector2(130f, 44f),
                ButtonRole.Neutral,
                18f);

            CreateIconImage(
                headerBar.transform,
                "Icon_ModalSection",
                sectionIcon,
                sectionIconColor,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(168f, 0f), new Vector2(28f, 28f));

            titleText = CreateText(
                headerBar.transform,
                "Text_ModalTitle",
                title,
                22f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(206f, 0f), new Vector2(396f, 36f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            balanceText = null;
            if (coinIcon != null)
            {
                GameObject balChip = CreateSkinnedBorderedPanel(
                    headerBar.transform,
                    "Badge_ModalBalance",
                    theme.PillSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-22f, 0f), new Vector2(196f, 44f), 1.2f);

                CreateIconImage(
                    balChip.transform,
                    "Icon_ModalBalance",
                    coinIcon,
                    theme.BusGreenSoft,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f), new Vector2(22f, 22f));

                balanceText = CreateText(
                    balChip.transform,
                    "Text_ModalBalance",
                    "0.00 €",
                    theme.MinTextSize,
                    TextRole.Title,
                    TextAlignmentOptions.MidlineLeft,
                    theme.BusGreenSoft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(46f, 0f), new Vector2(-58f, 34f),
                    theme,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap);
            }

            return backBtn;
        }

        private static GameObject CreateKpiCard(
            Transform parent,
            string name,
            int col,
            int row,
            string label,
            Sprite icon,
            Color accentColor,
            Sprite cardSkin,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI valueText,
            out TextMeshProUGUI subText,
            bool includeSubtext = false)
        {
            float x = 22f + col * 405f;
            float y = -94f - row * 208f;

            GameObject card = CreateSkinnedBorderedPanel(
                parent,
                name,
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y), new Vector2(391f, 192f), 1.3f);

            CreateIconImage(
                card.transform,
                "Icon_KPI",
                icon,
                accentColor,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -18f), new Vector2(28f, 28f));

            CreateText(
                card.transform,
                "Text_KPILabel",
                label,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -18f), new Vector2(-74f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            valueText = CreateText(
                card.transform,
                "Text_KPIValue",
                "0",
                36f,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(20f, 4f), new Vector2(-40f, 52f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            subText = null;
            if (includeSubtext)
            {
                subText = CreateText(
                    card.transform,
                    "Text_KPISubtext",
                    string.Empty,
                    theme.MinTextSize,
                    TextRole.Body,
                    TextAlignmentOptions.MidlineLeft,
                    accentColor,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(20f, 16f), new Vector2(-40f, 24f),
                    theme,
                    FontStyles.Normal,
                    TextWrappingModes.NoWrap);
            }

            return card;
        }

        private static RectTransform CreateRangeMarker(Transform parent, string name, Color color, float initialNormalized)
        {
            GameObject markerGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            markerGo.transform.SetParent(parent, false);

            RectTransform rt = markerGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(initialNormalized, 0f);
            rt.anchorMax = new Vector2(initialNormalized, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(4f, 6f);

            Image img = markerGo.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static Image CreateIconImage(
            Transform parent,
            string name,
            Sprite sprite,
            Color tint,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static GameObject CreateSkinnedBorderedPanel(
            Transform parent,
            string name,
            Sprite skin,
            Color backgroundColor,
            Color borderColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float borderThickness = 1.5f,
            Image.Type imageType = Image.Type.Sliced)
        {
            GameObject panelGo = CreateSkinnedPanel(
                parent,
                name,
                skin,
                backgroundColor,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta,
                imageType);
            CampusUiTheme.ApplyBorder(panelGo, borderColor, borderThickness);
            return panelGo;
        }

        private static GameObject CreateSkinnedPanel(
            Transform parent,
            string name,
            Sprite skin,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Image.Type imageType = Image.Type.Sliced)
        {
            GameObject panelGo = CreatePanel(
                parent,
                name,
                color,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta);
            Image img = panelGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, skin, color, imageType);
            return panelGo;
        }

        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject panelGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(parent, false);

            RectTransform rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = panelGo.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = true;

            return panelGo;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string initialText,
            float fontSize,
            TextRole role,
            TextAlignmentOptions alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            CampusUiThemeAsset theme,
            FontStyles fontStyle = FontStyles.Normal,
            TextWrappingModes wrapping = TextWrappingModes.Normal,
            TextOverflowModes overflow = TextOverflowModes.Overflow)
        {
            GameObject textGo = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(parent, false);

            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI uiText = textGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = theme.GetFont(role);
            if (font != null)
            {
                uiText.font = font;
            }

            uiText.text = initialText;
            uiText.fontSize = Mathf.Max(theme.MinTextSize, fontSize);
            uiText.fontStyle = fontStyle;
            uiText.alignment = alignment;
            uiText.color = color;
            uiText.textWrappingMode = wrapping;
            uiText.overflowMode = overflow;
            uiText.raycastTarget = false;

            return uiText;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            float fontSize = 18f)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, buttonSkin, Color.white);
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            CreateText(
                btnGo.transform,
                "Label",
                label,
                fontSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.GetButtonForegroundColor(role),
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -4f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Ellipsis);

            return btn;
        }

        private static Button CreateIconButton(
            Transform parent,
            string name,
            string label,
            Sprite icon,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            float fontSize = 18f)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, buttonSkin, Color.white);
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            float iconSize = Mathf.Clamp(sizeDelta.y * 0.44f, 16f, 30f);
            Color fg = theme.GetButtonForegroundColor(role);
            CreateIconImage(
                btnGo.transform,
                "Icon",
                icon,
                fg,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(14f, 0f), new Vector2(iconSize, iconSize));

            CreateText(
                btnGo.transform,
                "Label",
                label,
                fontSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                fg,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                new Vector2(iconSize * 0.45f, 0f),
                new Vector2(-(iconSize + 24f), -4f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Ellipsis);

            return btn;
        }

        private static Button CreateIconOnlyButton(
            Transform parent,
            string name,
            Sprite icon,
            Sprite buttonSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            float iconSize)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(img, buttonSkin, Color.white);
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            CreateIconImage(
                btnGo.transform,
                "Icon",
                icon,
                theme.GetButtonForegroundColor(role),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(iconSize, iconSize));

            return btn;
        }

        private static TMP_InputField CreateInputField(
            Transform parent,
            string name,
            string placeholderText,
            Sprite cardSkin,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject inputGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGo.transform.SetParent(parent, false);

            RectTransform rt = inputGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image bg = inputGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(bg, cardSkin, theme.InputBackground);
            CampusUiTheme.ApplyBorder(inputGo, theme.BorderGranite, 1.2f);

            GameObject textAreaGo = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textAreaGo.transform.SetParent(inputGo.transform, false);
            RectTransform textAreaRt = textAreaGo.GetComponent<RectTransform>();
            textAreaRt.anchorMin = Vector2.zero;
            textAreaRt.anchorMax = Vector2.one;
            textAreaRt.offsetMin = new Vector2(12f, 6f);
            textAreaRt.offsetMax = new Vector2(-12f, -6f);

            TextMeshProUGUI placeholder = CreateText(
                textAreaGo.transform,
                "Placeholder",
                placeholderText,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextMutedOnDark,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Italic,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI textComponent = CreateText(
                textAreaGo.transform,
                "Text",
                string.Empty,
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
            textComponent.richText = false;

            TMP_InputField inputField = inputGo.GetComponent<TMP_InputField>();
            inputField.targetGraphic = bg;
            inputField.textViewport = textAreaRt;
            inputField.textComponent = textComponent;
            inputField.placeholder = placeholder;
            TMP_FontAsset bodyFont = theme.GetFont(TextRole.Body);
            if (bodyFont != null)
            {
                inputField.fontAsset = bodyFont;
            }

            inputField.pointSize = Mathf.Max(theme.MinTextSize, theme.BodySize);
            inputField.richText = false;

            return inputField;
        }

        private static Slider CreateLabeledSlider(
            Transform parent,
            string name,
            string label,
            float min,
            float max,
            bool wholeNumbers,
            float yOffset,
            Sprite cardSkin,
            Sprite progressSkin,
            Sprite swatchSkin,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI valueLabel)
        {
            GameObject rowCard = CreateSkinnedBorderedPanel(
                parent,
                $"Row_{name}",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yOffset), new Vector2(-44f, 70f), 1.2f);

            CreateText(
                rowCard.transform,
                $"{name}_Label",
                label,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), new Vector2(236f, 36f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject sliderGo = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(rowCard.transform, false);

            RectTransform sliderRt = sliderGo.GetComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0f, 0.5f);
            sliderRt.anchorMax = new Vector2(1f, 0.5f);
            sliderRt.pivot = new Vector2(0.5f, 0.5f);
            sliderRt.anchoredPosition = new Vector2(56f, 0f);
            sliderRt.sizeDelta = new Vector2(-412f, 28f);

            GameObject bgGo = CreateSkinnedPanel(sliderGo.transform, "Background", progressSkin, theme.ProgressTrackBackground,
                new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CampusUiTheme.ApplyBorder(bgGo, theme.BorderGranite, 1f);

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(5f, 0f);
            fillAreaRt.offsetMax = new Vector2(-5f, 0f);

            GameObject fillGo = CreateSkinnedPanel(fillArea.transform, "Fill", progressSkin, theme.OchreAccent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handleGo = CreateSkinnedPanel(handleArea.transform, "Handle", swatchSkin, theme.TextOnDark,
                Vector2.zero, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 0f), Image.Type.Sliced);
            Image handleImg = handleGo.GetComponent<Image>();

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = min;

            valueLabel = CreateText(
                rowCard.transform,
                $"{name}_Value",
                string.Empty,
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.OchreAccent,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-20f, 0f), new Vector2(130f, 34f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            return slider;
        }

        private static Toggle CreateToggleCard(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Sprite cardSkin,
            Sprite checkIcon,
            CampusUiThemeAsset theme)
        {
            GameObject cardGo = CreateSkinnedBorderedPanel(
                parent,
                $"Card_{name}",
                cardSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                anchoredPosition, sizeDelta, 1.2f);

            GameObject toggleGo = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            toggleGo.transform.SetParent(cardGo.transform, false);

            RectTransform rt = toggleGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(18f, 8f);
            rt.offsetMax = new Vector2(-18f, -8f);

            GameObject bgGo = CreateSkinnedBorderedPanel(toggleGo.transform, "Background", cardSkin, theme.InputBackground, theme.BorderGranite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(32f, 32f), 1.2f);
            Image bgImg = bgGo.GetComponent<Image>();

            GameObject checkGo = CreatePanel(bgGo.transform, "Checkmark", theme.BusGreenSoft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f));
            Image checkImg = checkGo.GetComponent<Image>();
            checkImg.sprite = checkIcon;
            checkImg.preserveAspect = true;

            CreateText(
                toggleGo.transform,
                "Label",
                label,
                theme.MinTextSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(-46f, 0f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Toggle toggle = toggleGo.GetComponent<Toggle>();
            toggle.targetGraphic = bgImg;
            toggle.graphic = checkImg;
            toggle.isOn = false;

            return toggle;
        }

        private static void EnsureBuildSettingsScenes()
        {
            var orderedScenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(CaceresSceneBuilder.ScenePath, true)
            };

            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    EditorBuildSettingsScene scene = existing[i];
                    if (scene == null || string.IsNullOrWhiteSpace(scene.path))
                    {
                        continue;
                    }

                    if (string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(scene.path, CaceresSceneBuilder.ScenePath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    orderedScenes.Add(scene);
                }
            }

            EditorBuildSettings.scenes = orderedScenes.ToArray();
        }

        private static GameObject CreateStaticPrimitive(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            bool keepCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
            }

            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }

            return go;
        }

        private static void AssignObjectArray<T>(SerializedProperty prop, T[] items) where T : UnityEngine.Object
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void AssignStringArray(SerializedProperty prop, string[] items)
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).stringValue = items[i];
            }
        }

        private static void EnsureDirectoryExists(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
        }
    }
}
