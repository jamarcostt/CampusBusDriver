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
        public const string SedanBodyMaterialPath = "Assets/Materials/Traffic/Mat_Traffic_Sedan_Body.mat";
        public const string SedanPrefabPath = "Assets/Prefabs/Traffic/TrafficSedan.prefab";
        public const string TrafficPhysicsDir = "Assets/Physics";
        public const string SedanPhysicsMaterialPath = "Assets/Physics/PhysMat_Traffic_Sedan.physicMaterial";
        private const string LegacyInvalidPhysicsMaterialPath = "Assets/Physics/PhysMat_Traffic_Sedan.physicsMaterial";

        /// <summary>
        /// Crea o actualiza el material de carrocería y el prefab <see cref="SedanPrefabPath"/>.
        /// </summary>
        public static TrafficVehicleAgent BuildOrUpdateSedanPrefab()
        {
            Material bodyMaterial = EnsureSedanBodyMaterial();
            CampusVisualEnvironmentFactory.BusMaterialSet commonMaterials = CampusVisualEnvironmentFactory.EnsureBusMaterials();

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

                BuildSedanHierarchy(root.transform, visual, bodyMaterial, commonMaterials);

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
            var bodyCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xED, 0xEA, 0xE2, 255));
            bodyCfg.ShadowTint = new Color(0.38f, 0.42f, 0.40f, 1f);
            bodyCfg.FlatShading = 0.85f;
            bodyCfg.SpecularStrength = 0.16f;
            bodyCfg.Smoothness = 36f;
            bodyCfg.RimStrength = 0.14f;

            return CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(
                TrafficMaterialsDir,
                "Mat_Traffic_Sedan_Body",
                bodyCfg);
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
            Transform root,
            TrafficSedanVisual visual,
            Material bodyMat,
            CampusVisualEnvironmentFactory.BusMaterialSet materials)
        {
            var bodyPaintRenderers = new List<Renderer>(12);
            var shadowCasters = new List<Renderer>(16);
            var brakeLights = new List<Renderer>(4);
            var leftSignals = new List<Renderer>(4);
            var rightSignals = new List<Renderer>(4);

            GameObject chassisGo = new GameObject("VisualChassis");
            chassisGo.transform.SetParent(root, false);
            Transform chassis = chassisGo.transform;

            // Carrocería principal (1.80 x 1.44 x 4.35 m)
            AddPaintedPart(chassis, "LowerBody", PrimitiveType.Cube,
                new Vector3(0f, 0.48f, 0f), new Vector3(1.76f, 0.46f, 4.24f), Vector3.zero,
                bodyMat, castShadows: true, bodyPaintRenderers, shadowCasters);

            AddPaintedPart(chassis, "HoodPanel", PrimitiveType.Cube,
                new Vector3(0f, 0.76f, 1.38f), new Vector3(1.66f, 0.14f, 1.36f), new Vector3(3f, 0f, 0f),
                bodyMat, castShadows: true, bodyPaintRenderers, shadowCasters);

            AddPaintedPart(chassis, "TrunkDeck", PrimitiveType.Cube,
                new Vector3(0f, 0.78f, -1.56f), new Vector3(1.66f, 0.16f, 0.96f), Vector3.zero,
                bodyMat, castShadows: true, bodyPaintRenderers, shadowCasters);

            AddPaintedPart(chassis, "CabinRoof", PrimitiveType.Cube,
                new Vector3(0f, 1.38f, -0.14f), new Vector3(1.42f, 0.10f, 1.72f), Vector3.zero,
                bodyMat, castShadows: true, bodyPaintRenderers, shadowCasters);

            // Pilares A/B/C
            AddPaintedPart(chassis, "Pillar_FL", PrimitiveType.Cube,
                new Vector3(-0.69f, 1.09f, 0.70f), new Vector3(0.08f, 0.58f, 0.10f), new Vector3(-30f, 0f, 0f),
                bodyMat, castShadows: false, bodyPaintRenderers, shadowCasters);
            AddPaintedPart(chassis, "Pillar_FR", PrimitiveType.Cube,
                new Vector3( 0.69f, 1.09f, 0.70f), new Vector3(0.08f, 0.58f, 0.10f), new Vector3(-30f, 0f, 0f),
                bodyMat, castShadows: false, bodyPaintRenderers, shadowCasters);
            AddPaintedPart(chassis, "Pillar_BL", PrimitiveType.Cube,
                new Vector3(-0.71f, 1.10f, -0.14f), new Vector3(0.07f, 0.48f, 0.10f), Vector3.zero,
                bodyMat, castShadows: false, bodyPaintRenderers, shadowCasters);
            AddPaintedPart(chassis, "Pillar_BR", PrimitiveType.Cube,
                new Vector3( 0.71f, 1.10f, -0.14f), new Vector3(0.07f, 0.48f, 0.10f), Vector3.zero,
                bodyMat, castShadows: false, bodyPaintRenderers, shadowCasters);
            AddPaintedPart(chassis, "Pillar_CL", PrimitiveType.Cube,
                new Vector3(-0.69f, 1.10f, -1.02f), new Vector3(0.09f, 0.56f, 0.12f), new Vector3(34f, 0f, 0f),
                bodyMat, castShadows: false, bodyPaintRenderers, shadowCasters);
            AddPaintedPart(chassis, "Pillar_CR", PrimitiveType.Cube,
                new Vector3( 0.69f, 1.10f, -1.02f), new Vector3(0.09f, 0.56f, 0.12f), new Vector3(34f, 0f, 0f),
                bodyMat, castShadows: false, bodyPaintRenderers, shadowCasters);

            // Interior oscuro y acristalamiento
            CreateVisualPart(chassis, "InteriorCabin", PrimitiveType.Cube,
                new Vector3(0f, 0.94f, -0.14f), new Vector3(1.32f, 0.52f, 1.72f), Vector3.zero,
                materials.Interior, castShadows: false);

            CreateVisualPart(chassis, "Windshield", PrimitiveType.Cube,
                new Vector3(0f, 1.09f, 0.72f), new Vector3(1.36f, 0.56f, 0.04f), new Vector3(-30f, 0f, 0f),
                materials.Glass, castShadows: false);
            CreateVisualPart(chassis, "RearWindow", PrimitiveType.Cube,
                new Vector3(0f, 1.10f, -1.04f), new Vector3(1.34f, 0.54f, 0.04f), new Vector3(34f, 0f, 0f),
                materials.Glass, castShadows: false);
            CreateVisualPart(chassis, "SideGlass_L", PrimitiveType.Cube,
                new Vector3(-0.71f, 1.10f, -0.14f), new Vector3(0.03f, 0.44f, 1.66f), Vector3.zero,
                materials.Glass, castShadows: false);
            CreateVisualPart(chassis, "SideGlass_R", PrimitiveType.Cube,
                new Vector3( 0.71f, 1.10f, -0.14f), new Vector3(0.03f, 0.44f, 1.66f), Vector3.zero,
                materials.Glass, castShadows: false);

            // Paragolpes, parrilla, faldones, retrovisores y matrículas
            Renderer frontBumper = CreateVisualPart(chassis, "FrontBumper", PrimitiveType.Cube,
                new Vector3(0f, 0.28f, 2.12f), new Vector3(1.78f, 0.22f, 0.12f), Vector3.zero,
                materials.DarkTrim, castShadows: true);
            shadowCasters.Add(frontBumper);

            Renderer rearBumper = CreateVisualPart(chassis, "RearBumper", PrimitiveType.Cube,
                new Vector3(0f, 0.28f, -2.12f), new Vector3(1.78f, 0.22f, 0.12f), Vector3.zero,
                materials.DarkTrim, castShadows: true);
            shadowCasters.Add(rearBumper);

            CreateVisualPart(chassis, "FrontGrille", PrimitiveType.Cube,
                new Vector3(0f, 0.48f, 2.14f), new Vector3(0.88f, 0.18f, 0.04f), Vector3.zero,
                materials.DarkTrim, castShadows: false);
            CreateVisualPart(chassis, "Skirt_L", PrimitiveType.Cube,
                new Vector3(-0.87f, 0.22f, 0f), new Vector3(0.06f, 0.10f, 2.36f), Vector3.zero,
                materials.DarkTrim, castShadows: false);
            CreateVisualPart(chassis, "Skirt_R", PrimitiveType.Cube,
                new Vector3( 0.87f, 0.22f, 0f), new Vector3(0.06f, 0.10f, 2.36f), Vector3.zero,
                materials.DarkTrim, castShadows: false);

            CreateVisualPart(chassis, "Mirror_L", PrimitiveType.Cube,
                new Vector3(-0.86f, 0.88f, 0.48f), new Vector3(0.12f, 0.08f, 0.14f), Vector3.zero,
                materials.DarkTrim, castShadows: false);
            CreateVisualPart(chassis, "Mirror_R", PrimitiveType.Cube,
                new Vector3( 0.86f, 0.88f, 0.48f), new Vector3(0.12f, 0.08f, 0.14f), Vector3.zero,
                materials.DarkTrim, castShadows: false);

            CreateVisualPart(chassis, "Plate_Front", PrimitiveType.Cube,
                new Vector3(0f, 0.30f, 2.185f), new Vector3(0.48f, 0.11f, 0.02f), Vector3.zero,
                materials.Plate, castShadows: false);
            CreateVisualPart(chassis, "Plate_Rear", PrimitiveType.Cube,
                new Vector3(0f, 0.48f, -2.135f), new Vector3(0.48f, 0.11f, 0.02f), Vector3.zero,
                materials.Plate, castShadows: false);

            // Ópticas delanteras, frenos e intermitentes (sin solape AABB con LowerBody Z=[-2.12, +2.12])
            CreateVisualPart(chassis, "Headlight_L", PrimitiveType.Cube,
                new Vector3(-0.55f, 0.56f, 2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero,
                materials.HeadlightEmissive, castShadows: false);
            CreateVisualPart(chassis, "Headlight_R", PrimitiveType.Cube,
                new Vector3( 0.55f, 0.56f, 2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero,
                materials.HeadlightEmissive, castShadows: false);

            brakeLights.Add(CreateVisualPart(chassis, "BrakeLight_L", PrimitiveType.Cube,
                new Vector3(-0.55f, 0.60f, -2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero,
                materials.TaillightEmissive, castShadows: false));
            brakeLights.Add(CreateVisualPart(chassis, "BrakeLight_R", PrimitiveType.Cube,
                new Vector3( 0.55f, 0.60f, -2.145f), new Vector3(0.30f, 0.12f, 0.04f), Vector3.zero,
                materials.TaillightEmissive, castShadows: false));
            brakeLights.Add(CreateVisualPart(chassis, "BrakeLight_Center", PrimitiveType.Cube,
                new Vector3( 0.00f, 1.32f, -1.070f), new Vector3(0.36f, 0.045f, 0.03f), Vector3.zero,
                materials.TaillightEmissive, castShadows: false));

            leftSignals.Add(CreateVisualPart(chassis, "TurnSignal_FL", PrimitiveType.Cube,
                new Vector3(-0.80f, 0.56f, 2.145f), new Vector3(0.12f, 0.10f, 0.04f), Vector3.zero,
                materials.AmberEmissive, castShadows: false));
            leftSignals.Add(CreateVisualPart(chassis, "TurnSignal_RL", PrimitiveType.Cube,
                new Vector3(-0.80f, 0.60f, -2.145f), new Vector3(0.12f, 0.12f, 0.04f), Vector3.zero,
                materials.AmberEmissive, castShadows: false));

            rightSignals.Add(CreateVisualPart(chassis, "TurnSignal_FR", PrimitiveType.Cube,
                new Vector3( 0.80f, 0.56f, 2.145f), new Vector3(0.12f, 0.10f, 0.04f), Vector3.zero,
                materials.AmberEmissive, castShadows: false));
            rightSignals.Add(CreateVisualPart(chassis, "TurnSignal_RR", PrimitiveType.Cube,
                new Vector3( 0.80f, 0.60f, -2.145f), new Vector3(0.12f, 0.12f, 0.04f), Vector3.zero,
                materials.AmberEmissive, castShadows: false));

            // Ruedas (radio 0.32 m, batalla 2.68 m)
            Transform steerPivotFL = CreateChildPivot(root, "SteerPivot_FL", new Vector3(-0.81f, 0.32f, 1.34f));
            Transform steerPivotFR = CreateChildPivot(root, "SteerPivot_FR", new Vector3( 0.81f, 0.32f, 1.34f));

            Transform wheelFL = CreateWheelVisual(steerPivotFL, "Wheel_FL", Vector3.zero, materials, shadowCasters);
            Transform wheelFR = CreateWheelVisual(steerPivotFR, "Wheel_FR", Vector3.zero, materials, shadowCasters);
            Transform wheelRL = CreateWheelVisual(root, "Wheel_RL", new Vector3(-0.81f, 0.32f, -1.34f), materials, shadowCasters);
            Transform wheelRR = CreateWheelVisual(root, "Wheel_RR", new Vector3( 0.81f, 0.32f, -1.34f), materials, shadowCasters);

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
                steerPivotFR);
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
            CampusVisualEnvironmentFactory.BusMaterialSet materials,
            List<Renderer> shadowCasters)
        {
            Transform wheelRoot = CreateChildPivot(parent, name, localPos);

            Renderer tireRend = CreateVisualPart(wheelRoot, "Tire", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.64f, 0.105f, 0.64f), new Vector3(0f, 0f, 90f),
                materials.Tire, castShadows: true);
            shadowCasters.Add(tireRend);

            CreateVisualPart(wheelRoot, "Rim", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.40f, 0.115f, 0.40f), new Vector3(0f, 0f, 90f),
                materials.Rim, castShadows: false);

            CreateVisualPart(wheelRoot, "HubCap", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.16f, 0.125f, 0.16f), new Vector3(0f, 0f, 90f),
                materials.Rim, castShadows: false);

            return wheelRoot;
        }

        private static void AddPaintedPart(
            Transform parent,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material material,
            bool castShadows,
            List<Renderer> bodyPaintRenderers,
            List<Renderer> shadowCasters)
        {
            Renderer rend = CreateVisualPart(parent, name, primitiveType, localPos, localScale, localEuler, material, castShadows);
            if (rend != null)
            {
                bodyPaintRenderers.Add(rend);
                if (castShadows)
                {
                    shadowCasters.Add(rend);
                }
            }
        }

        private static Renderer CreateVisualPart(
            Transform parent,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material material,
            bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.Euler(localEuler);

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                if (material != null)
                {
                    rend.sharedMaterial = material;
                }

                rend.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            return rend;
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
