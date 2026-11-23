using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private const string GreyboxMaterialsDir = "Assets/Materials/Greybox";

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

        [MenuItem("CampusBusDriver/Build Caceres Campus Scene")]
        public static string BuildCaceresCampusScene()
        {
            // 1. Crear escena nueva y vacía
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materiales URP Low Poly del entorno de Cáceres
            Material asphaltMat = GetOrCreateMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Asphalt", new Color32(0x2A, 0x2D, 0x32, 255), 0.1f);
            Material groundMat = GetOrCreateMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Ground", new Color32(0x55, 0x61, 0x50, 255), 0.05f);
            Material buildingMat = GetOrCreateMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Building", new Color32(0xD6, 0xC3, 0x9A, 255), 0.1f);
            Material natureMat = GetOrCreateMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Nature", new Color32(0x3C, 0x7A, 0x3E, 255), 0.05f);
            Material plazaMat = GetOrCreateMaterial(EnvironmentMaterialsDir, "Mat_Caceres_Plaza", new Color32(0x9B, 0xA0, 0xA6, 255), 0.1f);

            // Materiales reutilizados para autobús y paradas
            Material busBodyMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Bus_Blue", new Color(0.098f, 0.463f, 0.824f));
            Material wheelMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Wheel_Black", new Color(0.067f, 0.067f, 0.067f));
            Material postMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Post_Orange", new Color(1.0f, 0.627f, 0.0f));
            Material curbMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Curb_White", new Color(0.96f, 0.96f, 0.96f));
            Material doorMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Door_Panel", new Color(0.75f, 0.85f, 0.92f));
            Material indicatorMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Door_Indicator", new Color(0.95f, 0.15f, 0.15f));
            Material bayMat = GetOrCreateMaterial(GreyboxMaterialsDir, "Mat_Stop_Bay_Yellow", new Color(1.0f, 0.85f, 0.0f));

            // 2. Iluminación direccional
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.2f;
            dirLight.color = Color.white;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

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

            // 5. Autobús CampusBus
            CreateBus(
                busSpawnPos,
                busSpawnRot,
                busBodyMat,
                wheelMat,
                doorMat,
                indicatorMat,
                out GameObject busGo,
                out BusController busController,
                out BusDoorController busDoorController,
                out BusOccupancyDynamics busOccupancy);

            // 6. SessionManager con ShiftSessionController
            GameObject sessionGo = new GameObject("SessionManager");
            ShiftSessionController sessionController = sessionGo.AddComponent<ShiftSessionController>();

            SerializedObject sessionSo = new SerializedObject(sessionController);
            sessionSo.FindProperty("_busController").objectReferenceValue = busController;
            sessionSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            sessionSo.FindProperty("_occupancyDynamics").objectReferenceValue = busOccupancy;
            sessionSo.FindProperty("_autoStartShift").boolValue = false;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 7. Cámara en tercera persona con farClipPlane ampliado para mapa urbano
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera mainCamera = cameraGo.AddComponent<Camera>();
            mainCamera.farClipPlane = 4000f;
            cameraGo.AddComponent<AudioListener>();

            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = busGo.transform;
            cameraFollow.Offset = new Vector3(0f, 4.5f, -9f);
            cameraFollow.LookOffset = new Vector3(0f, 1.8f, 0f);
            cameraFollow.MinDistance = 4.0f;
            cameraFollow.MaxDistance = 22.0f;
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
            Material busBodyMat,
            Material wheelMat,
            Material doorMat,
            Material indicatorMat,
            out GameObject busGo,
            out BusController busController,
            out BusDoorController busDoorController,
            out BusOccupancyDynamics busOccupancy)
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
            busChassisCollider.size = new Vector3(2.5f, 3.0f, 10f);
            busChassisCollider.center = new Vector3(0f, 1.5f, 0f);

            GameObject visualChassis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visualChassis.name = "VisualChassis";
            visualChassis.transform.SetParent(busGo.transform, false);
            visualChassis.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            visualChassis.transform.localScale = new Vector3(2.5f, 3.0f, 10f);
            UnityEngine.Object.DestroyImmediate(visualChassis.GetComponent<Collider>());
            visualChassis.GetComponent<Renderer>().sharedMaterial = busBodyMat;

            GameObject frontDoor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frontDoor.name = "FrontDoorPanel";
            frontDoor.transform.SetParent(busGo.transform, false);
            frontDoor.transform.localPosition = new Vector3(1.26f, 1.4f, 3.2f);
            frontDoor.transform.localScale = new Vector3(0.08f, 2.2f, 1.1f);
            UnityEngine.Object.DestroyImmediate(frontDoor.GetComponent<Collider>());
            frontDoor.GetComponent<Renderer>().sharedMaterial = doorMat;

            GameObject rearDoor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rearDoor.name = "RearDoorPanel";
            rearDoor.transform.SetParent(busGo.transform, false);
            rearDoor.transform.localPosition = new Vector3(1.26f, 1.4f, -2.2f);
            rearDoor.transform.localScale = new Vector3(0.08f, 2.2f, 1.1f);
            UnityEngine.Object.DestroyImmediate(rearDoor.GetComponent<Collider>());
            rearDoor.GetComponent<Renderer>().sharedMaterial = doorMat;

            GameObject doorIndicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            doorIndicator.name = "DoorIndicatorLight";
            doorIndicator.transform.SetParent(busGo.transform, false);
            doorIndicator.transform.localPosition = new Vector3(1.30f, 2.7f, 3.2f);
            doorIndicator.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
            UnityEngine.Object.DestroyImmediate(doorIndicator.GetComponent<Collider>());
            Renderer indicatorRenderer = doorIndicator.GetComponent<Renderer>();
            indicatorRenderer.sharedMaterial = indicatorMat;

            WheelCollider wheelFL = CreateWheel(busGo, "Wheel_FL", new Vector3(-1.2f, 0.5f, 3.0f), wheelMat);
            WheelCollider wheelFR = CreateWheel(busGo, "Wheel_FR", new Vector3(1.2f, 0.5f, 3.0f), wheelMat);
            WheelCollider wheelRL = CreateWheel(busGo, "Wheel_RL", new Vector3(-1.2f, 0.5f, -3.0f), wheelMat);
            WheelCollider wheelRR = CreateWheel(busGo, "Wheel_RR", new Vector3(1.2f, 0.5f, -3.0f), wheelMat);

            busController = busGo.AddComponent<BusController>();
            busController.ConfigureWheels(wheelFL, wheelFR, wheelRL, wheelRR);

            BusInputReader busInputReader = busGo.AddComponent<BusInputReader>();
            busController.InputReader = busInputReader;

            busDoorController = busGo.AddComponent<BusDoorController>();
            busDoorController.SetInputReader(busInputReader);
            busDoorController.ConfigureVisuals(
                frontDoor.transform,
                rearDoor.transform,
                new Vector3(0f, 0f, 1.0f),
                indicatorRenderer);

            busOccupancy = busGo.AddComponent<BusOccupancyDynamics>();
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
                busWidth: 2.5f,
                exitGraceSeconds: 2.0f,
                immediateExitSpeedKmh: 15.0f);

            SerializedObject triggerSo = new SerializedObject(trigger);
            triggerSo.FindProperty("_curbMarker").objectReferenceValue = curb.transform;
            triggerSo.FindProperty("_curbCollider").objectReferenceValue = curb.GetComponent<Collider>();
            triggerSo.FindProperty("_curbTolerance").floatValue = 2.0f;
            triggerSo.FindProperty("_busWidth").floatValue = 2.5f;
            triggerSo.FindProperty("_exitGraceSeconds").floatValue = 2.0f;
            triggerSo.FindProperty("_immediateExitSpeedKmh").floatValue = 15.0f;
            triggerSo.ApplyModifiedPropertiesWithoutUndo();

            return stopParent;
        }

        private static WheelCollider CreateWheel(GameObject parent, string name, Vector3 localPos, Material wheelMat)
        {
            GameObject wheelGo = new GameObject(name);
            wheelGo.transform.SetParent(parent.transform, false);
            wheelGo.transform.localPosition = localPos;

            WheelCollider wc = wheelGo.AddComponent<WheelCollider>();
            wc.radius = 0.5f;
            wc.suspensionDistance = 0.25f;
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

            GameObject visualWheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visualWheel.name = "VisualWheel";
            visualWheel.transform.SetParent(wheelGo.transform, false);
            visualWheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            visualWheel.transform.localScale = new Vector3(0.9f, 0.22f, 0.9f);
            UnityEngine.Object.DestroyImmediate(visualWheel.GetComponent<Collider>());
            if (wheelMat != null)
            {
                visualWheel.GetComponent<Renderer>().sharedMaterial = wheelMat;
            }

            return wc;
        }

        private static void BuildHudAndEventSystem(
            ShiftSessionController sessionController,
            BusController busController,
            BusDoorController busDoorController,
            CameraFollow cameraFollow)
        {
            Font defaultFont = GetDefaultFont();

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
                new Color(0.08f, 0.10f, 0.14f, 0.88f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 75f));

            Text speedText = CreateText(
                topHudPanel.transform,
                "Text_Speedometer",
                "0 km/h",
                28,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                new Color(1f, 0.85f, 0.2f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(30f, 0f),
                new Vector2(340f, 50f),
                defaultFont);
            speedText.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text nextStopText = CreateText(
                topHudPanel.transform,
                "Text_NextStop",
                "Próxima parada: LC-01 Cánovas",
                20,
                FontStyle.Normal,
                TextAnchor.MiddleLeft,
                new Color(0.4f, 0.85f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(380f, 0f),
                new Vector2(450f, 50f),
                defaultFont);

            Text occupancyText = CreateText(
                topHudPanel.transform,
                "Text_Occupancy",
                "Pasajeros: 0 / 40",
                20,
                FontStyle.Normal,
                TextAnchor.MiddleRight,
                Color.white,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-580f, 0f),
                new Vector2(280f, 50f),
                defaultFont);
            occupancyText.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text doorsText = CreateText(
                topHudPanel.transform,
                "Text_DoorsState",
                "Puertas: CERRADAS",
                20,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.95f, 0.35f, 0.35f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-330f, 0f),
                new Vector2(200f, 50f),
                defaultFont);

            Text clockText = CreateText(
                topHudPanel.transform,
                "Text_Clock",
                "09:00 | Restante: 3h 00m",
                22,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                Color.white,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-30f, 0f),
                new Vector2(280f, 50f),
                defaultFont);

            DrivingHUDController hudController = topHudPanel.AddComponent<DrivingHUDController>();
            SerializedObject hudSo = new SerializedObject(hudController);
            hudSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            hudSo.FindProperty("_busController").objectReferenceValue = busController;
            hudSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            hudSo.FindProperty("_speedometerText").objectReferenceValue = speedText;
            hudSo.FindProperty("_clockText").objectReferenceValue = clockText;
            hudSo.FindProperty("_occupancyText").objectReferenceValue = occupancyText;
            hudSo.FindProperty("_doorsStateText").objectReferenceValue = doorsText;
            hudSo.FindProperty("_nextStopText").objectReferenceValue = nextStopText;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // B. Panel_ShiftSummary con ShiftSummaryUI
            GameObject summaryPanel = CreatePanel(
                canvasGo.transform,
                "Panel_ShiftSummary",
                new Color(0.07f, 0.09f, 0.12f, 0.98f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 580f));

            Text summaryTitleText = CreateText(
                summaryPanel.transform,
                "Text_SummaryTitle",
                "RESUMEN DE JORNADA",
                30,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                new Color(1f, 0.85f, 0.2f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(700f, 50f),
                defaultFont);

            Text passengersSummaryText = CreateText(
                summaryPanel.transform,
                "Text_PassengersSummary",
                "Pasajeros transportados: 0 / 0 (NO ALCANZADO)\nNo transportados: 0 (En espera: 0, A bordo: 0)",
                18,
                FontStyle.Normal,
                TextAnchor.UpperLeft,
                Color.white,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -110f),
                new Vector2(700f, 70f),
                defaultFont);

            Text incidentsSummaryText = CreateText(
                summaryPanel.transform,
                "Text_IncidentsSummary",
                "Choques: 0\nAtropellos: 0\nParadas saltadas: 0\nParadas mal posicionadas: 0\nArranques indebidos: 0\nExcesos de velocidad: 0\nTotal incidentes: 0",
                17,
                FontStyle.Normal,
                TextAnchor.UpperLeft,
                new Color(0.95f, 0.85f, 0.85f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -200f),
                new Vector2(700f, 160f),
                defaultFont);

            Text reputationSummaryText = CreateText(
                summaryPanel.transform,
                "Text_ReputationSummary",
                "Reputación inicial: 50.0\nVariación: +0.0 pts\nReputación final: 50.0",
                18,
                FontStyle.Bold,
                TextAnchor.UpperLeft,
                new Color(0.4f, 0.9f, 0.5f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -380f),
                new Vector2(700f, 75f),
                defaultFont);

            Button summaryContinueButton = CreateButton(
                summaryPanel.transform,
                "Btn_Continue",
                "Continuar / Reiniciar",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 45f),
                new Vector2(280f, 50f),
                new Color(0.18f, 0.65f, 0.28f),
                Color.white,
                defaultFont);

            ShiftSummaryUI summaryUI = canvasGo.AddComponent<ShiftSummaryUI>();
            SerializedObject summarySo = new SerializedObject(summaryUI);
            summarySo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            summarySo.FindProperty("_summaryPanel").objectReferenceValue = summaryPanel;
            summarySo.FindProperty("_titleText").objectReferenceValue = summaryTitleText;
            summarySo.FindProperty("_passengersText").objectReferenceValue = passengersSummaryText;
            summarySo.FindProperty("_incidentsText").objectReferenceValue = incidentsSummaryText;
            summarySo.FindProperty("_reputationText").objectReferenceValue = reputationSummaryText;
            summarySo.FindProperty("_continueButton").objectReferenceValue = summaryContinueButton;
            summarySo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            summarySo.ApplyModifiedPropertiesWithoutUndo();
            summaryPanel.SetActive(false);

            // C. Panel_PauseMenu con PauseMenuController
            GameObject pausePanel = CreatePanel(
                canvasGo.transform,
                "Panel_PauseMenu",
                new Color(0.08f, 0.10f, 0.12f, 0.96f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(480f, 420f));

            CreateText(
                pausePanel.transform,
                "Text_PauseTitle",
                "JUEGO EN PAUSA",
                32,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.white,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(440f, 50f),
                defaultFont);

            Button resumeButton = CreateButton(
                pausePanel.transform,
                "Btn_Resume",
                "Reanudar",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 50f),
                new Vector2(280f, 50f),
                new Color(0.12f, 0.48f, 0.85f),
                Color.white,
                defaultFont);

            Button restartButton = CreateButton(
                pausePanel.transform,
                "Btn_Restart",
                "Reiniciar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(280f, 50f),
                new Color(0.85f, 0.45f, 0.1f),
                Color.white,
                defaultFont);

            Button abandonButton = CreateButton(
                pausePanel.transform,
                "Btn_Abandon",
                "Abandonar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -90f),
                new Vector2(280f, 50f),
                new Color(0.8f, 0.2f, 0.2f),
                Color.white,
                defaultFont);

            CreateText(
                pausePanel.transform,
                "Text_PauseHint",
                "Pulsa Escape o P para alternar la pausa",
                14,
                FontStyle.Normal,
                TextAnchor.MiddleCenter,
                new Color(0.7f, 0.7f, 0.7f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 25f),
                new Vector2(440f, 30f),
                defaultFont);

            PauseMenuController pauseController = canvasGo.AddComponent<PauseMenuController>();
            SerializedObject pauseSo = new SerializedObject(pauseController);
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
                new Color(0.08f, 0.11f, 0.16f, 0.96f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(720f, 320f));

            CreateText(
                promptPanel.transform,
                "Text_PromptTitle",
                "CAMPUS BUS DRIVER - CÁCERES (MAPA REAL)",
                24,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                new Color(1f, 0.85f, 0.2f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                new Vector2(680f, 45f),
                defaultFont);

            Text promptDescText = CreateText(
                promptPanel.transform,
                "Text_PromptDesc",
                "LÍNEA CAMPUS - CÁCERES (CÁNOVAS ↔ CAMPUS UNIVERSITARIO)\nPulsa cualquier tecla o haz clic para iniciar la jornada",
                20,
                FontStyle.Normal,
                TextAnchor.MiddleCenter,
                Color.white,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f),
                new Vector2(660f, 70f),
                defaultFont);

            Button startButton = CreateButton(
                promptPanel.transform,
                "Btn_StartShift",
                "Comenzar Jornada",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 45f),
                new Vector2(260f, 55f),
                new Color(0.18f, 0.65f, 0.28f),
                Color.white,
                defaultFont);

            StartShiftPromptUI promptUI = canvasGo.AddComponent<StartShiftPromptUI>();
            SerializedObject promptSo = new SerializedObject(promptUI);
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

        private static Material GetOrCreateMaterial(string directory, string name, Color color, float? smoothness = null)
        {
            EnsureDirectoryExists(directory);
            string assetPath = $"{directory}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }
                if (shader == null)
                {
                    shader = Shader.Find("Hidden/InternalErrorShader");
                }

                mat = new Material(shader) { name = name };
                SetMaterialProperties(mat, color, smoothness);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                SetMaterialProperties(mat, color, smoothness);
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static void SetMaterialProperties(Material mat, Color color, float? smoothness)
        {
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            if (smoothness.HasValue)
            {
                if (mat.HasProperty("_Smoothness"))
                {
                    mat.SetFloat("_Smoothness", smoothness.Value);
                }

                if (mat.HasProperty("_Glossiness"))
                {
                    mat.SetFloat("_Glossiness", smoothness.Value);
                }
            }
        }

        private static Font GetDefaultFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return font;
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

        private static Text CreateText(
            Transform parent,
            string name,
            string initialText,
            int fontSize,
            FontStyle fontStyle,
            TextAnchor alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Font font)
        {
            GameObject textGo = new GameObject(name, typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(parent, false);

            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Text text = textGo.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = color;
            text.text = initialText;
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
            Color normalColor,
            Color textColor,
            Font font)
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
            img.color = normalColor;
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = normalColor;
            cb.highlightedColor = normalColor * 1.2f;
            cb.pressedColor = normalColor * 0.8f;
            btn.colors = cb;

            CreateText(
                btnGo.transform,
                "Label",
                label,
                20,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                textColor,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                font);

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
