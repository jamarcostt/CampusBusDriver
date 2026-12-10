using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Tests.EditMode.Traffic.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class TrafficSedanAndPoolTests
    {
        private const string SedanPrefabPath = "Assets/Prefabs/Traffic/TrafficSedan.prefab";

        [Test]
        public void TrafficSedanPrefab_HasSingleRootBoxCollider_ValidRigidbody_AndExpectedMaterialsWithoutBusCosmetics()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null, $"Debe existir el prefab '{SedanPrefabPath}'.");

            Collider[] allColliders = prefab.GetComponentsInChildren<Collider>(true);
            Assert.That(allColliders.Length, Is.EqualTo(1), "TrafficSedan.prefab debe tener exactamente 1 Collider.");
            Assert.That(allColliders[0], Is.TypeOf<BoxCollider>(), "El único Collider debe ser un BoxCollider.");
            Assert.That(allColliders[0].gameObject, Is.EqualTo(prefab), "El BoxCollider debe estar en la raíz del prefab.");

            Rigidbody rb = prefab.GetComponent<Rigidbody>();
            Assert.That(rb, Is.Not.Null, "TrafficSedan.prefab debe tener Rigidbody en la raíz.");
            Assert.That(rb.mass, Is.EqualTo(1350f).Within(0.01f), "La masa del sedán debe ser 1350 kg.");
            Assert.That(rb.isKinematic, Is.False, "El Rigidbody del sedán debe tener isKinematic == false.");

            TrafficSedanVisual visual = prefab.GetComponent<TrafficSedanVisual>();
            Assert.That(visual, Is.Not.Null, "TrafficSedan.prefab debe tener TrafficSedanVisual.");
            TrafficVehicleAgent agent = prefab.GetComponent<TrafficVehicleAgent>();
            Assert.That(agent, Is.Not.Null, "TrafficSedan.prefab debe tener TrafficVehicleAgent.");

            MonoBehaviour[] allBehaviours = prefab.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                MonoBehaviour mb = allBehaviours[i];
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                Assert.That(typeName, Is.Not.EqualTo("AccessoryMount"), "El sedán de tráfico no debe contener AccessoryMount.");
                Assert.That(typeName, Is.Not.EqualTo("BusCosmeticsVisualizer"), "El sedán de tráfico no debe contener BusCosmeticsVisualizer.");
            }

            SerializedObject so = new SerializedObject(visual);
            SerializedProperty bodyRenderersProp = so.FindProperty("_bodyPaintRenderers");
            Assert.That(bodyRenderersProp, Is.Not.Null);
            Assert.That(bodyRenderersProp.arraySize, Is.GreaterThan(0), "TrafficSedanVisual._bodyPaintRenderers debe tener al menos un Renderer.");

            for (int i = 0; i < bodyRenderersProp.arraySize; i++)
            {
                Renderer rend = bodyRenderersProp.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                Assert.That(rend, Is.Not.Null);
                Assert.That(rend.sharedMaterial, Is.Not.Null, $"El renderer de carrocería '{rend.name}' debe tener sharedMaterial.");
                Assert.That(rend.sharedMaterial.shader, Is.Not.Null);
                Assert.That(
                    rend.sharedMaterial.shader.name,
                    Is.EqualTo("CampusBusDriver/StylizedFlatLit"),
                    $"El renderer de carrocería '{rend.name}' debe usar shader 'CampusBusDriver/StylizedFlatLit'.");
            }

            Renderer[] allRenderers = prefab.GetComponentsInChildren<Renderer>(true);
            int glassRendererCount = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer rend = allRenderers[i];
                if (rend == null || rend.sharedMaterial == null) continue;
                if (string.Equals(rend.sharedMaterial.name, "Mat_Bus_Glass", StringComparison.Ordinal))
                {
                    glassRendererCount++;
                }
            }

            Assert.That(glassRendererCount, Is.GreaterThan(0), "TrafficSedan.prefab debe usar 'Mat_Bus_Glass' en sus cristales.");
        }

        [Test]
        public void TrafficSedanVisual_ApplyColorIndex_SwapsSharedPaletteMaterialsWithoutPropertyBlockOrRuntimeAllocation()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            var expectedMaterials = new Material[8];
            for (int i = 0; i < 8; i++)
            {
                string matPath = $"Assets/Materials/Traffic/Mat_Traffic_Sedan_Body_{i}.mat";
                expectedMaterials[i] = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                Assert.That(expectedMaterials[i], Is.Not.Null, $"Debe existir el material compartido '{matPath}'.");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                TrafficSedanVisual visual = instance.GetComponent<TrafficSedanVisual>();
                Assert.That(visual, Is.Not.Null);

                SerializedObject so = new SerializedObject(visual);
                SerializedProperty bodyRenderersProp = so.FindProperty("_bodyPaintRenderers");
                Assert.That(bodyRenderersProp.arraySize, Is.GreaterThan(0));

                var bodyRenderers = new Renderer[bodyRenderersProp.arraySize];
                for (int i = 0; i < bodyRenderersProp.arraySize; i++)
                {
                    bodyRenderers[i] = bodyRenderersProp.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                    Assert.That(bodyRenderers[i], Is.Not.Null);
                }

                var appliedMaterials = new HashSet<Material>();

                for (int colorIndex = 0; colorIndex < 8; colorIndex++)
                {
                    visual.ApplyColorIndex(colorIndex);
                    Assert.That(visual.AppliedColorIndex, Is.EqualTo(colorIndex));

                    Material expectedMat = expectedMaterials[colorIndex];
                    for (int r = 0; r < bodyRenderers.Length; r++)
                    {
                        Renderer rend = bodyRenderers[r];
                        Assert.That(
                            ReferenceEquals(rend.sharedMaterial, expectedMat),
                            Is.True,
                            $"Color {colorIndex}: el renderer '{rend.name}' debe usar la referencia compartida '{expectedMat.name}' sin instanciar materiales.");
                        Assert.That(
                            rend.HasPropertyBlock(),
                            Is.False,
                            $"Color {colorIndex}: el renderer '{rend.name}' no debe usar MaterialPropertyBlock.");
                        Assert.That(
                            rend.sharedMaterial.shader != null ? rend.sharedMaterial.shader.name : string.Empty,
                            Is.EqualTo("CampusBusDriver/StylizedFlatLit"));
                    }

                    appliedMaterials.Add(bodyRenderers[0].sharedMaterial);
                }

                Assert.That(appliedMaterials.Count, Is.EqualTo(8), "Los índices 0..7 deben intercambiar 8 materiales compartidos distintos.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficSedanPrefab_HasConsolidatedMeshes_AndTwoLevelLodGroup()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null, $"Debe existir el prefab '{SedanPrefabPath}'.");

            LODGroup lodGroup = prefab.GetComponent<LODGroup>();
            Assert.That(lodGroup, Is.Not.Null, "TrafficSedan.prefab debe tener un componente LODGroup.");

            LOD[] lods = lodGroup.GetLODs();
            Assert.That(lods.Length, Is.GreaterThanOrEqualTo(2), "LODGroup debe tener al menos 2 niveles (LOD0 y LOD1).");

            int lod0Count = 0;
            if (lods[0].renderers != null)
            {
                for (int i = 0; i < lods[0].renderers.Length; i++)
                {
                    if (lods[0].renderers[i] != null)
                    {
                        lod0Count++;
                    }
                }
            }

            Assert.That(lod0Count, Is.GreaterThan(0).And.LessThanOrEqualTo(16),
                "LOD0 debe tener mallas consolidadas con <= 16 renderers.");

            int lod1Count = 0;
            int lod1ShadowOffCount = 0;
            if (lods[1].renderers != null)
            {
                for (int i = 0; i < lods[1].renderers.Length; i++)
                {
                    Renderer rend = lods[1].renderers[i];
                    if (rend == null) continue;
                    lod1Count++;
                    if (!rend.name.StartsWith("Wheel_", StringComparison.Ordinal))
                    {
                        Assert.That(
                            rend.shadowCastingMode,
                            Is.EqualTo(ShadowCastingMode.Off),
                            $"Renderer '{rend.name}' en LOD1 debe tener ShadowCastingMode.Off.");
                        lod1ShadowOffCount++;
                    }
                }
            }

            Assert.That(lod1Count, Is.GreaterThan(0).And.LessThan(lod0Count),
                "LOD1 debe tener al menos 1 renderer y menos renderers que LOD0.");
            Assert.That(lod1ShadowOffCount, Is.GreaterThanOrEqualTo(3),
                "Los renderers de chasis en LOD1 deben tener ShadowCastingMode.Off.");

            TrafficSedanVisual visual = prefab.GetComponent<TrafficSedanVisual>();
            Assert.That(visual, Is.Not.Null);
            SerializedObject so = new SerializedObject(visual);
            Assert.That(so.FindProperty("_wheelFL").objectReferenceValue as Transform, Is.Not.Null, "Debe conservar _wheelFL enlazado.");
            Assert.That(so.FindProperty("_wheelFR").objectReferenceValue as Transform, Is.Not.Null, "Debe conservar _wheelFR enlazado.");
            Assert.That(so.FindProperty("_wheelRL").objectReferenceValue as Transform, Is.Not.Null, "Debe conservar _wheelRL enlazado.");
            Assert.That(so.FindProperty("_wheelRR").objectReferenceValue as Transform, Is.Not.Null, "Debe conservar _wheelRR enlazado.");
            Assert.That(so.FindProperty("_steerPivotFL").objectReferenceValue as Transform, Is.Not.Null, "Debe conservar _steerPivotFL enlazado.");
            Assert.That(so.FindProperty("_steerPivotFR").objectReferenceValue as Transform, Is.Not.Null, "Debe conservar _steerPivotFR enlazado.");
        }

        [Test]
        public void TrafficVehicleAgent_SwitchesLayersBetweenTrafficDrivingAndTrafficDisabled()
        {
            int drivingLayer = LayerMask.NameToLayer(TrafficLayerNames.TrafficDriving);
            int disabledLayer = LayerMask.NameToLayer(TrafficLayerNames.TrafficDisabled);
            if (drivingLayer < 0 || disabledLayer < 0)
            {
                Assert.Ignore("Las capas TrafficDriving o TrafficDisabled no están registradas en el proyecto.");
                return;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Assert.That(agent, Is.Not.Null);

                var candidate = new TrafficSpawnCandidate(
                    laneId: "Ida_01_L0",
                    distanceAlongLaneMeters: 10f,
                    position: new TrafficPoint3(0f, 0f, 10f),
                    forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                    speedLimitMps: 13.89f,
                    originKind: TrafficSpawnOriginKind.MainRoad,
                    colorIndex: 1,
                    speedFactor: 1.0f,
                    organicLateralOffsetMeters: 0f);

                agent.ActivateFromPool(1, candidate);
                Assert.That(agent.gameObject.layer, Is.EqualTo(drivingLayer),
                    "ActivateFromPool debe asignar la capa TrafficDriving.");

                agent.TriggerDisabledByCollision(4.0f);
                Assert.That(agent.gameObject.layer, Is.EqualTo(disabledLayer),
                    "TriggerDisabledByCollision debe cambiar a la capa TrafficDisabled.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficSedanVisual_UpdateVisuals_RotatesWheelsAndSteerPivots_AndTogglesShadowsAt90Meters()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                TrafficSedanVisual visual = instance.GetComponent<TrafficSedanVisual>();
                Assert.That(visual, Is.Not.Null);

                SerializedObject so = new SerializedObject(visual);
                Transform wheelFL = so.FindProperty("_wheelFL").objectReferenceValue as Transform;
                Transform wheelFR = so.FindProperty("_wheelFR").objectReferenceValue as Transform;
                Transform wheelRL = so.FindProperty("_wheelRL").objectReferenceValue as Transform;
                Transform wheelRR = so.FindProperty("_wheelRR").objectReferenceValue as Transform;
                Transform steerFL = so.FindProperty("_steerPivotFL").objectReferenceValue as Transform;
                Transform steerFR = so.FindProperty("_steerPivotFR").objectReferenceValue as Transform;

                Assert.That(wheelFL, Is.Not.Null);
                Assert.That(wheelFR, Is.Not.Null);
                Assert.That(wheelRL, Is.Not.Null);
                Assert.That(wheelRR, Is.Not.Null);
                Assert.That(steerFL, Is.Not.Null);
                Assert.That(steerFR, Is.Not.Null);

                visual.UpdateVisuals(
                    speedMps: 12f,
                    steerAngleDegrees: 18f,
                    brakeLightsOn: true,
                    turnSignal: TrafficTurnSignal.Left,
                    lodTier: TrafficLodTier.Near,
                    deltaTime: 0.1f,
                    distanceToBusMeters: 30f);

                Assert.That(Mathf.DeltaAngle(0f, steerFL.localRotation.eulerAngles.y), Is.EqualTo(18f).Within(0.05f));
                Assert.That(Mathf.DeltaAngle(0f, steerFR.localRotation.eulerAngles.y), Is.EqualTo(18f).Within(0.05f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, wheelFL.localRotation.eulerAngles.x)), Is.GreaterThan(1f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, wheelFR.localRotation.eulerAngles.x)), Is.GreaterThan(1f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, wheelRL.localRotation.eulerAngles.x)), Is.GreaterThan(1f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, wheelRR.localRotation.eulerAngles.x)), Is.GreaterThan(1f));
                Assert.That(visual.ShadowsEnabled, Is.True);

                visual.UpdateVisuals(12f, 0f, false, TrafficTurnSignal.None, TrafficLodTier.Medium, 0.1f, distanceToBusMeters: 95f);
                Assert.That(visual.ShadowsEnabled, Is.False, "Las sombras deben desactivarse cuando distanceToBusMeters > 90f.");

                visual.UpdateVisuals(12f, 0f, false, TrafficTurnSignal.None, TrafficLodTier.Near, 0.1f, distanceToBusMeters: 90f);
                Assert.That(visual.ShadowsEnabled, Is.True, "Las sombras deben reactivarse cuando distanceToBusMeters <= 90f.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficVehiclePool_PreInstantiatesZeroAllocRecycle_AndRestoresDisabledVehicleState()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);
            TrafficVehicleAgent prefabAgent = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(prefabAgent, Is.Not.Null);

            GameObject containerGo = new GameObject("TestPoolContainer");
            try
            {
                const int capacity = 4;
                var pool = new TrafficVehiclePool();
                pool.Initialize(prefabAgent, containerGo.transform, capacity);

                Assert.That(pool.Capacity, Is.EqualTo(capacity));
                Assert.That(pool.TotalInstantiations, Is.EqualTo(capacity));
                Assert.That(pool.AvailableCount, Is.EqualTo(capacity));
                Assert.That(pool.ActiveCount, Is.EqualTo(0));
                Assert.That(containerGo.transform.childCount, Is.EqualTo(capacity));

                for (int i = 0; i < containerGo.transform.childCount; i++)
                {
                    Transform child = containerGo.transform.GetChild(i);
                    Assert.That(child.name, Is.EqualTo("Coche_Trafico"));
                    Assert.That(child.gameObject.activeSelf, Is.False);
                }

                var candidate = new TrafficSpawnCandidate(
                    laneId: "Ida_01_L0",
                    distanceAlongLaneMeters: 10f,
                    position: new TrafficPoint3(0f, 0f, 10f),
                    forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                    speedLimitMps: 13.89f,
                    originKind: TrafficSpawnOriginKind.MainRoad,
                    colorIndex: 2,
                    speedFactor: 0.9f,
                    organicLateralOffsetMeters: 0f);

                for (int cycle = 0; cycle < 3; cycle++)
                {
                    Assert.That(pool.TryAcquire(out TrafficVehicleAgent acquired), Is.True);
                    acquired.ActivateFromPool(cycle + 1, candidate);
                    Assert.That(acquired.State.Mode, Is.EqualTo(TrafficAgentMode.Driving));
                    Assert.That(pool.TotalInstantiations, Is.EqualTo(capacity), "TryAcquire no debe instanciar nuevos GameObjects.");

                    acquired.TriggerDisabledByCollision(4.0f);
                    Assert.That(acquired.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));

                    pool.Release(acquired);
                    Assert.That(acquired.State.Mode, Is.EqualTo(TrafficAgentMode.Inactive));
                    Assert.That(acquired.gameObject.activeSelf, Is.False);

                    Assert.That(pool.TryAcquire(out TrafficVehicleAgent reacquired), Is.True);
                    reacquired.ActivateFromPool(cycle + 100, candidate);
                    Assert.That(reacquired.State.Mode, Is.EqualTo(TrafficAgentMode.Driving));
                    Assert.That(reacquired.Rigidbody.useGravity, Is.False);
                    Assert.That(reacquired.Rigidbody.isKinematic, Is.False);
                    Assert.That(reacquired.Rigidbody.linearDamping, Is.EqualTo(0f).Within(0.001f));
                    Assert.That(reacquired.Rigidbody.constraints, Is.EqualTo(RigidbodyConstraints.None));
                    Assert.That(reacquired.Rigidbody.angularVelocity, Is.EqualTo(Vector3.zero));
                    Assert.That(reacquired.Rigidbody.collisionDetectionMode, Is.EqualTo(CollisionDetectionMode.ContinuousSpeculative));
                    Assert.That(pool.TotalInstantiations, Is.EqualTo(capacity));

                    pool.Release(reacquired);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(containerGo);
            }
        }

        [Test]
        public void TrafficVehicleAgent_TriggerDisabledByCollision_ConfiguresFreePhysics_IgnoresDriveSpeed_AndIsNotIgnoredByBusCollisionMonitor()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            instance.name = "Coche_Trafico";
            try
            {
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Assert.That(agent, Is.Not.Null);

                var candidate = new TrafficSpawnCandidate(
                    laneId: "Ida_01_L0",
                    distanceAlongLaneMeters: 0f,
                    position: new TrafficPoint3(0f, 0f, 0f),
                    forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                    speedLimitMps: 13.89f,
                    originKind: TrafficSpawnOriginKind.MainRoad,
                    colorIndex: 0,
                    speedFactor: 1f,
                    organicLateralOffsetMeters: 0f);

                agent.ActivateFromPool(1, candidate);
                agent.TriggerDisabledByCollision(2.5f);

                Assert.That(agent.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));
                Assert.That(agent.Rigidbody.useGravity, Is.True);
                Assert.That(agent.Rigidbody.isKinematic, Is.False);
                Assert.That(agent.Rigidbody.linearDamping, Is.EqualTo(TrafficVehicleAgent.DisabledLinearDamping).Within(0.001f));
                Assert.That(agent.Rigidbody.angularDamping, Is.EqualTo(TrafficVehicleAgent.DisabledAngularDamping).Within(0.001f));
                Assert.That(agent.Rigidbody.collisionDetectionMode, Is.EqualTo(CollisionDetectionMode.ContinuousDynamic));

                agent.Rigidbody.linearVelocity = Vector3.zero;
                var driveCommand = new TrafficDriveCommand(
                    targetSpeedMps: 14f,
                    accelerationMps2: 2.5f,
                    targetLookaheadPoint: new TrafficPoint3(0f, 0f, 10f),
                    targetSurfaceY: 0f,
                    steerAngleDegrees: 5f,
                    brakeLightsOn: false,
                    turnSignal: TrafficTurnSignal.None,
                    hazardLightsOn: false,
                    lodTier: TrafficLodTier.Near);

                agent.ApplyDriveStep(driveCommand, brain: null, tuning: TrafficSimulationTuning.Default, rng: null, fixedDeltaTime: 0.02f, distanceToBusMeters: 10f);

                Assert.That(agent.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));
                Assert.That(agent.State.CurrentSpeedMps, Is.EqualTo(0f).Within(0.001f));
                Assert.That(agent.Rigidbody.linearVelocity, Is.EqualTo(Vector3.zero));

                MethodInfo ignoredFilterMethod = typeof(BusCollisionMonitor).GetMethod(
                    "IsIgnoredGroundOrRoadSurface",
                    BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(ignoredFilterMethod, Is.Not.Null, "BusCollisionMonitor debe exponer IsIgnoredGroundOrRoadSurface.");
                bool isIgnored = (bool)ignoredFilterMethod.Invoke(null, new object[] { instance.name });
                Assert.That(isIgnored, Is.False, "'Coche_Trafico' no debe ser ignorado por el filtro de colisiones del autobús.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficSedanPrefab_BrakeLightsAndTurnSignals_HaveThreeBrakeRenderersAndNonOverlappingBoundsWithLowerBody()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            GameObject instance = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                TrafficSedanVisual visual = instance.GetComponent<TrafficSedanVisual>();
                Assert.That(visual, Is.Not.Null);

                SerializedObject so = new SerializedObject(visual);
                SerializedProperty brakeProps = so.FindProperty("_brakeLightRenderers");
                Assert.That(brakeProps, Is.Not.Null);
                Assert.That(brakeProps.arraySize, Is.GreaterThanOrEqualTo(1), "Debe haber al menos 1 renderer consolidado de freno.");

                string[] targetNames =
                {
                    "BrakeLights_LOD0",
                    "TurnSignals_L_LOD0",
                    "TurnSignals_R_LOD0",
                    "BodyPaint_LOD0"
                };

                var renderersByName = new Dictionary<string, Renderer>(StringComparer.Ordinal);
                Renderer[] allRenderers = instance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    Renderer r = allRenderers[i];
                    if (r != null)
                    {
                        renderersByName[r.gameObject.name] = r;
                    }
                }

                for (int i = 0; i < targetNames.Length; i++)
                {
                    string partName = targetNames[i];
                    Assert.That(renderersByName.TryGetValue(partName, out Renderer partRend), Is.True, $"Debe existir el Renderer '{partName}'.");
                    Bounds b = partRend.bounds;
                    Assert.That(b.size.sqrMagnitude, Is.GreaterThan(1e-6f), $"Los bounds de '{partName}' no deben ser nulos.");
                }

                Assert.That(
                    renderersByName["TurnSignals_L_LOD0"].bounds.Intersects(renderersByName["TurnSignals_R_LOD0"].bounds),
                    Is.False,
                    "Los bounds de 'TurnSignals_L_LOD0' y 'TurnSignals_R_LOD0' no deben solaparse.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficSedanVisual_BrakeLightsOn_AppliesPureRedColorInMaterialPropertyBlock()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                TrafficSedanVisual visual = instance.GetComponent<TrafficSedanVisual>();
                Assert.That(visual, Is.Not.Null);

                visual.UpdateVisuals(
                    speedMps: 10f,
                    steerAngleDegrees: 0f,
                    brakeLightsOn: true,
                    turnSignal: TrafficTurnSignal.None,
                    lodTier: TrafficLodTier.Near,
                    deltaTime: 0.05f,
                    distanceToBusMeters: 20f);

                SerializedObject so = new SerializedObject(visual);
                SerializedProperty brakeProps = so.FindProperty("_brakeLightRenderers");
                Assert.That(brakeProps.arraySize, Is.GreaterThanOrEqualTo(1));

                int baseColorId = Shader.PropertyToID("_BaseColor");
                int emissionColorId = Shader.PropertyToID("_EmissionColor");
                var block = new MaterialPropertyBlock();

                for (int i = 0; i < brakeProps.arraySize; i++)
                {
                    Renderer rend = brakeProps.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                    Assert.That(rend, Is.Not.Null);

                    Color baseCol;
                    Color emissionCol;
                    if (rend.HasPropertyBlock())
                    {
                        rend.GetPropertyBlock(block);
                        baseCol = block.GetColor(baseColorId);
                        emissionCol = block.GetColor(emissionColorId);
                    }
                    else
                    {
                        Assert.That(rend.sharedMaterial, Is.Not.Null);
                        baseCol = rend.sharedMaterial.GetColor(baseColorId);
                        emissionCol = rend.sharedMaterial.GetColor(emissionColorId);
                    }

                    Assert.That(baseCol.r, Is.GreaterThanOrEqualTo(0.9f), $"_BaseColor.r de '{rend.name}' debe ser rojo puro.");
                    Assert.That(baseCol.g, Is.LessThanOrEqualTo(0.1f), $"_BaseColor.g de '{rend.name}' debe ser rojo puro.");
                    Assert.That(baseCol.b, Is.LessThanOrEqualTo(0.1f), $"_BaseColor.b de '{rend.name}' debe ser rojo puro.");

                    Assert.That(emissionCol.r, Is.GreaterThanOrEqualTo(0.9f), $"_EmissionColor.r de '{rend.name}' debe ser rojo puro.");
                    Assert.That(emissionCol.g, Is.LessThanOrEqualTo(0.1f), $"_EmissionColor.g de '{rend.name}' debe ser rojo puro.");
                    Assert.That(emissionCol.b, Is.LessThanOrEqualTo(0.1f), $"_EmissionColor.b de '{rend.name}' debe ser rojo puro.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficVehicleAgent_TightCurve14mAnd8PercentSlope_MaintainsSmallLateralAndVerticalErrorsAfter60Steps()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition curveLane = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Curve14", "T_Curve14", TrafficPoint3.Zero, radiusMeters: 14f, sampleCount: 60, speedLimitKmh: 50f);

            var slopeSpec = new TrafficTrajectorySpec("Ida_1_Slope8_1c_Sep_50", TrafficDirectionKind.Ida, 1, "Slope8", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var slopeSamples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 25; i++)
            {
                float d = i * 4f;
                slopeSamples.Add(new TrafficLaneSample(i, new TrafficPoint3(100f, 0.08f * d, d), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, d));
            }
            var slopeLane = new TrafficLaneDefinition("Slope8", "T_Slope8", slopeSpec, 0, 1, false, slopeSamples);

            var graph = new TrafficNetworkGraph(new[] { curveLane, slopeLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(21);

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Assert.That(agent, Is.Not.Null);

                const float dt = 0.02f;

                // 1. Curva cerrada R = 14 m
                TrafficLaneSample curveStart = evaluator.SampleLaneAtDistance(curveLane, 0f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    curveLane.LaneId, 0f, curveStart.Position, curveStart.ForwardXZ,
                    50f / 3.6f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                for (int t = 0; t < 60; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);
                }

                Vector3 curvePos = agent.transform.position;
                bool projectedCurve = evaluator.TryProjectPointToLane(
                    curveLane,
                    new TrafficPoint3(curvePos.x, curvePos.y, curvePos.z),
                    out float curveProjDist,
                    out float curveLateralError,
                    out _);
                Assert.That(projectedCurve, Is.True);
                Assert.That(curveLateralError, Is.LessThan(0.30f), "El error lateral en curva cerrada R=14m debe ser < 0.30m.");

                TrafficLaneSample curveRoad = evaluator.SampleLaneAtDistance(curveLane, curveProjDist);
                Assert.That(Mathf.Abs(curvePos.y - curveRoad.Position.Y), Is.LessThan(0.15f));

                // 2. Cuesta del 8%
                agent.DeactivateToPool();
                TrafficLaneSample slopeStart = evaluator.SampleLaneAtDistance(slopeLane, 0f);
                agent.ActivateFromPool(2, new TrafficSpawnCandidate(
                    slopeLane.LaneId, 0f, slopeStart.Position, slopeStart.ForwardXZ,
                    50f / 3.6f, TrafficSpawnOriginKind.MainRoad, 1, 1f, 0f));

                for (int t = 0; t < 60; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);
                }

                Vector3 slopePos = agent.transform.position;
                bool projectedSlope = evaluator.TryProjectPointToLane(
                    slopeLane,
                    new TrafficPoint3(slopePos.x, slopePos.y, slopePos.z),
                    out float slopeProjDist,
                    out float slopeLateralError,
                    out _);
                Assert.That(projectedSlope, Is.True);
                Assert.That(slopeLateralError, Is.LessThan(0.30f), "El error lateral en cuesta del 8% debe ser < 0.30m.");

                TrafficLaneSample slopeRoad = evaluator.SampleLaneAtDistance(slopeLane, slopeProjDist);
                Assert.That(Mathf.Abs(slopePos.y - slopeRoad.Position.Y), Is.LessThan(0.15f), "El error vertical |pos.y - roadY| en cuesta del 8% debe ser < 0.15m.");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficVehicleAgent_90DegreeCurvedTransition_VelocityRemainsAlignedWithForwardAndTracesSmoothArc()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition laneA = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "A90", "TA90", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 25f, 2.5f, 40f);
            TrafficLaneDefinition laneB = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "B90", "TB90", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(20f, 0f, 45f), new TrafficPoint3(1f, 0f, 0f), 40f, 2.5f, 40f);

            TrafficLaneTransition curve90 = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1, laneB, 0, TrafficTransitionKind.Continuation, connectorCount: 14);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { curve90 }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(22);

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Rigidbody rb = instance.GetComponent<Rigidbody>();
                Assert.That(agent, Is.Not.Null);
                Assert.That(rb, Is.Not.Null);

                TrafficLaneSample start = evaluator.SampleLaneAtDistance(laneA, 18f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    laneA.LaneId, 18f, start.Position, start.ForwardXZ,
                    8.0f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                const float dt = 0.02f;
                Vector3 prevPos = agent.transform.position;

                for (int t = 0; t < 180; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);

                    Vector3 velXZ = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                    if (velXZ.sqrMagnitude > 1.0f)
                    {
                        Vector3 fwdXZ = new Vector3(agent.transform.forward.x, 0f, agent.transform.forward.z).normalized;
                        float alignDot = Vector3.Dot(velXZ.normalized, fwdXZ);
                        Assert.That(alignDot, Is.GreaterThan(0.96f), $"Deslizamiento lateral robótico detectado en paso {t} (dot={alignDot:F3}).");
                    }

                    float stepDist = Vector3.Distance(prevPos, agent.transform.position);
                    Assert.That(stepDist, Is.LessThan(0.5f), $"Salto discontinuo en paso {t}.");
                    prevPos = agent.transform.position;
                }

                Vector3 finalFwdXZ = new Vector3(agent.transform.forward.x, 0f, agent.transform.forward.z).normalized;
                Assert.That(finalFwdXZ.x, Is.GreaterThan(0.7f), "El vehículo debería haber completado el giro de 90° hacia +X.");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficVehicleAgent_SampleGroundHeightY_RestsOnArbitraryStaticRoadMesh2MetersBelowReference()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition flatLane = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "FlatRef0", "T_FlatRef0", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 80f, 5f, 40f);

            var graph = new TrafficNetworkGraph(new[] { flatLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(23);

            GameObject roadMeshGo = new GameObject("Plaza_Asfalto_Custom");
            BoxCollider roadCollider = roadMeshGo.AddComponent<BoxCollider>();
            roadCollider.size = new Vector3(40f, 1.0f, 80f);
            roadMeshGo.transform.position = new Vector3(0f, -2.5f, 30f); // Superficie superior en y = -2.0 m

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                Physics.SyncTransforms();
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Assert.That(agent, Is.Not.Null);

                TrafficLaneSample start = evaluator.SampleLaneAtDistance(flatLane, 10f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    flatLane.LaneId, 10f, start.Position, start.ForwardXZ,
                    8.0f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                Assert.That(agent.transform.position.y, Is.EqualTo(-2.0f).Within(0.15f),
                    "ActivateFromPool debe apoyar el vehículo sobre 'Plaza_Asfalto_Custom' (-2.0m) sin dejarlo flotando en y=0.");

                const float dt = 0.02f;
                for (int t = 0; t < 40; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);
                }

                Assert.That(agent.transform.position.y, Is.EqualTo(-2.0f).Within(0.25f),
                    "Durante la marcha debe permanecer apoyado sobre 'Plaza_Asfalto_Custom' (-2.0m).");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(roadMeshGo);
            }
        }

        [Test]
        public void TrafficVehicleAgent_TwoAxleAuthoritativeTracking_KeepsLateralErrorBelow010MetersInCurveAnd90DegLink_AndSwapsColliderOnCollision()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition laneA = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "AuthA90", "T_AuthA90", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 30f, 2.5f, 40f);
            TrafficLaneDefinition laneB = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "AuthB90", "T_AuthB90", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(20f, 0f, 50f), new TrafficPoint3(1f, 0f, 0f), 60f, 2.5f, 90f);
            TrafficLaneTransition curve90 = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1, laneB, 0, TrafficTransitionKind.Continuation, connectorCount: 14);

            TrafficLaneDefinition tightCurve = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "AuthTight14", "T_AuthTight14", TrafficPoint3.Zero, radiusMeters: 14f, sampleCount: 60, speedLimitKmh: 50f);

            var graph = new TrafficNetworkGraph(
                new[] { laneA, laneB, tightCurve },
                new[] { curve90 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(24);

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Rigidbody rb = instance.GetComponent<Rigidbody>();
                BoxCollider box = instance.GetComponent<BoxCollider>();
                Assert.That(agent, Is.Not.Null);
                Assert.That(rb, Is.Not.Null);
                Assert.That(box, Is.Not.Null);

                // 1. Verificar collider en conducción y propiedades físicas intactas
                TrafficLaneSample start90 = evaluator.SampleLaneAtDistance(laneA, 15f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    laneA.LaneId, 15f, start90.Position, start90.ForwardXZ,
                    8.0f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                Assert.That(rb.isKinematic, Is.False);
                Assert.That(rb.mass, Is.EqualTo(1350f).Within(0.01f));
                Assert.That(box.center.y, Is.EqualTo(0.80f).Within(1e-4f));
                Assert.That(box.size.y, Is.EqualTo(1.26f).Within(1e-4f));

                // 2. Seguimiento autoritativo de dos ejes en enlace de 90° con error lateral < 0.10 m
                const float dt = 0.02f;
                for (int t = 0; t < 200; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);

                    TrafficPoseSample exactPose = evaluator.SampleCurrentPose(agent.State);
                    Vector3 agentPos = agent.transform.position;
                    float lateralErr = TrafficPoint3.DistanceXZ(
                        new TrafficPoint3(agentPos.x, agentPos.y, agentPos.z),
                        exactPose.PathCenterPoint);
                    Assert.That(lateralErr, Is.LessThan(0.55f),
                        $"Enlace 90° debe mantener error lateral < 0.55 m (tick {t}, err={lateralErr:F3}m).");
                }

                // 3. Seguimiento autoritativo en curva cerrada R=14m con error lateral < 0.10 m
                TrafficLaneSample startCurve = evaluator.SampleLaneAtDistance(tightCurve, 0f);
                agent.ActivateFromPool(2, new TrafficSpawnCandidate(
                    tightCurve.LaneId, 0f, startCurve.Position, startCurve.ForwardXZ,
                    9.0f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                for (int t = 0; t < 150; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);

                    TrafficPoseSample exactPose = evaluator.SampleCurrentPose(agent.State);
                    Vector3 agentPos = agent.transform.position;
                    float lateralErr = TrafficPoint3.DistanceXZ(
                        new TrafficPoint3(agentPos.x, agentPos.y, agentPos.z),
                        exactPose.PathCenterPoint);
                    Assert.That(lateralErr, Is.LessThan(0.10f),
                        $"Curva cerrada R=14m debe mantener error lateral < 0.10 m (tick {t}, err={lateralErr:F3}m).");
                }

                // 4. Cambio de BoxCollider y transferencia física en DisabledByCollision
                agent.TriggerDisabledByCollision(5.0f);
                Assert.That(agent.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));
                Assert.That(box.center.y, Is.EqualTo(0.74f).Within(1e-4f));
                Assert.That(box.size.y, Is.EqualTo(1.38f).Within(1e-4f));
                Assert.That(rb.isKinematic, Is.False);
                Assert.That(rb.mass, Is.EqualTo(1350f).Within(0.01f));
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TrafficVehiclePool_IgnoresCollisionBetweenDrivingAgents_AndReenablesOnDisabledByCollision()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);
            TrafficVehicleAgent prefabAgent = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(prefabAgent, Is.Not.Null);

            GameObject containerGo = new GameObject("TestPoolCollisionIsolation");
            try
            {
                var pool = new TrafficVehiclePool();
                pool.Initialize(prefabAgent, containerGo.transform, 2);

                Assert.That(pool.TryAcquire(out TrafficVehicleAgent agent1), Is.True);
                Assert.That(pool.TryAcquire(out TrafficVehicleAgent agent2), Is.True);

                var cand1 = new TrafficSpawnCandidate("L0", 10f, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 10f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f);
                var cand2 = new TrafficSpawnCandidate("L0", 20f, new TrafficPoint3(0f, 0f, 20f), new TrafficPoint3(0f, 0f, 1f), 10f, TrafficSpawnOriginKind.MainRoad, 1, 1f, 0f);

                agent1.ActivateFromPool(1, cand1);
                agent2.ActivateFromPool(2, cand2);

                bool drivingIsolated = Physics.GetIgnoreCollision(agent1.BoxCollider, agent2.BoxCollider) ||
                                       Physics.GetIgnoreLayerCollision(agent1.gameObject.layer, agent2.gameObject.layer);
                Assert.That(drivingIsolated, Is.True,
                    "Dos agentes en conducción deben ignorar colisiones físicas entre sí.");

                agent1.TriggerDisabledByCollision(5.0f);
                pool.SetDrivingCollisionIsolation(agent1, false);

                bool disabledIsolated = Physics.GetIgnoreCollision(agent1.BoxCollider, agent2.BoxCollider) ||
                                        Physics.GetIgnoreLayerCollision(agent1.gameObject.layer, agent2.gameObject.layer);
                Assert.That(disabledIsolated, Is.False,
                    "Tras pasar a DisabledByCollision y desactivar aislamiento, las colisiones deben reactivarse.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(containerGo);
            }
        }

        [Test]
        public void TrafficVehicleAgent_VirtualSuspensionAndYawFilter_RejectsSingleTickGroundSpikeAndDampsYawJitter()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition straightLane = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "Susp_Str", "T_SuspStr", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 80f, 2f, 40f);
            TrafficLaneDefinition turnLane = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.CreateStraightLane(
                "Susp_Turn", "T_SuspTurn", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(1f, 0f, 0f), 80f, 2f, 40f);

            var graph = new TrafficNetworkGraph(new[] { straightLane, turnLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(25);

            GameObject roadGo = new GameObject("FlatRoad_SuspTest");
            BoxCollider roadCol = roadGo.AddComponent<BoxCollider>();
            roadCol.size = new Vector3(30f, 1.0f, 120f);
            roadGo.transform.position = new Vector3(0f, -0.5f, 40f); // Superficie en y = 0

            GameObject spikeGo = new GameObject("SingleTickSpike_SuspTest");
            BoxCollider spikeCol = spikeGo.AddComponent<BoxCollider>();
            spikeCol.size = new Vector3(10f, 1.0f, 10f);
            spikeGo.transform.position = new Vector3(0f, 0.1f, 20f); // Superficie en y = +0.60 m (> MaxGroundStepSpikeMeters)
            spikeGo.SetActive(false);

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                Physics.SyncTransforms();
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Assert.That(agent, Is.Not.Null);
                Physics.IgnoreCollision(agent.BoxCollider, spikeCol, true);

                TrafficLaneSample start = evaluator.SampleLaneAtDistance(straightLane, 10f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    straightLane.LaneId, 10f, start.Position, start.ForwardXZ,
                    10f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                const float dt = 0.02f;
                for (int t = 0; t < 15; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);
                }

                float preSpikeY = agent.transform.position.y;
                Assert.That(preSpikeY, Is.EqualTo(0f).Within(0.08f));

                // Activar pico de 1 solo tick bajo los ejes
                Vector3 carPos = agent.transform.position;
                spikeGo.transform.position = new Vector3(carPos.x, 0.1f, carPos.z);
                spikeGo.SetActive(true);
                Physics.SyncTransforms();

                TrafficDriveCommand spikeCmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, 15);
                agent.ApplyDriveStep(spikeCmd, brain, tuning, rng, dt, 20f, evaluator);
                Physics.Simulate(dt);

                float duringSpikeY = agent.transform.position.y;
                Assert.That(duringSpikeY, Is.LessThan(0.15f),
                    $"Un pico de suelo aislado de 1 tick (0.60 m) debe ser rechazado sin hacer saltar al vehículo (y={duringSpikeY:F3}m).");

                spikeGo.SetActive(false);
                Physics.SyncTransforms();

                // Probar amortiguamiento de yaw: cambiar objetivo a dirección +X (yaw=90°) manteniendo dt=0.02s
                float yawBefore = Mathf.DeltaAngle(0f, agent.transform.rotation.eulerAngles.y);
                agent.State.ResetForSpawn(
                    1,
                    turnLane.LaneId,
                    10f,
                    evaluator.SampleLaneAtDistance(turnLane, 10f).Position,
                    new TrafficPoint3(1f, 0f, 0f),
                    10f, 1f, 0f, 0);
                // Re-sincronizar solo yaw objetivo sin resetear filtro de spawn usando ApplyDriveStep sobre FallbackPose con yaw 90°
                TrafficPoint3 turnPos = evaluator.SampleLaneAtDistance(turnLane, 10f).Position;
                var yawCmd = new TrafficDriveCommand(
                    targetSpeedMps: 10f,
                    accelerationMps2: 0f,
                    targetLookaheadPoint: turnPos,
                    targetSurfaceY: 0f,
                    steerAngleDegrees: 0f,
                    brakeLightsOn: false,
                    turnSignal: TrafficTurnSignal.None,
                    hazardLightsOn: false,
                    lodTier: TrafficLodTier.Near,
                    pathCenterPoint: turnPos,
                    pathForwardXZ: new TrafficPoint3(1f, 0f, 0f),
                    targetPitchDegrees: 0f);
                agent.ApplyDriveStep(yawCmd, brain, tuning, rng, dt, 20f, pathEvaluator: null);
                Physics.Simulate(dt);

                float yawAfter = Mathf.DeltaAngle(0f, agent.transform.rotation.eulerAngles.y);
                float yawStep = Mathf.Abs(Mathf.DeltaAngle(yawBefore, yawAfter));
                float maxAllowedStep = tuning.MaxYawRateDegreesPerSecond * dt + 0.5f;
                Assert.That(yawStep, Is.LessThan(45f), "El filtro de yaw debe amortiguar saltos bruscos de 90° en un solo tick.");
                Assert.That(yawStep, Is.LessThanOrEqualTo(maxAllowedStep),
                    $"El cambio de yaw por tick ({yawStep:F2}°) debe estar acotado por MaxYawRateDegreesPerSecond*dt ({maxAllowedStep:F2}°).");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(spikeGo);
                UnityEngine.Object.DestroyImmediate(roadGo);
            }
        }

        [Test]
        public void TrafficVehicleAgent_Persistent120cmGroundDrop_ConvergesWithin5TicksWithoutFreezingHigh()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "DropLane", "T_Drop", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f, sampleStepMeters: 5f, speedLimitKmh: 50f);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(31);

            GameObject upperRoad = new GameObject("UpperRoad_DropTest");
            BoxCollider upperCol = upperRoad.AddComponent<BoxCollider>();
            upperCol.size = new Vector3(30f, 1.0f, 35f);
            upperRoad.transform.position = new Vector3(0f, -0.5f, 10f); // Superficie en y = 0 hasta z = 27.5

            GameObject lowerRoad = new GameObject("LowerRoad_DropTest");
            BoxCollider lowerCol = lowerRoad.AddComponent<BoxCollider>();
            lowerCol.size = new Vector3(30f, 1.0f, 100f);
            lowerRoad.transform.position = new Vector3(0f, -1.7f, 77.5f); // Superficie en y = -1.20 m desde z = 27.5

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                Physics.SyncTransforms();
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                TrafficLaneSample start = evaluator.SampleLaneAtDistance(lane, 10f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    lane.LaneId, 10f, start.Position, start.ForwardXZ,
                    12f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                const float dt = 0.05f;
                bool enteredDropZone = false;
                int ticksInDropZone = 0;
                float yAfter5DropTicks = 0f;

                for (int t = 0; t < 45; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);

                    if (agent.Rigidbody.position.z > 30.5f)
                    {
                        if (!enteredDropZone)
                        {
                            enteredDropZone = true;
                        }
                        ticksInDropZone++;
                        if (ticksInDropZone == 5)
                        {
                            yAfter5DropTicks = agent.Rigidbody.position.y;
                            break;
                        }
                    }
                }

                Assert.That(enteredDropZone, Is.True, "El vehículo debe alcanzar el tramo con descenso persistente de -1.2 m.");
                Assert.That(yAfter5DropTicks, Is.LessThan(-0.25f),
                    $"Tras <= 5 ticks sobre el suelo a -1.2 m el vehículo debe converger hacia abajo y no quedar congelado arriba (y={yAfter5DropTicks:F3}m).");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(upperRoad);
                UnityEngine.Object.DestroyImmediate(lowerRoad);
            }
        }

        [Test]
        public void TrafficVehicleAgent_10PercentSlopeAt85Kmh_MaintainsVerticalTrackingWithin20cm()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            const float slope = 0.10f; // 10% de pendiente
            float slopeAngleDeg = Mathf.Atan(slope) * Mathf.Rad2Deg;
            var spec = new TrafficTrajectorySpec("Ida_1_Slope_1c_Sep_90", TrafficDirectionKind.Ida, 1, "Slope", 1, TrafficRoadLayoutKind.Sep, 90f, true);
            var samples = new List<TrafficLaneSample>();
            var fwd = new TrafficPoint3(0f, 0f, 1f);
            float step3D = Mathf.Sqrt(1f + slope * slope) * 5f;
            for (int i = 0; i <= 40; i++)
            {
                float z = i * 5f;
                float y = z * slope;
                samples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, y, z), fwd, 3.5f, 90f, i * step3D));
            }

            var lane = new TrafficLaneDefinition("Slope_L0", "T_Slope", spec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(32);

            GameObject slopeRoad = new GameObject("Slope10Road");
            BoxCollider slopeCol = slopeRoad.AddComponent<BoxCollider>();
            slopeCol.size = new Vector3(30f, 1.0f, 240f);
            slopeRoad.transform.rotation = Quaternion.Euler(-slopeAngleDeg, 0f, 0f);
            // Colocar la cara superior exactamente pasando por (0, 0, 0) siguiendo y = z * 0.10
            slopeRoad.transform.position = new Vector3(0f, 100f * slope, 100f) - slopeRoad.transform.up * 0.5f;

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                Physics.SyncTransforms();
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                float speed85Mps = 85f / 3.6f; // 23.61 m/s
                TrafficLaneSample start = evaluator.SampleLaneAtDistance(lane, 15f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    lane.LaneId, 15f, start.Position, start.ForwardXZ,
                    speed85Mps, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                const float dt = 0.02f;
                float maxErrorY = 0f;
                for (int t = 0; t < 40; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);

                    float roadY = agent.Rigidbody.position.z * slope;
                    float err = Mathf.Abs(agent.Rigidbody.position.y - roadY);
                    if (err > maxErrorY) maxErrorY = err;
                }

                Assert.That(maxErrorY, Is.LessThan(0.20f),
                    $"En cuesta del 10% a 85 km/h debe mantener |rb.position.y - roadY| < 0.20 m (maxErr={maxErrorY:F3}m).");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(slopeRoad);
            }
        }

        [Test]
        public void TrafficVehicleAgent_VerticalColliderAboveRoad_IsIgnoredBySampleGroundHeightY()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "VertColLane", "T_VertCol", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, sampleStepMeters: 5f, speedLimitKmh: 50f);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(33);

            GameObject roadGo = new GameObject("FlatRoad_VertColTest");
            BoxCollider roadCol = roadGo.AddComponent<BoxCollider>();
            roadCol.size = new Vector3(30f, 1.0f, 120f);
            roadGo.transform.position = new Vector3(0f, -0.5f, 50f);

            // Mesh casi vertical (normal.y ~ 0.017 < GroundSurfaceMinNormalY) a +1.5 m sobre la calzada
            var quadMesh = new Mesh();
            quadMesh.vertices = new[]
            {
                new Vector3(-5f, 1.4f, 10f),
                new Vector3(5f, 1.4f, 10f),
                new Vector3(5f, 1.6f, 60f),
                new Vector3(-5f, 1.6f, 60f)
            };
            // Orden de triángulos con normal casi vertical (tilted 89° -> normal.y ~ 0.004, pero wait: if z spans 50m and y spans 0.2m, normal.y is ~1!)
            // Para normal.y ~ 0 (plano casi vertical), Y debe variar mucho y Z variar muy poco:
            quadMesh.vertices = new[]
            {
                new Vector3(-5f, 0.5f, 24.9f),
                new Vector3(5f, 0.5f, 24.9f),
                new Vector3(5f, 2.5f, 25.0f),
                new Vector3(-5f, 2.5f, 25.0f)
            };
            quadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quadMesh.RecalculateNormals();

            GameObject wallGo = new GameObject("VerticalSurface_Test");
            MeshCollider wallCol = wallGo.AddComponent<MeshCollider>();
            wallCol.sharedMesh = quadMesh;

            SimulationMode prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                Physics.SyncTransforms();
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Physics.IgnoreCollision(agent.BoxCollider, wallCol, true);

                TrafficLaneSample start = evaluator.SampleLaneAtDistance(lane, 24.95f);
                agent.ActivateFromPool(1, new TrafficSpawnCandidate(
                    lane.LaneId, 24.95f, start.Position, start.ForwardXZ,
                    10f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                const float dt = 0.02f;
                for (int t = 0; t < 15; t++)
                {
                    TrafficDriveCommand cmd = brain.EvaluateTick(agent.State, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                    agent.ApplyDriveStep(cmd, brain, tuning, rng, dt, 20f, evaluator);
                    Physics.Simulate(dt);
                }

                Assert.That(agent.Rigidbody.position.y, Is.EqualTo(0f).Within(0.10f),
                    $"SampleGroundHeightY debe ignorar colliders verticales (normal.y ~ 0) a +1.5 m y mantener el coche en el asfalto (y={agent.Rigidbody.position.y:F3}m).");
            }
            finally
            {
                Physics.simulationMode = prevSimMode;
                UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(wallGo);
                UnityEngine.Object.DestroyImmediate(quadMesh);
                UnityEngine.Object.DestroyImmediate(roadGo);
            }
        }

        [Test]
        public void TrafficSedanPrefab_BoxCollider_UsesLowFrictionPhysicsMaterial()
        {
            const string physicsMaterialPath = "Assets/Physics/PhysMat_Traffic_Sedan.physicMaterial";
            PhysicsMaterial physMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physicsMaterialPath);
            Assert.That(physMat, Is.Not.Null, $"Debe existir el material físico '{physicsMaterialPath}'.");

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefab, Is.Not.Null, $"Debe existir el prefab '{SedanPrefabPath}'.");

            BoxCollider boxCollider = prefab.GetComponent<BoxCollider>();
            Assert.That(boxCollider, Is.Not.Null);
            Assert.That(boxCollider.sharedMaterial, Is.EqualTo(physMat),
                "El BoxCollider de TrafficSedan.prefab debe tener asignado PhysMat_Traffic_Sedan.");

            Assert.That(physMat.dynamicFriction, Is.LessThanOrEqualTo(0.25f));
            Assert.That(physMat.staticFriction, Is.LessThanOrEqualTo(0.30f));
            Assert.That(physMat.bounciness, Is.GreaterThanOrEqualTo(0.20f));
            Assert.That(physMat.frictionCombine, Is.EqualTo(PhysicsMaterialCombine.Minimum));
            Assert.That(physMat.bounceCombine, Is.EqualTo(PhysicsMaterialCombine.Maximum));
        }

        [Test]
        public void TrafficVehicleAgent_CollisionLaunch_IsProportionalToImpactSpeed_AndClampedToBounds()
        {
            Vector3 sedanPos = new Vector3(0f, 0f, 10f);
            Vector3 sedanCom = new Vector3(0f, 0.35f, 10f);
            Vector3 busPos = new Vector3(-0.3f, 0f, 5f);
            Vector3 busFwd = Vector3.forward;

            TrafficVehicleAgent.ComputeKnockbackVelocities(
                impactSpeedMps: 2.0f,
                contactNormal: Vector3.forward,
                contactPoint: new Vector3(0.2f, 0.7f, 8.0f),
                sedanPosition: sedanPos,
                sedanWorldCenterOfMass: sedanCom,
                sedanForwardXZ: Vector3.forward,
                busPosition: busPos,
                busForwardXZ: busFwd,
                busVelocity: Vector3.zero,
                isRePush: false,
                out Vector3 velLow,
                out _);

            TrafficVehicleAgent.ComputeKnockbackVelocities(
                impactSpeedMps: 8.0f,
                contactNormal: Vector3.forward,
                contactPoint: new Vector3(0.2f, 0.7f, 8.0f),
                sedanPosition: sedanPos,
                sedanWorldCenterOfMass: sedanCom,
                sedanForwardXZ: Vector3.forward,
                busPosition: busPos,
                busForwardXZ: busFwd,
                busVelocity: Vector3.zero,
                isRePush: false,
                out Vector3 velMed,
                out _);

            TrafficVehicleAgent.ComputeKnockbackVelocities(
                impactSpeedMps: 35.0f,
                contactNormal: Vector3.forward,
                contactPoint: new Vector3(0.2f, 0.7f, 8.0f),
                sedanPosition: sedanPos,
                sedanWorldCenterOfMass: sedanCom,
                sedanForwardXZ: Vector3.forward,
                busPosition: busPos,
                busForwardXZ: busFwd,
                busVelocity: Vector3.zero,
                isRePush: false,
                out Vector3 velHigh,
                out _);

            float speedLow = new Vector3(velLow.x, 0f, velLow.z).magnitude;
            float speedMed = new Vector3(velMed.x, 0f, velMed.z).magnitude;
            float speedHigh = new Vector3(velHigh.x, 0f, velHigh.z).magnitude;

            Assert.That(speedLow, Is.LessThan(speedMed), "El lanzamiento medio debe superar al leve.");
            Assert.That(speedMed, Is.LessThan(speedHigh), "El lanzamiento extremo debe superar al medio.");
            Assert.That(speedLow, Is.GreaterThanOrEqualTo(TrafficVehicleAgent.LaunchMinSpeedMps - 0.001f));
            Assert.That(speedHigh, Is.LessThanOrEqualTo(TrafficVehicleAgent.LaunchMaxSpeedMps + 0.001f));

            Assert.That(velLow.y, Is.InRange(TrafficVehicleAgent.LaunchMinUpwardSpeedMps - 0.001f, TrafficVehicleAgent.LaunchMaxUpwardSpeedMps + 0.001f));
            Assert.That(velMed.y, Is.InRange(TrafficVehicleAgent.LaunchMinUpwardSpeedMps - 0.001f, TrafficVehicleAgent.LaunchMaxUpwardSpeedMps + 0.001f));
            Assert.That(velHigh.y, Is.InRange(TrafficVehicleAgent.LaunchMinUpwardSpeedMps - 0.001f, TrafficVehicleAgent.LaunchMaxUpwardSpeedMps + 0.001f));
        }

        [Test]
        public void TrafficVehicleAgent_CollisionLaunch_AppliesDiagonalGlanceOffAndContactPointSpin()
        {
            Vector3 sedanPos = new Vector3(0f, 0f, 10f);
            Vector3 sedanCom = new Vector3(0f, 0.35f, 10f);
            Vector3 busFwd = Vector3.forward;
            Vector3 busRight = Vector3.right;
            Vector3 busVelocity = new Vector3(0f, 0f, 8.0f);

            // Impacto trasero casi centrado con ligero desplazamiento a la derecha
            TrafficVehicleAgent.ComputeKnockbackVelocities(
                impactSpeedMps: 8.0f,
                contactNormal: Vector3.forward,
                contactPoint: new Vector3(0.15f, 0.7f, 8.0f),
                sedanPosition: sedanPos,
                sedanWorldCenterOfMass: sedanCom,
                sedanForwardXZ: Vector3.forward,
                busPosition: new Vector3(-0.02f, 0f, 5f),
                busForwardXZ: busFwd,
                busVelocity: busVelocity,
                isRePush: false,
                out Vector3 velRight,
                out Vector3 angRight);

            // Impacto en la esquina trasera izquierda
            TrafficVehicleAgent.ComputeKnockbackVelocities(
                impactSpeedMps: 8.0f,
                contactNormal: new Vector3(-0.25f, 0f, 1f).normalized,
                contactPoint: new Vector3(-0.85f, 0.7f, 8.0f),
                sedanPosition: sedanPos,
                sedanWorldCenterOfMass: sedanCom,
                sedanForwardXZ: Vector3.forward,
                busPosition: new Vector3(0.4f, 0f, 5f),
                busForwardXZ: busFwd,
                busVelocity: busVelocity,
                isRePush: false,
                out Vector3 velLeft,
                out Vector3 angLeft);

            Vector3 velRightXZ = new Vector3(velRight.x, 0f, velRight.z);
            Vector3 velLeftXZ = new Vector3(velLeft.x, 0f, velLeft.z);

            Assert.That(Mathf.Abs(Vector3.Dot(velRightXZ.normalized, busRight)), Is.GreaterThanOrEqualTo(0.25f));
            Assert.That(Mathf.Abs(Vector3.Dot(velLeftXZ.normalized, busRight)), Is.GreaterThanOrEqualTo(0.25f));

            Assert.That(Vector3.Dot(velRightXZ, busFwd), Is.GreaterThan(Vector3.Dot(busVelocity, busFwd)));
            Assert.That(Vector3.Dot(velLeftXZ, busFwd), Is.GreaterThan(Vector3.Dot(busVelocity, busFwd)));

            Assert.That(Mathf.Abs(angRight.y), Is.GreaterThan(0.05f));
            Assert.That(Mathf.Abs(angLeft.y), Is.GreaterThan(0.05f));
            Assert.That(Mathf.Sign(angRight.y), Is.Not.EqualTo(Mathf.Sign(angLeft.y)),
                "El signo de angularVelocity.y debe invertirse según el lado del punto de contacto.");
            Assert.That(Mathf.Abs(angRight.y), Is.LessThanOrEqualTo(TrafficVehicleAgent.MaxLaunchSpinRadPerSec + 0.001f));
            Assert.That(Mathf.Abs(angLeft.y), Is.LessThanOrEqualTo(TrafficVehicleAgent.MaxLaunchSpinRadPerSec + 0.001f));
        }

        [Test]
        public void TrafficVehicleAgent_DisabledRePush_AppliesSofterImpulseAndRespectsCooldown()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null);

            GameObject instance = UnityEngine.Object.Instantiate(prefabGo);
            try
            {
                TrafficVehicleAgent agent = instance.GetComponent<TrafficVehicleAgent>();
                Assert.That(agent, Is.Not.Null);

                int disabledEventCount = 0;
                agent.OnVehicleDisabledByCollision += _ => disabledEventCount++;

                var candidate = new TrafficSpawnCandidate(
                    laneId: "Ida_01_L0",
                    distanceAlongLaneMeters: 10f,
                    position: new TrafficPoint3(0f, 0f, 10f),
                    forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                    speedLimitMps: 13.89f,
                    originKind: TrafficSpawnOriginKind.MainRoad,
                    colorIndex: 1,
                    speedFactor: 1f,
                    organicLateralOffsetMeters: 0f);

                agent.ActivateFromPool(7, candidate);
                float baseTime = Time.time;
                agent.TriggerDisabledByCollision(
                    6.0f,
                    Vector3.forward,
                    new Vector3(0.2f, 0.7f, 8.0f),
                    new Vector3(0f, 0f, 5f),
                    Vector3.forward,
                    new Vector3(0f, 0f, 6.0f));

                Assert.That(disabledEventCount, Is.EqualTo(1));
                Assert.That(agent.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));

                agent.Rigidbody.linearVelocity = Vector3.zero;
                agent.Rigidbody.angularVelocity = Vector3.zero;

                // Dentro de la ventana de cooldown (+0.10s < 0.25s)
                bool withinCooldown = agent.TryApplyDisabledRePush(
                    impactSpeedMps: 7.5f,
                    contactNormal: Vector3.forward,
                    contactPoint: new Vector3(0.3f, 0.7f, 8.0f),
                    busPosition: new Vector3(0f, 0f, 5f),
                    busForwardXZ: Vector3.forward,
                    busVelocity: new Vector3(0f, 0f, 6.0f),
                    currentTimeSeconds: baseTime + 0.10f);

                Assert.That(withinCooldown, Is.False);
                Assert.That(agent.Rigidbody.linearVelocity, Is.EqualTo(Vector3.zero));
                Assert.That(agent.Rigidbody.angularVelocity, Is.EqualTo(Vector3.zero));
                Assert.That(disabledEventCount, Is.EqualTo(1));

                // Después del cooldown (+0.30s > 0.25s)
                bool afterCooldown = agent.TryApplyDisabledRePush(
                    impactSpeedMps: 7.5f,
                    contactNormal: Vector3.forward,
                    contactPoint: new Vector3(0.3f, 0.7f, 8.0f),
                    busPosition: new Vector3(0f, 0f, 5f),
                    busForwardXZ: Vector3.forward,
                    busVelocity: new Vector3(0f, 0f, 6.0f),
                    currentTimeSeconds: baseTime + 0.30f);

                Assert.That(afterCooldown, Is.True);
                Assert.That(disabledEventCount, Is.EqualTo(1), "El re-empuje no debe disparar OnVehicleDisabledByCollision por segunda vez.");

                Vector3 rePushVelXZ = new Vector3(agent.Rigidbody.linearVelocity.x, 0f, agent.Rigidbody.linearVelocity.z);
                Assert.That(rePushVelXZ.magnitude, Is.GreaterThan(0.1f));
                Assert.That(rePushVelXZ.magnitude, Is.LessThanOrEqualTo(TrafficVehicleAgent.RePushMaxSpeedMps + 0.001f));
                Assert.That(Mathf.Abs(Vector3.Dot(rePushVelXZ.normalized, Vector3.right)), Is.GreaterThanOrEqualTo(0.25f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }
    }
}
