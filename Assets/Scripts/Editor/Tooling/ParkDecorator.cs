using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Decora el Parque del Príncipe y el paseo adyacente con vallas, bancos y vegetación.
    /// </summary>
    public static class ParkDecorator
    {
        private const string Fence5PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence5.prefab";
        private const string Fence10PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence10.prefab";
        private const string Bench1PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bench1.prefab";

        private static readonly string[] TreePrefabs =
        {
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_02.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_03.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_04.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_05.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 1 (1) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 2 (1) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 3 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/pine tree 1 (4) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/pine tree 2 (3) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/pine tree 3 (1) Variant.prefab"
        };

        private static readonly string[] SmallVegPrefabs =
        {
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_02.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_03.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Flowers_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Flowers_02.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Grass_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Grass_02.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Rock_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Rock_02.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 1 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 2 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/berry bush 1 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/berry bush 2 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 1 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 2 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 3 (5) Variant.prefab"
        };

        private static readonly string[] InteriorBenchPrefabs =
        {
            "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bench1.prefab",
            "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bench2.prefab",
            "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bench3.prefab"
        };

        private const string CanovasTree1PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 1 (1) Variant.prefab";
        private const string CanovasTree2PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 2 (1) Variant.prefab";
        private const string CanovasLampPrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Lamp2.prefab";
        private const string CanovasBushPrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 1 Variant.prefab";

        private const string BrickRedMatPath = "Assets/Materials/Environment/Mat_Park_Pillar_BrickRed.mat";
        private const string CanovasSouthPrefabPath = "Assets/Prefabs/Park-Fence5_CanovasSouth.prefab";
        private const string ParquePrincipePrefabPath = "Assets/Prefabs/Park-Fence5_ParquePrincipe.prefab";

        public static string CreateParkFencePrefabsAndUpdateScene(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence5PrefabPath);
            if (basePrefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Park-Fence5.prefab.\"}";
            }

            // 1. Crear o actualizar material rojizo ladrillo en Assets/Materials/Environment/
            EnsureFolderExists("Assets/Materials/Environment");
            EnsureFolderExists("Assets/Prefabs");

            Material brickMat = AssetDatabase.LoadAssetAtPath<Material>(BrickRedMatPath);
            if (brickMat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                brickMat = new Material(urpLit);
                AssetDatabase.CreateAsset(brickMat, BrickRedMatPath);
            }
            if (brickMat.HasProperty("_BaseColor")) brickMat.SetColor("_BaseColor", new Color(0.62f, 0.22f, 0.16f, 1f));
            if (brickMat.HasProperty("_Color")) brickMat.SetColor("_Color", new Color(0.62f, 0.22f, 0.16f, 1f));
            if (brickMat.HasProperty("_Smoothness")) brickMat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(brickMat);

            // 2. Crear Prefab Variant para Cánovas Sur (conservando pilares de piedra Beige.mat)
            GameObject canovasVariant = CreateFence5VariantPrefab(basePrefab, CanovasSouthPrefabPath, null);

            // 3. Crear Prefab Variant para Parque del Príncipe (pilares color rojizo ladrillo)
            GameObject parqueVariant = CreateFence5VariantPrefab(basePrefab, ParquePrincipePrefabPath, brickMat);

            AssetDatabase.SaveAssets();

            // 4. Reemplazar instancias en Park_CanovasSouthFences5 y Park_Fences5
            int southUpdated = SwapChildrenToPrefab("Park_CanovasSouthFences5", canovasVariant);
            int parqueUpdated = SwapChildrenToPrefab("Park_Fences5", parqueVariant);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"canovasSouthPrefab\":\"{0}\",\"parquePrincipePrefab\":\"{1}\",\"brickMaterial\":\"{2}\",\"southUpdated\":{3},\"parqueUpdated\":{4}}}",
                CanovasSouthPrefabPath, ParquePrincipePrefabPath, BrickRedMatPath, southUpdated, parqueUpdated);
        }

        private static GameObject CreateFence5VariantPrefab(GameObject basePrefab, string targetPath, Material pillarOverrideMat)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(basePrefab) as GameObject;
            try
            {
                if (pillarOverrideMat != null)
                {
                    Transform layer1 = instance.transform.Find("layer 1");
                    if (layer1 != null)
                    {
                        MeshRenderer mr = layer1.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            mr.sharedMaterial = pillarOverrideMat;
                        }
                    }
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, targetPath);
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static int SwapChildrenToPrefab(string rootName, GameObject prefabAsset)
        {
            GameObject root = GameObject.Find(rootName);
            if (root == null || prefabAsset == null) return 0;

            int count = root.transform.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform oldChild = root.transform.GetChild(i);
                string childName = oldChild.name;
                Vector3 pos = oldChild.position;
                Quaternion rot = oldChild.rotation;
                Vector3 scl = oldChild.localScale;

                GameObject newChild = PrefabUtility.InstantiatePrefab(prefabAsset, root.transform) as GameObject;
                newChild.name = childName;
                newChild.transform.position = pos;
                newChild.transform.rotation = rot;
                newChild.transform.localScale = scl;
                newChild.transform.SetSiblingIndex(i);

                UnityEngine.Object.DestroyImmediate(oldChild.gameObject);
            }

            return count;
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        public static string BuildCanovasSouthFences5(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence5PrefabPath);
            if (prefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró el prefab Park-Fence5.\"}";
            }

            // Eliminar los marcadores Park-Fence5 colocados por el usuario fuera de Park_*
            List<GameObject> userFences = new List<GameObject>();
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name.StartsWith("Park_", StringComparison.Ordinal)) continue;
                CollectPrefabMatches(r, "Park-Fence5", userFences);
            }
            DestroyAll(userFences);

            GameObject root = GetOrCreateCleanRoot("Park_CanovasSouthFences5");
            Vector3 fenceScale = new Vector3(1.63f, 1.17f, 1.00f);
            const float mergedStep = 3.99f;

            // Lado derecho: desde el extremo norte (1661.28, 880.62) hasta la esquina (1613.85, 800.02)
            Vector2 rightStart = new Vector2(1661.28f, 880.62f);
            Vector2 rightEnd = new Vector2(1613.85f, 800.02f);
            int rightCount = PlaceFence5Line(prefab, root.transform, "CanovasSouth_Fence5_R", rightStart, rightEnd, mergedStep, fenceScale);

            // Lado inferior: desde la esquina (1609.96, 798.99) hasta el extremo oeste (1561.96, 827.54)
            Vector2 bottomStart = new Vector2(1609.96f, 798.99f);
            Vector2 bottomEnd = new Vector2(1561.96f, 827.54f);
            int bottomCount = PlaceFence5Line(prefab, root.transform, "CanovasSouth_Fence5_B", bottomStart, bottomEnd, mergedStep, fenceScale);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"rightSideFences\":{0},\"bottomSideFences\":{1},\"totalFences\":{2},\"removedMarkers\":{3}}}",
                rightCount, bottomCount, rightCount + bottomCount, userFences.Count);
        }

        private static int PlaceFence5Line(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2 start,
            Vector2 end,
            float mergedStep,
            Vector3 scale)
        {
            Vector2 ab = end - start;
            float len = ab.magnitude;
            if (len < 1f) return 0;

            Vector2 dir = ab / len;
            int intervals = Mathf.Max(1, Mathf.RoundToInt(len / mergedStep));
            int count = intervals + 1;

            for (int k = 0; k < count; k++)
            {
                float t = (float)k / intervals;
                Vector2 pos = Vector2.Lerp(start, end, t);
                SampleGround(pos, out Vector3 hitPos, out Vector3 hitNormal);

                Vector3 right = Vector3.ProjectOnPlane(new Vector3(dir.x, 0f, dir.y), hitNormal).normalized;
                if (right.sqrMagnitude < 1e-4f) right = new Vector3(dir.x, 0f, dir.y).normalized;
                Vector3 forward = Vector3.Cross(right, hitNormal).normalized;

                GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
                if (go == null) go = UnityEngine.Object.Instantiate(prefab, parent);
                go.name = $"{prefix}_{k + 1:D3}";
                go.transform.position = hitPos;
                go.transform.rotation = Quaternion.LookRotation(forward, hitNormal);
                go.transform.localScale = scale;
            }

            return count;
        }

        public static string DecorateCanovasBorder(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject tree1Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanovasTree1PrefabPath);
            GameObject tree2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanovasTree2PrefabPath);
            GameObject lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanovasLampPrefabPath);
            GameObject bushPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanovasBushPrefabPath);
            if (tree1Prefab == null || tree2Prefab == null || lampPrefab == null || bushPrefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"Faltan prefabs requeridos para Cánovas.\"}";
            }

            // Eliminar cualquier marcador previo en ambas zonas de Cánovas (Z >= 880, fuera de Park_*)
            List<GameObject> toRemove = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal)) continue;
                CollectUserCanovasProps(root, toRemove);
            }
            DestroyAll(toRemove);

            // 1. Zona alargada principal de Cánovas
            DecorateLeisureIslandBorder(
                new Vector3(1799f, 465f, 1231f),
                10.0f,
                "Park_CanovasBorder",
                "Canovas",
                tree1Prefab,
                tree2Prefab,
                lampPrefab,
                bushPrefab,
                new System.Random(20261127),
                out int edgesMain,
                out int treesMain,
                out int lampsMain,
                out int bushesMain);

            // 2. Rectángulo verde al otro lado de Cánovas (rotonda suroeste)
            DecorateLeisureIslandBorder(
                new Vector3(1607f, 458f, 904f),
                5.0f,
                "Park_CanovasSouthBorder",
                "CanovasSouth",
                tree1Prefab,
                tree2Prefab,
                lampPrefab,
                bushPrefab,
                new System.Random(20261128),
                out int edgesSouth,
                out int treesSouth,
                out int lampsSouth,
                out int bushesSouth);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"main\":{{\"edges\":{0},\"trees\":{1},\"lamps\":{2},\"bushes\":{3}}},\"south\":{{\"edges\":{4},\"trees\":{5},\"lamps\":{6},\"bushes\":{7}}},\"removedUserProps\":{8}}}",
                edgesMain, treesMain, lampsMain, bushesMain,
                edgesSouth, treesSouth, lampsSouth, bushesSouth,
                toRemove.Count);
        }

        private static void DecorateLeisureIslandBorder(
            Vector3 seedPos,
            float simplifyEps,
            string rootName,
            string prefix,
            GameObject tree1Prefab,
            GameObject tree2Prefab,
            GameObject lampPrefab,
            GameObject bushPrefab,
            System.Random rng,
            out int edgeCount,
            out int totalTrees,
            out int totalLamps,
            out int totalBushes)
        {
            edgeCount = 0;
            totalTrees = 0;
            totalLamps = 0;
            totalBushes = 0;

            List<Vector3> rawLoop = ParkSceneTool.ExtractParkBoundaryLoop(seedPos, out _);
            List<Vector2> raw2D = new List<Vector2>(rawLoop.Count);
            for (int i = 0; i < rawLoop.Count; i++)
            {
                raw2D.Add(new Vector2(rawLoop[i].x, rawLoop[i].z));
            }

            List<Vector2> simp = SimplifyClosedPolygon2D(raw2D, simplifyEps);
            List<Vector2> cleanPoly = new List<Vector2>();
            for (int i = 0; i < simp.Count; i++)
            {
                if (cleanPoly.Count == 0 || Vector2.Distance(cleanPoly[cleanPoly.Count - 1], simp[i]) >= 6.0f)
                {
                    cleanPoly.Add(simp[i]);
                }
            }
            if (cleanPoly.Count > 2 && Vector2.Distance(cleanPoly[0], cleanPoly[cleanPoly.Count - 1]) < 6.0f)
            {
                cleanPoly.RemoveAt(cleanPoly.Count - 1);
            }

            if (cleanPoly.Count < 3) return;
            if (SignedArea2D(cleanPoly) < 0f) cleanPoly.Reverse();

            edgeCount = cleanPoly.Count;
            GameObject root = GetOrCreateCleanRoot(rootName);

            const float insetMeters = 2.5f;
            const float itemStep = 8.5f;
            int cycleIdx = 0;

            for (int i = 0; i < cleanPoly.Count; i++)
            {
                Vector2 a = cleanPoly[i];
                Vector2 b = cleanPoly[(i + 1) % cleanPoly.Count];
                Vector2 ab = b - a;
                float len = ab.magnitude;
                if (len < 6.0f) continue;

                Vector2 dir = ab / len;
                Vector2 inward = new Vector2(-dir.y, dir.x);
                Vector2 aIn = a + inward * insetMeters;
                Vector2 bIn = b + inward * insetMeters;

                int count = Mathf.Max(1, Mathf.FloorToInt(len / itemStep));
                for (int k = 0; k < count; k++)
                {
                    float t = count == 1 ? 0.5f : (k + 0.5f) / count;
                    Vector2 pos = Vector2.Lerp(aIn, bIn, t);

                    int slot = cycleIdx % 4;
                    if (slot == 0)
                    {
                        bool useFirst = rng.Next(2) == 0;
                        GameObject treePf = useFirst ? tree1Prefab : tree2Prefab;
                        Vector3 treeScale = useFirst ? new Vector3(0.86f, 0.84f, 1.00f) : new Vector3(0.85f, 0.91f, 1.00f);
                        SpawnAlignedCanovasProp(treePf, root.transform, $"{prefix}_Tree_{totalTrees + 1:D3}", pos, dir, treeScale);
                        totalTrees++;
                    }
                    else if (slot == 1 || slot == 3)
                    {
                        SpawnAlignedCanovasProp(lampPrefab, root.transform, $"{prefix}_Lamp_{totalLamps + 1:D3}", pos, dir, new Vector3(2.13f, 2.13f, 2.13f));
                        totalLamps++;
                    }
                    else
                    {
                        SpawnAlignedCanovasProp(bushPrefab, root.transform, $"{prefix}_Bush_{totalBushes + 1:D3}", pos, dir, new Vector3(1.00f, 0.82f, 0.64f));
                        totalBushes++;
                    }

                    cycleIdx++;
                }
            }
        }

        private static void SpawnAlignedCanovasProp(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 xz,
            Vector2 edgeDir2,
            Vector3 scale)
        {
            SampleGround(xz, out Vector3 hitPos, out Vector3 hitNormal);
            Vector3 fwd = Vector3.ProjectOnPlane(new Vector3(edgeDir2.x, 0f, edgeDir2.y), hitNormal).normalized;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;

            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (go == null) go = UnityEngine.Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.LookRotation(fwd, hitNormal);
            go.transform.localScale = scale;
        }

        private static float SignedArea2D(List<Vector2> poly)
        {
            float area = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                area += (a.x * b.y - b.x * a.y);
            }
            return area * 0.5f;
        }

        private static void CollectUserCanovasProps(GameObject go, List<GameObject> result)
        {
            string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (!string.IsNullOrEmpty(pp) && PrefabUtility.GetOutermostPrefabInstanceRoot(go) == go)
            {
                if ((pp.StartsWith("Assets/Imported/Environment/FastMesh/", StringComparison.Ordinal) ||
                     pp.StartsWith("Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/", StringComparison.Ordinal) ||
                     pp.StartsWith("Assets/Imported/Environment/SimpleNaturePack/", StringComparison.Ordinal)) &&
                    go.transform.position.z >= 880f)
                {
                    result.Add(go);
                }
                return;
            }

            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                CollectUserCanovasProps(t.GetChild(i).gameObject, result);
            }
        }

        public static string FixPromenadeAndFence5Stretch(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            List<Vector2> crosswalkZones = CollectCrosswalkStripePositions();

            // 1. Rehacer Park_Fences10 y Park_PromenadeBenches sobre Ways:camino
            int fence10Count = RebuildFence10OnCamino(crosswalkZones, out List<Vector2> caminoWestEdge);
            int benchCount = RebuildBenchesOnCamino(caminoWestEdge, crosswalkZones);

            // 2. Rehacer únicamente el tramo Park-Fence5_001..025 pegado a la zona verde (Areas:leisure)
            int newStretchCount = RebuildFence5FirstStretch();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"fence10\":{0},\"promenadeBenches\":{1},\"fence5StretchReplaced\":{2}}}",
                fence10Count, benchCount, newStretchCount);
        }

        private static int RebuildFence10OnCamino(List<Vector2> crosswalkZones, out List<Vector2> caminoWestEdge)
        {
            caminoWestEdge = new List<Vector2>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence10PrefabPath);
            if (prefab == null) return 0;

            Vector2 pStartTop = new Vector2(1865.84f, 541.18f);
            Vector2 pBeforeGap = new Vector2(1870.63f, 527.92f);
            Vector2 pAfterGap = new Vector2(1877.68f, 508.43f);
            Vector2 pEndBottom = new Vector2(1842.65f, -3.56f);

            List<Vector2> traced = TraceCaminoWestEdge(pAfterGap, pEndBottom);
            List<Vector2> simplified = SimplifyOpenChain2D(traced, 0.8f);

            caminoWestEdge.Add(pStartTop);
            caminoWestEdge.Add(pBeforeGap);
            caminoWestEdge.AddRange(simplified);

            GameObject root = GetOrCreateCleanRoot("Park_Fences10");

            const float scale = 3.07f;
            const float fullLen = 7.30f;
            const float mergedStep = 7.05f;
            int placed = 0;

            PlaceFence10Segment(prefab, root.transform, pStartTop, pBeforeGap, 3, scale, crosswalkZones, false, ref placed);

            for (int i = 0; i < simplified.Count - 1; i++)
            {
                Vector2 a = simplified[i];
                Vector2 b = simplified[i + 1];
                float len = Vector2.Distance(a, b);
                if (len < 3.0f) continue;

                int count = Mathf.Max(1, Mathf.RoundToInt((len - 0.25f) / mergedStep));
                Vector2 dir2 = (b - a) / len;

                if (count == 1)
                {
                    Vector2 mid = (a + b) * 0.5f;
                    if (!IsNearCrosswalk(mid, crosswalkZones, 6.2f))
                    {
                        SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence10_{placed + 1:D3}", mid, dir2, scale);
                        placed++;
                    }
                }
                else
                {
                    float startOff = fullLen * 0.5f;
                    float endOff = len - fullLen * 0.5f;
                    if (endOff <= startOff)
                    {
                        Vector2 mid = (a + b) * 0.5f;
                        if (!IsNearCrosswalk(mid, crosswalkZones, 6.2f))
                        {
                            SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence10_{placed + 1:D3}", mid, dir2, scale);
                            placed++;
                        }
                    }
                    else
                    {
                        for (int k = 0; k < count; k++)
                        {
                            float t = (float)k / (count - 1);
                            Vector2 pos = a + dir2 * Mathf.Lerp(startOff, endOff, t);
                            if (IsNearCrosswalk(pos, crosswalkZones, 6.2f)) continue;
                            SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence10_{placed + 1:D3}", pos, dir2, scale);
                            placed++;
                        }
                    }
                }
            }

            return placed;
        }

        private static int RebuildBenchesOnCamino(List<Vector2> caminoWestEdge, List<Vector2> crosswalkZones)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bench1PrefabPath);
            if (prefab == null || caminoWestEdge.Count < 2) return 0;

            GameObject root = GetOrCreateCleanRoot("Park_PromenadeBenches");

            // Colocar los bancos sobre Ways:camino (~2.2m al este del borde oeste, dentro de Ways:camino)
            List<Vector2> benchLine = new List<Vector2>();
            for (int i = 1; i < caminoWestEdge.Count; i++)
            {
                Vector2 w = caminoWestEdge[i];
                if (TryGetCaminoSpanAtZ(w.y, w.x, out float minX, out float maxX))
                {
                    float targetX = Mathf.Clamp(minX + 2.2f, minX + 1.0f, maxX - 1.0f);
                    benchLine.Add(new Vector2(targetX, w.y));
                }
                else
                {
                    benchLine.Add(new Vector2(w.x + 2.2f, w.y));
                }
            }

            float totalLen = 0f;
            for (int i = 0; i < benchLine.Count - 1; i++)
            {
                totalLen += Vector2.Distance(benchLine[i], benchLine[i + 1]);
            }

            const float spacing = 18.0f;
            int count = Mathf.Max(2, Mathf.RoundToInt(totalLen / spacing) + 1);
            int placed = 0;

            for (int k = 0; k < count; k++)
            {
                float targetDist = (float)k / (count - 1) * totalLen;
                SamplePolylineAtDistance(benchLine, targetDist, out Vector2 pos, out Vector2 dir);
                if (IsNearCrosswalk(pos, crosswalkZones, 4.5f)) continue;

                SpawnOrientedOnGround(prefab, root.transform, $"Park-Bench1_{placed + 1:D3}", pos, dir, 1.0f);
                placed++;
            }

            return placed;
        }

        private static int RebuildFence5FirstStretch()
        {
            GameObject f5Root = GameObject.Find("Park_Fences5");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence5PrefabPath);
            if (f5Root == null || prefab == null || f5Root.transform.childCount < 26) return 0;

            // Punto final del tramo: inicio de Park-Fence5_026
            Transform f26 = f5Root.transform.GetChild(25);
            Vector3 f26Right = f26.right;
            Vector2 endPoint = new Vector2(f26.position.x - f26Right.x * 6.975f, f26.position.z - f26Right.z * 6.975f);

            // Extraer el borde exacto de Areas:leisure desde (1857.3, -10.6) hasta endPoint
            List<Vector3> rawLoop = ParkSceneTool.ExtractParkBoundaryLoop(new Vector3(1870f, 440f, 0f), out _);
            int startIdx = -1;
            int endIdx = -1;
            float bestStartD = float.MaxValue;
            float bestEndD = float.MaxValue;
            Vector2 startCorner = new Vector2(1857.3f, -10.6f);

            for (int i = 0; i < rawLoop.Count; i++)
            {
                Vector2 p = new Vector2(rawLoop[i].x, rawLoop[i].z);
                float ds = Vector2.Distance(p, startCorner);
                if (ds < bestStartD) { bestStartD = ds; startIdx = i; }
                float de = Vector2.Distance(p, endPoint);
                if (de < bestEndD) { bestEndD = de; endIdx = i; }
            }

            if (startIdx < 0 || endIdx < 0) return 0;

            List<Vector2> stretch = new List<Vector2>();
            int idx = startIdx;
            int safety = 0;
            while (safety++ < rawLoop.Count)
            {
                Vector2 p = new Vector2(rawLoop[idx].x, rawLoop[idx].z);
                if (p.x >= 1850f || p.y >= -5f)
                {
                    stretch.Add(p);
                }
                if (idx == endIdx) break;
                idx = (idx + 1) % rawLoop.Count;
            }
            stretch.Add(endPoint);

            List<Vector2> simp = SimplifyOpenChain2D(stretch, 0.75f);

            // Eliminar únicamente Park-Fence5_001 .. Park-Fence5_025
            for (int i = 24; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(f5Root.transform.GetChild(i).gameObject);
            }

            const float scale = 4.47f;
            const float fullLength = 13.95f;
            const float mergedStep = 10.95f;
            List<GameObject> created = new List<GameObject>();

            for (int i = 0; i < simp.Count - 1; i++)
            {
                Vector2 a = simp[i];
                Vector2 b = simp[i + 1];
                float len = Vector2.Distance(a, b);
                if (len < 4.0f) continue;

                Vector2 dir2 = (b - a) / len;
                int count = Mathf.Max(1, Mathf.RoundToInt((len - 3.0f) / mergedStep));

                if (count == 1)
                {
                    Vector2 mid = (a + b) * 0.5f;
                    GameObject go = InstantiateOrientedOnGround(prefab, f5Root.transform, $"Park-Fence5_S{created.Count + 1:D3}", mid, dir2, scale);
                    created.Add(go);
                }
                else
                {
                    float startOff = fullLength * 0.5f;
                    float endOff = len - fullLength * 0.5f;
                    for (int k = 0; k < count; k++)
                    {
                        float t = (float)k / (count - 1);
                        Vector2 pos = a + dir2 * Mathf.Lerp(startOff, endOff, t);
                        GameObject go = InstantiateOrientedOnGround(prefab, f5Root.transform, $"Park-Fence5_S{created.Count + 1:D3}", pos, dir2, scale);
                        created.Add(go);
                    }
                }
            }

            for (int i = 0; i < created.Count; i++)
            {
                created[i].transform.SetSiblingIndex(i);
            }

            return created.Count;
        }

        private static GameObject InstantiateOrientedOnGround(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 xz,
            Vector2 dir2,
            float scale)
        {
            SampleGround(xz, out Vector3 hitPos, out Vector3 hitNormal);
            Vector3 right = Vector3.ProjectOnPlane(new Vector3(dir2.x, 0f, dir2.y), hitNormal).normalized;
            if (right.sqrMagnitude < 1e-4f) right = new Vector3(dir2.x, 0f, dir2.y).normalized;
            Vector3 forward = Vector3.Cross(right, hitNormal).normalized;

            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (go == null) go = UnityEngine.Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.LookRotation(forward, hitNormal);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static List<Vector2> TraceCaminoWestEdge(Vector2 start, Vector2 end)
        {
            List<Vector2> pts = new List<Vector2>();
            pts.Add(start);

            float prevEdgeX = start.x;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(start.y - end.y) / 2.5f));
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                float z = Mathf.Lerp(start.y, end.y, t);
                if (TryGetCaminoSpanAtZ(z, prevEdgeX, out float minX, out _))
                {
                    prevEdgeX = minX;
                    pts.Add(new Vector2(minX, z));
                }
            }

            pts.Add(end);
            return pts;
        }

        private static bool TryGetCaminoSpanAtZ(float z, float refX, out float minX, out float maxX)
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            for (float x = refX - 25f; x <= refX + 35f; x += 0.25f)
            {
                Vector3 o = new Vector3(x, 550f, z);
                RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 250f);
                for (int h = 0; h < hits.Length; h++)
                {
                    if (hits[h].collider.name.IndexOf("camino", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        break;
                    }
                }
            }
            return minX < float.MaxValue;
        }

        public static string DecorateAll(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            // 1. Obtener polígono del Parque del Príncipe
            List<Vector3> rawLoop = ParkSceneTool.ExtractParkBoundaryLoop(new Vector3(1870f, 440f, 0f), out _);
            List<Vector2> parkPoly = BuildCleanParkPolygon(rawLoop);
            if (parkPoly.Count < 3)
            {
                return "{\"status\":\"error\",\"message\":\"No se pudo extraer el polígono del parque.\"}";
            }

            // 2. Recopilar marcadores previos y pasos de peatones
            List<GameObject> existingFence5 = FindPrefabInstances(scene, "Park-Fence5");
            List<GameObject> existingFence10 = FindPrefabInstances(scene, "Park-Fence10");
            List<GameObject> existingBench1 = FindPrefabInstances(scene, "Park-Bench1");
            List<Vector2> crosswalkZones = CollectCrosswalkStripePositions();

            // 3. Vallas Park-Fence5 rodeando el Parque del Príncipe
            int fence5Count = PlaceParkFence5Perimeter(parkPoly, existingFence5);

            // 4. Vallas Park-Fence10 y bancos Park-Bench1 a lo largo del paseo
            int fence10Count = PlacePromenadeFence10(existingFence10, crosswalkZones, out List<Vector2> promenadePath);
            int promBenchCount = PlacePromenadeBenches(promenadePath, existingBench1, crosswalkZones);

            // 5. Vegetación y bancos dentro del Parque del Príncipe
            int treeCount = PlaceParkInteriorVegetation(parkPoly, out int smallVegCount, out int interiorBenchCount);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"parkVertices\":{0},\"fence5\":{1},\"fence10\":{2},\"promenadeBenches\":{3},\"trees\":{4},\"smallVeg\":{5},\"interiorBenches\":{6}}}",
                parkPoly.Count, fence5Count, fence10Count, promBenchCount, treeCount, smallVegCount, interiorBenchCount);
        }

        private static List<Vector2> BuildCleanParkPolygon(List<Vector3> rawLoop)
        {
            // Excluir la cola suroeste fuera de la esquina (1857.3, -10.6)
            List<Vector2> filtered = new List<Vector2>();
            for (int i = 0; i < rawLoop.Count; i++)
            {
                Vector3 p = rawLoop[i];
                if (p.x < 1850f && p.z < -5f) continue;
                filtered.Add(new Vector2(p.x, p.z));
            }

            List<Vector2> simplified = SimplifyClosedPolygon2D(filtered, 6.0f);
            // Fusionar vértices demasiado próximos (< 7m) para evitar segmentos microscópicos
            List<Vector2> merged = new List<Vector2>();
            for (int i = 0; i < simplified.Count; i++)
            {
                if (merged.Count == 0 || Vector2.Distance(merged[merged.Count - 1], simplified[i]) >= 7.0f)
                {
                    merged.Add(simplified[i]);
                }
            }
            if (merged.Count > 2 && Vector2.Distance(merged[0], merged[merged.Count - 1]) < 7.0f)
            {
                merged.RemoveAt(merged.Count - 1);
            }
            return merged;
        }

        private static int PlaceParkFence5Perimeter(List<Vector2> poly, List<GameObject> oldMarkers)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence5PrefabPath);
            if (prefab == null) return 0;

            DestroyAll(oldMarkers);
            GameObject root = GetOrCreateCleanRoot("Park_Fences5");

            const float scale = 4.47f;
            const float fullLength = 13.95f;
            const float mergedStep = 10.95f;
            int placed = 0;

            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                Vector2 ab = b - a;
                float len = ab.magnitude;
                if (len < 4.0f) continue;

                Vector2 dir2 = ab / len;
                int count = Mathf.Max(1, Mathf.RoundToInt((len - 3.0f) / mergedStep));

                if (count == 1)
                {
                    Vector2 mid = (a + b) * 0.5f;
                    SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence5_{placed + 1:D3}", mid, dir2, scale);
                    placed++;
                }
                else
                {
                    float startOffset = fullLength * 0.5f;
                    float endOffset = len - fullLength * 0.5f;
                    if (endOffset <= startOffset)
                    {
                        Vector2 mid = (a + b) * 0.5f;
                        SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence5_{placed + 1:D3}", mid, dir2, scale);
                        placed++;
                    }
                    else
                    {
                        for (int k = 0; k < count; k++)
                        {
                            float t = (float)k / (count - 1);
                            float distAlong = Mathf.Lerp(startOffset, endOffset, t);
                            Vector2 pos = a + dir2 * distAlong;
                            SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence5_{placed + 1:D3}", pos, dir2, scale);
                            placed++;
                        }
                    }
                }
            }

            return placed;
        }

        private static int PlacePromenadeFence10(
            List<GameObject> oldMarkers,
            List<Vector2> crosswalkZones,
            out List<Vector2> promenadePath)
        {
            promenadePath = new List<Vector2>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence10PrefabPath);
            if (prefab == null) return 0;

            // Referencias del usuario: [01] (1865.84, 541.18) .. [03] (1870.63, 527.92) -> hueco -> [04] (1877.68, 508.43) .. [05] (1842.65, -3.56)
            Vector2 pStartTop = new Vector2(1865.84f, 541.18f);
            Vector2 pBeforeGap = new Vector2(1870.63f, 527.92f);
            Vector2 pAfterGap = new Vector2(1877.68f, 508.43f);
            Vector2 pEndBottom = new Vector2(1842.65f, -3.56f);

            // Trazar borde este de Ways:highway entre Z=508.43 y Z=-3.56
            List<Vector2> traced = TraceRoadEastEdge(pAfterGap, pEndBottom);
            List<Vector2> simplified = SimplifyOpenChain2D(traced, 1.5f);

            promenadePath.Add(pStartTop);
            promenadePath.Add(pBeforeGap);
            promenadePath.AddRange(simplified);

            DestroyAll(oldMarkers);
            GameObject root = GetOrCreateCleanRoot("Park_Fences10");

            const float scale = 3.07f;
            const float fullLen = 7.30f;
            const float mergedStep = 7.05f;
            int placed = 0;

            // Tramo 1: los 3 primeros antes del primer paso de peatones
            placed += PlaceFence10Segment(prefab, root.transform, pStartTop, pBeforeGap, 3, scale, crosswalkZones, false, ref placed);

            // Tramo 2: desde pAfterGap hasta pEndBottom siguiendo la polilínea del borde de carretera
            for (int i = 0; i < simplified.Count - 1; i++)
            {
                Vector2 a = simplified[i];
                Vector2 b = simplified[i + 1];
                float len = Vector2.Distance(a, b);
                if (len < 3.0f) continue;

                int count = Mathf.Max(1, Mathf.RoundToInt((len - 0.25f) / mergedStep));
                Vector2 dir2 = (b - a) / len;

                if (count == 1)
                {
                    Vector2 mid = (a + b) * 0.5f;
                    if (!IsNearCrosswalk(mid, crosswalkZones, 6.2f))
                    {
                        SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence10_{placed + 1:D3}", mid, dir2, scale);
                        placed++;
                    }
                }
                else
                {
                    float startOff = fullLen * 0.5f;
                    float endOff = len - fullLen * 0.5f;
                    if (endOff <= startOff)
                    {
                        Vector2 mid = (a + b) * 0.5f;
                        if (!IsNearCrosswalk(mid, crosswalkZones, 6.2f))
                        {
                            SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence10_{placed + 1:D3}", mid, dir2, scale);
                            placed++;
                        }
                    }
                    else
                    {
                        for (int k = 0; k < count; k++)
                        {
                            float t = (float)k / (count - 1);
                            Vector2 pos = a + dir2 * Mathf.Lerp(startOff, endOff, t);
                            if (IsNearCrosswalk(pos, crosswalkZones, 6.2f)) continue;
                            SpawnOrientedOnGround(prefab, root.transform, $"Park-Fence10_{placed + 1:D3}", pos, dir2, scale);
                            placed++;
                        }
                    }
                }
            }

            return placed;
        }

        private static int PlaceFence10Segment(
            GameObject prefab,
            Transform parent,
            Vector2 a,
            Vector2 b,
            int count,
            float scale,
            List<Vector2> crosswalkZones,
            bool checkCrosswalk,
            ref int counter)
        {
            Vector2 dir2 = (b - a).normalized;
            int added = 0;
            for (int k = 0; k < count; k++)
            {
                float t = count == 1 ? 0.5f : (float)k / (count - 1);
                Vector2 pos = Vector2.Lerp(a, b, t);
                if (checkCrosswalk && IsNearCrosswalk(pos, crosswalkZones, 6.2f)) continue;
                SpawnOrientedOnGround(prefab, parent, $"Park-Fence10_{counter + 1:D3}", pos, dir2, scale);
                counter++;
                added++;
            }
            return 0;
        }

        private static int PlacePromenadeBenches(
            List<Vector2> promenadePath,
            List<GameObject> oldBenches,
            List<Vector2> crosswalkZones)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bench1PrefabPath);
            if (prefab == null || promenadePath.Count < 2) return 0;

            DestroyAll(oldBenches);
            GameObject root = GetOrCreateCleanRoot("Park_PromenadeBenches");

            // Empezar desde el tercer punto (pBeforeGap -> pAfterGap -> ... -> pEndBottom), desplazado +2.4m al este (hacia el paseo)
            List<Vector2> benchLine = new List<Vector2>();
            for (int i = 1; i < promenadePath.Count; i++)
            {
                Vector2 p = promenadePath[i];
                Vector2 tangent = i < promenadePath.Count - 1
                    ? (promenadePath[i + 1] - p).normalized
                    : (p - promenadePath[i - 1]).normalized;
                // Normal apuntando al este (+X) respecto al avance hacia el sur (-Z)
                Vector2 eastNormal = new Vector2(-tangent.y, tangent.x);
                if (eastNormal.x < 0f) eastNormal = -eastNormal;
                benchLine.Add(p + eastNormal * 2.4f);
            }

            // Calcular longitud total y muestrear equidistantemente cada ~18m
            float totalLen = 0f;
            for (int i = 0; i < benchLine.Count - 1; i++)
            {
                totalLen += Vector2.Distance(benchLine[i], benchLine[i + 1]);
            }

            const float spacing = 18.0f;
            int count = Mathf.Max(2, Mathf.RoundToInt(totalLen / spacing) + 1);
            int placed = 0;

            for (int k = 0; k < count; k++)
            {
                float targetDist = (float)k / (count - 1) * totalLen;
                SamplePolylineAtDistance(benchLine, targetDist, out Vector2 pos, out Vector2 dir);
                if (IsNearCrosswalk(pos, crosswalkZones, 4.5f)) continue;

                SpawnOrientedOnGround(prefab, root.transform, $"Park-Bench1_{placed + 1:D3}", pos, dir, 1.0f);
                placed++;
            }

            return placed;
        }

        private static int PlaceParkInteriorVegetation(
            List<Vector2> parkPoly,
            out int smallVegCount,
            out int interiorBenchCount)
        {
            smallVegCount = 0;
            interiorBenchCount = 0;

            GameObject vegRoot = GetOrCreateCleanRoot("Park_Vegetation");
            GameObject benchRoot = GetOrCreateCleanRoot("Park_InteriorBenches");

            List<GameObject> treePrefabs = LoadPrefabs(TreePrefabs);
            List<GameObject> smallPrefabs = LoadPrefabs(SmallVegPrefabs);
            List<GameObject> benchPrefabs = LoadPrefabs(InteriorBenchPrefabs);

            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < parkPoly.Count; i++)
            {
                if (parkPoly[i].x < minX) minX = parkPoly[i].x;
                if (parkPoly[i].x > maxX) maxX = parkPoly[i].x;
                if (parkPoly[i].y < minZ) minZ = parkPoly[i].y;
                if (parkPoly[i].y > maxZ) maxZ = parkPoly[i].y;
            }

            System.Random rng = new System.Random(202611);
            List<Vector2> treePositions = new List<Vector2>();
            List<Vector2> smallPositions = new List<Vector2>();
            List<Vector2> benchPositions = new List<Vector2>();

            // 1. Árboles dentro del parque
            int attempts = 0;
            while (treePositions.Count < 240 && attempts < 6000)
            {
                attempts++;
                Vector2 p = new Vector2(
                    Mathf.Lerp(minX, maxX, (float)rng.NextDouble()),
                    Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble()));

                if (!IsValidParkInteriorPoint(p, parkPoly, 6.0f)) continue;
                if (!HasMinDistance(p, treePositions, 14.0f)) continue;

                GameObject pf = treePrefabs[rng.Next(treePrefabs.Count)];
                float yaw = (float)rng.NextDouble() * 360f;
                float s = Mathf.Lerp(0.95f, 1.35f, (float)rng.NextDouble());
                SpawnOnGroundWithYaw(pf, vegRoot.transform, $"ParkTree_{treePositions.Count + 1:D3}", p, yaw, s);
                treePositions.Add(p);
            }

            // 2. Arbustos, flores, hierba y rocas
            attempts = 0;
            while (smallVegCount < 380 && attempts < 8000)
            {
                attempts++;
                Vector2 p = new Vector2(
                    Mathf.Lerp(minX, maxX, (float)rng.NextDouble()),
                    Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble()));

                if (!IsValidParkInteriorPoint(p, parkPoly, 4.5f)) continue;
                if (!HasMinDistance(p, smallPositions, 5.0f)) continue;
                if (!HasMinDistance(p, treePositions, 2.5f)) continue;

                GameObject pf = smallPrefabs[rng.Next(smallPrefabs.Count)];
                float yaw = (float)rng.NextDouble() * 360f;
                float s = Mathf.Lerp(0.85f, 1.25f, (float)rng.NextDouble());
                SpawnOnGroundWithYaw(pf, vegRoot.transform, $"ParkFlora_{smallVegCount + 1:D3}", p, yaw, s);
                smallPositions.Add(p);
                smallVegCount++;
            }

            // 3. Bancos interiores en el parque
            attempts = 0;
            while (interiorBenchCount < 28 && attempts < 3000)
            {
                attempts++;
                Vector2 p = new Vector2(
                    Mathf.Lerp(minX, maxX, (float)rng.NextDouble()),
                    Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble()));

                if (!IsValidParkInteriorPoint(p, parkPoly, 8.0f)) continue;
                if (!HasMinDistance(p, benchPositions, 32.0f)) continue;
                if (!HasMinDistance(p, treePositions, 4.0f)) continue;

                GameObject pf = benchPrefabs[rng.Next(benchPrefabs.Count)];
                float yaw = (float)rng.NextDouble() * 360f;
                SpawnOnGroundWithYaw(pf, benchRoot.transform, $"ParkBench_{interiorBenchCount + 1:D3}", p, yaw, 1.0f);
                benchPositions.Add(p);
                interiorBenchCount++;
            }

            return treePositions.Count;
        }

        private static List<Vector2> TraceRoadEastEdge(Vector2 start, Vector2 end)
        {
            List<Vector2> pts = new List<Vector2>();
            pts.Add(start);

            float prevEdgeX = start.x - 1.4f;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(start.y - end.y) / 4.0f));
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                float z = Mathf.Lerp(start.y, end.y, t);
                float bestX = float.MinValue;

                for (float x = prevEdgeX - 22f; x <= prevEdgeX + 22f; x += 0.5f)
                {
                    Vector3 o = new Vector3(x, 550f, z);
                    RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 250f);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        if (hits[h].collider.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (x > bestX) bestX = x;
                            break;
                        }
                    }
                }

                if (bestX > float.MinValue)
                {
                    prevEdgeX = bestX;
                    pts.Add(new Vector2(bestX + 1.4f, z));
                }
            }

            pts.Add(end);
            return pts;
        }

        private static void SpawnOrientedOnGround(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 xz,
            Vector2 dir2,
            float scale)
        {
            SampleGround(xz, out Vector3 hitPos, out Vector3 hitNormal);
            Vector3 right = Vector3.ProjectOnPlane(new Vector3(dir2.x, 0f, dir2.y), hitNormal).normalized;
            if (right.sqrMagnitude < 1e-4f) right = new Vector3(dir2.x, 0f, dir2.y).normalized;
            Vector3 forward = Vector3.Cross(right, hitNormal).normalized;

            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (go == null) go = UnityEngine.Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.LookRotation(forward, hitNormal);
            go.transform.localScale = Vector3.one * scale;
        }

        private static void SpawnOnGroundWithYaw(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 xz,
            float yawDeg,
            float scale)
        {
            SampleGround(xz, out Vector3 hitPos, out Vector3 hitNormal);
            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (go == null) go = UnityEngine.Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, hitNormal) * Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        private static void SampleGround(Vector2 xz, out Vector3 hitPos, out Vector3 hitNormal)
        {
            Vector3 o = new Vector3(xz.x, 600f, xz.y);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 300f);
            float bestY = float.MinValue;
            hitPos = new Vector3(xz.x, 445f, xz.y);
            hitNormal = Vector3.up;

            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("Park-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                if (hits[i].point.y > bestY)
                {
                    bestY = hits[i].point.y;
                    hitPos = hits[i].point;
                    hitNormal = hits[i].normal;
                }
            }
        }

        private static bool IsValidParkInteriorPoint(Vector2 p, List<Vector2> poly, float minEdgeDist)
        {
            if (!PointInPolygon2D(p, poly)) return false;

            for (int i = 0; i < poly.Count; i++)
            {
                if (DistancePointToSeg2D(p, poly[i], poly[(i + 1) % poly.Count]) < minEdgeDist)
                {
                    return false;
                }
            }

            Vector3 o = new Vector3(p.x, 600f, p.y);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 300f);
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("building", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool PointInPolygon2D(Vector2 p, List<Vector2> poly)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 pi = poly[i];
                Vector2 pj = poly[j];
                if (((pi.y > p.y) != (pj.y > p.y)) &&
                    (p.x < (pj.x - pi.x) * (p.y - pi.y) / (pj.y - pi.y + 1e-6f) + pi.x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static bool HasMinDistance(Vector2 p, List<Vector2> existing, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < existing.Count; i++)
            {
                if ((p - existing[i]).sqrMagnitude < sq) return false;
            }
            return true;
        }

        private static bool IsNearCrosswalk(Vector2 p, List<Vector2> crosswalks, float radius)
        {
            float sq = radius * radius;
            for (int i = 0; i < crosswalks.Count; i++)
            {
                if ((p - crosswalks[i]).sqrMagnitude < sq) return true;
            }
            return false;
        }

        private static List<Vector2> CollectCrosswalkStripePositions()
        {
            List<Vector2> pts = new List<Vector2>();
            GameObject cwRoot = GameObject.Find("Crosswalks");
            if (cwRoot == null) return pts;

            for (int i = 0; i < cwRoot.transform.childCount; i++)
            {
                Transform cw = cwRoot.transform.GetChild(i);
                for (int s = 0; s < cw.childCount; s++)
                {
                    Vector3 p = cw.GetChild(s).position;
                    pts.Add(new Vector2(p.x, p.z));
                }
            }
            return pts;
        }

        private static void SamplePolylineAtDistance(List<Vector2> pts, float dist, out Vector2 pos, out Vector2 dir)
        {
            float acc = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                float seg = Vector2.Distance(pts[i], pts[i + 1]);
                if (acc + seg >= dist || i == pts.Count - 2)
                {
                    float t = seg > 1e-4f ? Mathf.Clamp01((dist - acc) / seg) : 0f;
                    pos = Vector2.Lerp(pts[i], pts[i + 1], t);
                    dir = (pts[i + 1] - pts[i]).normalized;
                    return;
                }
                acc += seg;
            }
            pos = pts[pts.Count - 1];
            dir = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
        }

        private static List<Vector2> SimplifyClosedPolygon2D(List<Vector2> pts, float eps)
        {
            if (pts.Count < 4) return new List<Vector2>(pts);
            int farIdx = 1;
            float maxD = -1f;
            for (int i = 1; i < pts.Count; i++)
            {
                float d = Vector2.Distance(pts[0], pts[i]);
                if (d > maxD) { maxD = d; farIdx = i; }
            }
            var c1 = pts.GetRange(0, farIdx + 1);
            var c2 = pts.GetRange(farIdx, pts.Count - farIdx);
            c2.Add(pts[0]);

            var s1 = SimplifyOpenChain2D(c1, eps);
            var s2 = SimplifyOpenChain2D(c2, eps);
            var res = new List<Vector2>();
            for (int i = 0; i < s1.Count - 1; i++) res.Add(s1[i]);
            for (int i = 0; i < s2.Count - 1; i++) res.Add(s2[i]);
            return res;
        }

        private static List<Vector2> SimplifyOpenChain2D(List<Vector2> pts, float eps)
        {
            if (pts.Count <= 2) return new List<Vector2>(pts);
            int idx = -1;
            float maxD = 0f;
            for (int i = 1; i < pts.Count - 1; i++)
            {
                float d = DistancePointToSeg2D(pts[i], pts[0], pts[pts.Count - 1]);
                if (d > maxD) { maxD = d; idx = i; }
            }
            if (maxD > eps && idx > 0)
            {
                var left = SimplifyOpenChain2D(pts.GetRange(0, idx + 1), eps);
                var right = SimplifyOpenChain2D(pts.GetRange(idx, pts.Count - idx), eps);
                var res = new List<Vector2>(left.Count + right.Count - 1);
                res.AddRange(left);
                for (int i = 1; i < right.Count; i++) res.Add(right[i]);
                return res;
            }
            return new List<Vector2> { pts[0], pts[pts.Count - 1] };
        }

        private static float DistancePointToSeg2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static List<GameObject> LoadPrefabs(string[] paths)
        {
            List<GameObject> list = new List<GameObject>();
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (pf != null) list.Add(pf);
            }
            return list;
        }

        private static List<GameObject> FindPrefabInstances(Scene scene, string namePart)
        {
            List<GameObject> result = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectPrefabMatches(root, namePart, result);
            }
            return result;
        }

        private static void CollectPrefabMatches(GameObject go, string namePart, List<GameObject> result)
        {
            string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (!string.IsNullOrEmpty(pp) &&
                PrefabUtility.GetOutermostPrefabInstanceRoot(go) == go &&
                pp.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                result.Add(go);
                return;
            }

            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                CollectPrefabMatches(t.GetChild(i).gameObject, namePart, result);
            }
        }

        private static GameObject GetOrCreateCleanRoot(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            return new GameObject(name);
        }

        private static void DestroyAll(List<GameObject> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) UnityEngine.Object.DestroyImmediate(list[i]);
            }
        }
    }
}
