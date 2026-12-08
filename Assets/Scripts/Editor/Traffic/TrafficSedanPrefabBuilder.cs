using System.Collections.Generic;
using System.IO;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Runtime.Traffic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusBusDriver.Editor.Traffic
{
    /// <summary>
    /// Generador procedural del prefab base del sedán de tráfico (1.80 x 1.44 x 4.35 m)
    /// compartiendo el perfil visual <c>StylizedFlatLit</c> y materiales comunes del autobús.
    /// </summary>
    public static class TrafficSedanPrefabBuilder
    {
        public const string TrafficMaterialsDir = "Assets/Materials/Traffic";
        public const string TrafficModelsDir = "Assets/Models/Traffic";
        public const string SedanBodyMaterialPath = "Assets/Materials/Traffic/Mat_Traffic_Sedan_Body.mat";
        public const string SedanPrefabPath = "Assets/Prefabs/Traffic/TrafficSedan.prefab";
        public const string TrafficPhysicsDir = "Assets/Physics";
        public const string SedanPhysicsMaterialPath = "Assets/Physics/PhysMat_Traffic_Sedan.physicMaterial";
        private const string LegacyInvalidPhysicsMaterialPath = "Assets/Physics/PhysMat_Traffic_Sedan.physicsMaterial";

        private struct PrimitivePartSpec
        {
            public PrimitiveType Primitive;
            public Vector3 LocalPos;
            public Vector3 LocalScale;
            public Vector3 LocalEuler;

            public PrimitivePartSpec(PrimitiveType primitive, Vector3 localPos, Vector3 localScale, Vector3 localEuler)
            {
                Primitive = primitive;
                LocalPos = localPos;
                LocalScale = localScale;
                LocalEuler = localEuler;
            }
        }

        /// <summary>
        /// Crea o actualiza los materiales, mallas combinadas persistentes y el prefab <see cref="SedanPrefabPath"/>.
        /// </summary>
        public static TrafficVehicleAgent BuildOrUpdateSedanPrefab()
        {
            EnsureSedanBodyMaterial();
            Material[] bodyPaletteMaterials = EnsureSedanBodyPaletteMaterials();
            Material brakeIdleMat = EnsureLightMaterial(
                "Mat_Traffic_Brake_Idle",
                new Color(0.42f, 0.02f, 0.02f, 1f),
                new Color(0.30f, 0.005f, 0.005f, 1f));
            Material brakeActiveMat = EnsureLightMaterial(
                "Mat_Traffic_Brake_Active",
                new Color(1.0f, 0.03f, 0.03f, 1f),
                new Color(2.2f, 0.01f, 0.01f, 1f));
            Material signalIdleMat = EnsureLightMaterial(
                "Mat_Traffic_Signal_Idle",
                new Color(0.42f, 0.24f, 0.03f, 1f),
                new Color(0.08f, 0.04f, 0.005f, 1f));
            Material signalActiveMat = EnsureLightMaterial(
                "Mat_Traffic_Signal_Active",
                new Color(1.0f, 0.68f, 0.05f, 1f),
                new Color(2.4f, 1.35f, 0.05f, 1f));

            CampusVisualEnvironmentFactory.BusMaterialSet commonMaterials = CampusVisualEnvironmentFactory.EnsureBusMaterials();

            EnsureFolderExists(TrafficModelsDir);
            EnsureFolderExists(Path.GetDirectoryName(SedanPrefabPath));

            GameObject root = new GameObject("TrafficSedan");
            try
            {
                BoxCollider boxCollider = root.AddComponent<BoxCollider>();
                boxCollider.center = new Vector3(0f, 0.74f, 0f);
                boxCollider.size = new Vector3(1.80f, 1.38f, 4.35f);
                boxCollider.sharedMaterial = EnsureSedanPhysicsMaterial();

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.mass = TrafficVehicleAgent.SedanMassKg;
                rb.centerOfMass = TrafficVehicleAgent.CenterOfMassOffset;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                TrafficSedanVisual visual = root.AddComponent<TrafficSedanVisual>();
                root.AddComponent<TrafficVehicleAgent>();

                BuildSedanHierarchy(
                    root,
                    visual,
                    bodyPaletteMaterials,
                    brakeIdleMat,
                    brakeActiveMat,
                    signalIdleMat,
                    signalActiveMat,
                    commonMaterials);

                if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int trafficLayer))
                {
                    TrafficLayerNames.SetLayerRecursively(root, trafficLayer);
                }

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, SedanPrefabPath);
                AssetDatabase.SaveAssets();
                return savedPrefab != null ? savedPrefab.GetComponent<TrafficVehicleAgent>() : null;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material EnsureSedanBodyMaterial()
        {
            var bodyCfg = CreateBodyMaterialConfig(new Color32(0xED, 0xEA, 0xE2, 255));
            Material mat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(
                TrafficMaterialsDir,
                "Mat_Traffic_Sedan_Body",
                bodyCfg);
            if (mat != null && !mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Material[] EnsureSedanBodyPaletteMaterials()
        {
            Color[] palette = TrafficSedanVisual.UrbanColorPalette;
            var result = new Material[palette.Length];
            for (int i = 0; i < palette.Length; i++)
            {
                var cfg = CreateBodyMaterialConfig(palette[i]);
                Material mat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(
                    TrafficMaterialsDir,
                    $"Mat_Traffic_Sedan_Body_{i}",
                    cfg);
                if (mat != null && !mat.enableInstancing)
                {
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                }
                result[i] = mat;
            }
            return result;
        }

        private static CampusVisualEnvironmentFactory.StylizedMaterialConfig CreateBodyMaterialConfig(Color baseColor)
        {
            var bodyCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(baseColor);
            bodyCfg.ShadowTint = new Color(0.38f, 0.42f, 0.40f, 1f);
            bodyCfg.FlatShading = 0.85f;
            bodyCfg.SpecularStrength = 0.16f;
            bodyCfg.Smoothness = 36f;
            bodyCfg.RimStrength = 0.14f;
            return bodyCfg;
        }

        private static Material EnsureLightMaterial(string materialName, Color baseColor, Color emissionColor)
        {
            var cfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(baseColor);
            cfg.FlatShading = 0.5f;
            cfg.SpecularStrength = 0.25f;
            cfg.Smoothness = 48f;
            cfg.RimStrength = 0f;
            cfg.EmissionColor = emissionColor;

            Material mat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(
                TrafficMaterialsDir,
                materialName,
                cfg);
            if (mat != null && !mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static PhysicsMaterial EnsureSedanPhysicsMaterial()
        {
            EnsureFolderExists(TrafficPhysicsDir);
            if (AssetDatabase.LoadMainAssetAtPath(LegacyInvalidPhysicsMaterialPath) != null)
            {
                AssetDatabase.DeleteAsset(LegacyInvalidPhysicsMaterialPath);
            }

            PhysicsMaterial physMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(SedanPhysicsMaterialPath);
            if (physMat == null)
            {
                physMat = new PhysicsMaterial("PhysMat_Traffic_Sedan");
                AssetDatabase.CreateAsset(physMat, SedanPhysicsMaterialPath);
            }

            physMat.dynamicFriction = 0.22f;
            physMat.staticFriction = 0.25f;
            physMat.bounciness = 0.28f;
            physMat.frictionCombine = PhysicsMaterialCombine.Minimum;
            physMat.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(physMat);

            return physMat;
        }

        private static void BuildSedanHierarchy(
            GameObject rootGo,
            TrafficSedanVisual visual,
            Material[] bodyPaletteMaterials,
            Material brakeIdleMat,
            Material brakeActiveMat,
            Material signalIdleMat,
            Material signalActiveMat,
            CampusVisualEnvironmentFactory.BusMaterialSet materials)
        {
            Transform root = rootGo.transform;
            Material defaultBodyMat = bodyPaletteMaterials[0];

            var bodyPaintRenderers = new List<Renderer>(2);
            var shadowCasters = new List<Renderer>(6);
            var brakeLights = new List<Renderer>(1);
            var leftSignals = new List<Renderer>(1);
            var rightSignals = new List<Renderer>(1);
            var lod0Renderers = new List<Renderer>(13);
            var lod1Renderers = new List<Renderer>(7);

            Mesh cubeMesh = GetPrimitiveMesh(PrimitiveType.Cube);
            Mesh cylinderMesh = GetPrimitiveMesh(PrimitiveType.Cylinder);

            // --- LOD0 (VisualChassis_LOD0) ---
            GameObject chassisLod0Go = new GameObject("VisualChassis_LOD0");
            chassisLod0Go.transform.SetParent(root, false);
            Transform chassisLod0 = chassisLod0Go.transform;

            Mesh bodyPaintLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_BodyPaint_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.48f, 0f), new Vector3(1.76f, 0.46f, 4.24f), Vector3.zero),       // LowerBody
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.76f, 1.38f), new Vector3(1.66f, 0.14f, 1.36f), new Vector3(3f, 0f, 0f)), // HoodPanel
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.78f, -1.56f), new Vector3(1.66f, 0.16f, 0.96f), Vector3.zero),  // TrunkDeck
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 1.38f, -0.14f), new Vector3(1.42f, 0.10f, 1.72f), Vector3.zero),  // CabinRoof
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.69f, 1.09f, 0.70f), new Vector3(0.08f, 0.58f, 0.10f), new Vector3(-30f, 0f, 0f)), // Pillar_FL
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.69f, 1.09f, 0.70f), new Vector3(0.08f, 0.58f, 0.10f), new Vector3(-30f, 0f, 0f)), // Pillar_FR
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.71f, 1.10f, -0.14f), new Vector3(0.07f, 0.48f, 0.10f), Vector3.zero), // Pillar_BL
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.71f, 1.10f, -0.14f), new Vector3(0.07f, 0.48f, 0.10f), Vector3.zero), // Pillar_BR
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.69f, 1.10f, -1.02f), new Vector3(0.09f, 0.56f, 0.12f), new Vector3(34f, 0f, 0f)), // Pillar_CL
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.69f, 1.10f, -1.02f), new Vector3(0.09f, 0.56f, 0.12f), new Vector3(34f, 0f, 0f)), // Pillar_CR
            });
            Renderer bodyPaintLod0Rend = CreateMeshPart(chassisLod0, "BodyPaint_LOD0", bodyPaintLod0Mesh, defaultBodyMat, castShadows: true);
            bodyPaintRenderers.Add(bodyPaintLod0Rend);
            shadowCasters.Add(bodyPaintLod0Rend);
            lod0Renderers.Add(bodyPaintLod0Rend);

            Mesh darkTrimLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_DarkTrim_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.28f, 2.12f), new Vector3(1.78f, 0.22f, 0.12f), Vector3.zero),   // FrontBumper
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.28f, -2.12f), new Vector3(1.78f, 0.22f, 0.12f), Vector3.zero),  // RearBumper
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.48f, 2.14f), new Vector3(0.88f, 0.18f, 0.04f), Vector3.zero),   // FrontGrille
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.87f, 0.22f, 0f), new Vector3(0.06f, 0.10f, 2.36f), Vector3.zero),  // Skirt_L
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.87f, 0.22f, 0f), new Vector3(0.06f, 0.10f, 2.36f), Vector3.zero),  // Skirt_R
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.86f, 0.88f, 0.48f), new Vector3(0.12f, 0.08f, 0.14f), Vector3.zero), // Mirror_L
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.86f, 0.88f, 0.48f), new Vector3(0.12f, 0.08f, 0.14f), Vector3.zero), // Mirror_R
            });
            Renderer darkTrimLod0Rend = CreateMeshPart(chassisLod0, "DarkTrim_LOD0", darkTrimLod0Mesh, materials.DarkTrim, castShadows: true);
            shadowCasters.Add(darkTrimLod0Rend);
            lod0Renderers.Add(darkTrimLod0Rend);

            Mesh glassLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_Glass_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 1.09f, 0.72f), new Vector3(1.36f, 0.56f, 0.04f), new Vector3(-30f, 0f, 0f)), // Windshield
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 1.10f, -1.04f), new Vector3(1.34f, 0.54f, 0.04f), new Vector3(34f, 0f, 0f)), // RearWindow
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.71f, 1.10f, -0.14f), new Vector3(0.03f, 0.44f, 1.66f), Vector3.zero), // SideGlass_L
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.71f, 1.10f, -0.14f), new Vector3(0.03f, 0.44f, 1.66f), Vector3.zero), // SideGlass_R
            });
            lod0Renderers.Add(CreateMeshPart(chassisLod0, "Glass_LOD0", glassLod0Mesh, materials.Glass, castShadows: false));

            Mesh interiorLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_Interior_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.94f, -0.14f), new Vector3(1.32f, 0.52f, 1.72f), Vector3.zero), // InteriorCabin
            });
            lod0Renderers.Add(CreateMeshPart(chassisLod0, "Interior_LOD0", interiorLod0Mesh, materials.Interior, castShadows: false));

            Mesh platesLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_Plates_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.30f, 2.185f), new Vector3(0.48f, 0.11f, 0.02f), Vector3.zero),  // Plate_Front
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.48f, -2.135f), new Vector3(0.48f, 0.11f, 0.02f), Vector3.zero), // Plate_Rear
            });
            lod0Renderers.Add(CreateMeshPart(chassisLod0, "Plates_LOD0", platesLod0Mesh, materials.Plate, castShadows: false));

            Mesh headlightsLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_Headlights_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.55f, 0.56f, 2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero), // Headlight_L
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.55f, 0.56f, 2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero), // Headlight_R
            });
            lod0Renderers.Add(CreateMeshPart(chassisLod0, "Headlights_LOD0", headlightsLod0Mesh, materials.HeadlightEmissive, castShadows: false));

            Mesh brakeLightsLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_BrakeLights_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.55f, 0.60f, -2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero),   // BrakeLight_L
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.55f, 0.60f, -2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero),   // BrakeLight_R
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.00f, 1.32f, -1.070f), new Vector3(0.36f, 0.045f, 0.03f), Vector3.zero),  // BrakeLight_Center
            });
            Renderer brakeRend = CreateMeshPart(chassisLod0, "BrakeLights_LOD0", brakeLightsLod0Mesh, brakeIdleMat, castShadows: false);
            brakeLights.Add(brakeRend);
            lod0Renderers.Add(brakeRend);

            Mesh leftSignalsLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_TurnSignals_L_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.80f, 0.56f,  2.145f), new Vector3(0.12f, 0.10f, 0.04f), Vector3.zero), // TurnSignal_FL
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.80f, 0.60f, -2.145f), new Vector3(0.12f, 0.12f, 0.04f), Vector3.zero), // TurnSignal_RL
            });
            Renderer leftSigRend = CreateMeshPart(chassisLod0, "TurnSignals_L_LOD0", leftSignalsLod0Mesh, signalIdleMat, castShadows: false);
            leftSignals.Add(leftSigRend);
            lod0Renderers.Add(leftSigRend);

            Mesh rightSignalsLod0Mesh = BuildAndSaveCombinedMesh("TrafficSedan_TurnSignals_R_LOD0", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0.80f, 0.56f,  2.145f), new Vector3(0.12f, 0.10f, 0.04f), Vector3.zero), // TurnSignal_FR
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0.80f, 0.60f, -2.145f), new Vector3(0.12f, 0.12f, 0.04f), Vector3.zero), // TurnSignal_RR
            });
            Renderer rightSigRend = CreateMeshPart(chassisLod0, "TurnSignals_R_LOD0", rightSignalsLod0Mesh, signalIdleMat, castShadows: false);
            rightSignals.Add(rightSigRend);
            lod0Renderers.Add(rightSigRend);

            // --- LOD1 (VisualChassis_LOD1) ---
            GameObject chassisLod1Go = new GameObject("VisualChassis_LOD1");
            chassisLod1Go.transform.SetParent(root, false);
            Transform chassisLod1 = chassisLod1Go.transform;

            Mesh bodyPaintLod1Mesh = BuildAndSaveCombinedMesh("TrafficSedan_BodyPaint_LOD1", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.48f, 0f), new Vector3(1.76f, 0.46f, 4.24f), Vector3.zero),       // LowerBody
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.76f, 1.38f), new Vector3(1.66f, 0.14f, 1.36f), new Vector3(3f, 0f, 0f)), // HoodPanel
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.78f, -1.56f), new Vector3(1.66f, 0.16f, 0.96f), Vector3.zero),  // TrunkDeck
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 1.38f, -0.14f), new Vector3(1.42f, 0.10f, 1.72f), Vector3.zero),  // CabinRoof (sin pilares)
            });
            Renderer bodyPaintLod1Rend = CreateMeshPart(chassisLod1, "BodyPaint_LOD1", bodyPaintLod1Mesh, defaultBodyMat, castShadows: false);
            bodyPaintRenderers.Add(bodyPaintLod1Rend);
            lod1Renderers.Add(bodyPaintLod1Rend);

            Mesh darkTrimLod1Mesh = BuildAndSaveCombinedMesh("TrafficSedan_DarkTrim_LOD1", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.28f,  2.12f), new Vector3(1.78f, 0.22f, 0.12f), Vector3.zero), // FrontBumper
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 0.28f, -2.12f), new Vector3(1.78f, 0.22f, 0.12f), Vector3.zero), // RearBumper
            });
            lod1Renderers.Add(CreateMeshPart(chassisLod1, "DarkTrim_LOD1", darkTrimLod1Mesh, materials.DarkTrim, castShadows: false));

            Mesh glassLod1Mesh = BuildAndSaveCombinedMesh("TrafficSedan_Glass_LOD1", cubeMesh, new[]
            {
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 1.09f, 0.72f), new Vector3(1.36f, 0.56f, 0.04f), new Vector3(-30f, 0f, 0f)),
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(0f, 1.10f, -1.04f), new Vector3(1.34f, 0.54f, 0.04f), new Vector3(34f, 0f, 0f)),
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3(-0.71f, 1.10f, -0.14f), new Vector3(0.03f, 0.44f, 1.66f), Vector3.zero),
                new PrimitivePartSpec(PrimitiveType.Cube, new Vector3( 0.71f, 1.10f, -0.14f), new Vector3(0.03f, 0.44f, 1.66f), Vector3.zero),
            });
            lod1Renderers.Add(CreateMeshPart(chassisLod1, "Glass_LOD1", glassLod1Mesh, materials.Glass, castShadows: false));

            // --- Ruedas (1 renderer de 2 submallas [Tire, Rim] por rueda) ---
            Mesh wheelMesh = BuildAndSaveWheelMesh("TrafficSedan_Wheel_LOD0", cylinderMesh);
            Material[] wheelMaterials = { materials.Tire, materials.Rim };

            Transform steerPivotFL = CreateChildPivot(root, "SteerPivot_FL", new Vector3(-0.81f, 0.32f, 1.34f));
            Transform steerPivotFR = CreateChildPivot(root, "SteerPivot_FR", new Vector3( 0.81f, 0.32f, 1.34f));

            Transform wheelFL = CreateWheelVisual(steerPivotFL, "Wheel_FL", Vector3.zero, wheelMesh, wheelMaterials, shadowCasters, lod0Renderers, lod1Renderers);
            Transform wheelFR = CreateWheelVisual(steerPivotFR, "Wheel_FR", Vector3.zero, wheelMesh, wheelMaterials, shadowCasters, lod0Renderers, lod1Renderers);
            Transform wheelRL = CreateWheelVisual(root, "Wheel_RL", new Vector3(-0.81f, 0.32f, -1.34f), wheelMesh, wheelMaterials, shadowCasters, lod0Renderers, lod1Renderers);
            Transform wheelRR = CreateWheelVisual(root, "Wheel_RR", new Vector3( 0.81f, 0.32f, -1.34f), wheelMesh, wheelMaterials, shadowCasters, lod0Renderers, lod1Renderers);

            // --- LODGroup en la raíz ---
            LODGroup lodGroup = rootGo.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[]
            {
                new LOD(0.08f, lod0Renderers.ToArray()),
                new LOD(0.015f, lod1Renderers.ToArray())
            });
            lodGroup.RecalculateBounds();

            visual.ConfigureSerializedReferences(
                bodyPaintRenderers.ToArray(),
                shadowCasters.ToArray(),
                brakeLights.ToArray(),
                leftSignals.ToArray(),
                rightSignals.ToArray(),
                wheelFL,
                wheelFR,
                wheelRL,
                wheelRR,
                steerPivotFL,
                steerPivotFR,
                bodyPaletteMaterials,
                brakeIdleMat,
                brakeActiveMat,
                signalIdleMat,
                signalActiveMat);
        }

        private static Transform CreateChildPivot(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Transform CreateWheelVisual(
            Transform parent,
            string name,
            Vector3 localPos,
            Mesh wheelMesh,
            Material[] wheelMaterials,
            List<Renderer> shadowCasters,
            List<Renderer> lod0Renderers,
            List<Renderer> lod1Renderers)
        {
            Transform wheelRoot = CreateChildPivot(parent, name, localPos);

            MeshFilter mf = wheelRoot.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = wheelMesh;

            MeshRenderer mr = wheelRoot.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterials = wheelMaterials;
            mr.shadowCastingMode = ShadowCastingMode.On;

            shadowCasters.Add(mr);
            lod0Renderers.Add(mr);
            lod1Renderers.Add(mr);

            return wheelRoot;
        }

        private static Renderer CreateMeshPart(
            Transform parent,
            string name,
            Mesh mesh,
            Material material,
            bool castShadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            return mr;
        }

        private static Mesh GetPrimitiveMesh(PrimitiveType primitiveType)
        {
            GameObject temp = GameObject.CreatePrimitive(primitiveType);
            try
            {
                MeshFilter mf = temp.GetComponent<MeshFilter>();
                return mf != null ? mf.sharedMesh : null;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        private static Mesh BuildAndSaveCombinedMesh(string assetName, Mesh sourceMesh, PrimitivePartSpec[] parts)
        {
            var combines = new CombineInstance[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                combines[i] = new CombineInstance
                {
                    mesh = sourceMesh,
                    transform = Matrix4x4.TRS(parts[i].LocalPos, Quaternion.Euler(parts[i].LocalEuler), parts[i].LocalScale)
                };
            }

            Mesh combined = new Mesh { name = assetName };
            combined.CombineMeshes(combines, mergeSubMeshes: true, useMatrices: true);
            combined.Optimize();
            return SaveOrUpdateMeshAsset(combined, $"{TrafficModelsDir}/{assetName}.asset");
        }

        private static Mesh BuildAndSaveWheelMesh(string assetName, Mesh cylinderMesh)
        {
            // Submalla 0: Tire
            var tireCombines = new[]
            {
                new CombineInstance
                {
                    mesh = cylinderMesh,
                    transform = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.64f, 0.105f, 0.64f))
                }
            };
            Mesh tireMesh = new Mesh();
            tireMesh.CombineMeshes(tireCombines, mergeSubMeshes: true, useMatrices: true);

            // Submalla 1: Rim + HubCap
            var rimCombines = new[]
            {
                new CombineInstance
                {
                    mesh = cylinderMesh,
                    transform = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.40f, 0.115f, 0.40f))
                },
                new CombineInstance
                {
                    mesh = cylinderMesh,
                    transform = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.16f, 0.125f, 0.16f))
                }
            };
            Mesh rimMesh = new Mesh();
            rimMesh.CombineMeshes(rimCombines, mergeSubMeshes: true, useMatrices: true);

            var submeshCombines = new[]
            {
                new CombineInstance { mesh = tireMesh, transform = Matrix4x4.identity },
                new CombineInstance { mesh = rimMesh, transform = Matrix4x4.identity }
            };

            Mesh combined = new Mesh { name = assetName };
            combined.CombineMeshes(submeshCombines, mergeSubMeshes: false, useMatrices: false);
            combined.Optimize();

            Object.DestroyImmediate(tireMesh);
            Object.DestroyImmediate(rimMesh);

            return SaveOrUpdateMeshAsset(combined, $"{TrafficModelsDir}/{assetName}.asset");
        }

        private static Mesh SaveOrUpdateMeshAsset(Mesh newMesh, string assetPath)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                string originalName = existing.name;
                EditorUtility.CopySerialized(newMesh, existing);
                existing.name = originalName;
                Object.DestroyImmediate(newMesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(newMesh, assetPath);
            return newMesh;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath)) return;
            string normalized = folderPath.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(normalized)) return;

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
    }
}
