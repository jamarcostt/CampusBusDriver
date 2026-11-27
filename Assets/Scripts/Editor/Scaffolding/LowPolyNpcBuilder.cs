using System.IO;
using UnityEditor;
using UnityEngine;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Passengers;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Utilidad de Editor para generar los materiales, prefab de NPC low-poly sin piernas
    /// y construir pasos de cebra y coordinadores de NPCs en las escenas (JUG-15, JUG-16).
    /// </summary>
    public static class LowPolyNpcBuilder
    {
        public const string NpcMaterialsDir = "Assets/Materials/NPCs";
        public const string NpcPrefabsDir = "Assets/Prefabs/NPCs";
        public const string TorsoMaterialPath = "Assets/Materials/NPCs/Mat_Npc_Torso.mat";
        public const string SkinMaterialPath = "Assets/Materials/NPCs/Mat_Npc_Skin.mat";
        public const string NpcPrefabPath = "Assets/Prefabs/NPCs/LowPolyNpc.prefab";

        /// <summary>
        /// Garantiza la existencia de los materiales y del prefab base de NPC low-poly sin piernas.
        /// </summary>
        public static void EnsureNpcAssets(out GameObject npcPrefab, out Material torsoMat, out Material skinMat)
        {
            EnsureDirectoryExists(NpcMaterialsDir);
            EnsureDirectoryExists(NpcPrefabsDir);

            var torsoConfig = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(Color.white);
            torsoConfig.ShadowTint = new Color(0.42f, 0.40f, 0.42f, 1f);
            torsoConfig.FlatShading = 0.88f;
            torsoConfig.SpecularStrength = 0.05f;
            torsoConfig.RimStrength = 0.10f;
            torsoConfig.HeightGradStrength = 0f;

            var skinConfig = CampusVisualEnvironmentFactory.StylizedMaterialConfig.CreateDefault(
                new Color32(0xE8, 0xBE, 0x9E, 255));
            skinConfig.ShadowTint = new Color(0.52f, 0.42f, 0.38f, 1f);
            skinConfig.FlatShading = 0.85f;
            skinConfig.SpecularStrength = 0.04f;
            skinConfig.RimStrength = 0.08f;
            skinConfig.HeightGradStrength = 0f;

            torsoMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(
                NpcMaterialsDir,
                "Mat_Npc_Torso",
                torsoConfig);

            skinMat = CampusVisualEnvironmentFactory.GetOrCreateStylizedMaterial(
                NpcMaterialsDir,
                "Mat_Npc_Skin",
                skinConfig);

            GameObject tempRoot = LowPolyNpcVisual.CreateBasicLowPolyNpc(
                "LowPolyNpc",
                null,
                torsoMat,
                skinMat,
                Color.white);

            npcPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, NpcPrefabPath);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Crea en escena el GameObject <c>NpcCoordinator</c> con <see cref="StopPassengerVisualizer"/> enlazado.
        /// </summary>
        public static StopPassengerVisualizer CreateNpcCoordinator(
            ShiftSessionController sessionController,
            BusController busController,
            GameObject npcPrefab,
            Material torsoMat,
            Material skinMat)
        {
            GameObject coordinatorGo = new GameObject("NpcCoordinator");
            StopPassengerVisualizer visualizer = coordinatorGo.AddComponent<StopPassengerVisualizer>();

            SerializedObject so = new SerializedObject(visualizer);
            so.FindProperty("_sessionController").objectReferenceValue = sessionController;
            so.FindProperty("_busController").objectReferenceValue = busController;
            so.FindProperty("_npcPrefab").objectReferenceValue = npcPrefab;
            so.FindProperty("_torsoMaterial").objectReferenceValue = torsoMat;
            so.FindProperty("_skinMaterial").objectReferenceValue = skinMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            return visualizer;
        }

        /// <summary>
        /// Construye un paso de cebra con franjas blancas sin collider y su <see cref="CrosswalkZone"/> configurada.
        /// </summary>
        public static GameObject CreateCrosswalk(
            Transform parent,
            string name,
            Vector3 centerPos,
            Vector3 roadForward,
            Vector3 roadNormal,
            float crossingLength,
            Material stripeMat,
            GameObject npcPrefab,
            Material torsoMat,
            Material skinMat,
            ShiftSessionController sessionController,
            int pedestrianCount = 1,
            bool startAtOppositeCurb = false)
        {
            Vector3 up = roadNormal.sqrMagnitude > 1e-5f ? roadNormal.normalized : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(roadForward, up);
            if (forward.sqrMagnitude < 1e-5f)
            {
                forward = roadForward;
            }
            forward.Normalize();

            GameObject crosswalkGo = new GameObject(name);
            if (parent != null)
            {
                crosswalkGo.transform.SetParent(parent, false);
            }
            crosswalkGo.transform.position = centerPos;
            crosswalkGo.transform.rotation = Quaternion.LookRotation(forward, up);

            const int stripeCount = 6;
            float span = crossingLength * 0.80f;
            for (int i = 0; i < stripeCount; i++)
            {
                float t = stripeCount > 1 ? (float)i / (stripeCount - 1) : 0.5f;
                float localX = Mathf.Lerp(-span * 0.5f, span * 0.5f, t);

                GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = $"Stripe_{i}";
                stripe.transform.SetParent(crosswalkGo.transform, false);
                stripe.transform.localPosition = new Vector3(localX, 0.015f, 0f);
                stripe.transform.localRotation = Quaternion.identity;
                stripe.transform.localScale = new Vector3(0.55f, 0.015f, 3.0f);
                UnityEngine.Object.DestroyImmediate(stripe.GetComponent<Collider>());
                if (stripeMat != null)
                {
                    stripe.GetComponent<Renderer>().sharedMaterial = stripeMat;
                }
            }

            CrosswalkZone zone = crosswalkGo.AddComponent<CrosswalkZone>();
            float halfLength = crossingLength * 0.5f;
            SerializedObject zoneSo = new SerializedObject(zone);
            zoneSo.FindProperty("_startCurbPoint").vector3Value = new Vector3(-halfLength, 0f, 0f);
            zoneSo.FindProperty("_endCurbPoint").vector3Value = new Vector3(halfLength, 0f, 0f);
            zoneSo.FindProperty("_useLocalOffsets").boolValue = true;
            zoneSo.FindProperty("_pedestrianCount").intValue = Mathf.Max(1, pedestrianCount);
            zoneSo.FindProperty("_startAtOppositeCurb").boolValue = startAtOppositeCurb;
            zoneSo.FindProperty("_npcPrefab").objectReferenceValue = npcPrefab;
            zoneSo.FindProperty("_torsoMaterial").objectReferenceValue = torsoMat;
            zoneSo.FindProperty("_skinMaterial").objectReferenceValue = skinMat;
            zoneSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            return crosswalkGo;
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
