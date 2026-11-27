using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Generador procedural de la escena real de Cáceres (ENT-01, ENT-02, ENT-03, JUG-11, GRA-02).
    /// Instancia el modelo FBX de Cáceres, filtra mallas sin topología de triángulos, asigna materiales
    /// URP Low Poly, genera MeshColliders y posiciona mediante Raycast sobre calzada real el autobús
    /// CampusBus y las 6 paradas de la Línea Campus con la sesión y HUD completos.
    /// Invocable desde el menú del Editor.
    /// </summary>
    public static class CaceresSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/CaceresCampusScene.unity";
        private const string EnvironmentFbxPath = "Assets/Models/Environment/caceres-lc.fbx";
        private const string EnvironmentMaterialsDir = "Assets/Materials/Environment";

        private readonly struct StopPlacementSpec
        {
            public readonly Vector2 Xz;
            public readonly float FallbackY;
            public readonly Vector3 TangentXz;

            public StopPlacementSpec(Vector2 xz, float fallbackY, Vector3 tangentXz)
            {
                Xz = xz;
                FallbackY = fallbackY;
                TangentXz = tangentXz;
            }
        }

        private static readonly StopPlacementSpec[] StopPlacements =
        {
            new StopPlacementSpec(new Vector2(1852.24f, 1085.01f), 462.50f, new Vector3(-0.87f, 0f, 0.49f)),   // LC-01 Cánovas
            new StopPlacementSpec(new Vector2(1277.80f, 974.80f), 446.34f, new Vector3(-0.69f, 0f, -0.72f)),   // LC-02 Hacienda
            new StopPlacementSpec(new Vector2(557.84f, 835.91f), 429.71f, new Vector3(-0.68f, 0f, -0.73f)),    // LC-03 Plaza de América
            new StopPlacementSpec(new Vector2(-1930.10f, 75.50f), 374.52f, new Vector3(-0.99f, 0f, -0.11f)),   // LC-04 Campus Universitario
            new StopPlacementSpec(new Vector2(-286.56f, 144.00f), 406.27f, new Vector3(0.84f, 0f, -0.54f)),    // LC-05 Ronda del Carmen
            new StopPlacementSpec(new Vector2(1500.75f, -484.11f), 435.11f, new Vector3(-0.30f, 0f, 0.96f)),   // LC-06 San Blas
        };

        private static readonly StopPlacementSpec[] CrosswalkPlacements =
        {
            new StopPlacementSpec(new Vector2(1751.31f, 742.88f), 455.0f, new Vector3(0.54f, 0f, 0.84f)),
            new StopPlacementSpec(new Vector2(1060.80f, 1123.30f), 445.0f, new Vector3(-0.93f, 0f, 0.38f)),
            new StopPlacementSpec(new Vector2(-801.04f, 501.78f), 400.0f, new Vector3(-1.00f, 0f, 0.05f)),
            new StopPlacementSpec(new Vector2(-2150.77f, -35.97f), 375.0f, new Vector3(-0.96f, 0f, 0.27f))
        };

        [MenuItem("CampusBusDriver/Build Caceres Campus Scene")]
        public static string BuildCaceresCampusScene()
        {
            // 1. Crear escena nueva y vacía
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materiales estilizados StylizedFlatLit del entorno de Cáceres y paradas
            EnsureCaceresEnvironmentMaterials(
                out Material asphaltMat,
                out Material groundMat,
                out Material buildingMat,
                out Material natureMat,
                out Material plazaMat,
                out Material postMat,
                out Material curbMat,
                out Material bayMat);

            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials =
                CampusVisualEnvironmentFactory.EnsureBusMaterials();

            // 2. Skybox degradado, iluminación cálida, niebla lineal y VolumeProfile de Cáceres
            SetupCaceresAtmosphereAndLighting();

            // 3. Instanciación del mapa real de Cáceres y generación de MeshColliders
            int colliderCount = SetupEnvironment(asphaltMat, groundMat, buildingMat, natureMat, plazaMat);

            // 4. Raycast sobre calzada real: Spawn del autobús y las 6 paradas de Línea Campus
            int roadHits = 0;

            Vector2 busSpawnXz = new Vector2(1887.04f, 1065.41f);
            Vector3 busFallbackPos = new Vector3(busSpawnXz.x, 462.50f, busSpawnXz.y);
            Vector3 busForwardXz = new Vector3(-0.87f, 0f, 0.49f).normalized;

            if (SampleRoadSurface(busSpawnXz, busFallbackPos, out Vector3 busHitPos, out Vector3 busRoadNormal))
            {
                roadHits++;
            }

            Vector3 busSpawnPos = busHitPos + busRoadNormal * 0.49f;
            Vector3 busProjectedForward = Vector3.ProjectOnPlane(busForwardXz, busRoadNormal);
            if (busProjectedForward.sqrMagnitude < 1e-5f)
            {
                busProjectedForward = busForwardXz;
            }
            Quaternion busSpawnRot = Quaternion.LookRotation(busProjectedForward.normalized, busRoadNormal);

            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            GameObject stopsRoot = new GameObject("Stops");
            for (int i = 0; i < route.StopCount && i < StopPlacements.Length; i++)
            {
                StopPlacementSpec spec = StopPlacements[i];
                Vector3 fallbackPos = new Vector3(spec.Xz.x, spec.FallbackY, spec.Xz.y);
                if (SampleRoadSurface(spec.Xz, fallbackPos, out Vector3 stopHitPos, out Vector3 stopNormal))
                {
                    roadHits++;
                }

                CreateStop(
                    stopsRoot,
                    route.GetStop(i),
                    stopHitPos,
                    spec.TangentXz,
                    stopNormal,
                    curbMat,
                    postMat,
                    bayMat);
            }

            // 5. Autobús CampusBus con jerarquía visual detallada compartida
            CreateBus(
                busSpawnPos,
                busSpawnRot,
                busMaterials,
                out GameObject busGo,
                out BusController busController,
                out BusDoorController busDoorController,
                out BusOccupancyDynamics busOccupancy,
                out BusInputReader busInputReader,
                out BusCollisionMonitor busCollisionMonitor);

            // 6. SessionManager con ShiftSessionController
            GameObject sessionGo = new GameObject("SessionManager");
            ShiftSessionController sessionController = sessionGo.AddComponent<ShiftSessionController>();

            SerializedObject sessionSo = new SerializedObject(sessionController);
            sessionSo.FindProperty("_busController").objectReferenceValue = busController;
            sessionSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            sessionSo.FindProperty("_occupancyDynamics").objectReferenceValue = busOccupancy;
            sessionSo.FindProperty("_inputReader").objectReferenceValue = busInputReader;
            sessionSo.FindProperty("_collisionMonitor").objectReferenceValue = busCollisionMonitor;
            sessionSo.FindProperty("_autoStartShift").boolValue = false;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 6.b. NPCs Low-Poly, StopPassengerVisualizer y 4 pasos de cebra (JUG-15, JUG-16)
            LowPolyNpcBuilder.EnsureNpcAssets(out GameObject npcPrefab, out Material npcTorsoMat, out Material npcSkinMat);
            LowPolyNpcBuilder.CreateNpcCoordinator(sessionController, busController, npcPrefab, npcTorsoMat, npcSkinMat);

            GameObject crosswalksRoot = new GameObject("Crosswalks");
            for (int i = 0; i < CrosswalkPlacements.Length; i++)
            {
                StopPlacementSpec cwSpec = CrosswalkPlacements[i];
                Vector3 fallbackPos = new Vector3(cwSpec.Xz.x, cwSpec.FallbackY, cwSpec.Xz.y);
                if (SampleRoadSurface(cwSpec.Xz, fallbackPos, out Vector3 cwHitPos, out Vector3 cwNormal))
                {
                    roadHits++;
                }

                LowPolyNpcBuilder.CreateCrosswalk(
                    crosswalksRoot.transform,
                    $"Crosswalk_{i + 1}",
                    cwHitPos + cwNormal * 0.02f,
                    cwSpec.TangentXz,
                    cwNormal,
                    crossingLength: 10f,
                    curbMat,
                    npcPrefab,
                    npcTorsoMat,
                    npcSkinMat,
                    sessionController,
                    pedestrianCount: 1,
                    startAtOppositeCurb: (i % 2) != 0);
            }

            // 7. Cámara en tercera persona con Skybox, post-procesado URP y farClipPlane ampliado
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera mainCamera = cameraGo.AddComponent<Camera>();
            mainCamera.clearFlags = CameraClearFlags.Skybox;
            mainCamera.farClipPlane = 4000f;
            cameraGo.AddComponent<AudioListener>();
            CampusVisualEnvironmentFactory.EnableCameraPostProcessing(mainCamera);

            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = busGo.transform;
            cameraFollow.Offset = new Vector3(0f, 3.9f, -7.8f);
            cameraFollow.LookOffset = new Vector3(0f, 1.45f, 0f);
            cameraFollow.MinDistance = 3.5f;
            cameraFollow.MaxDistance = 20.0f;
            cameraFollow.SnapToTarget();

            // 8. UI Canvas y EventSystem completo
            BuildHudAndEventSystem(sessionController, busController, busDoorController, cameraFollow);

            // 9. Guardar escena
            EnsureDirectoryExists("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            string resultJson =
                $"{{\"status\":\"success\",\"scene\":\"{ScenePath}\",\"stops\":{route.StopCount},\"bus\":\"{busGo.name}\",\"colliderCount\":{colliderCount},\"roadHits\":{roadHits}}}";
            Debug.Log($"[CaceresSceneBuilder] Escena de Cáceres construida con éxito en {ScenePath} (colliders={colliderCount}, roadHits={roadHits})");
            return resultJson;
        }

        private static void EnsureCaceresEnvironmentMaterials(
            out Material asphaltMat,
            out Material groundMat,
            out Material buildingMat,
            out Material natureMat,
            out Material plazaMat,
            out Material postMat,
            out Material curbMat,
            out Material bayMat)
        {
            var asphaltCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x4B, 0x4D, 0x52, 255));
            asphaltCfg.FlatShading = 0.65f;
            asphaltCfg.ShadowTint = new Color(0.56f, 0.56f, 0.60f, 1f);
            asphaltCfg.SpecularStrength = 0.10f;
            asphaltCfg.Smoothness = 20f;
            asphaltCfg.RimStrength = 0.04f;

            var groundCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x6D, 0x6E, 0x55, 255));
            groundCfg.FlatShading = 0.86f;
            groundCfg.ShadowTint = new Color(0.48f, 0.45f, 0.40f, 1f);
            groundCfg.SpecularStrength = 0.03f;
            groundCfg.RimStrength = 0.06f;
            groundCfg.HeightGradStrength = 0.22f;
            groundCfg.UseObjectSpaceHeight = false;
            groundCfg.HeightMin = 370f;
            groundCfg.HeightMax = 470f;
            groundCfg.HeightBottomColor = new Color(0.78f, 0.74f, 0.66f, 1f);
            groundCfg.HeightTopColor = new Color(1.04f, 1.02f, 0.96f, 1f);

            var buildingCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xCC, 0xBE, 0xA4, 255));
            buildingCfg.FlatShading = 0.92f;
            buildingCfg.ShadowTint = new Color(0.54f, 0.49f, 0.46f, 1f);
            buildingCfg.ToonThreshold = 0.10f;
            buildingCfg.ToonSmoothness = 0.20f;
            buildingCfg.SpecularStrength = 0.04f;
            buildingCfg.RimStrength = 0.08f;
            buildingCfg.HeightGradStrength = 0.36f;
            buildingCfg.UseObjectSpaceHeight = false;
            buildingCfg.HeightMin = 385f;
            buildingCfg.HeightMax = 475f;
            buildingCfg.HeightBottomColor = new Color(0.72f, 0.66f, 0.58f, 1f);
            buildingCfg.HeightTopColor = new Color(1.04f, 1.01f, 0.96f, 1f);

            var natureCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x46, 0x73, 0x3F, 255));
            natureCfg.FlatShading = 0.90f;
            natureCfg.ShadowTint = new Color(0.32f, 0.40f, 0.32f, 1f);
            natureCfg.SpecularStrength = 0.04f;
            natureCfg.RimStrength = 0.14f;

            var plazaCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0x9D, 0x98, 0x8E, 255));
            plazaCfg.FlatShading = 0.82f;
            plazaCfg.ShadowTint = new Color(0.44f, 0.42f, 0.40f, 1f);
            plazaCfg.SpecularStrength = 0.06f;

            var postCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xE8, 0x8B, 0x1C, 255));
            postCfg.ShadowTint = new Color(0.48f, 0.34f, 0.24f, 1f);

            var curbCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xEA, 0xE6, 0xDC, 255));
            curbCfg.ShadowTint = new Color(0.50f, 0.48f, 0.45f, 1f);

            var bayCfg = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xEB, 0xB9, 0x23, 255));
            bayCfg.SpecularStrength = 0.04f;

            asphaltMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Asphalt", asphaltCfg);
            groundMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Ground", groundCfg);
            buildingMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Building", buildingCfg);
            natureMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Nature", natureCfg);
            plazaMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Plaza", plazaCfg);

            postMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Stop_Post", postCfg);
            curbMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Stop_Curb", curbCfg);
            bayMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(EnvironmentMaterialsDir, "Mat_Stop_Bay", bayCfg);
        }

        private static void SetupCaceresAtmosphereAndLighting()
        {
            RenderSettings.skybox = CampusVisualEnvironmentFactory.GetOrCreateCaceresSkyboxMaterial();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.64f, 0.76f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.76f, 0.68f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.33f, 0.29f, 1f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 160f;
            RenderSettings.fogEndDistance = 950f;
            RenderSettings.fogColor = CampusVisualEnvironmentFactory.CaceresHorizonColor;

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.28f;
            dirLight.color = new Color(1.0f, 0.93f, 0.80f);
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, 42f, 0f);

            VolumeProfile caceresProfile = CampusVisualEnvironmentFactory.GetOrCreateCaceresVolumeProfile();
            CampusVisualEnvironmentFactory.CreatePostProcessVolume("Caceres_PostProcessVolume", caceresProfile);
        }

        private static int SetupEnvironment(
            Material asphaltMat,
            Material groundMat,
            Material buildingMat,
            Material natureMat,
            Material plazaMat)
        {
            GameObject envPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentFbxPath);
            if (envPrefab == null)
            {
                throw new FileNotFoundException($"No se pudo cargar el prefab FBX de Cáceres en '{EnvironmentFbxPath}'.", EnvironmentFbxPath);
            }

            GameObject envRoot = PrefabUtility.InstantiatePrefab(envPrefab) as GameObject;
            if (envRoot == null)
            {
                envRoot = UnityEngine.Object.Instantiate(envPrefab);
            }

            envRoot.name = "Caceres_Environment";
            envRoot.transform.position = Vector3.zero;

            int colliderCount = 0;
            MeshFilter[] meshFilters = envRoot.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in meshFilters)
            {
                GameObject nodeGo = mf.gameObject;
                Mesh mesh = mf.sharedMesh;

                if (!HasValidTriangleMesh(mesh))
                {
                    nodeGo.SetActive(false);
                    continue;
                }

                if (string.Equals(nodeGo.name, "EXPORT_GOOGLE_SAT_WM", StringComparison.Ordinal))
                {
                    Vector3 lp = nodeGo.transform.localPosition;
                    lp.y -= 0.25f;
                    nodeGo.transform.localPosition = lp;
                }

                MeshRenderer mr = nodeGo.GetComponent<MeshRenderer>();
                Material targetMat = ResolveEnvironmentMaterial(
                    nodeGo.name,
                    asphaltMat,
                    groundMat,
                    buildingMat,
                    natureMat,
                    plazaMat);

                if (mr != null && targetMat != null)
                {
                    int slotCount = Mathf.Max(1, mesh.subMeshCount);
                    Material[] assignedMaterials = new Material[slotCount];
                    for (int i = 0; i < slotCount; i++)
                    {
                        assignedMaterials[i] = targetMat;
                    }
                    mr.sharedMaterials = assignedMaterials;
                }

                MeshCollider mc = nodeGo.GetComponent<MeshCollider>();
                if (mc == null)
                {
                    mc = nodeGo.AddComponent<MeshCollider>();
                }
                mc.convex = false;
                mc.sharedMesh = mesh;
                colliderCount++;
            }

            Physics.SyncTransforms();
            return colliderCount;
        }

        private static bool HasValidTriangleMesh(Mesh mesh)
        {
            if (mesh == null || mesh.vertexCount == 0 || mesh.subMeshCount == 0)
            {
                return false;
            }

            for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                if (mesh.GetTopology(subMesh) == MeshTopology.Triangles && mesh.GetIndexCount(subMesh) >= 3)
                {
                    return true;
                }
            }

            return false;
        }

        private static Material ResolveEnvironmentMaterial(
            string nodeName,
            Material asphaltMat,
            Material groundMat,
            Material buildingMat,
            Material natureMat,
            Material plazaMat)
        {
            if (string.IsNullOrEmpty(nodeName))
            {
                return null;
            }

            if (nodeName.StartsWith("Ways:highway", StringComparison.OrdinalIgnoreCase))
            {
                return asphaltMat;
            }

            if (nodeName.StartsWith("Areas:highway", StringComparison.OrdinalIgnoreCase))
            {
                return plazaMat;
            }

            if (nodeName.StartsWith("Base-", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeName, "EXPORT_GOOGLE_SAT_WM", StringComparison.OrdinalIgnoreCase))
            {
                return groundMat;
            }

            if (nodeName.StartsWith("Areas:natural", StringComparison.OrdinalIgnoreCase) ||
                nodeName.StartsWith("Areas:leisure", StringComparison.OrdinalIgnoreCase))
            {
                return natureMat;
            }

            if (nodeName.StartsWith("Areas:Canovas", StringComparison.OrdinalIgnoreCase) ||
                nodeName.StartsWith("Areas:Av-Universidad", StringComparison.OrdinalIgnoreCase) ||
                nodeName.StartsWith("Areas:Campus", StringComparison.OrdinalIgnoreCase))
            {
                return buildingMat;
            }

            return null;
        }

        private static bool SampleRoadSurface(Vector2 xz, Vector3 fallbackPos, out Vector3 hitPos, out Vector3 hitNormal)
        {
            Vector3 origin = new Vector3(xz.x, 700f, xz.y);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 500f);

            bool hasHighwayHit = false;
            RaycastHit bestHighwayHit = default;

            bool hasBaseHit = false;
            RaycastHit bestBaseHit = default;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.normal.y <= 0.5f || hit.transform == null)
                {
                    continue;
                }

                string hitName = hit.transform.name;
                if (hitName.StartsWith("Ways:highway.", StringComparison.OrdinalIgnoreCase))
                {
                    if (!hasHighwayHit || hit.point.y > bestHighwayHit.point.y)
                    {
                        hasHighwayHit = true;
                        bestHighwayHit = hit;
                    }
                }
                else if (hitName.IndexOf("Base-", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!hasBaseHit || hit.point.y > bestBaseHit.point.y)
                    {
                        hasBaseHit = true;
                        bestBaseHit = hit;
                    }
                }
            }

            if (hasHighwayHit)
            {
                hitPos = bestHighwayHit.point;
                hitNormal = bestHighwayHit.normal.normalized;
                return true;
            }

            if (hasBaseHit)
            {
                hitPos = bestBaseHit.point;
                hitNormal = bestBaseHit.normal.normalized;
                return true;
            }

            hitPos = fallbackPos;
            hitNormal = Vector3.up;
            return false;
        }

        private static void CreateBus(
            Vector3 position,
            Quaternion rotation,
            CampusVisualEnvironmentFactory.BusMaterialSet busMaterials,
            out GameObject busGo,
            out BusController busController,
            out BusDoorController busDoorController,
            out BusOccupancyDynamics busOccupancy,
            out BusInputReader busInputReader,
            out BusCollisionMonitor busCollisionMonitor)
        {
            busGo = new GameObject("CampusBus");
            busGo.transform.position = position;
            busGo.transform.rotation = rotation;

            Rigidbody busRb = busGo.AddComponent<Rigidbody>();
            busRb.mass = 9000f;
            busRb.linearDamping = 0.015f;
            busRb.angularDamping = 0.5f;
            busRb.interpolation = RigidbodyInterpolation.Interpolate;

            BoxCollider busChassisCollider = busGo.AddComponent<BoxCollider>();
            busChassisCollider.size = new Vector3(2.05f, 2.45f, 8.2f);
            busChassisCollider.center = new Vector3(0f, 1.40f, 0f);

            WheelCollider wheelFL = CreateWheelCollider(busGo, "Wheel_FL", new Vector3(-0.98f, 0.45f, 2.45f));
            WheelCollider wheelFR = CreateWheelCollider(busGo, "Wheel_FR", new Vector3( 0.98f, 0.45f, 2.45f));
            WheelCollider wheelRL = CreateWheelCollider(busGo, "Wheel_RL", new Vector3(-0.98f, 0.45f,-2.45f));
            WheelCollider wheelRR = CreateWheelCollider(busGo, "Wheel_RR", new Vector3( 0.98f, 0.45f,-2.45f));

            CampusVisualEnvironmentFactory.BusVisualBuildResult busVisuals =
                CampusVisualEnvironmentFactory.BuildBusVisualHierarchy(
                    busGo.transform,
                    busMaterials,
                    wheelFL.transform,
                    wheelFR.transform,
                    wheelRL.transform,
                    wheelRR.transform);

            busController = busGo.AddComponent<BusController>();
            busController.ConfigureWheels(wheelFL, wheelFR, wheelRL, wheelRR);

            busInputReader = busGo.AddComponent<BusInputReader>();
            busController.InputReader = busInputReader;

            busDoorController = busGo.AddComponent<BusDoorController>();
            busDoorController.SetInputReader(busInputReader);
            busDoorController.ConfigureVisuals(
                busVisuals.FrontDoorPanel,
                busVisuals.RearDoorPanel,
                new Vector3(0f, 0f, 0.85f),
                busVisuals.DoorIndicatorRenderer);

            busOccupancy = busGo.AddComponent<BusOccupancyDynamics>();
            busCollisionMonitor = busGo.AddComponent<BusCollisionMonitor>();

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
        }

        private static GameObject CreateStop(
            GameObject stopsRoot,
            StopDefinition stopDef,
            Vector3 roadCenterPos,
            Vector3 roadTangentXz,
            Vector3 roadNormal,
            Material curbMat,
            Material postMat,
            Material bayMat)
        {
            Vector3 up = roadNormal.normalized;
            Vector3 forward = Vector3.ProjectOnPlane(roadTangentXz, up);
            if (forward.sqrMagnitude < 1e-5f)
            {
                forward = roadTangentXz;
            }
            forward.Normalize();

            Quaternion rot = Quaternion.LookRotation(forward, up);

            GameObject stopParent = new GameObject($"Stop_{stopDef.Id}_{stopDef.DisplayName}");
            stopParent.transform.SetParent(stopsRoot.transform, false);
            stopParent.transform.position = roadCenterPos;
            stopParent.transform.rotation = rot;

            // 1. Señalización horizontal de parada adaptada a calzada de 10m de ancho
            GameObject bayMarking = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bayMarking.name = "StopBayMarking";
            bayMarking.transform.SetParent(stopParent.transform, false);
            bayMarking.transform.localPosition = new Vector3(3.25f, 0.03f, 0f);
            bayMarking.transform.localRotation = Quaternion.identity;
            bayMarking.transform.localScale = new Vector3(3.5f, 0.02f, 18.0f);
            bayMarking.GetComponent<Renderer>().sharedMaterial = bayMat;
            UnityEngine.Object.DestroyImmediate(bayMarking.GetComponent<Collider>());

            // 2. Acera física (Curb) en borde exterior derecho de calzada de 10m
            GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curb.name = "Curb";
            curb.transform.SetParent(stopParent.transform, false);
            curb.transform.localPosition = new Vector3(5.30f, 0.15f, 0f);
            curb.transform.localRotation = Quaternion.identity;
            curb.transform.localScale = new Vector3(0.6f, 0.3f, 18.0f);
            curb.GetComponent<Renderer>().sharedMaterial = curbMat;

            // 3. Marquesina y poste detrás del bordillo
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(stopParent.transform, false);
            post.transform.localPosition = new Vector3(6.80f, 1.5f, 0f);
            post.transform.localRotation = Quaternion.identity;
            post.transform.localScale = new Vector3(0.3f, 3.0f, 0.3f);
            post.GetComponent<Renderer>().sharedMaterial = postMat;

            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "CanopyRoof";
            roof.transform.SetParent(stopParent.transform, false);
            roof.transform.localPosition = new Vector3(6.80f, 3.0f, 0f);
            roof.transform.localRotation = Quaternion.identity;
            roof.transform.localScale = new Vector3(2.5f, 0.15f, 4.0f);
            roof.GetComponent<Renderer>().sharedMaterial = postMat;

            // 4. Zona de parada con trigger
            GameObject zoneGo = new GameObject("StopZone");
            zoneGo.transform.SetParent(stopParent.transform, false);
            zoneGo.transform.localPosition = new Vector3(2.50f, 2.5f, 0f);
            zoneGo.transform.localRotation = Quaternion.identity;

            BoxCollider zoneCollider = zoneGo.AddComponent<BoxCollider>();
            zoneCollider.isTrigger = true;
            zoneCollider.size = new Vector3(10f, 5f, 26f);

            StopZoneTrigger trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(
                stopDef.Order,
                stopDef.Id,
                stopDef.DisplayName,
                curb.transform,
                curbTolerance: 2.0f,
                curb.GetComponent<Collider>(),
                busWidth: 2.05f,
                exitGraceSeconds: 2.0f,
                immediateExitSpeedKmh: 15.0f);

            SerializedObject triggerSo = new SerializedObject(trigger);
            triggerSo.FindProperty("_curbMarker").objectReferenceValue = curb.transform;
            triggerSo.FindProperty("_curbCollider").objectReferenceValue = curb.GetComponent<Collider>();
            triggerSo.FindProperty("_curbTolerance").floatValue = 2.0f;
            triggerSo.FindProperty("_busWidth").floatValue = 2.05f;
            triggerSo.FindProperty("_exitGraceSeconds").floatValue = 2.0f;
            triggerSo.FindProperty("_immediateExitSpeedKmh").floatValue = 15.0f;
            triggerSo.ApplyModifiedPropertiesWithoutUndo();

            return stopParent;
        }

        private static WheelCollider CreateWheelCollider(GameObject parent, string name, Vector3 localPos)
        {
            GameObject wheelGo = new GameObject(name);
            wheelGo.transform.SetParent(parent.transform, false);
            wheelGo.transform.localPosition = localPos;

            WheelCollider wc = wheelGo.AddComponent<WheelCollider>();
            wc.radius = 0.45f;
            wc.suspensionDistance = 0.22f;
            wc.mass = 50f;

            JointSpring spring = wc.suspensionSpring;
            spring.spring = 35000f;
            spring.damper = 4500f;
            spring.targetPosition = 0.5f;
            wc.suspensionSpring = spring;

            WheelFrictionCurve fFriction = wc.forwardFriction;
            fFriction.extremumSlip = 0.3f;
            fFriction.extremumValue = 1.15f;
            fFriction.asymptoteSlip = 0.6f;
            fFriction.asymptoteValue = 0.80f;
            fFriction.stiffness = 1.25f;
            wc.forwardFriction = fFriction;

            WheelFrictionCurve sFriction = wc.sidewaysFriction;
            sFriction.extremumSlip = 0.25f;
            sFriction.extremumValue = 1.15f;
            sFriction.asymptoteSlip = 0.5f;
            sFriction.asymptoteValue = 0.80f;
            sFriction.stiffness = 1.25f;
            wc.sidewaysFriction = sFriction;

            return wc;
        }

        private static void AssignObjectArray<T>(SerializedProperty prop, T[] items) where T : UnityEngine.Object
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void BuildHudAndEventSystem(
            ShiftSessionController sessionController,
            BusController busController,
            BusDoorController busDoorController,
            CameraFollow cameraFollow)
        {
            CampusUiThemeAsset theme = LoadOrCreateThemeAsset();
            Color hudSurface = new Color(theme.SurfaceBase.r, theme.SurfaceBase.g, theme.SurfaceBase.b, 0.94f);
            Color modalSurface = new Color(theme.SurfaceBase.r, theme.SurfaceBase.g, theme.SurfaceBase.b, 0.97f);

            GameObject canvasGo = new GameObject("Canvas_HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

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

            // A. Panel_TopHUD con DrivingHUDController
            GameObject topHudPanel = CreatePanel(
                canvasGo.transform,
                "Panel_TopHUD",
                hudSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 75f));

            TextMeshProUGUI speedText = CreateText(
                topHudPanel.transform,
                "Text_Speedometer",
                "0 km/h",
                28f,
                TextRole.Led,
                TextAlignmentOptions.MidlineLeft,
                theme.SignalAmber,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(30f, 0f),
                new Vector2(340f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI nextStopText = CreateText(
                topHudPanel.transform,
                "Text_NextStop",
                "Próxima parada: LC-01 Cánovas",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                theme.OchreAccent,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(380f, 0f),
                new Vector2(450f, 50f),
                theme);

            TextMeshProUGUI occupancyText = CreateText(
                topHudPanel.transform,
                "Text_Occupancy",
                "Pasajeros: 0 / 40",
                20f,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.TextOnDark,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-580f, 0f),
                new Vector2(280f, 50f),
                theme,
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI doorsText = CreateText(
                topHudPanel.transform,
                "Text_DoorsState",
                "Puertas: CERRADAS",
                20f,
                TextRole.Label,
                TextAlignmentOptions.MidlineRight,
                theme.AlertRed,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-330f, 0f),
                new Vector2(210f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI clockText = CreateText(
                topHudPanel.transform,
                "Text_Clock",
                "09:00 | Restante: 3h 00m",
                22f,
                TextRole.Led,
                TextAlignmentOptions.MidlineRight,
                theme.TextOnDark,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-30f, 0f),
                new Vector2(290f, 50f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            // A.2. Panel_StressAndHorn debajo de Panel_TopHUD
            GameObject stressHornPanel = CreatePanel(
                canvasGo.transform,
                "Panel_StressAndHorn",
                hudSurface,
                theme.CardSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(20f, -85f),
                new Vector2(380f, 76f));

            TextMeshProUGUI stressText = CreateText(
                stressHornPanel.transform,
                "Text_Stress",
                "Estrés: 0 %",
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineLeft,
                theme.TextOnDark,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(12f, -6f),
                new Vector2(160f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI hornStatusText = CreateText(
                stressHornPanel.transform,
                "Text_HornStatus",
                "Claxon [H]: LISTO",
                theme.MinTextSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                theme.BusGreenSoft,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-12f, -6f),
                new Vector2(190f, 28f),
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject stressBarBg = CreatePanel(
                stressHornPanel.transform,
                "StressBar_Background",
                theme.ProgressTrackBackground,
                theme.LedHousingSkin,
                theme.BorderGranite,
                1f,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 10f),
                new Vector2(-24f, 22f));
            stressBarBg.GetComponent<Image>().raycastTarget = false;

            GameObject stressBarFillGo = new GameObject("StressBar_Fill", typeof(RectTransform), typeof(Image));
            stressBarFillGo.transform.SetParent(stressBarBg.transform, false);
            RectTransform stressFillRt = stressBarFillGo.GetComponent<RectTransform>();
            stressFillRt.anchorMin = Vector2.zero;
            stressFillRt.anchorMax = Vector2.one;
            stressFillRt.offsetMin = new Vector2(2f, 2f);
            stressFillRt.offsetMax = new Vector2(-2f, -2f);

            Image stressBarFill = stressBarFillGo.GetComponent<Image>();
            stressBarFill.sprite = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            stressBarFill.color = theme.StressZoneGreen;
            stressBarFill.type = Image.Type.Filled;
            stressBarFill.fillMethod = Image.FillMethod.Horizontal;
            stressBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            stressBarFill.fillAmount = 0f;
            stressBarFill.raycastTarget = false;

            DrivingHUDController hudController = topHudPanel.AddComponent<DrivingHUDController>();
            SerializedObject hudSo = new SerializedObject(hudController);
            hudSo.FindProperty("_theme").objectReferenceValue = theme;
            hudSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            hudSo.FindProperty("_busController").objectReferenceValue = busController;
            hudSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            hudSo.FindProperty("_speedometerText").objectReferenceValue = speedText;
            hudSo.FindProperty("_clockText").objectReferenceValue = clockText;
            hudSo.FindProperty("_occupancyText").objectReferenceValue = occupancyText;
            hudSo.FindProperty("_doorsStateText").objectReferenceValue = doorsText;
            hudSo.FindProperty("_nextStopText").objectReferenceValue = nextStopText;
            hudSo.FindProperty("_stressBarFill").objectReferenceValue = stressBarFill;
            hudSo.FindProperty("_stressText").objectReferenceValue = stressText;
            hudSo.FindProperty("_hornStatusText").objectReferenceValue = hornStatusText;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // B. Panel_ShiftSummary con ShiftSummaryUI
            GameObject summaryPanel = CreatePanel(
                canvasGo.transform,
                "Panel_ShiftSummary",
                modalSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 640f));

            TextMeshProUGUI summaryTitleText = CreateText(
                summaryPanel.transform,
                "Text_SummaryTitle",
                "RESUMEN DE JORNADA",
                30f,
                TextRole.Title,
                TextAlignmentOptions.Center,
                theme.SignalAmber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(700f, 50f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI passengersSummaryText = CreateText(
                summaryPanel.transform,
                "Text_PassengersSummary",
                "Pasajeros transportados: 0 / 0 (NO ALCANZADO)\nNo transportados: 0 (En espera: 0, A bordo: 0)",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextOnDark,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -110f),
                new Vector2(700f, 70f),
                theme);

            TextMeshProUGUI incidentsSummaryText = CreateText(
                summaryPanel.transform,
                "Text_IncidentsSummary",
                "Choques: 0\nAtropellos: 0\nParadas saltadas: 0\nParadas mal posicionadas: 0\nArranques indebidos: 0\nExcesos de velocidad: 0\nTotal incidentes: 0",
                18f,
                TextRole.Body,
                TextAlignmentOptions.TopLeft,
                theme.TextMutedOnDark,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -200f),
                new Vector2(700f, 170f),
                theme);

            TextMeshProUGUI reputationSummaryText = CreateText(
                summaryPanel.transform,
                "Text_ReputationSummary",
                "Reputación inicial: 50.0\nVariación: +0.0 pts\nReputación final: 50.0",
                18f,
                TextRole.Data,
                TextAlignmentOptions.TopLeft,
                theme.BusGreenSoft,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -385f),
                new Vector2(700f, 78f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI stressSummaryText = CreateText(
                summaryPanel.transform,
                "Text_StressSummary",
                "Estrés final: 0.0 / 100 (Zona roja: 0.0 s)",
                18f,
                TextRole.Data,
                TextAlignmentOptions.TopLeft,
                theme.SignalAmber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -475f),
                new Vector2(700f, 40f),
                theme,
                FontStyles.Bold);

            Button summaryContinueButton = CreateButton(
                summaryPanel.transform,
                "Btn_Continue",
                "Continuar / Reiniciar",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 45f),
                new Vector2(280f, 52f),
                ButtonRole.Primary,
                theme);

            ShiftSummaryUI summaryUI = canvasGo.AddComponent<ShiftSummaryUI>();
            SerializedObject summarySo = new SerializedObject(summaryUI);
            summarySo.FindProperty("_theme").objectReferenceValue = theme;
            summarySo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            summarySo.FindProperty("_summaryPanel").objectReferenceValue = summaryPanel;
            summarySo.FindProperty("_titleText").objectReferenceValue = summaryTitleText;
            summarySo.FindProperty("_passengersText").objectReferenceValue = passengersSummaryText;
            summarySo.FindProperty("_incidentsText").objectReferenceValue = incidentsSummaryText;
            summarySo.FindProperty("_reputationText").objectReferenceValue = reputationSummaryText;
            summarySo.FindProperty("_stressSummaryText").objectReferenceValue = stressSummaryText;
            summarySo.FindProperty("_continueButton").objectReferenceValue = summaryContinueButton;
            summarySo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            summarySo.ApplyModifiedPropertiesWithoutUndo();
            summaryPanel.SetActive(false);

            // C. Panel_PauseMenu con PauseMenuController
            GameObject pausePanel = CreatePanel(
                canvasGo.transform,
                "Panel_PauseMenu",
                modalSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(480f, 420f));

            CreateText(
                pausePanel.transform,
                "Text_PauseTitle",
                "JUEGO EN PAUSA",
                32f,
                TextRole.Title,
                TextAlignmentOptions.Center,
                theme.TextOnDark,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(440f, 50f),
                theme,
                FontStyles.Bold);

            Button resumeButton = CreateButton(
                pausePanel.transform,
                "Btn_Resume",
                "Reanudar",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 50f),
                new Vector2(280f, 50f),
                ButtonRole.Primary,
                theme);

            Button restartButton = CreateButton(
                pausePanel.transform,
                "Btn_Restart",
                "Reiniciar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(280f, 50f),
                ButtonRole.Secondary,
                theme);

            Button abandonButton = CreateButton(
                pausePanel.transform,
                "Btn_Abandon",
                "Abandonar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -90f),
                new Vector2(280f, 50f),
                ButtonRole.Danger,
                theme);

            CreateText(
                pausePanel.transform,
                "Text_PauseHint",
                "Pulsa Escape o P para alternar la pausa",
                theme.MinTextSize,
                TextRole.Body,
                TextAlignmentOptions.Center,
                theme.TextMutedOnDark,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 25f),
                new Vector2(440f, 34f),
                theme);

            PauseMenuController pauseController = canvasGo.AddComponent<PauseMenuController>();
            SerializedObject pauseSo = new SerializedObject(pauseController);
            pauseSo.FindProperty("_theme").objectReferenceValue = theme;
            pauseSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            pauseSo.FindProperty("_pausePanel").objectReferenceValue = pausePanel;
            pauseSo.FindProperty("_resumeButton").objectReferenceValue = resumeButton;
            pauseSo.FindProperty("_restartButton").objectReferenceValue = restartButton;
            pauseSo.FindProperty("_abandonButton").objectReferenceValue = abandonButton;
            pauseSo.FindProperty("_summaryUI").objectReferenceValue = summaryUI;
            pauseSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            pauseSo.ApplyModifiedPropertiesWithoutUndo();
            pausePanel.SetActive(false);

            // D. Panel_StartPrompt con StartShiftPromptUI
            GameObject promptPanel = CreatePanel(
                canvasGo.transform,
                "Panel_StartPrompt",
                modalSurface,
                theme.PanelSkin,
                theme.BorderGranite,
                theme.BorderThickness,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(720f, 320f));

            CreateText(
                promptPanel.transform,
                "Text_PromptTitle",
                "CAMPUS BUS DRIVER - CÁCERES (MAPA REAL)",
                24f,
                TextRole.Title,
                TextAlignmentOptions.Center,
                theme.SignalAmber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(680f, 45f),
                theme,
                FontStyles.Bold);

            TextMeshProUGUI promptDescText = CreateText(
                promptPanel.transform,
                "Text_PromptDesc",
                "LÍNEA CAMPUS - CÁCERES (CÁNOVAS ↔ CAMPUS UNIVERSITARIO)\nPulsa cualquier tecla o haz clic para iniciar la jornada",
                20f,
                TextRole.Body,
                TextAlignmentOptions.Center,
                theme.TextOnDark,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f),
                new Vector2(660f, 70f),
                theme);

            Button startButton = CreateButton(
                promptPanel.transform,
                "Btn_StartShift",
                "Comenzar Jornada",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 45f),
                new Vector2(260f, 55f),
                ButtonRole.Primary,
                theme);

            StartShiftPromptUI promptUI = canvasGo.AddComponent<StartShiftPromptUI>();
            SerializedObject promptSo = new SerializedObject(promptUI);
            promptSo.FindProperty("_theme").objectReferenceValue = theme;
            promptSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            promptSo.FindProperty("_promptPanel").objectReferenceValue = promptPanel;
            promptSo.FindProperty("_promptText").objectReferenceValue = promptDescText;
            promptSo.FindProperty("_startButton").objectReferenceValue = startButton;
            promptSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            promptSo.ApplyModifiedPropertiesWithoutUndo();
            promptPanel.SetActive(true);

            SerializedObject pausePromptLinkSo = new SerializedObject(pauseController);
            pausePromptLinkSo.FindProperty("_startPromptUI").objectReferenceValue = promptUI;
            pausePromptLinkSo.ApplyModifiedPropertiesWithoutUndo();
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

        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Color color,
            Sprite skin,
            Color borderColor,
            float borderThickness,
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
            CampusUiTheme.ApplyImageSkin(img, skin, color);
            img.raycastTarget = true;
            CampusUiTheme.ApplyBorder(panelGo, borderColor, borderThickness);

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
            TextWrappingModes wrapping = TextWrappingModes.Normal)
        {
            GameObject textGo = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(parent, false);

            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI text = textGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = theme.GetFont(role);
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = Mathf.Max(theme.MinTextSize, fontSize);
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = color;
            text.text = initialText;
            text.textWrappingMode = wrapping;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            CampusUiThemeAsset theme)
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
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            CampusUiTheme.ApplyButtonRole(btn, role, theme);

            CreateText(
                btnGo.transform,
                "Label",
                label,
                theme.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.GetButtonForegroundColor(role),
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            return btn;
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
