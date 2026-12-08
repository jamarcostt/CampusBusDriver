using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Traffic
{
    /// <summary>
    /// Herramienta de Editor para generar el prefab de sedán de tráfico y configurar
    /// <see cref="TrafficSimulationManager"/> en <c>CaceresCampusIntegrated.unity</c>.
    /// </summary>
    public static class TrafficSceneSetupTool
    {
        public const string TrafficManagerObjectName = "TrafficManager";
        public const string TrafficPoolObjectName = "TrafficPool";

        [MenuItem("CampusBusDriver/Traffic/Build Sedan Prefab")]
        public static void BuildOrUpdateSedanPrefab()
        {
            TrafficVehicleAgent agent = TrafficSedanPrefabBuilder.BuildOrUpdateSedanPrefab();
            if (agent != null)
            {
                Debug.Log($"[TrafficSceneSetupTool] Prefab de sedán actualizado en {TrafficSedanPrefabBuilder.SedanPrefabPath}");
            }
        }

        [MenuItem("CampusBusDriver/Traffic/Setup Traffic Simulation In Integrated Scene")]
        public static void SetupTrafficSimulationInIntegratedScene()
        {
            // 1. Verificar/compilar CaceresTrafficNetwork.asset si aún no existe
            TrafficNetworkAsset networkAsset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(
                TrafficNetworkCompilerTool.NetworkAssetPath);
            if (networkAsset == null)
            {
                TrafficNetworkCompilerTool.CompileTrafficNetworkInIntegratedScene();
                networkAsset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(
                    TrafficNetworkCompilerTool.NetworkAssetPath);
            }

            // 2. Generar/actualizar el prefab del sedán de tráfico
            TrafficVehicleAgent sedanPrefab = TrafficSedanPrefabBuilder.BuildOrUpdateSedanPrefab();

            // 3. Abrir escena integrada
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != TrafficNetworkCompilerTool.IntegratedScenePath)
            {
                scene = EditorSceneManager.OpenScene(
                    TrafficNetworkCompilerTool.IntegratedScenePath,
                    OpenSceneMode.Single);
            }

            // 4. Crear/actualizar TrafficManager + hijo TrafficPool
            GameObject managerGo = GameObject.Find(TrafficManagerObjectName);
            if (managerGo == null)
            {
                managerGo = new GameObject(TrafficManagerObjectName);
            }

            TrafficSimulationManager manager = managerGo.GetComponent<TrafficSimulationManager>();
            if (manager == null)
            {
                manager = managerGo.AddComponent<TrafficSimulationManager>();
            }

            Transform poolTransform = managerGo.transform.Find(TrafficPoolObjectName);
            if (poolTransform == null)
            {
                GameObject poolGo = new GameObject(TrafficPoolObjectName);
                poolGo.transform.SetParent(managerGo.transform, false);
                poolTransform = poolGo.transform;
            }

            // 5. Enlazar referencias en TrafficSimulationManager
            TrafficNetworkSceneAnchor networkAnchor = Object.FindAnyObjectByType<TrafficNetworkSceneAnchor>(
                FindObjectsInactive.Include);
            if (networkAnchor != null && networkAnchor.NetworkAsset == null && networkAsset != null)
            {
                networkAnchor.SetNetworkAsset(networkAsset);
                EditorUtility.SetDirty(networkAnchor);
            }

            BusController busController = Object.FindAnyObjectByType<BusController>(
                FindObjectsInactive.Include);
            ShiftSessionController sessionController = Object.FindAnyObjectByType<ShiftSessionController>(
                FindObjectsInactive.Include);
            UnityEngine.Camera mainCamera = UnityEngine.Camera.main ?? Object.FindAnyObjectByType<UnityEngine.Camera>(FindObjectsInactive.Include);

            var serializedManager = new SerializedObject(manager);
            serializedManager.FindProperty("_networkAnchor").objectReferenceValue = networkAnchor;
            serializedManager.FindProperty("_busController").objectReferenceValue = busController;
            serializedManager.FindProperty("_sessionController").objectReferenceValue = sessionController;
            serializedManager.FindProperty("_mainCamera").objectReferenceValue = mainCamera;
            serializedManager.FindProperty("_sedanPrefab").objectReferenceValue = sedanPrefab;
            serializedManager.FindProperty("_poolContainer").objectReferenceValue = poolTransform;
            SerializedProperty poolCapacityProp = serializedManager.FindProperty("_poolCapacity");
            if (poolCapacityProp != null)
            {
                poolCapacityProp.intValue = Mathf.Max(poolCapacityProp.intValue, 32);
            }
            SerializedProperty maxActiveProp = serializedManager.FindProperty("_maxActiveVehicles");
            if (maxActiveProp != null)
            {
                maxActiveProp.intValue = 17;
            }
            SerializedProperty targetActiveProp = serializedManager.FindProperty("_targetActiveVehicles");
            if (targetActiveProp != null)
            {
                targetActiveProp.intValue = 13;
            }
            SerializedProperty initialPrepopulateProp = serializedManager.FindProperty("_initialPrepopulateCount");
            if (initialPrepopulateProp != null)
            {
                initialPrepopulateProp.intValue = 9;
            }
            SerializedProperty afluenteExitProp = serializedManager.FindProperty("_afluenteExitProbability");
            if (afluenteExitProp != null)
            {
                afluenteExitProp.floatValue = 0.30f;
            }
            SerializedProperty afluenteTransitProp = serializedManager.FindProperty("_afluenteTransitConnectorProbability");
            if (afluenteTransitProp != null)
            {
                afluenteTransitProp.floatValue = 0.40f;
            }
            SerializedProperty oppositeSpawnProp = serializedManager.FindProperty("_oppositeDirectionSpawnProbability");
            if (oppositeSpawnProp != null)
            {
                oppositeSpawnProp.floatValue = 0.22f;
            }
            SerializedProperty maxOppositeShareProp = serializedManager.FindProperty("_maxOppositeDirectionShare");
            if (maxOppositeShareProp != null)
            {
                maxOppositeShareProp.floatValue = 0.25f;
            }
            serializedManager.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(manager);

            // 6. Mantener Ref_Trafico inactivo
            GameObject[] rootObjects = scene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                if (rootObjects[i].name == TrafficNetworkCompilerTool.RefTraficoObjectName)
                {
                    if (rootObjects[i].activeSelf)
                    {
                        rootObjects[i].SetActive(false);
                    }
                    break;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[TrafficSceneSetupTool] Simulación de tráfico configurada y guardada en CaceresCampusIntegrated.unity");
        }
    }
}
