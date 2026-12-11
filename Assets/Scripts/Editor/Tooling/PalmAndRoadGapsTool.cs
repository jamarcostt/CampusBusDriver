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
    /// Convierte materiales de PolyRonin a URP y genera zonas verdes en los huecos entre carreteras marcados con Palm7.
    /// </summary>
    public static class PalmAndRoadGapsTool
    {
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        private const string Tree2PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 2 (1) Variant.prefab";
        private static readonly string[] GrassPrefabs =
        {
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 1 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 2 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 3 (5) Variant.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Grass_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Grass_02.prefab"
        };

        private const string Palm7PrefabPath = "Assets/Imported/Environment/PolyRonin/Desert Oasis Pack/Prefabs/Palm7.prefab";
        private const string Bush2PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 2 Variant.prefab";

        private const string BrickRedMatPath = "Assets/Materials/Environment/Mat_Park_Pillar_BrickRed.mat";
        private const string BrickCapMatPath = "Assets/Materials/Environment/Mat_Wall_BrickCap.mat";

        public static string BuildBrickWalls(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject c0 = GameObject.Find("Cube");
            GameObject c1 = GameObject.Find("Cube (1)");
            GameObject c2 = GameObject.Find("Cube (2)");
            GameObject c3 = GameObject.Find("Cube (3)");
            if (c0 == null || c1 == null || c2 == null || c3 == null)
            {
                return "{\"status\":\"error\",\"message\":\"Faltan Cube, Cube (1), Cube (2) o Cube (3) en la escena.\"}";
            }

            Vector2 p0 = new Vector2(c0.transform.position.x, c0.transform.position.z);
            Vector2 p1 = new Vector2(c1.transform.position.x, c1.transform.position.z);
            Vector2 p2 = new Vector2(c2.transform.position.x, c2.transform.position.z);
            Vector2 p3 = new Vector2(c3.transform.position.x, c3.transform.position.z);
            float refY = c0.transform.position.y;

            Material brickMat = GetOrCreateBrickMat(BrickRedMatPath, new Color(0.62f, 0.22f, 0.16f, 1f));
            Material capMat = GetOrCreateBrickMat(BrickCapMatPath, new Color(0.45f, 0.16f, 0.12f, 1f));

            UnityEngine.Object.DestroyImmediate(c0);
            UnityEngine.Object.DestroyImmediate(c1);
            UnityEngine.Object.DestroyImmediate(c2);
            UnityEngine.Object.DestroyImmediate(c3);

            GameObject wallsRoot = GetOrCreateCleanRoot("World_BrickWalls");
            int segs1 = CreateLowPolyBrickWall(wallsRoot.transform, "BrickWall_1", p0, p1, refY, brickMat, capMat);
            int segs2 = CreateLowPolyBrickWall(wallsRoot.transform, "BrickWall_2", p2, p3, refY, brickMat, capMat);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            return $"{{\"status\":\"success\",\"wall1Segments\":{segs1},\"wall2Segments\":{segs2}}}";
        }

        public static string RepositionBrickWall1(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject wallsRoot = GameObject.Find("World_BrickWalls");
            if (wallsRoot == null)
            {
                return "{\"status\":\"error\",\"message\":\"No existe World_BrickWalls en la escena.\"}";
            }

            Transform oldWall1 = wallsRoot.transform.Find("BrickWall_1");
            if (oldWall1 != null)
            {
                UnityEngine.Object.DestroyImmediate(oldWall1.gameObject);
            }

            Vector2 p0 = new Vector2(-1806.94f, -99.58f);
            Vector2 p1 = new Vector2(-1861.17f, -211.36f);
            Vector2 dir = (p1 - p0).normalized;
            Vector2 right = new Vector2(dir.y, -dir.x);

            const float backOffset = -5.5f;
            Vector2 offsetP0 = p0 + right * backOffset;
            Vector2 offsetP1 = p1 + right * backOffset;

            Material brickMat = GetOrCreateBrickMat(BrickRedMatPath, new Color(0.62f, 0.22f, 0.16f, 1f));
            Material capMat = GetOrCreateBrickMat(BrickCapMatPath, new Color(0.45f, 0.16f, 0.12f, 1f));

            int segs1 = CreateLowPolyBrickWall(wallsRoot.transform, "BrickWall_1", offsetP0, offsetP1, 372.5f, brickMat, capMat);
            Transform newWall1 = wallsRoot.transform.Find("BrickWall_1");
            if (newWall1 != null)
            {
                newWall1.SetSiblingIndex(0);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            return $"{{\"status\":\"success\",\"wall1Segments\":{segs1},\"backOffset\":{backOffset.ToString(CultureInfo.InvariantCulture)}}}";
        }

        private const string ParkFence7PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence7.prefab";

        public static string PlaceFencesOnBrickWalls(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject wallsRoot = GameObject.Find("World_BrickWalls");
            if (wallsRoot == null)
            {
                return "{\"status\":\"error\",\"message\":\"No existe World_BrickWalls en la escena.\"}";
            }

            GameObject fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ParkFence7PrefabPath);
            if (fencePrefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontro Park-Fence7.prefab.\"}";
            }

            // Eliminar las vallas manuales de muestra al inicio de BrickWall_1 para evitar duplicados
            foreach (string sampleName in new[] { "Park-Fence7 (51)", "Park-Fence7 (52)", "Park-Fence7 (53)" })
            {
                GameObject sample = GameObject.Find(sampleName);
                if (sample != null)
                {
                    UnityEngine.Object.DestroyImmediate(sample);
                }
            }

            int count1 = PlaceFenceRowOnWall(wallsRoot.transform.Find("BrickWall_1"), fencePrefab);
            int count2 = PlaceFenceRowOnWall(wallsRoot.transform.Find("BrickWall_2"), fencePrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            return $"{{\"status\":\"success\",\"wall1Fences\":{count1},\"wall2Fences\":{count2}}}";
        }

        private static int PlaceFenceRowOnWall(Transform wallTransform, GameObject fencePrefab)
        {
            if (wallTransform == null) return 0;

            Transform oldFences = wallTransform.Find("TopFences");
            if (oldFences != null)
            {
                UnityEngine.Object.DestroyImmediate(oldFences.gameObject);
            }

            Transform firstPillar = null;
            Transform lastPillar = null;
            int maxPillarIdx = -1;
            foreach (Transform child in wallTransform)
            {
                if (!child.name.StartsWith("Pillar_")) continue;
                if (int.TryParse(child.name.Substring("Pillar_".Length), out int idx))
                {
                    if (firstPillar == null || idx == 1) firstPillar = child;
                    if (idx > maxPillarIdx)
                    {
                        maxPillarIdx = idx;
                        lastPillar = child;
                    }
                }
            }

            if (firstPillar == null || lastPillar == null) return 0;

            Vector2 a = new Vector2(firstPillar.position.x, firstPillar.position.z);
            Vector2 b = new Vector2(lastPillar.position.x, lastPillar.position.z);
            Vector2 ab = b - a;
            float totalLen = ab.magnitude;
            Vector2 dir2 = ab / totalLen;
            Vector3 dir3 = new Vector3(dir2.x, 0f, dir2.y);

            const float fenceScale = 1.495f;
            const float targetSpacing = 3.2276f;
            int count = Mathf.Max(1, Mathf.RoundToInt(totalLen / targetSpacing));
            Quaternion rot = Quaternion.LookRotation(dir3, Vector3.up) * Quaternion.Euler(0f, 90f, 0f);

            GameObject fencesGroup = new GameObject("TopFences");
            fencesGroup.transform.SetParent(wallTransform, false);

            float refY = firstPillar.position.y;
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                Vector2 p = Vector2.Lerp(a, b, t);
                float groundY = SampleTerrainExcludingCubes(p.x, p.y, refY);
                float fenceY = groundY + 1.48f;

                GameObject fence = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, fencesGroup.transform);
                fence.name = $"Park-Fence7_{i + 1:D2}";
                fence.transform.position = new Vector3(p.x, fenceY, p.y);
                fence.transform.rotation = rot;
                fence.transform.localScale = new Vector3(fenceScale, fenceScale, fenceScale);
            }

            return count;
        }

        public static string InspectLeisureBoundaryAndProps(string argsJson = null)
        {
            var sb = new System.Text.StringBuilder();

            // 1. Check adjacent Park-Fence10 spacing in Park_Fences10
            GameObject pf10 = GameObject.Find("Park_Fences10");
            if (pf10 != null)
            {
                var list = new List<Transform>();
                foreach (Transform c in pf10.transform) list.Add(c);
                // Find any pair within 10m of each other
                for (int i = 0; i < list.Count && i < 30; i++)
                {
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        float d = Vector2.Distance(
                            new Vector2(list[i].position.x, list[i].position.z),
                            new Vector2(list[j].position.x, list[j].position.z));
                        if (d > 5.0f && d < 9.0f)
                        {
                            sb.AppendLine($"Sample spacing: {list[i].name} <-> {list[j].name} dist2D={d:F3}");
                            break;
                        }
                    }
                }
            }

            // 2. Extract boundary edges of Areas:leisure in XZ box [820..990] x [-340..-220]
            GameObject leisure = GameObject.Find("Areas:leisure");
            Mesh mesh = leisure.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            Transform lt = leisure.transform;

            var edgeCounts = new Dictionary<(int, int), int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                void AddEdge(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    edgeCounts[key] = edgeCounts.TryGetValue(key, out int c) ? c + 1 : 1;
                }
                AddEdge(i0, i1);
                AddEdge(i1, i2);
                AddEdge(i2, i0);
            }

            var boundaryEdges = new List<(Vector3 a, Vector3 b)>();
            foreach (var kv in edgeCounts)
            {
                if (kv.Value != 1) continue;
                Vector3 wa = lt.TransformPoint(verts[kv.Key.Item1]);
                Vector3 wb = lt.TransformPoint(verts[kv.Key.Item2]);
                if (wa.x >= 820f && wa.x <= 995f && wa.z >= -340f && wa.z <= -220f)
                {
                    boundaryEdges.Add((wa, wb));
                }
            }
            sb.AppendLine($"Boundary edges in ROI: {boundaryEdges.Count}");
            foreach (var e in boundaryEdges)
            {
                sb.AppendLine($"  E: ({e.a.x:F2},{e.a.y:F2},{e.a.z:F2}) -> ({e.b.x:F2},{e.b.y:F2},{e.b.z:F2})");
            }

            // 3. List all lamps/trees/bushes/palms near the ROI [830..985] x [-330..-230]
            sb.AppendLine("--- Props in ROI [830..985] x [-330..-230] ---");
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var t in all)
            {
                if (t == null) continue;
                Vector3 p = t.position;
                if (p.x < 830f || p.x > 985f || p.z < -330f || p.z > -230f) continue;
                string n = t.name;
                if (n.IndexOf("Park-Lamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sb.AppendLine($"  {n} pos=({p.x:F2},{p.y:F2},{p.z:F2})");
                }
            }

            return sb.ToString();
        }

        private const string ParkFence10PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence10.prefab";

        public static string ConnectParkFence10Curves(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject pf10Root = GameObject.Find("Park_Fences10");
            if (pf10Root == null)
            {
                return "{\"status\":\"error\",\"message\":\"No existe Park_Fences10 en la escena.\"}";
            }

            GameObject fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ParkFence10PrefabPath);
            if (fencePrefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontro Park-Fence10.prefab.\"}";
            }

            Transform oldGroup = pf10Root.transform.Find("CurvedConnectors");
            if (oldGroup != null)
            {
                UnityEngine.Object.DestroyImmediate(oldGroup.gameObject);
            }

            GameObject connectors = new GameObject("CurvedConnectors");
            connectors.transform.SetParent(pf10Root.transform, false);

            var curve1Pts = new Vector2[]
            {
                new Vector2(976.96f, -242.64f),
                new Vector2(965.03f, -240.50f),
                new Vector2(950.97f, -240.00f),
                new Vector2(939.57f, -240.25f),
                new Vector2(936.50f, -240.40f)
            };

            var curve2Pts = new Vector2[]
            {
                new Vector2(918.56f, -243.57f),
                new Vector2(916.05f, -244.25f),
                new Vector2(903.35f, -248.98f),
                new Vector2(890.30f, -256.05f),
                new Vector2(880.18f, -263.82f),
                new Vector2(868.22f, -274.72f),
                new Vector2(859.30f, -285.82f),
                new Vector2(851.90f, -298.25f),
                new Vector2(845.85f, -311.78f),
                new Vector2(842.89f, -320.35f)
            };

            var placedPositions = new List<Vector2>();
            int count1 = PlaceFence10AlongCurve(connectors.transform, "Fence10_19_20", curve1Pts, fencePrefab, placedPositions);
            int count2 = PlaceFence10AlongCurve(connectors.transform, "Fence10_21_22", curve2Pts, fencePrefab, placedPositions);

            // Also include endpoint fences (19)..(22) when checking lamp clearance
            placedPositions.Add(curve1Pts[0]);
            placedPositions.Add(curve1Pts[curve1Pts.Length - 1]);
            placedPositions.Add(curve2Pts[0]);
            placedPositions.Add(curve2Pts[curve2Pts.Length - 1]);

            var movedLamps = new List<string>();
            var nearTrees = new List<string>();
            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                string n = t.name;
                bool isLamp = n.StartsWith("Park-Lamp", StringComparison.OrdinalIgnoreCase);
                bool isTree = n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              n.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isLamp && !isTree) continue;

                Vector2 p2 = new Vector2(t.position.x, t.position.z);
                float minDist = float.MaxValue;
                Vector2 nearestFence = Vector2.zero;
                foreach (var fp in placedPositions)
                {
                    float d = Vector2.Distance(p2, fp);
                    if (d < minDist)
                    {
                        minDist = d;
                        nearestFence = fp;
                    }
                }

                if (isLamp && minDist < 2.4f)
                {
                    Vector2 pushDir = (p2 - nearestFence);
                    if (pushDir.sqrMagnitude < 0.0001f) pushDir = new Vector2(-1f, 0f);
                    pushDir.Normalize();
                    Vector2 newPos2 = nearestFence + pushDir * 2.5f;
                    float newY = SampleGroundForFence10(newPos2.x, newPos2.y, t.position.y);
                    t.position = new Vector3(newPos2.x, newY, newPos2.y);
                    movedLamps.Add($"{n}({minDist:F2}m->2.50m)");
                }
                else if (isTree && minDist < 3.5f)
                {
                    nearTrees.Add($"{n}({minDist:F2}m)");
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            return $"{{\"status\":\"success\",\"curve1Fences\":{count1},\"curve2Fences\":{count2},\"movedLamps\":\"{string.Join(",", movedLamps)}\",\"nearTrees\":\"{string.Join(",", nearTrees)}\"}}";
        }

        private static int PlaceFence10AlongCurve(
            Transform parent,
            string prefix,
            Vector2[] ctrlPts,
            GameObject fencePrefab,
            List<Vector2> outPositions)
        {
            List<Vector2> samples = SampleCatmullRomPolyline(ctrlPts, 24);
            var cumLen = new float[samples.Count];
            cumLen[0] = 0f;
            for (int i = 1; i < samples.Count; i++)
            {
                cumLen[i] = cumLen[i - 1] + Vector2.Distance(samples[i - 1], samples[i]);
            }

            float totalLen = cumLen[samples.Count - 1];
            const float targetSpacing = 7.183f;
            int intervals = Mathf.Max(2, Mathf.RoundToInt(totalLen / targetSpacing));
            int count = intervals - 1;
            const float fenceScale = 3.070f;

            for (int i = 1; i <= count; i++)
            {
                float s = totalLen * (i / (float)intervals);
                Vector2 p = EvaluatePolylineAtArcLen(samples, cumLen, s);
                Vector2 pBehind = EvaluatePolylineAtArcLen(samples, cumLen, Mathf.Max(0f, s - 2.0f));
                Vector2 pAhead = EvaluatePolylineAtArcLen(samples, cumLen, Mathf.Min(totalLen, s + 2.0f));

                float y = SampleGroundForFence10(p.x, p.y, 414f);
                float yBehind = SampleGroundForFence10(pBehind.x, pBehind.y, y);
                float yAhead = SampleGroundForFence10(pAhead.x, pAhead.y, y);

                Vector3 tangent = new Vector3(pAhead.x - pBehind.x, yAhead - yBehind, pAhead.y - pBehind.y).normalized;
                Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);

                GameObject fence = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent);
                fence.name = $"{prefix}_{i:D2}";
                fence.transform.position = new Vector3(p.x, y, p.y);
                fence.transform.rotation = rot;
                fence.transform.localScale = new Vector3(fenceScale, fenceScale, fenceScale);

                outPositions.Add(p);
            }

            return count;
        }

        private static List<Vector2> SampleCatmullRomPolyline(Vector2[] pts, int subdivPerSeg)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)];
                Vector2 p1 = pts[i];
                Vector2 p2 = pts[i + 1];
                Vector2 p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];

                for (int j = 0; j < subdivPerSeg; j++)
                {
                    float t = j / (float)subdivPerSeg;
                    result.Add(CatmullRom2D(p0, p1, p2, p3, t));
                }
            }
            result.Add(pts[pts.Length - 1]);
            return result;
        }

        private static Vector2 CatmullRom2D(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        private static Vector2 EvaluatePolylineAtArcLen(List<Vector2> samples, float[] cumLen, float s)
        {
            if (s <= 0f) return samples[0];
            float total = cumLen[cumLen.Length - 1];
            if (s >= total) return samples[samples.Count - 1];
            for (int i = 1; i < cumLen.Length; i++)
            {
                if (cumLen[i] >= s)
                {
                    float segLen = cumLen[i] - cumLen[i - 1];
                    float f = segLen > 0.0001f ? (s - cumLen[i - 1]) / segLen : 0f;
                    return Vector2.Lerp(samples[i - 1], samples[i], f);
                }
            }
            return samples[samples.Count - 1];
        }

        private static float SampleGroundForFence10(float wx, float wz, float fallbackY)
        {
            Vector3 o = new Vector3(wx, fallbackY + 25f, wz);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 60f);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.StartsWith("EXPORT_GOOGLE_SAT_WM", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Areas:leisure", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Ways:highway", StringComparison.OrdinalIgnoreCase))
                {
                    if (hits[i].point.y > bestY) bestY = hits[i].point.y;
                }
            }
            return bestY > float.MinValue ? bestY : fallbackY;
        }

        private const string DiocesanoLogoTexPath = "Assets/Models/Environment/CD-DIOCESANO.jpg";
        private const string DiocesanoLogoMatPath = "Assets/Materials/Environment/Mat_Logo_Diocesano.mat";

        public static string SetupPauseSettingsAndPopAudio(string argsJson = null)
        {
            var scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            var pm = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.PauseMenuController>(FindObjectsInactive.Include);
            if (pm == null) return "ERROR: PauseMenuController not found in scene.";
            if (pm.PausePanel == null) return "ERROR: PauseMenuController.PausePanel is null.";

            const string popClipPath = "Assets/Imported/Audio/Free UI Click Sound Effects Pack/AUDIO/Pop/SFX_UI_Click_Organic_Pop_Thin_Generic_2.wav";
            var popClip = AssetDatabase.LoadAssetAtPath<AudioClip>(popClipPath);
            if (popClip == null) return $"ERROR: AudioClip not found at {popClipPath}";

            var theme = pm.Theme;

            Transform pausePanelTf = pm.PausePanel.transform;
            Transform cardTicketTf = pausePanelTf.Find("Card_PauseTicket");
            if (cardTicketTf == null) return "ERROR: Card_PauseTicket not found under Panel_PauseMenu.";

            Transform btnResumeTf = cardTicketTf.Find("Btn_Resume");
            Transform btnHelpTf = cardTicketTf.Find("Btn_Help");
            Transform btnRestartTf = cardTicketTf.Find("Btn_Restart");
            Transform btnAbandonTf = cardTicketTf.Find("Btn_Abandon");
            if (btnResumeTf == null || btnHelpTf == null || btnRestartTf == null || btnAbandonTf == null)
                return "ERROR: Expected buttons (Btn_Resume, Btn_Help, Btn_Restart, Btn_Abandon) not found under Card_PauseTicket.";

            // Preservar el icono de salida de Btn_Abandon si existe antes de reconstruirlo
            Sprite abandonIconSprite = null;
            Transform existingAbandonIcon = btnAbandonTf.Find("Icon");
            if (existingAbandonIcon != null)
            {
                var iconImg = existingAbandonIcon.GetComponent<UnityEngine.UI.Image>();
                if (iconImg != null) abandonIconSprite = iconImg.sprite;
            }

            // Limpiar instancias previas para idempotencia
            Transform existingSettingsBtn = cardTicketTf.Find("Btn_Settings");
            if (existingSettingsBtn != null) UnityEngine.Object.DestroyImmediate(existingSettingsBtn.gameObject);

            Transform existingSettingsCard = pausePanelTf.Find("Card_PauseSettings");
            if (existingSettingsCard != null) UnityEngine.Object.DestroyImmediate(existingSettingsCard.gameObject);

            var cardTicketRt = cardTicketTf as RectTransform;
            if (cardTicketRt != null)
                cardTicketRt.sizeDelta = new Vector2(480f, 756f);

            // 1. Btn_Help: borde y texto amarillo/ámbar (estilo original = LabelTone.Amber)
            SetRectTopCenter(btnHelpTf as RectTransform, new Vector2(0f, -346f), new Vector2(416f, 62f));
            ApplyPaperOutlineButtonStyle(btnHelpTf.gameObject, "INFORMACIÓN", CampusBusDriver.Runtime.UI.LabelTone.Amber, theme);
            var btnHelpTmp = btnHelpTf.GetComponentInChildren<TMPro.TMP_Text>(true);
            var btnHelpComp = btnHelpTf.GetComponent<UnityEngine.UI.Button>();

            // 2. Btn_Settings: borde negro y texto negro (estilo de Btn_Restart original = LabelTone.OnPaper)
            GameObject btnSettingsGo = UnityEngine.Object.Instantiate(btnRestartTf.gameObject, cardTicketTf, false);
            btnSettingsGo.name = "Btn_Settings";
            btnSettingsGo.transform.SetSiblingIndex(btnHelpTf.GetSiblingIndex() + 1);
            SetRectTopCenter(btnSettingsGo.GetComponent<RectTransform>(), new Vector2(0f, -424f), new Vector2(416f, 62f));
            ApplyPaperOutlineButtonStyle(btnSettingsGo, "AJUSTES", CampusBusDriver.Runtime.UI.LabelTone.OnPaper, theme);
            if (theme != null)
            {
                var settingsHoverAnim = btnSettingsGo.GetComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>()
                    ?? btnSettingsGo.AddComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>();
                settingsHoverAnim.Configure(theme);
            }
            var btnSettingsComp = btnSettingsGo.GetComponent<UnityEngine.UI.Button>();

            // 3. Btn_Restart: borde rojo y texto rojo (estilo de Btn_Abandon original = LabelTone.Alert)
            SetRectTopCenter(btnRestartTf as RectTransform, new Vector2(0f, -502f), new Vector2(416f, 62f));
            ApplyPaperOutlineButtonStyle(btnRestartTf.gameObject, "REINICIAR TURNO", CampusBusDriver.Runtime.UI.LabelTone.Alert, theme);
            var btnRestartComp = btnRestartTf.GetComponent<UnityEngine.UI.Button>();

            // 4. Btn_Abandon: igual que Btn_Resume pero cambiando verde por rojo
            int abandonSibling = btnAbandonTf.GetSiblingIndex();
            UnityEngine.Object.DestroyImmediate(btnAbandonTf.gameObject);
            GameObject btnAbandonGo = UnityEngine.Object.Instantiate(btnResumeTf.gameObject, cardTicketTf, false);
            btnAbandonGo.name = "Btn_Abandon";
            btnAbandonGo.transform.SetSiblingIndex(abandonSibling);
            SetRectTopCenter(btnAbandonGo.GetComponent<RectTransform>(), new Vector2(0f, -580f), new Vector2(416f, 62f));

            var abandonThemedBtn = btnAbandonGo.GetComponent<CampusBusDriver.Runtime.UI.Components.ThemedButton>();
            if (abandonThemedBtn != null) UnityEngine.Object.DestroyImmediate(abandonThemedBtn);

            if (theme != null)
            {
                var abandonHoverAnim = btnAbandonGo.GetComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>()
                    ?? btnAbandonGo.AddComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>();
                abandonHoverAnim.Configure(theme);
            }

            var btnAbandonImg = btnAbandonGo.GetComponent<UnityEngine.UI.Image>();
            if (btnAbandonImg != null) btnAbandonImg.color = Color.white;

            var btnAbandonComp = btnAbandonGo.GetComponent<UnityEngine.UI.Button>();
            if (btnAbandonComp != null)
            {
                btnAbandonComp.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                Color red = theme.AlertRed;
                var cb = btnAbandonComp.colors;
                cb.normalColor = red;
                cb.highlightedColor = Color.Lerp(red, Color.white, 0.14f);
                cb.pressedColor = Color.Lerp(red, Color.black, 0.18f);
                cb.selectedColor = red;
                cb.disabledColor = new Color(red.r, red.g, red.b, 0.5f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = theme.HoverTransitionSeconds;
                btnAbandonComp.colors = cb;
            }

            Transform abandonIconTf = btnAbandonGo.transform.Find("Icon");
            if (abandonIconTf != null)
            {
                if (abandonIconSprite != null)
                {
                    var iconImg = abandonIconTf.GetComponent<UnityEngine.UI.Image>();
                    if (iconImg != null)
                    {
                        iconImg.sprite = abandonIconSprite;
                        iconImg.color = theme.TextOnDark;
                    }
                    var iconRt = abandonIconTf as RectTransform;
                    if (iconRt != null) iconRt.anchoredPosition = new Vector2(-128f, 0f);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(abandonIconTf.gameObject);
                }
            }

            var btnAbandonTmp = btnAbandonGo.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (btnAbandonTmp != null)
            {
                btnAbandonTmp.text = "ABANDONAR TURNO";
                btnAbandonTmp.color = theme.TextOnDark;
            }

            // 5. Card_PauseSettings con sliders idénticos al menú principal (CampusUiScaffoldKit.CreateSettingSliderRow)
            var hintTmp = cardTicketTf.Find("Text_PauseHint")?.GetComponent<TMPro.TMP_Text>();
            TMPro.TMP_FontAsset uiFont = btnHelpTmp != null ? btnHelpTmp.font : null;
            Color titleColor = hintTmp != null ? hintTmp.color : theme.InkDark;

            GameObject settingsCardGo = UnityEngine.Object.Instantiate(cardTicketTf.gameObject, pausePanelTf, false);
            settingsCardGo.name = "Card_PauseSettings";
            settingsCardGo.SetActive(false);
            Transform clonedTopStripe = settingsCardGo.transform.Find("TopStripe");
            if (clonedTopStripe != null)
                UnityEngine.Object.DestroyImmediate(clonedTopStripe.gameObject);
            var settingsCardRt = settingsCardGo.GetComponent<RectTransform>();
            if (settingsCardRt != null)
            {
                settingsCardRt.anchoredPosition = Vector2.zero;
                settingsCardRt.sizeDelta = new Vector2(560f, 628f);
            }

            var toRemove = new List<GameObject>();
            foreach (Transform child in settingsCardGo.transform)
            {
                if (child.GetComponent<UnityEngine.UI.Button>() != null ||
                    child.GetComponentInChildren<TMPro.TMP_Text>(true) != null ||
                    child.name == "Text_PauseHint")
                {
                    toRemove.Add(child.gameObject);
                }
            }
            foreach (var go in toRemove)
                UnityEngine.Object.DestroyImmediate(go);

            CreatePauseText(settingsCardGo.transform, "Text_SettingsTitle", "AJUSTES",
                new Vector2(0f, -44f), new Vector2(512f, 44f), 30f, TMPro.TextAlignmentOptions.Center, uiFont, titleColor);

            CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateSettingSliderRow(
                settingsCardGo.transform,
                "Row_MasterVolume",
                "Volumen General",
                0f, 1f, false,
                new Vector2(24f, -108f),
                new Vector2(512f, 64f),
                theme,
                out var masterSlider,
                out var masterValueText);

            CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateSettingSliderRow(
                settingsCardGo.transform,
                "Row_MusicVolume",
                "Volumen Música",
                0f, 1f, false,
                new Vector2(24f, -178f),
                new Vector2(512f, 64f),
                theme,
                out var musicSlider,
                out var musicValueText);

            CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateSettingSliderRow(
                settingsCardGo.transform,
                "Row_SfxVolume",
                "Volumen Efectos",
                0f, 1f, false,
                new Vector2(24f, -248f),
                new Vector2(512f, 64f),
                theme,
                out var sfxSlider,
                out var sfxValueText);

            CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateSettingSliderRow(
                settingsCardGo.transform,
                "Row_MouseCameraSensitivity",
                "Sensibilidad Cámara (Ratón)",
                0.25f, 3.0f, false,
                new Vector2(24f, -318f),
                new Vector2(512f, 64f),
                theme,
                out var mouseSensSlider,
                out var mouseSensValueText);

            CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateSettingSliderRow(
                settingsCardGo.transform,
                "Row_GamepadCameraSensitivity",
                "Sensibilidad Cámara (Mando)",
                0.25f, 3.0f, false,
                new Vector2(24f, -388f),
                new Vector2(512f, 64f),
                theme,
                out var gamepadSensSlider,
                out var gamepadSensValueText);

            var inverseSteeringToggle = CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateSettingToggleRow(
                settingsCardGo.transform,
                "Row_InverseSteering",
                "Invertir Dirección",
                new Vector2(24f, -458f),
                new Vector2(512f, 64f),
                theme,
                out _);

            GameObject btnBackGo = UnityEngine.Object.Instantiate(btnSettingsGo, settingsCardGo.transform, false);
            btnBackGo.name = "Btn_SettingsBack";
            SetRectTopCenter(btnBackGo.GetComponent<RectTransform>(), new Vector2(0f, -542f), new Vector2(416f, 62f));
            ApplyPaperOutlineButtonStyle(btnBackGo, "VOLVER", CampusBusDriver.Runtime.UI.LabelTone.OnPaper, theme);
            if (theme != null)
            {
                var backHoverAnim = btnBackGo.GetComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>()
                    ?? btnBackGo.AddComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>();
                backHoverAnim.Configure(theme);
            }
            var btnBackComp = btnBackGo.GetComponent<UnityEngine.UI.Button>();
            if (btnBackComp != null)
            {
                var nav = btnBackComp.navigation;
                nav.mode = UnityEngine.UI.Navigation.Mode.None;
                btnBackComp.navigation = nav;
            }

            var careerManager = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.Progression.CareerManager>(FindObjectsInactive.Include);

            SerializedObject so = new SerializedObject(pm);
            so.FindProperty("_pauseOpenClip").objectReferenceValue = popClip;
            so.FindProperty("_pauseCardRoot").objectReferenceValue = cardTicketTf.gameObject;
            so.FindProperty("_helpButton").objectReferenceValue = btnHelpComp;
            so.FindProperty("_settingsButton").objectReferenceValue = btnSettingsComp;
            so.FindProperty("_restartButton").objectReferenceValue = btnRestartComp;
            so.FindProperty("_abandonButton").objectReferenceValue = btnAbandonComp;
            so.FindProperty("_settingsPanel").objectReferenceValue = settingsCardGo;
            so.FindProperty("_masterVolumeSlider").objectReferenceValue = masterSlider;
            so.FindProperty("_musicVolumeSlider").objectReferenceValue = musicSlider;
            so.FindProperty("_sfxVolumeSlider").objectReferenceValue = sfxSlider;
            so.FindProperty("_masterVolumeValueText").objectReferenceValue = masterValueText;
            so.FindProperty("_musicVolumeValueText").objectReferenceValue = musicValueText;
            so.FindProperty("_sfxVolumeValueText").objectReferenceValue = sfxValueText;
            so.FindProperty("_cameraSensitivitySlider").objectReferenceValue = mouseSensSlider;
            so.FindProperty("_cameraSensitivityValueText").objectReferenceValue = mouseSensValueText;
            so.FindProperty("_gamepadCameraSensitivitySlider").objectReferenceValue = gamepadSensSlider;
            so.FindProperty("_gamepadCameraSensitivityValueText").objectReferenceValue = gamepadSensValueText;
            so.FindProperty("_inverseSteeringToggle").objectReferenceValue = inverseSteeringToggle;
            so.FindProperty("_settingsBackButton").objectReferenceValue = btnBackComp;
            if (careerManager != null)
                so.FindProperty("_careerManager").objectReferenceValue = careerManager;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(pm);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return "OK: SetupPauseSettingsAndPopAudio applied and saved CaceresCampusIntegrated.unity.";
        }

        public static string AddSpeedLimiterHelpTutorialToScene(string argsJson = null)
        {
            var scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            var helpController = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.HelpPanelController>(FindObjectsInactive.Include);
            if (helpController == null) return "ERROR: HelpPanelController not found in scene.";

            var cardIndicatorsGo = GameObject.Find("Card_HelpIndicators");
            Transform cardIndicatorsTf = null;
            if (cardIndicatorsGo != null)
            {
                cardIndicatorsTf = cardIndicatorsGo.transform;
            }
            else
            {
                foreach (var t in helpController.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Card_HelpIndicators")
                    {
                        cardIndicatorsTf = t;
                        break;
                    }
                }
            }

            if (cardIndicatorsTf == null) return "ERROR: Card_HelpIndicators not found under HelpPanelController.";

            var pm = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.PauseMenuController>(FindObjectsInactive.Include);
            var theme = pm != null ? pm.Theme : CampusBusDriver.Runtime.UI.CampusUiThemeAsset.Resolve(null);

            CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder.EnsureSpeedLimiterHelpRow(cardIndicatorsTf, theme);

            EditorUtility.SetDirty(cardIndicatorsTf.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return "OK: AddSpeedLimiterHelpTutorialToScene applied and saved CaceresCampusIntegrated.unity.";
        }

        public static string OrganizeImportedAssetPacks(string argsJson = null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Imported"))
                AssetDatabase.CreateFolder("Assets", "Imported");
            if (!AssetDatabase.IsValidFolder("Assets/Imported/Audio"))
                AssetDatabase.CreateFolder("Assets/Imported", "Audio");
            if (!AssetDatabase.IsValidFolder("Assets/Imported/Environment"))
                AssetDatabase.CreateFolder("Assets/Imported", "Environment");

            string[] audioPacks =
            {
                "Cyberleaf Music - Casual Soldiers",
                "Free UI Click Sound Effects Pack",
                "Racing Music Pack",
                "Synthwave Retrowave Music Pack",
                "Vehicle_Essentials"
            };

            string[] environmentPacks =
            {
                "FastMesh",
                "Nature Low-Poly Pack By TexTheMess",
                "PolyRonin",
                "SimpleNaturePack"
            };

            var sb = new System.Text.StringBuilder();
            int moved = 0;

            foreach (string pack in audioPacks)
            {
                string src = "Assets/" + pack;
                string dst = "Assets/Imported/Audio/" + pack;
                if (AssetDatabase.IsValidFolder(src) && !AssetDatabase.IsValidFolder(dst))
                {
                    string err = AssetDatabase.MoveAsset(src, dst);
                    if (!string.IsNullOrEmpty(err)) return $"ERROR moving {src} -> {dst}: {err}";
                    moved++;
                    sb.AppendLine($"{src} -> {dst}");
                }
            }

            foreach (string pack in environmentPacks)
            {
                string src = "Assets/" + pack;
                string dst = "Assets/Imported/Environment/" + pack;
                if (AssetDatabase.IsValidFolder(src) && !AssetDatabase.IsValidFolder(dst))
                {
                    string err = AssetDatabase.MoveAsset(src, dst);
                    if (!string.IsNullOrEmpty(err)) return $"ERROR moving {src} -> {dst}: {err}";
                    moved++;
                    sb.AppendLine($"{src} -> {dst}");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"OK: moved={moved}\n{sb}";
        }

        public static string SetupAchievementsInMainMenuScene(string argsJson = null)
        {
            Sprite trophySprite = EnsureTrophyIconSprite();
            if (trophySprite == null)
            {
                return "ERROR: Could not create or load Assets/UI/Icons/trophy.png.";
            }

            const string mainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
            var scene = EditorSceneManager.OpenScene(mainMenuScenePath, OpenSceneMode.Single);
            var menuCtrl = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.MainMenuUIController>(FindObjectsInactive.Include);
            if (menuCtrl == null)
            {
                return "ERROR: MainMenuUIController not found in MainMenuScene.unity.";
            }

            var theme = menuCtrl.Theme;
            Canvas canvas = menuCtrl.GetComponentInParent<Canvas>();
            if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            if (canvas == null) return "ERROR: Canvas not found in MainMenuScene.unity.";

            Transform headerTf = canvas.transform.Find("Panel_Header");
            if (headerTf == null)
            {
                foreach (Transform t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Panel_Header") { headerTf = t; break; }
                }
            }
            if (headerTf == null) return "ERROR: Panel_Header not found.";

            Transform btnSettingsTf = headerTf.Find("Btn_NavSettings");
            Transform btnStatsTf = headerTf.Find("Btn_NavStats");
            if (btnSettingsTf == null || btnStatsTf == null)
                return "ERROR: Btn_NavSettings or Btn_NavStats not found under Panel_Header.";

            var btnSettingsRt = btnSettingsTf as RectTransform;
            if (btnSettingsRt != null)
            {
                btnSettingsRt.anchoredPosition = new Vector2(-176f, 0f);
                btnSettingsRt.sizeDelta = new Vector2(152f, 46f);
            }

            var btnStatsRt = btnStatsTf as RectTransform;
            if (btnStatsRt != null)
            {
                btnStatsRt.anchoredPosition = new Vector2(-342f, 0f);
                btnStatsRt.sizeDelta = new Vector2(182f, 46f);
            }

            Transform existingAchBtn = headerTf.Find("Btn_NavAchievements");
            if (existingAchBtn != null) UnityEngine.Object.DestroyImmediate(existingAchBtn.gameObject);

            GameObject achBtnGo = UnityEngine.Object.Instantiate(btnStatsTf.gameObject, headerTf, false);
            achBtnGo.name = "Btn_NavAchievements";
            achBtnGo.transform.SetSiblingIndex(btnStatsTf.GetSiblingIndex());
            var achBtnRt = achBtnGo.GetComponent<RectTransform>();
            if (achBtnRt != null)
            {
                achBtnRt.anchoredPosition = new Vector2(-538f, 0f);
                achBtnRt.sizeDelta = new Vector2(154f, 46f);
            }

            var achBtnTmp = achBtnGo.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (achBtnTmp != null) achBtnTmp.text = "Logros";

            foreach (var img in achBtnGo.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (img.gameObject != achBtnGo && img.name.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    img.sprite = trophySprite;
                    break;
                }
            }

            Transform existingAchPanel = canvas.transform.Find("Panel_AchievementsModal");
            if (existingAchPanel != null) UnityEngine.Object.DestroyImmediate(existingAchPanel.gameObject);

            GameObject achPanelGo = BuildAchievementsPanel(canvas.transform, trophySprite, theme, menuCtrl);

            SerializedObject menuSo = new SerializedObject(menuCtrl);
            menuSo.FindProperty("_navAchievementsButton").objectReferenceValue = achBtnGo.GetComponent<UnityEngine.UI.Button>();
            menuSo.FindProperty("_achievementsPanel").objectReferenceValue = achPanelGo;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(menuCtrl);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return "OK: SetupAchievementsInMainMenuScene applied and saved MainMenuScene.unity.";
        }

        private static GameObject BuildAchievementsPanel(
            Transform canvasTransform,
            Sprite trophySprite,
            CampusBusDriver.Runtime.UI.CampusUiThemeAsset theme,
            CampusBusDriver.Runtime.UI.MainMenuUIController menuCtrl)
        {
            GameObject panelGo = CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateRightGaragePanel(
                canvasTransform,
                "Panel_AchievementsModal",
                theme.PanelSkin,
                theme);
            panelGo.SetActive(false);

            Sprite backSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/arrow-left.png");
            var backBtn = CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreatePanelHeader(
                panelGo.transform,
                "LOGROS Y TROFEOS",
                trophySprite,
                theme.SignalAmber,
                backSprite,
                null,
                theme,
                out _);

            if (backBtn != null)
            {
                UnityEditor.Events.UnityEventTools.AddPersistentListener(backBtn.onClick, menuCtrl.HandleBackRequested);
            }

            CreateAchLabel(
                panelGo.transform,
                "Text_AchievementsSummary",
                "0 / 8 CONSEGUIDOS",
                20f,
                CampusBusDriver.Runtime.UI.TextRole.Data,
                TMPro.TextAlignmentOptions.MidlineRight,
                theme.SignalAmber,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-34f, -38f),
                new Vector2(300f, 34f),
                theme,
                TMPro.FontStyles.Bold,
                TMPro.TextWrappingModes.NoWrap,
                TMPro.TextOverflowModes.Overflow);

            GameObject scrollGo = CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreateVerticalScrollContent(
                panelGo.transform,
                "Scroll_Achievements",
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 24f),
                new Vector2(-20f, -84f),
                theme,
                out RectTransform contentRt);

            var scrollRect = scrollGo.GetComponent<UnityEngine.UI.ScrollRect>();
            if (scrollRect != null)
            {
                scrollRect.horizontal = false;
            }

            var vlg = contentRt.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 16f;
                vlg.padding = new RectOffset(4, 4, 8, 16);
            }

            BuildAchievementSectionGroup(
                contentRt,
                "LOGROS COMUNES",
                CampusBusDriver.Core.Achievements.AchievementRarity.Common,
                trophySprite,
                theme);

            BuildAchievementSectionGroup(
                contentRt,
                "LOGROS RAROS",
                CampusBusDriver.Core.Achievements.AchievementRarity.Rare,
                trophySprite,
                theme);

            return panelGo;
        }

        private static void BuildAchievementSectionGroup(
            Transform contentRt,
            string sectionTitle,
            CampusBusDriver.Core.Achievements.AchievementRarity rarity,
            Sprite trophySprite,
            CampusBusDriver.Runtime.UI.CampusUiThemeAsset theme)
        {
            var all = CampusBusDriver.Core.Achievements.AchievementCatalog.All;
            var groupDefs = new List<CampusBusDriver.Core.Achievements.AchievementDefinition>();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Rarity == rarity) groupDefs.Add(all[i]);
            }

            const float headerH = 58f;
            const float rowH = 74f;
            const float rowSpacing = 8f;
            const float bottomPad = 18f;
            float sectionHeight = headerH + (groupDefs.Count * (rowH + rowSpacing)) - rowSpacing + bottomPad;

            GameObject sectionCard = CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreatePaperAccentCard(
                contentRt,
                $"Card_Achievements_{rarity}",
                Vector2.zero,
                new Vector2(982f, sectionHeight),
                theme,
                out UnityEngine.UI.Image accentStripe);
            if (accentStripe != null)
            {
                accentStripe.gameObject.SetActive(false);
            }

            var sLe = sectionCard.AddComponent<UnityEngine.UI.LayoutElement>();
            sLe.preferredHeight = sectionHeight;
            sLe.minHeight = sectionHeight;

            Color sectionColor = rarity == CampusBusDriver.Core.Achievements.AchievementRarity.Rare
                ? theme.BusGreen
                : theme.SignalAmber;

            CreateAchLabel(
                sectionCard.transform,
                $"Text_Section_{rarity}",
                sectionTitle,
                theme.SectionHeaderSize,
                CampusBusDriver.Runtime.UI.TextRole.SectionHeader,
                TMPro.TextAlignmentOptions.MidlineLeft,
                sectionColor,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -18f),
                new Vector2(480f, 30f),
                theme,
                TMPro.FontStyles.Bold,
                TMPro.TextWrappingModes.NoWrap,
                TMPro.TextOverflowModes.Overflow);

            for (int i = 0; i < groupDefs.Count; i++)
            {
                var def = groupDefs[i];
                float rowY = -(headerH + i * (rowH + rowSpacing));

                GameObject rowCard = CampusBusDriver.Editor.Scaffolding.CampusUiScaffoldKit.CreatePaperSurface(
                    sectionCard.transform,
                    $"Card_Achievement_{def.Id}",
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, rowY),
                    new Vector2(-40f, rowH),
                    theme);

                CreateAchIconImage(
                    rowCard.transform,
                    "Icon_AchievementTrophy",
                    trophySprite,
                    theme.InkMuted,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(18f, 0f),
                    new Vector2(36f, 36f));

                CreateAchLabel(
                    rowCard.transform,
                    "Text_AchievementTitle",
                    def.Title,
                    20f,
                    CampusBusDriver.Runtime.UI.TextRole.Label,
                    TMPro.TextAlignmentOptions.MidlineLeft,
                    theme.InkDark,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(68f, -10f),
                    new Vector2(500f, 28f),
                    theme,
                    TMPro.FontStyles.Bold,
                    TMPro.TextWrappingModes.NoWrap,
                    TMPro.TextOverflowModes.Ellipsis);

                CreateAchLabel(
                    rowCard.transform,
                    "Text_AchievementDesc",
                    def.Description,
                    18f,
                    CampusBusDriver.Runtime.UI.TextRole.Body,
                    TMPro.TextAlignmentOptions.MidlineLeft,
                    theme.InkMuted,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(68f, -40f),
                    new Vector2(500f, 26f),
                    theme,
                    TMPro.FontStyles.Normal,
                    TMPro.TextWrappingModes.NoWrap,
                    TMPro.TextOverflowModes.Ellipsis);

                CreateAchLabel(
                    rowCard.transform,
                    "Text_AchievementProgress",
                    def.RequiredPassengers > 0
                        ? $"0 / {def.RequiredPassengers} pasajeros"
                        : (def.RequiredGoodStops > 0 ? $"0 / {def.RequiredGoodStops} paradas" : string.Empty),
                    18f,
                    CampusBusDriver.Runtime.UI.TextRole.Data,
                    TMPro.TextAlignmentOptions.MidlineRight,
                    theme.InkMuted,
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(-212f, 0f),
                    new Vector2(190f, 28f),
                    theme,
                    TMPro.FontStyles.Bold,
                    TMPro.TextWrappingModes.NoWrap,
                    TMPro.TextOverflowModes.Overflow);

                GameObject badgeGo = CreateAchBorderedPanel(
                    rowCard.transform,
                    "Badge_AchievementStatus",
                    theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin,
                    theme.SurfaceElevated,
                    theme.BorderGranite,
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(-18f, 0f),
                    new Vector2(180f, 38f),
                    1.2f);

                CreateAchLabel(
                    badgeGo.transform,
                    "Text_Status",
                    "EN PROGRESO",
                    18f,
                    CampusBusDriver.Runtime.UI.TextRole.Label,
                    TMPro.TextAlignmentOptions.Center,
                    theme.TextMutedOnDark,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    Vector2.zero,
                    theme,
                    TMPro.FontStyles.Bold,
                    TMPro.TextWrappingModes.NoWrap,
                    TMPro.TextOverflowModes.Overflow);
            }
        }

        private static GameObject CreateAchBorderedPanel(
            Transform parent, string name, Sprite skin, Color fill, Color border,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, float borderThickness)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            CampusBusDriver.Runtime.UI.CampusUiTheme.ApplyImageSkin(
                img, skin, fill, skin != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
            img.raycastTarget = false;
            CampusBusDriver.Runtime.UI.CampusUiTheme.ApplyBorder(go, border, borderThickness);
            return go;
        }

        private static void CreateAchIconImage(
            Transform parent, string name, Sprite sprite, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static TMPro.TextMeshProUGUI CreateAchLabel(
            Transform parent, string name, string text, float size,
            CampusBusDriver.Runtime.UI.TextRole role, TMPro.TextAlignmentOptions alignment, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta,
            CampusBusDriver.Runtime.UI.CampusUiThemeAsset theme, TMPro.FontStyles style,
            TMPro.TextWrappingModes wrap, TMPro.TextOverflowModes overflow)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var tmp = go.GetComponent<TMPro.TextMeshProUGUI>();
            var font = theme.GetFont(role);
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.textWrappingMode = wrap;
            tmp.overflowMode = overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Sprite EnsureTrophyIconSprite()
        {
            const string iconPath = "Assets/UI/Icons/trophy.png";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    float dx = Mathf.Abs(nx - 0.5f);
                    bool solid = false;

                    // Copa superior del trofeo
                    if (ny >= 0.42f && ny <= 0.86f)
                    {
                        float t = (ny - 0.42f) / 0.44f;
                        float halfW = Mathf.Lerp(0.14f, 0.27f, Mathf.Sqrt(t));
                        if (dx <= halfW) solid = true;
                    }

                    // Asas laterales
                    if (ny >= 0.56f && ny <= 0.82f && dx >= 0.25f && dx <= 0.41f)
                    {
                        float cy = 0.69f;
                        float r = Mathf.Sqrt((dx - 0.26f) * (dx - 0.26f) + (ny - cy) * (ny - cy));
                        if (r >= 0.08f && r <= 0.14f) solid = true;
                    }

                    // Tallo
                    if (ny >= 0.24f && ny < 0.42f && dx <= 0.07f)
                    {
                        solid = true;
                    }

                    // Pedestal
                    if (ny >= 0.14f && ny < 0.24f && dx <= 0.22f)
                    {
                        solid = true;
                    }
                    if (ny >= 0.08f && ny < 0.14f && dx <= 0.29f)
                    {
                        solid = true;
                    }

                    pixels[y * size + x] = solid ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }

            return SaveWhiteIconSprite(iconPath, pixels, size);
        }

        private static Sprite SaveWhiteIconSprite(string iconPath, Color32[] pixels, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            System.IO.File.WriteAllBytes(iconPath, png);
            AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        }

        private static Sprite EnsureStarOutlineIconSprite()
        {
            const string iconPath = "Assets/UI/Icons/star-outline.png";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 64;
            var pixels = new Color32[size * size];
            const float outerR = 0.43f;
            const float innerR = 0.19f;
            const float strokeHalf = 0.042f;

            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * (Mathf.PI / 5f);
                float r = (i % 2 == 0) ? outerR : innerR;
                pts[i] = new Vector2(0.5f + Mathf.Cos(angle) * r, 0.48f + Mathf.Sin(angle) * r);
            }

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    var p = new Vector2(nx, ny);
                    float minDist = float.MaxValue;
                    for (int e = 0; e < 10; e++)
                    {
                        Vector2 a = pts[e];
                        Vector2 b = pts[(e + 1) % 10];
                        Vector2 ab = b - a;
                        float lenSq = Vector2.Dot(ab, ab);
                        float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                        float d = Vector2.Distance(p, a + ab * t);
                        if (d < minDist) minDist = d;
                    }

                    float alpha = Mathf.Clamp01(1f - (minDist - strokeHalf) / 0.025f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            return SaveWhiteIconSprite(iconPath, pixels, size);
        }

        private static Sprite EnsurePodiumIconSprite()
        {
            const string iconPath = "Assets/UI/Icons/podium.png";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    bool inCenter = nx >= 0.36f && nx <= 0.64f && ny >= 0.14f && ny <= 0.84f;
                    bool inLeft = nx >= 0.10f && nx <= 0.33f && ny >= 0.14f && ny <= 0.62f;
                    bool inRight = nx >= 0.67f && nx <= 0.90f && ny >= 0.14f && ny <= 0.48f;
                    bool inBase = nx >= 0.08f && nx <= 0.92f && ny >= 0.10f && ny < 0.16f;
                    bool solid = inCenter || inLeft || inRight || inBase;
                    pixels[y * size + x] = solid ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }

            return SaveWhiteIconSprite(iconPath, pixels, size);
        }

        public static string SetupStarRatingUiInScenes()
        {
            Sprite filledStar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/star.png");
            Sprite hollowStar = EnsureStarOutlineIconSprite();
            Sprite podium = EnsurePodiumIconSprite();

            // 1. Update CaceresCampusIntegrated.unity (clock + schedule tag + shift summary)
            var gameScene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            var clockWidget = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.Components.AnalogShiftClockWidget>(FindObjectsInactive.Include);
            CampusBusDriver.Runtime.UI.CampusUiThemeAsset theme = null;
            if (clockWidget != null)
            {
                var clockSo = new SerializedObject(clockWidget);
                theme = clockSo.FindProperty("_theme")?.objectReferenceValue as CampusBusDriver.Runtime.UI.CampusUiThemeAsset;
                var markerProp = clockSo.FindProperty("_starMarkerSprite");
                if (markerProp != null) markerProp.objectReferenceValue = filledStar;
                var radiusProp = clockSo.FindProperty("_starMarkerRadius");
                if (radiusProp != null) radiusProp.floatValue = 72f;
                var sizeProp = clockSo.FindProperty("_starMarkerSize");
                if (sizeProp != null) sizeProp.floatValue = 16f;
                clockSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(clockWidget);

                if (clockWidget.transform.parent != null)
                {
                    Transform scheduleTag = clockWidget.transform.parent.Find("Panel_ClockScheduleTag");
                    if (scheduleTag != null)
                    {
                        var tagRt = scheduleTag.GetComponent<RectTransform>();
                        if (tagRt != null)
                        {
                            tagRt.anchoredPosition = new Vector2(tagRt.anchoredPosition.x, -260f);
                            EditorUtility.SetDirty(tagRt);
                        }
                    }
                }
            }

            var summaryUi = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.ShiftSummaryUI>(FindObjectsInactive.Include);
            if (summaryUi != null)
            {
                var summarySo = new SerializedObject(summaryUi);
                if (theme == null)
                {
                    theme = summarySo.FindProperty("_theme")?.objectReferenceValue as CampusBusDriver.Runtime.UI.CampusUiThemeAsset;
                }

                Color amberCol = theme != null ? theme.SignalAmber : new Color(0.95f, 0.72f, 0.16f, 1f);
                Color greyCol = theme != null ? theme.OffDutyGrey : new Color(0.45f, 0.49f, 0.54f, 1f);

                var panelProp = summarySo.FindProperty("_summaryPanel");
                var earningsProp = summarySo.FindProperty("_earningsValueText");

                if (panelProp != null && panelProp.objectReferenceValue is GameObject panelGo && panelGo != null)
                {
                    Transform oldAnywhere = FindDescendantTransform(panelGo.transform, "Row_SummaryStars");
                    if (oldAnywhere != null) UnityEngine.Object.DestroyImmediate(oldAnywhere.gameObject);
                }

                TMPro.TMP_Text earningsTmp = earningsProp != null ? earningsProp.objectReferenceValue as TMPro.TMP_Text : null;
                Transform earningsRow = earningsTmp != null ? earningsTmp.transform.parent : null;
                Transform ticketCard = earningsRow != null ? earningsRow.parent : null;

                if (earningsRow != null && ticketCard != null)
                {
                    var earnRowRt = earningsRow.GetComponent<RectTransform>();
                    TMPro.TMP_Text templateLabel = earningsRow.Find("Text_Label")?.GetComponent<TMPro.TMP_Text>() ?? earningsTmp;

                    var rowGo = new GameObject("Row_SummaryStars", typeof(RectTransform));
                    rowGo.transform.SetParent(ticketCard, false);
                    var rowRt = rowGo.GetComponent<RectTransform>();
                    rowRt.anchorMin = earnRowRt.anchorMin;
                    rowRt.anchorMax = earnRowRt.anchorMax;
                    rowRt.pivot = earnRowRt.pivot;
                    rowRt.sizeDelta = earnRowRt.sizeDelta;
                    rowRt.anchoredPosition = new Vector2(earnRowRt.anchoredPosition.x, earnRowRt.anchoredPosition.y - 40f);

                    var labelGo = new GameObject("Text_SummaryStarsLabel", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                    labelGo.transform.SetParent(rowGo.transform, false);
                    var labelRt = labelGo.GetComponent<RectTransform>();
                    labelRt.anchorMin = new Vector2(0f, 0.5f);
                    labelRt.anchorMax = new Vector2(0f, 0.5f);
                    labelRt.pivot = new Vector2(0f, 0.5f);
                    labelRt.anchoredPosition = Vector2.zero;
                    labelRt.sizeDelta = new Vector2(200f, 34f);

                    var labelTmp = labelGo.GetComponent<TMPro.TextMeshProUGUI>();
                    if (templateLabel != null)
                    {
                        labelTmp.font = templateLabel.font;
                        labelTmp.fontSize = templateLabel.fontSize;
                        labelTmp.fontStyle = templateLabel.fontStyle;
                        labelTmp.color = templateLabel.color;
                    }
                    else
                    {
                        labelTmp.fontSize = 20f;
                        labelTmp.color = Color.black;
                    }
                    labelTmp.text = "Estrellas:";
                    labelTmp.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                    labelTmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    labelTmp.raycastTarget = false;

                    var starImages = new UnityEngine.UI.Image[3];
                    for (int s = 0; s < 3; s++)
                    {
                        string starName = $"Icon_SummaryStar_{s}";
                        CreateAchIconImage(
                            rowGo.transform, starName, hollowStar != null ? hollowStar : filledStar, greyCol,
                            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                            new Vector2(-((2 - s) * 32f), 0f), new Vector2(26f, 26f));
                        starImages[s] = rowGo.transform.Find(starName).GetComponent<UnityEngine.UI.Image>();
                    }

                    var iconsProp = summarySo.FindProperty("_starIcons");
                    if (iconsProp != null)
                    {
                        iconsProp.arraySize = 3;
                        for (int s = 0; s < 3; s++)
                        {
                            iconsProp.GetArrayElementAtIndex(s).objectReferenceValue = starImages[s];
                        }
                    }

                    var filledProp = summarySo.FindProperty("_filledStarSprite");
                    if (filledProp != null) filledProp.objectReferenceValue = filledStar;
                    var hollowProp = summarySo.FindProperty("_hollowStarSprite");
                    if (hollowProp != null) hollowProp.objectReferenceValue = hollowStar;
                    summarySo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(summaryUi);
                }
            }

            EditorSceneManager.SaveScene(gameScene);

            // 2. Update MainMenuScene.unity
            var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenuScene.unity", OpenSceneMode.Single);
            var menuCtrl = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.MainMenuUIController>(FindObjectsInactive.Include);
            if (menuCtrl == null)
            {
                return "ERROR: MainMenuUIController not found in MainMenuScene.unity";
            }

            var menuSo = new SerializedObject(menuCtrl);
            if (theme == null)
            {
                theme = menuSo.FindProperty("_theme")?.objectReferenceValue as CampusBusDriver.Runtime.UI.CampusUiThemeAsset;
            }
            Color amber = theme != null ? theme.SignalAmber : new Color(0.95f, 0.72f, 0.16f, 1f);
            Color grey = theme != null ? theme.OffDutyGrey : new Color(0.45f, 0.49f, 0.54f, 1f);
            Color textOnDark = theme != null ? theme.TextOnDark : Color.white;
            var menuFilledProp = menuSo.FindProperty("_filledStarSprite");
            if (menuFilledProp != null) menuFilledProp.objectReferenceValue = filledStar;
            var menuHollowProp = menuSo.FindProperty("_hollowStarSprite");
            if (menuHollowProp != null) menuHollowProp.objectReferenceValue = hollowStar;

            // Replace Header Reputation star icon with podium
            foreach (var img in menuCtrl.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (string.Equals(img.name, "Icon_RepStar", StringComparison.Ordinal))
                {
                    img.sprite = podium;
                    EditorUtility.SetDirty(img);
                }
            }

            // Profile cards: swap reputation star -> podium, add Badge_ProfileStars
            var profileContainersProp = menuSo.FindProperty("_profileCardContainers");
            if (profileContainersProp != null && profileContainersProp.isArray)
            {
                for (int i = 0; i < profileContainersProp.arraySize; i++)
                {
                    var cardGo = profileContainersProp.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                    if (cardGo == null) continue;

                    foreach (var img in cardGo.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    {
                        if (img.sprite == filledStar &&
                            (!img.name.Contains("Star", StringComparison.OrdinalIgnoreCase) ||
                             img.name.IndexOf("Rep", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            img.sprite = podium;
                            EditorUtility.SetDirty(img);
                        }
                    }

                    Transform oldBadge = cardGo.transform.Find("Badge_ProfileStars");
                    if (oldBadge != null) UnityEngine.Object.DestroyImmediate(oldBadge.gameObject);

                    TMPro.TMP_Text balanceTmp = FindDescendantTransform(cardGo.transform, $"Text_ProfileBalance_{i}")?.GetComponent<TMPro.TMP_Text>();

                    var badgeGo = new GameObject("Badge_ProfileStars", typeof(RectTransform));
                    badgeGo.transform.SetParent(cardGo.transform, false);
                    var badgeRt = badgeGo.GetComponent<RectTransform>();
                    badgeRt.anchorMin = Vector2.zero;
                    badgeRt.anchorMax = Vector2.zero;
                    badgeRt.pivot = Vector2.zero;
                    badgeRt.anchoredPosition = new Vector2(400f, 13f);
                    badgeRt.sizeDelta = new Vector2(110f, 26f);

                    CreateAchIconImage(
                        badgeGo.transform, "Icon_ProfileStars", filledStar, amber,
                        Vector2.zero, Vector2.zero, Vector2.zero,
                        new Vector2(0f, 3f), new Vector2(18f, 18f));

                    var starsLabelGo = new GameObject("Text_ProfileStars", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                    starsLabelGo.transform.SetParent(badgeGo.transform, false);
                    var starsLabelRt = starsLabelGo.GetComponent<RectTransform>();
                    starsLabelRt.anchorMin = Vector2.zero;
                    starsLabelRt.anchorMax = Vector2.zero;
                    starsLabelRt.pivot = Vector2.zero;
                    starsLabelRt.anchoredPosition = new Vector2(22f, 0f);
                    starsLabelRt.sizeDelta = new Vector2(88f, 26f);

                    var starsTmp = starsLabelGo.GetComponent<TMPro.TextMeshProUGUI>();
                    if (balanceTmp != null)
                    {
                        starsTmp.font = balanceTmp.font;
                        starsTmp.fontSize = balanceTmp.fontSize;
                        starsTmp.fontStyle = balanceTmp.fontStyle;
                        starsTmp.color = balanceTmp.color;
                    }
                    else
                    {
                        if (theme != null && theme.GetFont(CampusBusDriver.Runtime.UI.TextRole.Body) != null)
                            starsTmp.font = theme.GetFont(CampusBusDriver.Runtime.UI.TextRole.Body);
                        starsTmp.fontSize = 18f;
                        starsTmp.fontStyle = TMPro.FontStyles.Bold;
                        starsTmp.color = textOnDark;
                    }
                    starsTmp.text = "0";
                    starsTmp.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                    starsTmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    starsTmp.overflowMode = TMPro.TextOverflowModes.Overflow;
                    starsTmp.raycastTarget = false;
                }
            }

            // Weekly calendar tiles: place Row_WeekStars below day code (LUN..VIE) and above day number
            var weekButtonsProp = menuSo.FindProperty("_calendarDayButtons");
            if (weekButtonsProp != null && weekButtonsProp.isArray)
            {
                for (int i = 0; i < weekButtonsProp.arraySize; i++)
                {
                    var btn = weekButtonsProp.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.UI.Button;
                    if (btn == null) continue;

                    Transform dayNumberTr = btn.transform.Find("Text_DayNumber");
                    if (dayNumberTr != null)
                    {
                        RectTransform numRt = dayNumberTr.GetComponent<RectTransform>();
                        if (numRt != null)
                        {
                            numRt.anchoredPosition = new Vector2(numRt.anchoredPosition.x, -10f);
                            EditorUtility.SetDirty(numRt);
                        }
                    }

                    Transform oldRow = btn.transform.Find("Row_WeekStars");
                    if (oldRow != null) UnityEngine.Object.DestroyImmediate(oldRow.gameObject);

                    var rowGo = new GameObject("Row_WeekStars", typeof(RectTransform));
                    rowGo.transform.SetParent(btn.transform, false);
                    var rowRt = rowGo.GetComponent<RectTransform>();
                    rowRt.anchorMin = new Vector2(0.5f, 1f);
                    rowRt.anchorMax = new Vector2(0.5f, 1f);
                    rowRt.pivot = new Vector2(0.5f, 1f);
                    rowRt.anchoredPosition = new Vector2(0f, -33f);
                    rowRt.sizeDelta = new Vector2(46f, 13f);

                    for (int s = 0; s < 3; s++)
                    {
                        CreateAchIconImage(
                            rowGo.transform, $"Icon_WeekStar_{s}", hollowStar != null ? hollowStar : filledStar, grey,
                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2((s - 1) * 14f, 0f), new Vector2(12f, 12f));
                    }
                }
            }

            // Annual calendar cells: add Row_AnnualStars (3 tiny stars at bottom)
            var annualContainersProp = menuSo.FindProperty("_annualDayCellContainers");
            if (annualContainersProp != null && annualContainersProp.isArray)
            {
                for (int i = 0; i < annualContainersProp.arraySize; i++)
                {
                    var cellGo = annualContainersProp.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                    if (cellGo == null) continue;

                    Transform oldRow = cellGo.transform.Find("Row_AnnualStars");
                    if (oldRow != null) UnityEngine.Object.DestroyImmediate(oldRow.gameObject);

                    var rowGo = new GameObject("Row_AnnualStars", typeof(RectTransform));
                    rowGo.transform.SetParent(cellGo.transform, false);
                    var rowRt = rowGo.GetComponent<RectTransform>();
                    rowRt.anchorMin = new Vector2(0.5f, 0f);
                    rowRt.anchorMax = new Vector2(0.5f, 0f);
                    rowRt.pivot = new Vector2(0.5f, 0f);
                    rowRt.anchoredPosition = new Vector2(0f, 3f);
                    rowRt.sizeDelta = new Vector2(36f, 10f);

                    for (int s = 0; s < 3; s++)
                    {
                        CreateAchIconImage(
                            rowGo.transform, $"Icon_AnnualStar_{s}", hollowStar != null ? hollowStar : filledStar, grey,
                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2((s - 1) * 11f, 0f), new Vector2(9f, 9f));
                    }
                }
            }

            // Stats modal: replace reputation star icon with podium & add Card_Stat_TotalStars
            var statsModalTr = FindDescendantTransform(menuCtrl.transform, "Panel_StatsModal");
            if (statsModalTr != null)
            {
                foreach (var img in statsModalTr.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (img.sprite == filledStar && img.name.IndexOf("Star", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!img.transform.parent.name.Equals("Card_Stat_TotalStars", StringComparison.Ordinal))
                        {
                            img.sprite = podium;
                            EditorUtility.SetDirty(img);
                        }
                    }
                }

                var abandonedValueProp = menuSo.FindProperty("_statAbandonedValueText");
                var abandonedTmp = abandonedValueProp != null ? abandonedValueProp.objectReferenceValue as TMPro.TMP_Text : null;
                Transform abandonedCard = abandonedTmp != null ? abandonedTmp.transform.parent : null;
                if (abandonedCard != null && abandonedCard.parent != null)
                {
                    Transform existingTotalStarsCard = abandonedCard.parent.Find("Card_Stat_TotalStars");
                    if (existingTotalStarsCard != null) UnityEngine.Object.DestroyImmediate(existingTotalStarsCard.gameObject);

                    var totalStarsCard = UnityEngine.Object.Instantiate(abandonedCard.gameObject, abandonedCard.parent);
                    totalStarsCard.name = "Card_Stat_TotalStars";

                    TMPro.TMP_Text newValueTmp = null;
                    foreach (var tmp in totalStarsCard.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    {
                        if (string.Equals(tmp.name, abandonedTmp.name, StringComparison.Ordinal))
                        {
                            tmp.name = "Text_StatTotalStarsValue";
                            tmp.text = "0";
                            tmp.color = amber;
                            newValueTmp = tmp;
                        }
                        else if (tmp.text.IndexOf("ABANDON", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            tmp.text = "ESTRELLAS TOTALES";
                        }
                    }

                    foreach (var img in totalStarsCard.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    {
                        if (img.gameObject != totalStarsCard && img.sprite != null)
                        {
                            img.sprite = filledStar;
                            img.color = amber;
                        }
                    }

                    var totalStarsValueProp = menuSo.FindProperty("_statTotalStarsValueText");
                    if (totalStarsValueProp != null && newValueTmp != null)
                    {
                        totalStarsValueProp.objectReferenceValue = newValueTmp;
                    }
                }
            }

            menuSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menuCtrl);
            EditorSceneManager.SaveScene(menuScene);

            return "OK: Star rating UI configured in CaceresCampusIntegrated.unity and MainMenuScene.unity.";
        }

        private static Transform FindDescendantTransform(Transform root, string targetName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, targetName, StringComparison.Ordinal)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDescendantTransform(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        public static string EnsureShiftFeaturesHelpCardInScene(string argsJson = null)
        {
            var scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            var helpController = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.HelpPanelController>(FindObjectsInactive.Include);
            if (helpController == null) return "ERROR: HelpPanelController not found in scene.";

            Transform mechanicsTf = null;
            foreach (var t in helpController.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Card_HelpMechanics")
                {
                    mechanicsTf = t;
                    break;
                }
            }

            if (mechanicsTf == null || mechanicsTf.parent == null)
                return "ERROR: Card_HelpMechanics not found under HelpPanelController.";

            var pm = UnityEngine.Object.FindFirstObjectByType<CampusBusDriver.Runtime.UI.PauseMenuController>(FindObjectsInactive.Include);
            var theme = pm != null ? pm.Theme : CampusBusDriver.Runtime.UI.CampusUiThemeAsset.Resolve(null);

            CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder.EnsureShiftFeaturesHelpCard(mechanicsTf.parent, theme);

            EditorUtility.SetDirty(mechanicsTf.parent.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return "OK: EnsureShiftFeaturesHelpCardInScene applied and saved CaceresCampusIntegrated.unity.";
        }

        private static void SetRectTopCenter(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static void ApplyPaperOutlineButtonStyle(
            GameObject btnGo, string labelText, CampusBusDriver.Runtime.UI.LabelTone tone, CampusBusDriver.Runtime.UI.CampusUiThemeAsset theme)
        {
            if (btnGo == null) return;
            Color accent = theme.GetLabelColor(tone);
            var themedBtn = btnGo.GetComponent<CampusBusDriver.Runtime.UI.Components.ThemedButton>();
            if (themedBtn != null) UnityEngine.Object.DestroyImmediate(themedBtn);

            Transform iconTf = btnGo.transform.Find("Icon");
            if (iconTf != null) UnityEngine.Object.DestroyImmediate(iconTf.gameObject);

            Sprite skin = theme.OutlineButtonSkin != null ? theme.OutlineButtonSkin : theme.ButtonSkin;
            var img = btnGo.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                CampusBusDriver.Runtime.UI.CampusUiTheme.ApplyImageSkin(
                    img, skin, Color.white, skin != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
            }

            CampusBusDriver.Runtime.UI.CampusUiTheme.ApplyBorder(btnGo, accent, 2f);

            var btn = btnGo.GetComponent<UnityEngine.UI.Button>();
            if (btn != null)
            {
                btn.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                var cb = btn.colors;
                cb.normalColor = accent;
                cb.highlightedColor = Color.Lerp(accent, Color.white, 0.22f);
                cb.pressedColor = Color.Lerp(accent, Color.black, 0.20f);
                cb.selectedColor = accent;
                cb.disabledColor = theme.OffDutyGrey;
                cb.colorMultiplier = 1f;
                cb.fadeDuration = theme.HoverTransitionSeconds;
                btn.colors = cb;
            }

            if (theme != null)
            {
                var hoverAnim = btnGo.GetComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>()
                    ?? btnGo.AddComponent<CampusBusDriver.Runtime.UI.Components.UiButtonHoverAnimator>();
                hoverAnim.Configure(theme);
            }

            var themedLabel = btnGo.GetComponentInChildren<CampusBusDriver.Runtime.UI.Components.ThemedLabel>(true);
            if (themedLabel != null)
            {
                themedLabel.Configure(theme, CampusBusDriver.Runtime.UI.TextRole.Label, tone);
                EditorUtility.SetDirty(themedLabel);
            }

            var tmp = btnGo.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = labelText;
                tmp.color = accent;
            }
        }

        private static TMPro.TextMeshProUGUI CreatePauseText(
            Transform parent, string name, string text, Vector2 anchoredPos, Vector2 size,
            float fontSize, TMPro.TextAlignmentOptions alignment, TMPro.TMP_FontAsset font, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var tmp = go.GetComponent<TMPro.TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static string CleanUnusedAudioPackAssets(string argsJson = null)
        {
            var roots = new List<string>();
            foreach (string g in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
                roots.Add(AssetDatabase.GUIDToAssetPath(g));
            foreach (string g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
                roots.Add(AssetDatabase.GUIDToAssetPath(g));
            roots.Add("Assets/UI/Theme/CampusUiTheme.asset");

            var depSet = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true), StringComparer.OrdinalIgnoreCase);

            int deletedFiles = 0;
            int deletedFolders = 0;
            string[] targetFolders =
            {
                "Assets/Imported/Audio/Vehicle_Essentials",
                "Assets/Imported/Audio/Free UI Click Sound Effects Pack"
            };

            foreach (string rootFolder in targetFolders)
            {
                if (!AssetDatabase.IsValidFolder(rootFolder)) continue;

                string[] allGuids = AssetDatabase.FindAssets("", new[] { rootFolder });
                var paths = new List<string>();
                foreach (string g in allGuids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (!AssetDatabase.IsValidFolder(p)) paths.Add(p);
                }

                foreach (string p in paths)
                {
                    if (!depSet.Contains(p) && AssetDatabase.DeleteAsset(p))
                    {
                        deletedFiles++;
                    }
                }

                // Eliminar carpetas vacías de abajo hacia arriba
                var folders = new List<string>();
                CollectSubfoldersBottomUp(rootFolder, folders);
                foreach (string f in folders)
                {
                    if (f == rootFolder) continue;
                    string[] remaining = AssetDatabase.FindAssets("", new[] { f });
                    if (remaining.Length == 0 && AssetDatabase.DeleteAsset(f))
                    {
                        deletedFolders++;
                    }
                }
            }

            AssetDatabase.Refresh();
            return $"{{\"status\":\"success\",\"deletedFiles\":{deletedFiles},\"deletedFolders\":{deletedFolders}}}";
        }

        private static void CollectSubfoldersBottomUp(string folder, List<string> result)
        {
            foreach (string sub in AssetDatabase.GetSubFolders(folder))
            {
                CollectSubfoldersBottomUp(sub, result);
            }
            result.Add(folder);
        }

        public static string AssignUiClickAudio(string argsJson = null)
        {
            AudioClip clickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Free UI Click Sound Effects Pack/AUDIO/Button/SFX_UI_Button_Organic_Plastic_Thin_Generic_4.wav");
            AudioClip pauseOpenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Free UI Click Sound Effects Pack/AUDIO/Pop/SFX_UI_Click_Organic_Pop_Thin_Generic_2.wav");
            AudioClip clockAlarmClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UI/reloj-alarma.mp3");
            AudioClip clockTickTockClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UI/tictac.mp3");
            AudioClip menuMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Cyberleaf Music - Casual Soldiers/CasualSoldiers_INGAME.wav");
            AudioClip shiftMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Racing Music Pack/Fast is fast.wav");
            AudioClip eveningShiftMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Synthwave Retrowave Music Pack/Audio/02 - Synthwave.wav");
            if (clickClip == null || pauseOpenClip == null || clockAlarmClip == null || clockTickTockClip == null || menuMusicClip == null || shiftMusicClip == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontro alguno de los clips de UI.\"}";
            }

            var theme = AssetDatabase.LoadAssetAtPath<CampusBusDriver.Runtime.UI.CampusUiThemeAsset>("Assets/UI/Theme/CampusUiTheme.asset");
            if (theme == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontro CampusUiTheme.asset.\"}";
            }

            SerializedObject themeSo = new SerializedObject(theme);
            themeSo.FindProperty("buttonClickClip").objectReferenceValue = clickClip;
            themeSo.FindProperty("buttonClickVolume").floatValue = 0.55f;
            themeSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();

            int themedUpdated = 0;
            foreach (string sPath in new[] { "Assets/Scenes/MainMenuScene.unity", IntegratedScenePath })
            {
                Scene s = EditorSceneManager.OpenScene(sPath, OpenSceneMode.Single);
                bool dirty = false;

                var themedButtons = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.UI.Components.ThemedButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var tb in themedButtons)
                {
                    SerializedObject tbSo = new SerializedObject(tb);
                    tbSo.FindProperty("_clickClip").objectReferenceValue = clickClip;
                    tbSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(tb);
                    themedUpdated++;
                    dirty = true;
                }

                var menus = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.UI.MainMenuUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var m in menus)
                {
                    SerializedObject mSo = new SerializedObject(m);
                    var tp = mSo.FindProperty("_theme");
                    if (tp != null && tp.objectReferenceValue == null)
                    {
                        tp.objectReferenceValue = theme;
                    }
                    mSo.FindProperty("_menuMusicClip").objectReferenceValue = menuMusicClip;
                    mSo.FindProperty("_menuMusicVolume").floatValue = 0.35f;
                    mSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(m);
                    dirty = true;
                }

                var pauses = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.UI.PauseMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var p in pauses)
                {
                    SerializedObject pSo = new SerializedObject(p);
                    var tp = pSo.FindProperty("_theme");
                    if (tp != null && tp.objectReferenceValue == null)
                    {
                        tp.objectReferenceValue = theme;
                    }
                    pSo.FindProperty("_pauseOpenClip").objectReferenceValue = pauseOpenClip;
                    pSo.FindProperty("_clockAlarmClip"); // no-op check
                    pSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(p);
                    dirty = true;
                }

                var huds = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.UI.DrivingHUDController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var hud in huds)
                {
                    SerializedObject hSo = new SerializedObject(hud);
                    hSo.FindProperty("_clockAlarmClip").objectReferenceValue = clockAlarmClip;
                    hSo.FindProperty("_clockTickTockClip").objectReferenceValue = clockTickTockClip;
                    hSo.FindProperty("_clockAlarmVolume").floatValue = 0.45f;
                    hSo.FindProperty("_clockTickTockVolume").floatValue = 0.95f;

                    var paClipsProp = hSo.FindProperty("_nextStopAnnouncementClips");
                    paClipsProp.arraySize = 22;
                    for (int idx = 0; idx < 22; idx++)
                    {
                        string paPath = $"Assets/Audio/UI/PA/pa-LC-{idx + 1:D2}.mp3";
                        AudioClip paClip = AssetDatabase.LoadAssetAtPath<AudioClip>(paPath);
                        paClipsProp.GetArrayElementAtIndex(idx).objectReferenceValue = paClip;
                    }
                    hSo.FindProperty("_nextStopAnnouncementVolume").floatValue = 0.65f;

                    hSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hud);
                    dirty = true;
                }

                var sessions = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Session.ShiftSessionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var session in sessions)
                {
                    SerializedObject sSo = new SerializedObject(session);
                    sSo.FindProperty("_shiftMusicClip").objectReferenceValue = shiftMusicClip;
                    sSo.FindProperty("_eveningShiftMusicClip").objectReferenceValue = eveningShiftMusicClip;
                    sSo.FindProperty("_shiftMusicVolume").floatValue = 0.32f;
                    sSo.FindProperty("_eveningShiftMusicVolume").floatValue = 0.32f;
                    sSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(session);
                    dirty = true;
                }

                if (dirty)
                {
                    EditorSceneManager.MarkSceneDirty(s);
                    EditorSceneManager.SaveScene(s, s.path);
                }
            }

            return $"{{\"status\":\"success\",\"themedButtonsUpdated\":{themedUpdated}}}";
        }

        public static string UpdateEveningMusicAndTickTockAudio(string argsJson = null)
        {
            const string oldTickPath = "Assets/Audio/UI/reloj-tic-tac.mp3";
            const string newTickPath = "Assets/Audio/UI/tictac.mp3";
            const string eveningMusicPath = "Assets/Imported/Audio/Synthwave Retrowave Music Pack/Audio/02 - Synthwave.wav";

            AudioClip newTickClip = AssetDatabase.LoadAssetAtPath<AudioClip>(newTickPath);
            if (newTickClip == null) return $"ERROR: AudioClip not found at {newTickPath}";

            AudioClip eveningMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(eveningMusicPath);
            if (eveningMusicClip == null) return $"ERROR: AudioClip not found at {eveningMusicPath}";

            var scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            int updatedHuds = 0;
            int updatedSessions = 0;

            foreach (var hud in UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.UI.DrivingHUDController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SerializedObject hSo = new SerializedObject(hud);
                hSo.FindProperty("_clockTickTockClip").objectReferenceValue = newTickClip;
                hSo.FindProperty("_clockTickTockVolume").floatValue = 0.95f;
                hSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hud);
                updatedHuds++;
            }

            foreach (var session in UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Session.ShiftSessionController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SerializedObject sSo = new SerializedObject(session);
                sSo.FindProperty("_eveningShiftMusicClip").objectReferenceValue = eveningMusicClip;
                sSo.FindProperty("_eveningShiftMusicVolume").floatValue = 0.32f;
                sSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(session);
                updatedSessions++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            bool deletedOld = AssetDatabase.LoadAssetAtPath<AudioClip>(oldTickPath) != null && AssetDatabase.DeleteAsset(oldTickPath);
            AssetDatabase.SaveAssets();

            return $"OK: updatedHuds={updatedHuds}, updatedSessions={updatedSessions}, deletedOldTick={deletedOld}";
        }

        public static string AssignBusAudioClips(string argsJson = null)
        {
            AudioClip horn = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Vehicle_Essentials/Vehicle_Car/Vehicle_Car_Horns/Vehicle_Car_Horn_Interior.wav");
            AudioClip idle = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Vehicle_Essentials/Vehicle_Van/Vehicle_Van_Engine/Vehicle_Van_Idle_Exterior_Front_Loop_01.wav");
            AudioClip drive = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Vehicle_Essentials/Vehicle_Van/Vehicle_Van_Drive/Vehicle_Van_Drive_Exterior_Loop_01.wav");
            AudioClip crashSlow = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/bus-crash-slow.mp3");
            AudioClip crashFast = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/bus-crash-fast.mp3");
            AudioClip doorClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/open-close-doors.mp3");
            AudioClip doorCloseLatch = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Audio/Vehicle_Essentials/Vehicle_Car/Vehicle_Car_Doors/Vehicle_Car_Door_Closing_Exterior_01.wav");
            AudioClip boardClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/bus-audio-check.mp3");
            AudioClip runOverClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/atropello.mp3");
            AudioClip maleScream = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/male-scream.mp3");
            AudioClip femaleScream = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/female-scream.mp3");
            AudioClip skidClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/derrape.mp3");
            AudioClip handbrakeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/hand-brake.mp3");
            if (horn == null || idle == null || drive == null || crashSlow == null || crashFast == null || doorClip == null || doorCloseLatch == null || boardClip == null || runOverClip == null || maleScream == null || femaleScream == null || skidClip == null || handbrakeClip == null)
            {
                return "{\"status\":\"error\",\"message\":\"Falta alguno de los AudioClip requeridos.\"}";
            }

            int sceneCount = 0;
            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            if (scene.IsValid() && scene.isLoaded)
            {
                var buses = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Bus.BusController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var bus in buses)
                {
                    SerializedObject so = new SerializedObject(bus);
                    so.FindProperty("_hornClip").objectReferenceValue = horn;
                    so.FindProperty("_engineIdleClip").objectReferenceValue = idle;
                    so.FindProperty("_engineDriveClip").objectReferenceValue = drive;
                    so.FindProperty("_engineVolume").floatValue = 0.85f;
                    so.FindProperty("_brakeSkidClip").objectReferenceValue = skidClip;
                    so.FindProperty("_handbrakeStopClip").objectReferenceValue = handbrakeClip;
                    so.FindProperty("_brakeSkidVolume").floatValue = 1.0f;
                    so.FindProperty("_handbrakeStopVolume").floatValue = 0.22f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(bus);
                    sceneCount++;

                    Transform turnRL = bus.transform.Find("TurnSignal_RL");
                    if (turnRL != null)
                    {
                        turnRL.localPosition = new Vector3(-0.84f, turnRL.localPosition.y, turnRL.localPosition.z);
                        turnRL.localScale = new Vector3(0.34f, turnRL.localScale.y, turnRL.localScale.z);
                        EditorUtility.SetDirty(turnRL);
                    }

                    Transform turnRR = bus.transform.Find("TurnSignal_RR");
                    if (turnRR != null)
                    {
                        turnRR.localPosition = new Vector3(0.84f, turnRR.localPosition.y, turnRR.localPosition.z);
                        turnRR.localScale = new Vector3(0.34f, turnRR.localScale.y, turnRR.localScale.z);
                        EditorUtility.SetDirty(turnRR);
                    }
                }

                var monitors = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Bus.BusCollisionMonitor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var mon in monitors)
                {
                    SerializedObject so = new SerializedObject(mon);
                    so.FindProperty("_crashSlowClip").objectReferenceValue = crashSlow;
                    so.FindProperty("_crashFastClip").objectReferenceValue = crashFast;
                    so.FindProperty("_crashVolume").floatValue = 0.72f;
                    so.FindProperty("_crashSlowVolume").floatValue = 0.28f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(mon);
                }

                var doors = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Bus.BusDoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var door in doors)
                {
                    SerializedObject so = new SerializedObject(door);
                    so.FindProperty("_doorClip").objectReferenceValue = doorClip;
                    so.FindProperty("_doorVolume").floatValue = 0.28f;
                    so.FindProperty("_doorCloseLatchClip").objectReferenceValue = doorCloseLatch;
                    so.FindProperty("_doorCloseLatchVolume").floatValue = 0.42f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(door);
                }

                var visualizers = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Passengers.StopPassengerVisualizer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var vis in visualizers)
                {
                    SerializedObject so = new SerializedObject(vis);
                    so.FindProperty("_passengerBoardClip").objectReferenceValue = boardClip;
                    so.FindProperty("_passengerBoardVolume").floatValue = 0.35f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(vis);
                }

                var sessions = UnityEngine.Object.FindObjectsByType<CampusBusDriver.Runtime.Session.ShiftSessionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var session in sessions)
                {
                    SerializedObject so = new SerializedObject(session);
                    so.FindProperty("_runOverClip").objectReferenceValue = runOverClip;
                    so.FindProperty("_maleScreamClip").objectReferenceValue = maleScream;
                    so.FindProperty("_femaleScreamClip").objectReferenceValue = femaleScream;
                    so.FindProperty("_runOverVolume").floatValue = 0.45f;
                    so.FindProperty("_screamVolume").floatValue = 0.38f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(session);
                }

                if (sceneCount > 0 || monitors.Length > 0 || doors.Length > 0 || visualizers.Length > 0 || sessions.Length > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene, scene.path);
                }
            }

            return $"{{\"status\":\"success\",\"sceneBusesUpdated\":{sceneCount}}}";
        }

        public static string CleanupUnusedAssetsAndGroupRootObjects(string argsJson = null)
        {
            // 1. Eliminar assets no utilizados de FastMesh
            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" });
            var scenePaths = new List<string>();
            foreach (string g in sceneGuids) scenePaths.Add(AssetDatabase.GUIDToAssetPath(g));
            var depSet = new HashSet<string>(AssetDatabase.GetDependencies(scenePaths.ToArray(), true), StringComparer.OrdinalIgnoreCase);

            string[] fastMeshCandidates =
            {
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence1.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence2.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence3.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence4.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence6.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence8.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence9.prefab",
                "Assets/Imported/Environment/FastMesh/Meshs/Park/Park-Fence1.fbx",
                "Assets/Imported/Environment/FastMesh/Meshs/Park/Park-Fence3.fbx",
                "Assets/Imported/Environment/FastMesh/Meshs/Park/Park-Fence4.fbx",
                "Assets/Imported/Environment/FastMesh/Meshs/Park/Park-Fence6.fbx",
                "Assets/Imported/Environment/FastMesh/Meshs/Park/Park-Fence8.fbx",
                "Assets/Imported/Environment/FastMesh/Meshs/Park/Park-Fence9.fbx",
                "Assets/Imported/Environment/FastMesh/Materials/Wood.mat"
            };

            int deletedFastMesh = 0;
            foreach (string p in fastMeshCandidates)
            {
                if (!depSet.Contains(p) && AssetDatabase.LoadMainAssetAtPath(p) != null)
                {
                    if (AssetDatabase.DeleteAsset(p)) deletedFastMesh++;
                }
            }

            // 2. Eliminar assets no utilizados de PolyRonin (solo conservar los usados por escenas)
            int deletedPolyRonin = 0;
            if (AssetDatabase.IsValidFolder("Assets/Imported/Environment/PolyRonin"))
            {
                string[] prGuids = AssetDatabase.FindAssets("", new[] { "Assets/Imported/Environment/PolyRonin" });
                foreach (string g in prGuids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (AssetDatabase.IsValidFolder(p)) continue;
                    if (!depSet.Contains(p))
                    {
                        if (AssetDatabase.DeleteAsset(p)) deletedPolyRonin++;
                    }
                }
            }

            AssetDatabase.Refresh();

            // 3. Agrupar objetos sueltos en la raiz de CaceresCampusIntegrated.unity
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject[] roots = scene.GetRootGameObjects();
            int movedCount = 0;

            Transform GetOrCreateGroup(string groupName)
            {
                GameObject g = GameObject.Find(groupName);
                if (g == null) g = new GameObject(groupName);
                return g.transform;
            }

            foreach (GameObject r in roots)
            {
                if (r == null) continue;
                string n = r.name;

                string targetGroup = null;
                if (n.StartsWith("Park-Table", StringComparison.OrdinalIgnoreCase))
                    targetGroup = "Park_Tables";
                else if (n.StartsWith("bush ", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Bush_", StringComparison.OrdinalIgnoreCase))
                    targetGroup = "Park_CanovasBushes";
                else if (n.StartsWith("grass ", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Grass_", StringComparison.OrdinalIgnoreCase) ||
                         n.StartsWith("pine ", StringComparison.OrdinalIgnoreCase) || n.StartsWith("tree ", StringComparison.OrdinalIgnoreCase) ||
                         n.StartsWith("Tree_", StringComparison.OrdinalIgnoreCase))
                    targetGroup = r.transform.position.x < -1000f ? "Park_WestIslandsVegetation" : "Park_LooseVegetation";
                else if (n.StartsWith("Park-Fence2", StringComparison.OrdinalIgnoreCase))
                    targetGroup = "Park_Fences2";
                else if (n.StartsWith("Park-Fence7", StringComparison.OrdinalIgnoreCase))
                    targetGroup = "Park_Fences7";
                else if (n.StartsWith("Logo_", StringComparison.OrdinalIgnoreCase))
                    targetGroup = "World_BuildingLogos";

                if (targetGroup != null)
                {
                    r.transform.SetParent(GetOrCreateGroup(targetGroup), true);
                    movedCount++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            int remainingRoots = scene.GetRootGameObjects().Length;
            return $"{{\"status\":\"success\",\"deletedFastMesh\":{deletedFastMesh},\"deletedPolyRonin\":{deletedPolyRonin},\"groupedObjects\":{movedCount},\"remainingRoots\":{remainingRoots}}}";
        }

        public static string ReplaceFence41WithLogo(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject fence = GameObject.Find("Park-Fence10_076 (41)");
            if (fence == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontro Park-Fence10_076 (41).\"}";
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(DiocesanoLogoTexPath);
            if (tex == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontro CD-DIOCESANO.jpg.\"}";
            }

            var rend = fence.GetComponentInChildren<Renderer>();
            Vector3 center = rend != null ? rend.bounds.center : fence.transform.position + Vector3.up * 1.7f;
            Vector3 horizFwd = new Vector3(fence.transform.forward.x, 0f, fence.transform.forward.z).normalized;
            if (horizFwd.sqrMagnitude < 0.001f) horizFwd = Vector3.forward;

            // Determinar que lado mira hacia el edificio (Areas:building) y cual hacia el exterior
            Vector3 outward = horizFwd;
            bool hitPlus = Physics.Raycast(center - horizFwd * 1.5f, horizFwd, out RaycastHit hPlus, 6f) &&
                           hPlus.collider.name.StartsWith("Areas:building", StringComparison.OrdinalIgnoreCase);
            bool hitMinus = Physics.Raycast(center + horizFwd * 1.5f, -horizFwd, out RaycastHit hMinus, 6f) &&
                            hMinus.collider.name.StartsWith("Areas:building", StringComparison.OrdinalIgnoreCase);

            if (hitPlus && !hitMinus)
            {
                outward = -horizFwd;
            }
            else if (hitMinus && !hitPlus)
            {
                outward = horizFwd;
            }

            // Crear o actualizar material URP con la textura del logo
            Material logoMat = AssetDatabase.LoadAssetAtPath<Material>(DiocesanoLogoMatPath);
            if (logoMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                logoMat = new Material(shader);
                AssetDatabase.CreateAsset(logoMat, DiocesanoLogoMatPath);
            }
            if (logoMat.HasProperty("_BaseMap")) logoMat.SetTexture("_BaseMap", tex);
            if (logoMat.HasProperty("_MainTex")) logoMat.SetTexture("_MainTex", tex);
            if (logoMat.HasProperty("_BaseColor")) logoMat.SetColor("_BaseColor", Color.white);
            if (logoMat.HasProperty("_Smoothness")) logoMat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(logoMat);
            AssetDatabase.SaveAssets();

            // Eliminar valla temporal y cualquier logo previo con el mismo nombre
            UnityEngine.Object.DestroyImmediate(fence);
            GameObject oldLogo = GameObject.Find("Logo_ColegioDiocesano");
            if (oldLogo != null)
            {
                UnityEngine.Object.DestroyImmediate(oldLogo);
            }

            float aspect = (float)tex.width / Mathf.Max(1, tex.height);
            const float logoHeight = 5.0f;
            float logoWidth = logoHeight * aspect; // 2.5m x 5.0m (respeta 512x1024)

            GameObject root = new GameObject("Logo_ColegioDiocesano");
            root.transform.position = center;
            // Quad mira hacia -forward; alineamos -forward con outward
            root.transform.rotation = Quaternion.LookRotation(-outward, Vector3.up);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "LogoFace";
            quad.transform.SetParent(root.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(logoWidth, logoHeight, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = logoMat;
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());

            GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "LogoBacking";
            backing.transform.SetParent(root.transform, false);
            backing.transform.localPosition = Vector3.zero;
            backing.transform.localRotation = Quaternion.identity;
            backing.transform.localScale = new Vector3(logoWidth + 0.12f, logoHeight + 0.12f, 0.08f);
            Material frameMat = GetOrCreateBrickMat("Assets/Materials/Environment/Mat_Logo_FrameDark.mat", new Color(0.18f, 0.18f, 0.20f, 1f));
            backing.GetComponent<Renderer>().sharedMaterial = frameMat;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            return $"{{\"status\":\"success\",\"width\":{logoWidth.ToString("F2", CultureInfo.InvariantCulture)},\"height\":{logoHeight.ToString("F2", CultureInfo.InvariantCulture)},\"outward\":\"({outward.x:F2},{outward.z:F2})\",\"hitPlus\":{hitPlus.ToString().ToLower()},\"hitMinus\":{hitMinus.ToString().ToLower()}}}";
        }

        public static string PopulateFence7CurveVegetation(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            // 1. Recopilar todos los puntos de Fence7_Curve y construir poligono cerrado
            var rawPts = new List<Vector2>();
            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var t in allTransforms)
            {
                if (t != null && t.name.StartsWith("Fence7_Curve", StringComparison.OrdinalIgnoreCase))
                {
                    rawPts.Add(new Vector2(t.position.x, t.position.z));
                }
            }

            if (rawPts.Count < 3)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontraron suficientes segmentos Fence7_Curve.\"}";
            }

            List<Vector2> poly = OrderLoopNearestNeighbor(rawPts);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in poly)
            {
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minZ) minZ = p.y;
                if (p.y > maxZ) maxZ = p.y;
            }

            // 2. Cargar prefabs de pinos, arboles, arbustos y hierba
            var pinePrefabs = LoadPrefabs(new[]
            {
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/pine tree 1 (4) Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/pine tree 2 (3) Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/pine tree 3 (1) Variant.prefab"
            });
            var treePrefabs = LoadPrefabs(new[]
            {
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 1 (1) Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 2 (1) Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 3 (2) Variant.prefab",
                "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_01.prefab",
                "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_02.prefab",
                "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Tree_03.prefab"
            });
            var bushPrefabs = LoadPrefabs(new[]
            {
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 1 Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 2 Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/berry bush 1 Variant.prefab",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/berry bush 2 Variant.prefab",
                "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_01.prefab",
                "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_02.prefab",
                "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_03.prefab"
            });
            var grassPrefabs = LoadPrefabs(GrassPrefabs);

            if (pinePrefabs.Count == 0 || treePrefabs.Count == 0 || bushPrefabs.Count == 0 || grassPrefabs.Count == 0)
            {
                return "{\"status\":\"error\",\"message\":\"Faltan prefabs de vegetacion.\"}";
            }

            // 3. Recopilar obstaculos existentes dentro de la zona (farolas, arboles, arbustos previos)
            GameObject vegRoot = GetOrCreateCleanRoot("Park_Fence7Curve_Vegetation");
            var existingAvoid = new List<Vector2>();
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                if (t.IsChildOf(vegRoot.transform)) continue;
                Vector3 p = t.position;
                if (p.x < minX - 5f || p.x > maxX + 5f || p.z < minZ - 5f || p.z > maxZ + 5f) continue;
                string n = t.name;
                if (n.StartsWith("Park-Lamp", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Caceres_Tree", StringComparison.OrdinalIgnoreCase) ||
                    n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    existingAvoid.Add(new Vector2(p.x, p.z));
                }
            }

            var rng = new System.Random(20261203);
            var placedTrunks = new List<Vector2>(existingAvoid);
            var placedBushes = new List<Vector2>();

            int pineCount = 0, treeCount = 0, bushCount = 0, grassCount = 0;

            // 4. Colocar arboles y pinos en cuadricula con jitter natural
            const float treeStep = 8.2f;
            for (float x = minX + 3.5f; x <= maxX - 3.5f; x += treeStep)
            {
                for (float z = minZ + 3.5f; z <= maxZ - 3.5f; z += treeStep)
                {
                    float jx = x + (float)(rng.NextDouble() * 4.4 - 2.2);
                    float jz = z + (float)(rng.NextDouble() * 4.4 - 2.2);
                    var pt = new Vector2(jx, jz);

                    if (!IsPointInPolygon(pt, poly)) continue;
                    if (MinDistToPolygonEdges(pt, poly) < 3.6f) continue;
                    if (IsTooClose(pt, placedTrunks, 6.8f)) continue;
                    if (!TrySampleGreenParkGround(jx, jz, out float gy)) continue;

                    bool placePine = rng.NextDouble() < 0.45;
                    GameObject prefab = placePine
                        ? pinePrefabs[rng.Next(pinePrefabs.Count)]
                        : treePrefabs[rng.Next(treePrefabs.Count)];

                    float scale = placePine
                        ? (float)(1.00 + rng.NextDouble() * 0.35)
                        : (float)(0.95 + rng.NextDouble() * 0.35);

                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, vegRoot.transform);
                    inst.name = placePine ? $"Fence7Park_Pine_{++pineCount:D3}" : $"Fence7Park_Tree_{++treeCount:D3}";
                    inst.transform.position = new Vector3(jx, gy, jz);
                    inst.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                    inst.transform.localScale = new Vector3(scale, scale, scale);

                    placedTrunks.Add(pt);
                }
            }

            // 5. Colocar arbustos en claros y bordes interiores
            const float bushStep = 4.8f;
            for (float x = minX + 2.0f; x <= maxX - 2.0f; x += bushStep)
            {
                for (float z = minZ + 2.0f; z <= maxZ - 2.0f; z += bushStep)
                {
                    if (rng.NextDouble() > 0.58) continue;
                    float jx = x + (float)(rng.NextDouble() * 2.6 - 1.3);
                    float jz = z + (float)(rng.NextDouble() * 2.6 - 1.3);
                    var pt = new Vector2(jx, jz);

                    if (!IsPointInPolygon(pt, poly)) continue;
                    if (MinDistToPolygonEdges(pt, poly) < 2.1f) continue;
                    if (IsTooClose(pt, placedTrunks, 2.8f)) continue;
                    if (IsTooClose(pt, placedBushes, 3.4f)) continue;
                    if (!TrySampleGreenParkGround(jx, jz, out float gy)) continue;

                    GameObject prefab = bushPrefabs[rng.Next(bushPrefabs.Count)];
                    float scale = (float)(0.85 + rng.NextDouble() * 0.40);

                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, vegRoot.transform);
                    inst.name = $"Fence7Park_Bush_{++bushCount:D3}";
                    inst.transform.position = new Vector3(jx, gy, jz);
                    inst.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                    inst.transform.localScale = new Vector3(scale, scale, scale);

                    placedBushes.Add(pt);
                }
            }

            // 6. Colocar mucha hierba densa cubriendo toda el area verde
            const float grassStep = 2.15f;
            for (float x = minX + 1.2f; x <= maxX - 1.2f; x += grassStep)
            {
                for (float z = minZ + 1.2f; z <= maxZ - 1.2f; z += grassStep)
                {
                    if (rng.NextDouble() > 0.88) continue;
                    float jx = x + (float)(rng.NextDouble() * 1.3 - 0.65);
                    float jz = z + (float)(rng.NextDouble() * 1.3 - 0.65);
                    var pt = new Vector2(jx, jz);

                    if (!IsPointInPolygon(pt, poly)) continue;
                    if (MinDistToPolygonEdges(pt, poly) < 1.2f) continue;
                    if (IsTooClose(pt, placedTrunks, 1.3f)) continue;
                    if (!TrySampleGreenParkGround(jx, jz, out float gy)) continue;

                    GameObject prefab = grassPrefabs[rng.Next(grassPrefabs.Count)];
                    float scale = (float)(0.95 + rng.NextDouble() * 0.50);

                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, vegRoot.transform);
                    inst.name = $"Fence7Park_Grass_{++grassCount:D4}";
                    inst.transform.position = new Vector3(jx, gy, jz);
                    inst.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                    inst.transform.localScale = new Vector3(scale, scale, scale);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);

            return $"{{\"status\":\"success\",\"trees\":{treeCount},\"pines\":{pineCount},\"bushes\":{bushCount},\"grass\":{grassCount}}}";
        }

        private static List<GameObject> LoadPrefabs(string[] paths)
        {
            var list = new List<GameObject>();
            foreach (string p in paths)
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) list.Add(go);
            }
            return list;
        }

        private static List<Vector2> OrderLoopNearestNeighbor(List<Vector2> pts)
        {
            var remaining = new List<Vector2>(pts);
            var ordered = new List<Vector2>(pts.Count);
            ordered.Add(remaining[0]);
            remaining.RemoveAt(0);
            while (remaining.Count > 0)
            {
                Vector2 cur = ordered[ordered.Count - 1];
                int bestIdx = 0;
                float bestDist = float.MaxValue;
                for (int i = 0; i < remaining.Count; i++)
                {
                    float d = (remaining[i] - cur).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestIdx = i;
                    }
                }
                ordered.Add(remaining[bestIdx]);
                remaining.RemoveAt(bestIdx);
            }
            return ordered;
        }

        private static bool IsPointInPolygon(Vector2 pt, List<Vector2> poly)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 pi = poly[i];
                Vector2 pj = poly[j];
                if (((pi.y > pt.y) != (pj.y > pt.y)) &&
                    (pt.x < (pj.x - pi.x) * (pt.y - pi.y) / (pj.y - pi.y + 1e-6f) + pi.x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static float MinDistToPolygonEdges(Vector2 pt, List<Vector2> poly)
        {
            float minSq = float.MaxValue;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[j];
                Vector2 b = poly[i];
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(pt - a, ab) / lenSq) : 0f;
                Vector2 proj = a + ab * t;
                float dSq = (pt - proj).sqrMagnitude;
                if (dSq < minSq) minSq = dSq;
            }
            return Mathf.Sqrt(minSq);
        }

        private static bool IsTooClose(Vector2 pt, List<Vector2> list, float minDist)
        {
            float minSq = minDist * minDist;
            for (int i = 0; i < list.Count; i++)
            {
                if ((pt - list[i]).sqrMagnitude < minSq) return true;
            }
            return false;
        }

        private static bool TrySampleGreenParkGround(float wx, float wz, out float groundY)
        {
            groundY = 0f;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(wx, 450f, wz), Vector3.down, 80f);
            float topGroundY = float.MinValue;
            string topName = "";
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.StartsWith("Ways:highway", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Areas:building", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Areas:leisure", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("EXPORT_GOOGLE_SAT_WM", StringComparison.OrdinalIgnoreCase))
                {
                    if (hits[i].point.y > topGroundY)
                    {
                        topGroundY = hits[i].point.y;
                        topName = n;
                    }
                }
            }

            if (topGroundY <= float.MinValue) return false;
            if (topName.StartsWith("Ways:highway", StringComparison.OrdinalIgnoreCase) ||
                topName.StartsWith("Areas:building", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            groundY = topGroundY;
            return true;
        }

        private static int CreateLowPolyBrickWall(
            Transform parent,
            string wallName,
            Vector2 start,
            Vector2 end,
            float refY,
            Material brickMat,
            Material capMat)
        {
            GameObject wallGo = new GameObject(wallName);
            wallGo.transform.SetParent(parent, false);

            Vector2 ab = end - start;
            float totalLen = ab.magnitude;
            Vector2 dir2 = ab / totalLen;
            Vector3 dir3 = new Vector3(dir2.x, 0f, dir2.y);

            const float maxSegLen = 8.0f;
            int segCount = Mathf.Max(1, Mathf.CeilToInt(totalLen / maxSegLen));
            float segLen = totalLen / segCount;

            const float wallHeight = 1.40f;
            const float wallThick = 0.55f;
            const float pillarSize = 0.78f;
            const float pillarHeight = 1.58f;

            // Pilares en cada unión (0..segCount)
            for (int i = 0; i <= segCount; i++)
            {
                Vector2 p = Vector2.Lerp(start, end, (float)i / segCount);
                float y = SampleTerrainExcludingCubes(p.x, p.y, refY);
                Quaternion rot = Quaternion.LookRotation(dir3, Vector3.up);

                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = $"Pillar_{i + 1:D2}";
                pillar.transform.SetParent(wallGo.transform, false);
                pillar.transform.position = new Vector3(p.x, y + pillarHeight * 0.5f, p.y);
                pillar.transform.rotation = rot;
                pillar.transform.localScale = new Vector3(pillarSize, pillarHeight, pillarSize);
                pillar.GetComponent<Renderer>().sharedMaterial = brickMat;

                GameObject pCap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pCap.name = $"PillarCap_{i + 1:D2}";
                pCap.transform.SetParent(wallGo.transform, false);
                pCap.transform.position = new Vector3(p.x, y + pillarHeight + 0.07f, p.y);
                pCap.transform.rotation = rot;
                pCap.transform.localScale = new Vector3(pillarSize + 0.12f, 0.14f, pillarSize + 0.12f);
                pCap.GetComponent<Renderer>().sharedMaterial = capMat;
                UnityEngine.Object.DestroyImmediate(pCap.GetComponent<Collider>());
            }

            // Tramos de muro entre pilares
            for (int i = 0; i < segCount; i++)
            {
                Vector2 a = Vector2.Lerp(start, end, (float)i / segCount);
                Vector2 b = Vector2.Lerp(start, end, (float)(i + 1) / segCount);
                Vector2 mid = (a + b) * 0.5f;

                float ya = SampleTerrainExcludingCubes(a.x, a.y, refY);
                float yb = SampleTerrainExcludingCubes(b.x, b.y, refY);
                float yMid = (ya + yb) * 0.5f;

                Vector3 delta = new Vector3(b.x - a.x, yb - ya, b.y - a.y);
                float span = delta.magnitude;
                Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = $"WallSeg_{i + 1:D2}";
                body.transform.SetParent(wallGo.transform, false);
                body.transform.position = new Vector3(mid.x, yMid + wallHeight * 0.5f, mid.y);
                body.transform.rotation = rot;
                body.transform.localScale = new Vector3(wallThick, wallHeight, span);
                body.GetComponent<Renderer>().sharedMaterial = brickMat;

                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = $"WallCap_{i + 1:D2}";
                cap.transform.SetParent(wallGo.transform, false);
                cap.transform.position = new Vector3(mid.x, yMid + wallHeight + 0.06f, mid.y);
                cap.transform.rotation = rot;
                cap.transform.localScale = new Vector3(wallThick + 0.10f, 0.12f, span);
                cap.GetComponent<Renderer>().sharedMaterial = capMat;
                UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
            }

            return segCount;
        }

        private static float SampleTerrainExcludingCubes(float wx, float wz, float fallbackY)
        {
            Vector3 o = new Vector3(wx, fallbackY + 25f, wz);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 60f);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.StartsWith("Cube", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Wall", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Pillar", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
            return bestY > float.MinValue ? bestY : fallbackY;
        }

        private static Material GetOrCreateBrickMat(string assetPath, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        public static string RestoreZone3Trees(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Tree2PrefabPath);
            if (treePrefab == null) return "{\"status\":\"error\",\"message\":\"Falta tree 2 (1) Variant.prefab.\"}";

            // Verificar si ya existen los árboles del usuario en RoadGap_Green_03
            if (GameObject.Find("tree 2 (1) Variant (4)") != null)
            {
                return "{\"status\":\"already_present\",\"restored\":0}";
            }

            Vector3[] zone3Positions =
            {
                new Vector3(-2027.96f, 367.38f, -308.53f),
                new Vector3(-2026.02f, 367.49f, -303.31f),
                new Vector3(-2039.25f, 367.32f, -305.32f),
                new Vector3(-2037.30f, 367.43f, -300.10f),
                new Vector3(-2050.60f, 367.07f, -302.00f),
                new Vector3(-2048.66f, 367.18f, -296.78f),
                new Vector3(-2063.40f, 366.72f, -298.20f),
                new Vector3(-2061.46f, 366.83f, -292.98f),
                new Vector3(-2077.15f, 366.37f, -294.62f),
                new Vector3(-2075.20f, 366.48f, -289.40f),
                new Vector3(-2091.05f, 366.37f, -290.62f),
                new Vector3(-2089.10f, 366.48f, -285.40f),
                new Vector3(-2104.90f, 366.37f, -286.60f),
                new Vector3(-2102.96f, 366.48f, -281.38f),
                new Vector3(-2119.85f, 366.37f, -282.32f),
                new Vector3(-2117.90f, 366.48f, -277.10f)
            };

            GameObject root = GetOrCreateCleanRoot("Park_RoadGapZone3Trees");
            for (int i = 0; i < zone3Positions.Length; i++)
            {
                GameObject go = PrefabUtility.InstantiatePrefab(treePrefab, root.transform) as GameObject;
                go.name = $"RoadGap_Green_03_Tree_{i + 1:D2}";
                go.transform.position = zone3Positions[i];
                go.transform.rotation = Quaternion.identity;
                go.transform.localScale = new Vector3(0.36f, 0.36f, 0.36f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return $"{{\"status\":\"success\",\"restored\":{zone3Positions.Length}}}";
        }

        public static string PopulatePalmAndBushZones2And7(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            GameObject palmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Palm7PrefabPath);
            GameObject bushPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bush2PrefabPath);
            if (palmPrefab == null || bushPrefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"Falta Palm7.prefab o bush 2 Variant.prefab.\"}";
            }

            // Recopilar palmeras ya existentes para evitar solapamientos
            List<Vector2> existingPalms = new List<Vector2>();
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    existingPalms.Add(new Vector2(r.transform.position.x, r.transform.position.z));
                }
            }

            GameObject root = GetOrCreateCleanRoot("Park_PalmAndBushZones");
            string[] targetZones = { "RoadGap_Green_02", "RoadGap_Green_07" };
            int palmsAdded = 0;
            int bushesAdded = 0;

            foreach (string zn in targetZones)
            {
                GameObject zoneGo = GameObject.Find(zn);
                if (zoneGo == null ||
                    !zoneGo.TryGetComponent<MeshFilter>(out var mf) ||
                    mf.sharedMesh == null ||
                    !zoneGo.TryGetComponent<MeshCollider>(out var zoneCol))
                {
                    continue;
                }

                // Calcular eje principal (largo) de la zona en XZ
                Vector3[] verts = mf.sharedMesh.vertices;
                Vector2 centroid = Vector2.zero;
                for (int i = 0; i < verts.Length; i++)
                {
                    centroid += new Vector2(verts[i].x, verts[i].z);
                }
                centroid /= Mathf.Max(1, verts.Length);

                Vector2 longAxis = ComputePrincipalAxisXZ(verts, centroid);
                Vector2 perpAxis = new Vector2(-longAxis.y, longAxis.x);

                float minProj = float.MaxValue;
                float maxProj = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    float proj = Vector2.Dot(new Vector2(verts[i].x, verts[i].z) - centroid, longAxis);
                    if (proj < minProj) minProj = proj;
                    if (proj > maxProj) maxProj = proj;
                }

                const float stepAlong = 8.5f;
                const float halfPairWidth = 2.9f;
                int pairIdx = 0;

                for (float d = minProj + 5.0f; d <= maxProj - 5.0f; d += stepAlong)
                {
                    // Encontrar el centro transversal válido en esta sección d
                    Vector2 sliceBase = centroid + longAxis * d;
                    if (!TryFindSliceCenter(zoneCol, sliceBase, perpAxis, out Vector2 sliceCenter))
                    {
                        continue;
                    }

                    Vector2 pA = sliceCenter - perpAxis * halfPairWidth;
                    Vector2 pB = sliceCenter + perpAxis * halfPairWidth;

                    bool okA = HitsZoneOnly(zoneCol, pA, out float yA) && HasMinDistance(pA, existingPalms, 3.5f);
                    bool okB = HitsZoneOnly(zoneCol, pB, out float yB) && HasMinDistance(pB, existingPalms, 3.5f);

                    bool isPalmPair = (pairIdx % 2 == 0);
                    GameObject pf = isPalmPair ? palmPrefab : bushPrefab;
                    Vector3 scl = isPalmPair ? new Vector3(1.49f, 1.49f, 1.49f) : Vector3.one;
                    float yaw = Mathf.Atan2(longAxis.x, longAxis.y) * Mathf.Rad2Deg;

                    if (okA)
                    {
                        string itemName = isPalmPair ? $"{zn}_Palm_{palmsAdded + 1:D3}" : $"{zn}_Bush_{bushesAdded + 1:D3}";
                        SpawnOnY(pf, root.transform, itemName, pA, yA, yaw, scl);
                        if (isPalmPair) palmsAdded++; else bushesAdded++;
                    }
                    if (okB)
                    {
                        string itemName = isPalmPair ? $"{zn}_Palm_{palmsAdded + 1:D3}" : $"{zn}_Bush_{bushesAdded + 1:D3}";
                        SpawnOnY(pf, root.transform, itemName, pB, yB, yaw, scl);
                        if (isPalmPair) palmsAdded++; else bushesAdded++;
                    }

                    if (okA || okB) pairIdx++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IntegratedScenePath);

            return $"{{\"status\":\"success\",\"palmsAdded\":{palmsAdded},\"bushesAdded\":{bushesAdded}}}";
        }

        private static Vector2 ComputePrincipalAxisXZ(Vector3[] verts, Vector2 centroid)
        {
            double xx = 0, xz = 0, zz = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                double dx = verts[i].x - centroid.x;
                double dz = verts[i].z - centroid.y;
                xx += dx * dx;
                xz += dx * dz;
                zz += dz * dz;
            }
            double trace = xx + zz;
            double det = xx * zz - xz * xz;
            double disc = Math.Sqrt(Math.Max(0.0, trace * trace * 0.25 - det));
            double lambda1 = trace * 0.5 + disc;
            Vector2 axis = Math.Abs(xz) > 1e-6
                ? new Vector2((float)(lambda1 - zz), (float)xz)
                : (xx >= zz ? Vector2.right : Vector2.up);
            return axis.normalized;
        }

        private static bool TryFindSliceCenter(MeshCollider zoneCol, Vector2 sliceBase, Vector2 perpAxis, out Vector2 center)
        {
            float sum = 0f;
            int count = 0;
            for (float s = -25f; s <= 25f; s += 1.5f)
            {
                Vector2 p = sliceBase + perpAxis * s;
                if (HitsZoneOnly(zoneCol, p, out _))
                {
                    sum += s;
                    count++;
                }
            }
            if (count == 0)
            {
                center = sliceBase;
                return false;
            }
            center = sliceBase + perpAxis * (sum / count);
            return true;
        }

        public static string InspectPalmAndBushPattern(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            List<GameObject> items = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal) ||
                    root.name.StartsWith("World_", StringComparison.Ordinal))
                {
                    continue;
                }

                Vector3 p = root.transform.position;
                if (p.x >= -1970f && p.x <= -1780f && p.z >= -320f && p.z <= 0f)
                {
                    if (root.name.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        root.name.IndexOf("bush", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        items.Add(root);
                    }
                }
            }

            sb.AppendLine($"Items in palm/bush zone: {items.Count}");
            foreach (GameObject go in items)
            {
                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  {0} | prefab={1} | pos=({2:F2},{3:F2},{4:F2}) | euler=({5:F1},{6:F1},{7:F1}) | scale=({8:F2},{9:F2},{10:F2})",
                    go.name, pp,
                    go.transform.position.x, go.transform.position.y, go.transform.position.z,
                    go.transform.eulerAngles.x, go.transform.eulerAngles.y, go.transform.eulerAngles.z,
                    go.transform.localScale.x, go.transform.localScale.y, go.transform.localScale.z));
            }

            return sb.ToString();
        }

        public static string PopulateRoadGapTreesAndGrass(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Tree2PrefabPath);
            if (treePrefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró tree 2 (1) Variant.prefab.\"}";
            }

            List<GameObject> grassList = new List<GameObject>();
            foreach (string gp in GrassPrefabs)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(gp);
                if (pf != null) grassList.Add(pf);
            }

            GameObject treeRoot = GetOrCreateCleanRoot("Park_RoadGapTrees");
            GameObject grassRoot = GetOrCreateCleanRoot("Park_RoadGapGrass");

            // Pares iniciales colocados por el usuario en RoadGap_Green_04, 05 y 06
            (string zoneName, Vector2 a0, Vector2 b0)[] incompleteZones =
            {
                ("RoadGap_Green_04", new Vector2(-2141.05f, -276.32f), new Vector2(-2139.10f, -271.10f)),
                ("RoadGap_Green_05", new Vector2(-2278.94f, -236.13f), new Vector2(-2277.00f, -230.91f)),
                ("RoadGap_Green_06", new Vector2(-2403.99f, -199.78f), new Vector2(-2402.05f, -194.56f))
            };

            Vector2 stepVec = new Vector2(-13.10f, 3.82f);
            Vector3 treeScale = new Vector3(0.36f, 0.36f, 0.36f);
            int treesAdded = 0;

            foreach (var (zoneName, a0, b0) in incompleteZones)
            {
                GameObject zoneGo = GameObject.Find(zoneName);
                if (zoneGo == null || !zoneGo.TryGetComponent<MeshCollider>(out var zoneCol)) continue;

                for (int k = 1; k <= 15; k++)
                {
                    Vector2 ak = a0 + stepVec * k;
                    Vector2 bk = b0 + stepVec * k;
                    if (!HitsZoneOnly(zoneCol, ak, out float ya) || !HitsZoneOnly(zoneCol, bk, out float yb))
                    {
                        break;
                    }

                    SpawnOnY(treePrefab, treeRoot.transform, $"{zoneName}_Tree_{treesAdded + 1:D3}", ak, ya, 0f, treeScale);
                    treesAdded++;
                    SpawnOnY(treePrefab, treeRoot.transform, $"{zoneName}_Tree_{treesAdded + 1:D3}", bk, yb, 0f, treeScale);
                    treesAdded++;
                }
            }

            // Añadir hierba en las 4 zonas de árboles (RoadGap_Green_03, 04, 05, 06)
            string[] grassZones = { "RoadGap_Green_03", "RoadGap_Green_04", "RoadGap_Green_05", "RoadGap_Green_06" };
            System.Random rng = new System.Random(20261203);
            int grassAdded = 0;

            foreach (string zn in grassZones)
            {
                GameObject zoneGo = GameObject.Find(zn);
                if (zoneGo == null || !zoneGo.TryGetComponent<MeshCollider>(out var zoneCol)) continue;

                Bounds b = zoneCol.bounds;
                List<Vector2> placed = new List<Vector2>();
                int attempts = 0;
                while (placed.Count < 85 && attempts < 1200)
                {
                    attempts++;
                    Vector2 p = new Vector2(
                        Mathf.Lerp(b.min.x, b.max.x, (float)rng.NextDouble()),
                        Mathf.Lerp(b.min.z, b.max.z, (float)rng.NextDouble()));

                    if (!HitsZoneOnly(zoneCol, p, out float y)) continue;
                    if (!HasMinDistance(p, placed, 3.6f)) continue;

                    GameObject gpf = grassList[rng.Next(grassList.Count)];
                    float yaw = (float)rng.NextDouble() * 360f;
                    float s = Mathf.Lerp(0.75f, 1.30f, (float)rng.NextDouble());
                    SpawnOnY(gpf, grassRoot.transform, $"{zn}_Grass_{grassAdded + 1:D3}", p, y, yaw, Vector3.one * s);
                    placed.Add(p);
                    grassAdded++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IntegratedScenePath);

            return $"{{\"status\":\"success\",\"treesAdded\":{treesAdded},\"grassAdded\":{grassAdded}}}";
        }

        private static bool HitsZoneOnly(MeshCollider zoneCol, Vector2 xz, out float hitY)
        {
            hitY = 0f;
            Ray ray = new Ray(new Vector3(xz.x, zoneCol.bounds.max.y + 20f, xz.y), Vector3.down);
            if (!zoneCol.Raycast(ray, out RaycastHit zHit, 60f)) return false;

            foreach (RaycastHit h in Physics.RaycastAll(ray.origin, Vector3.down, 60f))
            {
                if (h.collider.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            }

            hitY = zHit.point.y;
            return true;
        }

        private static void SpawnOnY(GameObject prefab, Transform parent, string name, Vector2 xz, float y, float yaw, Vector3 scale)
        {
            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            go.name = name;
            go.transform.position = new Vector3(xz.x, y, xz.y);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
        }

        private static bool HasMinDistance(Vector2 p, List<Vector2> list, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < list.Count; i++)
            {
                if ((p - list[i]).sqrMagnitude < sq) return false;
            }
            return true;
        }

        private static GameObject GetOrCreateCleanRoot(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            return new GameObject(name);
        }

        public static string InspectRoadGapTrees(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            GameObject rgRoot = GameObject.Find("World_RoadGapGreenZones");
            if (rgRoot == null) return "World_RoadGapGreenZones not found!";

            List<GameObject> userTrees = new List<GameObject>();
            List<GameObject> palms = new List<GameObject>();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal) ||
                    root.name.StartsWith("World_", StringComparison.Ordinal) ||
                    root.name == "Stops" || root.name == "Crosswalks" ||
                    root.name == "Caceres_Environment" || root.name == "CampusBus")
                {
                    continue;
                }

                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
                if (root.name.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    palms.Add(root);
                }
                else if (!string.IsNullOrEmpty(pp) &&
                         (pp.IndexOf("tree", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    userTrees.Add(root);
                }
            }

            sb.AppendLine($"User trees outside Park_*: {userTrees.Count}, Palms: {palms.Count}");
            for (int i = 0; i < userTrees.Count; i++)
            {
                GameObject t = userTrees[i];
                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t);
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  Tree[{0:D2}] {1} | prefab={2} | pos=({3:F2},{4:F2},{5:F2}) | scale=({6:F2},{7:F2},{8:F2})",
                    i + 1, t.name, pp, t.transform.position.x, t.transform.position.y, t.transform.position.z,
                    t.transform.localScale.x, t.transform.localScale.y, t.transform.localScale.z));
            }

            for (int z = 0; z < rgRoot.transform.childCount; z++)
            {
                Transform zone = rgRoot.transform.GetChild(z);
                Bounds b = zone.GetComponent<Renderer>().bounds;
                int tCount = 0;
                int pCount = 0;
                foreach (var t in userTrees)
                {
                    Vector3 p = t.transform.position;
                    if (p.x >= b.min.x - 2f && p.x <= b.max.x + 2f && p.z >= b.min.z - 2f && p.z <= b.max.z + 2f) tCount++;
                }
                foreach (var pm in palms)
                {
                    Vector3 p = pm.transform.position;
                    if (p.x >= b.min.x - 2f && p.x <= b.max.x + 2f && p.z >= b.min.z - 2f && p.z <= b.max.z + 2f) pCount++;
                }
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  Zone {0}: center=({1:F1},{2:F1}) size=({3:F1},{4:F1}) | trees={5} | palms={6}",
                    zone.name, b.center.x, b.center.z, b.size.x, b.size.z, tCount, pCount));
            }

            return sb.ToString();
        }

        public static string FixPalmsAndCreateRoadGapGreenZones(string argsJson = null)
        {
            int upgradedMats = UpgradePolyRoninMaterialsToUrp();

            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            GameObject leisureGo = GameObject.Find("Areas:leisure");
            Material greenMat = leisureGo != null && leisureGo.TryGetComponent<MeshRenderer>(out var lmr)
                ? lmr.sharedMaterial
                : AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/Mat_Caceres_Nature.mat");

            // Recopilar todos los Palm7 de la escena
            List<GameObject> palm7List = new List<GameObject>();
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                CollectPalm7(r, palm7List);
            }

            GameObject existingGroup = GameObject.Find("World_RoadGapGreenZones");
            if (existingGroup != null) UnityEngine.Object.DestroyImmediate(existingGroup);
            GameObject groupRoot = new GameObject("World_RoadGapGreenZones");

            const float cellSize = 1.0f;
            HashSet<(int, int)> globalClaimedCells = new HashSet<(int, int)>();
            int zonesCreated = 0;
            int totalCells = 0;
            int skippedLarge = 0;

            for (int i = 0; i < palm7List.Count; i++)
            {
                Vector3 p = palm7List[i].transform.position;
                int sx = Mathf.RoundToInt(p.x / cellSize);
                int sz = Mathf.RoundToInt(p.z / cellSize);

                if (globalClaimedCells.Contains((sx, sz)))
                {
                    continue;
                }

                // Buscar celda semilla válida cercana si el punto exacto rozara un collider
                if (!TryFindSeedCell(sx, sz, cellSize, out int seedX, out int seedZ))
                {
                    continue;
                }

                if (globalClaimedCells.Contains((seedX, seedZ)))
                {
                    continue;
                }

                List<(int ix, int iz)> cells = FloodFillGridGap(seedX, seedZ, cellSize, maxRadiusMeters: 110f, maxCells: 4500, out bool hitLimit);
                if (cells.Count < 4)
                {
                    continue;
                }

                if (hitLimit)
                {
                    skippedLarge++;
                    continue;
                }

                foreach (var c in cells) globalClaimedCells.Add(c);

                CreateGridGreenMesh(groupRoot.transform, $"RoadGap_Green_{zonesCreated + 1:D2}", cells, cellSize, p.y, greenMat);
                zonesCreated++;
                totalCells += cells.Count;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IntegratedScenePath);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"upgradedMaterials\":{0},\"palm7Count\":{1},\"greenZonesCreated\":{2},\"totalCells\":{3},\"skippedOpenRegions\":{4}}}",
                upgradedMats, palm7List.Count, zonesCreated, totalCells, skippedLarge);
        }

        private static int UpgradePolyRoninMaterialsToUrp()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null || !AssetDatabase.IsValidFolder("Assets/Imported/Environment/PolyRonin")) return 0;

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Imported/Environment/PolyRonin" });
            int upgraded = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;
                if (mat.shader.name.StartsWith("Universal Render Pipeline", StringComparison.Ordinal)) continue;

                Color baseColor = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
                Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
                Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.15f;
                float mode = mat.HasProperty("_Mode") ? mat.GetFloat("_Mode") : 0f;
                float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;

                mat.shader = urpLit;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                if (mat.HasProperty("_BaseMap") && mainTex != null)
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureScale("_BaseMap", mainScale);
                    mat.SetTextureOffset("_BaseMap", mainOffset);
                }
                if (mat.HasProperty("_BumpMap") && bumpMap != null) mat.SetTexture("_BumpMap", bumpMap);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);

                if (Mathf.RoundToInt(mode) == 1)
                {
                    if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                    if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
                    mat.EnableKeyword("_ALPHATEST_ON");
                }

                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            if (upgraded > 0) AssetDatabase.SaveAssets();
            return upgraded;
        }

        private static bool TryFindSeedCell(int sx, int sz, float cellSize, out int outX, out int outZ)
        {
            for (int r = 0; r <= 4; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        int cx = sx + dx;
                        int cz = sz + dz;
                        if (!IsBlockedCell(cx * cellSize, cz * cellSize))
                        {
                            outX = cx;
                            outZ = cz;
                            return true;
                        }
                    }
                }
            }
            outX = sx;
            outZ = sz;
            return false;
        }

        private static List<(int ix, int iz)> FloodFillGridGap(
            int seedX,
            int seedZ,
            float cellSize,
            float maxRadiusMeters,
            int maxCells,
            out bool hitLimit)
        {
            hitLimit = false;
            List<(int, int)> result = new List<(int, int)>();
            HashSet<(int, int)> visited = new HashSet<(int, int)>();
            Queue<(int, int)> q = new Queue<(int, int)>();

            visited.Add((seedX, seedZ));
            q.Enqueue((seedX, seedZ));

            float seedWx = seedX * cellSize;
            float seedWz = seedZ * cellSize;
            float maxRadiusSq = maxRadiusMeters * maxRadiusMeters;

            int[] dx = { 1, -1, 0, 0 };
            int[] dz = { 0, 0, 1, -1 };

            while (q.Count > 0)
            {
                if (result.Count >= maxCells)
                {
                    hitLimit = true;
                    break;
                }

                var (cx, cz) = q.Dequeue();
                float wx = cx * cellSize;
                float wz = cz * cellSize;
                float dSq = (wx - seedWx) * (wx - seedWx) + (wz - seedWz) * (wz - seedWz);
                if (dSq > maxRadiusSq)
                {
                    hitLimit = true;
                    break;
                }

                if (IsBlockedCell(wx, wz)) continue;

                result.Add((cx, cz));
                for (int d = 0; d < 4; d++)
                {
                    var nb = (cx + dx[d], cz + dz[d]);
                    if (visited.Add(nb)) q.Enqueue(nb);
                }
            }

            return result;
        }

        private static bool IsBlockedCell(float wx, float wz)
        {
            Vector3 o = new Vector3(wx, 550f, wz);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 300f);
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("leisure", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("building", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void CreateGridGreenMesh(
            Transform parent,
            string name,
            List<(int ix, int iz)> cells,
            float cellSize,
            float fallbackY,
            Material greenMat)
        {
            // 1. Extraer el contorno exterior de las celdas en sentido horario/antihorario
            HashSet<(int, int)> cellSet = new HashSet<(int, int)>(cells);
            Dictionary<(int, int), List<(int, int)>> adj = new Dictionary<(int, int), List<(int, int)>>();

            foreach (var (ix, iz) in cells)
            {
                // Aristas de borde cuando el vecino no pertenece a la región
                if (!cellSet.Contains((ix, iz - 1))) AddDirEdge(adj, (ix, iz), (ix + 1, iz));
                if (!cellSet.Contains((ix + 1, iz))) AddDirEdge(adj, (ix + 1, iz), (ix + 1, iz + 1));
                if (!cellSet.Contains((ix, iz + 1))) AddDirEdge(adj, (ix + 1, iz + 1), (ix, iz + 1));
                if (!cellSet.Contains((ix - 1, iz))) AddDirEdge(adj, (ix, iz + 1), (ix, iz));
            }

            List<Vector2> rawLoop = TraceLongestBoundaryLoop(adj, cellSize);
            if (rawLoop.Count < 3) return;

            // 2. Simplificar el contorno (RDP) para eliminar los dientes de sierra y dejar lados rectos y lisos
            List<Vector2> poly = SimplifyClosedPolygon(rawLoop, 1.25f);
            if (poly.Count < 3) poly = rawLoop;

            // 3. Triangular el polígono limpio (ear clipping para soportar formas rectas y ligeramente curvas)
            if (SignedArea(poly) < 0f) poly.Reverse();
            List<int> tris = TriangulateEarClipping(poly);
            if (tris.Count < 3) return;

            Vector3[] verts = new Vector3[poly.Count];
            for (int i = 0; i < poly.Count; i++)
            {
                float wy = SampleBaseGroundHeight(poly[i].x, poly[i].y, fallbackY) + 0.06f;
                verts[i] = new Vector3(poly[i].x, wy, poly[i].y);
            }

            // Invertir winding en 3D para que las normales apunten hacia arriba (+Y)
            for (int i = 0; i < tris.Count; i += 3)
            {
                int tmp = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = tmp;
            }

            Mesh mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = greenMat;
            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        private static void AddDirEdge(Dictionary<(int, int), List<(int, int)>> adj, (int, int) u, (int, int) v)
        {
            if (!adj.TryGetValue(u, out var list))
            {
                list = new List<(int, int)>(2);
                adj[u] = list;
            }
            list.Add(v);
        }

        private static List<Vector2> TraceLongestBoundaryLoop(Dictionary<(int, int), List<(int, int)>> adj, float cellSize)
        {
            List<Vector2> bestLoop = new List<Vector2>();
            HashSet<((int, int), (int, int))> usedEdges = new HashSet<((int, int), (int, int))>();
            float half = cellSize * 0.5f;

            foreach (var kv in adj)
            {
                foreach (var nextStart in kv.Value)
                {
                    if (usedEdges.Contains((kv.Key, nextStart))) continue;

                    List<Vector2> loop = new List<Vector2>();
                    var curr = kv.Key;
                    var next = nextStart;
                    int safety = 0;

                    while (safety++ < 20000 && usedEdges.Add((curr, next)))
                    {
                        loop.Add(new Vector2(curr.Item1 * cellSize - half, curr.Item2 * cellSize - half));
                        curr = next;
                        if (!adj.TryGetValue(curr, out var outs)) break;

                        bool foundNext = false;
                        for (int i = 0; i < outs.Count; i++)
                        {
                            if (!usedEdges.Contains((curr, outs[i])))
                            {
                                next = outs[i];
                                foundNext = true;
                                break;
                            }
                        }
                        if (!foundNext) break;
                    }

                    if (loop.Count > bestLoop.Count)
                    {
                        bestLoop = loop;
                    }
                }
            }

            return bestLoop;
        }

        private static List<Vector2> SimplifyClosedPolygon(List<Vector2> pts, float eps)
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

            var s1 = RdpOpen(c1, eps);
            var s2 = RdpOpen(c2, eps);
            var res = new List<Vector2>();
            for (int i = 0; i < s1.Count - 1; i++) res.Add(s1[i]);
            for (int i = 0; i < s2.Count - 1; i++) res.Add(s2[i]);
            return res;
        }

        private static List<Vector2> RdpOpen(List<Vector2> pts, float eps)
        {
            if (pts.Count <= 2) return new List<Vector2>(pts);
            int idx = -1;
            float maxD = 0f;
            Vector2 a = pts[0];
            Vector2 b = pts[pts.Count - 1];
            Vector2 ab = b - a;
            float abLenSq = ab.sqrMagnitude;

            for (int i = 1; i < pts.Count - 1; i++)
            {
                float t = abLenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(pts[i] - a, ab) / abLenSq) : 0f;
                float d = Vector2.Distance(pts[i], a + ab * t);
                if (d > maxD) { maxD = d; idx = i; }
            }

            if (maxD > eps && idx > 0)
            {
                var left = RdpOpen(pts.GetRange(0, idx + 1), eps);
                var right = RdpOpen(pts.GetRange(idx, pts.Count - idx), eps);
                var res = new List<Vector2>(left.Count + right.Count - 1);
                res.AddRange(left);
                for (int i = 1; i < right.Count; i++) res.Add(right[i]);
                return res;
            }
            return new List<Vector2> { a, b };
        }

        private static float SignedArea(List<Vector2> poly)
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

        private static List<int> TriangulateEarClipping(List<Vector2> poly)
        {
            List<int> indices = new List<int>(poly.Count);
            for (int i = 0; i < poly.Count; i++) indices.Add(i);

            List<int> tris = new List<int>();
            int guard = 0;
            while (indices.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int iPrev = indices[(i - 1 + indices.Count) % indices.Count];
                    int iCurr = indices[i];
                    int iNext = indices[(i + 1) % indices.Count];

                    Vector2 a = poly[iPrev];
                    Vector2 b = poly[iCurr];
                    Vector2 c = poly[iNext];

                    if (Cross2D(a, b, c) <= 1e-5f) continue;

                    bool containsOther = false;
                    for (int j = 0; j < indices.Count; j++)
                    {
                        int idx = indices[j];
                        if (idx == iPrev || idx == iCurr || idx == iNext) continue;
                        if (PointInTri(poly[idx], a, b, c))
                        {
                            containsOther = true;
                            break;
                        }
                    }
                    if (containsOther) continue;

                    tris.Add(iPrev);
                    tris.Add(iCurr);
                    tris.Add(iNext);
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }

            if (indices.Count == 3)
            {
                tris.Add(indices[0]);
                tris.Add(indices[1]);
                tris.Add(indices[2]);
            }
            return tris;
        }

        private static float Cross2D(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        }

        private static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross2D(a, b, p) >= 0f && Cross2D(b, c, p) >= 0f && Cross2D(c, a, p) >= 0f;
        }

        private static int GetOrAddCornerVert(
            int gx,
            int gz,
            float ox,
            float oz,
            float cellSize,
            float fallbackY,
            Dictionary<(int, int), int> map,
            List<Vector3> verts)
        {
            if (map.TryGetValue((gx, gz), out int idx)) return idx;

            float wx = gx * cellSize + ox;
            float wz = gz * cellSize + oz;
            float wy = SampleBaseGroundHeight(wx, wz, fallbackY) + 0.06f;

            idx = verts.Count;
            verts.Add(new Vector3(wx, wy, wz));
            map[(gx, gz)] = idx;
            return idx;
        }

        private static float SampleBaseGroundHeight(float wx, float wz, float fallbackY)
        {
            Vector3 o = new Vector3(wx, fallbackY + 25f, wz);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 60f);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("RoadGap", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                if (hits[i].point.y > bestY)
                {
                    bestY = hits[i].point.y;
                }
            }
            return bestY > float.MinValue ? bestY : fallbackY;
        }

        private static void CollectPalm7(GameObject go, List<GameObject> list)
        {
            if (go.name.IndexOf("Palm7", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (go.transform.parent == null || go.transform.parent.name.IndexOf("Palm7", StringComparison.OrdinalIgnoreCase) < 0))
            {
                list.Add(go);
                return;
            }
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) CollectPalm7(t.GetChild(i).gameObject, list);
        }
    }
}
