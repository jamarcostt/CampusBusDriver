using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Utilidad de inspección y decoración del entorno de parque (vallas, bancos, vegetación y materiales URP).
    /// </summary>
    public static class ParkSceneTool
    {
        public static string InspectBrickWallCubes(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();
            string[] names = { "Cube", "Cube (1)", "Cube (2)", "Cube (3)" };
            foreach (string n in names)
            {
                GameObject go = GameObject.Find(n);
                if (go == null) { sb.AppendLine($"{n}: NOT FOUND"); continue; }
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: pos=({1:F2},{2:F2},{3:F2}) euler=({4:F1},{5:F1},{6:F1}) scale=({7:F2},{8:F2},{9:F2})",
                    n, go.transform.position.x, go.transform.position.y, go.transform.position.z,
                    go.transform.eulerAngles.x, go.transform.eulerAngles.y, go.transform.eulerAngles.z,
                    go.transform.localScale.x, go.transform.localScale.y, go.transform.localScale.z));
            }
            return sb.ToString();
        }

        public static string InspectPalmMarkers(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Scene: {scene.path}");

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject r in scene.GetRootGameObjects()) CollectAll(r, allGos);

            HashSet<Material> palmMats = new HashSet<Material>();
            int palmCount = 0;
            int palm7Count = 0;

            foreach (GameObject go in allGos)
            {
                if (go.name.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) < 0) continue;
                bool isRoot = go.transform.parent == null || go.transform.parent.name.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) < 0;
                if (isRoot)
                {
                    palmCount++;
                    string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                    if (go.name.IndexOf("Palm7", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        palm7Count++;
                        sb.AppendLine($"  Palm7[{palm7Count}]: {go.name} | pos={go.transform.position} | prefab={pp}");
                    }
                    else if (palmCount <= 10)
                    {
                        sb.AppendLine($"  Palm: {go.name} | pos={go.transform.position} | prefab={pp}");
                    }
                }

                foreach (Renderer rend in go.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material m in rend.sharedMaterials)
                    {
                        if (m != null) palmMats.Add(m);
                    }
                }
            }

            sb.AppendLine($"Total Palm roots={palmCount}, Palm7={palm7Count}, unique materials={palmMats.Count}");
            foreach (Material m in palmMats)
            {
                string path = AssetDatabase.GetAssetPath(m);
                string shader = m.shader != null ? m.shader.name : "null";
                sb.AppendLine($"  Mat: {m.name} | path={path} | shader={shader}");
            }

            return sb.ToString();
        }

        public static string InspectIntegratedStops(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Active scene: {scene.path}");

            GameObject stopsRoot = GameObject.Find("Stops");
            if (stopsRoot != null)
            {
                sb.AppendLine($"Stops children ({stopsRoot.transform.childCount}):");
                for (int i = 0; i < stopsRoot.transform.childCount; i++)
                {
                    Transform s = stopsRoot.transform.GetChild(i);
                    var trig = s.GetComponentInChildren<CampusBusDriver.Runtime.Stops.StopZoneTrigger>(true);
                    string info = trig != null ? $"idx={trig.StopIndex} id={trig.StopId} name={trig.StopName}" : "NO_TRIGGER";
                    sb.AppendLine($"  [{i:D2}] {s.name} | pos={s.position} | {info}");
                }
            }

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name.IndexOf("Stop_LC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("Cube", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("Parada", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var trig = r.GetComponentInChildren<CampusBusDriver.Runtime.Stops.StopZoneTrigger>(true);
                    sb.AppendLine($"Root match: {r.name} | pos={r.transform.position} | children={r.transform.childCount} | hasTrig={trig != null}");
                }
            }

            return sb.ToString();
        }

        public static string InspectDevelopSceneRoots(string argsJson = null)
        {
            StringBuilder sb = new StringBuilder();
            UnityEngine.SceneManagement.Scene prev = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/Scenes/CaceresCampusScene.unity",
                UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                sb.AppendLine($"CaceresCampusScene.unity roots ({prev.rootCount}):");
                foreach (GameObject r in prev.GetRootGameObjects())
                {
                    Component[] comps = r.GetComponentsInChildren<Component>(true);
                    List<string> types = new List<string>();
                    foreach (Component c in comps)
                    {
                        if (c == null) continue;
                        string tn = c.GetType().Name;
                        if (tn != "Transform" && tn != "RectTransform" && tn != "MeshFilter" && tn != "MeshRenderer" && !types.Contains(tn))
                            types.Add(tn);
                    }
                    sb.AppendLine($"  {r.name} (children={r.transform.childCount}) | comps=[{string.Join(", ", types)}]");
                }
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(prev, true);
            }

            UnityEngine.SceneManagement.Scene def1 = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/Scenes/CaceresCampusDef1.unity",
                UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                sb.AppendLine($"CaceresCampusDef1.unity roots ({def1.rootCount}):");
                foreach (GameObject r in def1.GetRootGameObjects())
                {
                    sb.AppendLine($"  {r.name} (children={r.transform.childCount})");
                }
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(def1, true);
            }

            return sb.ToString();
        }

        public static string InspectAdditionalFences7(string argsJson = null)
        {
            StringBuilder sb = new StringBuilder();
            GameObject r = GameObject.Find("Park_AdditionalFences7");
            if (r == null) return "Park_AdditionalFences7 not found!";
            sb.AppendLine($"Park_AdditionalFences7 children={r.transform.childCount}");
            for (int i = 0; i < Mathf.Min(10, r.transform.childCount); i++)
            {
                Transform c = r.transform.GetChild(i);
                Bounds b = ComputeWorldBounds(c.gameObject);
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  {0}: pos=({1:F2},{2:F2},{3:F2}) euler=({4:F1},{5:F1},{6:F1}) scale=({7:F2},{8:F2},{9:F2}) boundsCenter={10} size={11}",
                    c.name, c.position.x, c.position.y, c.position.z,
                    c.eulerAngles.x, c.eulerAngles.y, c.eulerAngles.z,
                    c.localScale.x, c.localScale.y, c.localScale.z, b.center, b.size));
            }
            return sb.ToString();
        }

        public static string InspectNewFenceMarkers(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();

            GameObject f7Pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence7.prefab");
            if (f7Pf != null)
            {
                MeshFilter mf = f7Pf.GetComponentInChildren<MeshFilter>();
                Bounds lb = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds();
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Prefab Park-Fence7: localBounds size=({0:F3},{1:F3},{2:F3})",
                    lb.size.x, lb.size.y, lb.size.z));
            }

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects()) CollectAll(root, allGos);

            List<GameObject> f7 = new List<GameObject>();
            List<GameObject> f10 = new List<GameObject>();
            List<GameObject> f5 = new List<GameObject>();

            foreach (GameObject go in allGos)
            {
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) continue;
                if (go.name.StartsWith("Park-Fence7", StringComparison.OrdinalIgnoreCase))
                    f7.Add(go);
                else if (go.name.StartsWith("Park-Fence10_076", StringComparison.OrdinalIgnoreCase))
                    f10.Add(go);
                else if (go.name.StartsWith("Park-Fence5_S005 (", StringComparison.OrdinalIgnoreCase))
                    f5.Add(go);
            }

            DumpGroup(sb, "Park-Fence7*", f7);
            DumpGroup(sb, "Park-Fence10_076*", f10);
            DumpGroup(sb, "Park-Fence5_S005 (*", f5);

            return sb.ToString();
        }

        public static string InspectGreenZonesAndTriangle(string argsJson = null)
        {
            StringBuilder sb = new StringBuilder();

            // 1. Comprobar cuántas Park_PlazaTorosFences5 tocan Ways:highway
            GameObject f5Root = GameObject.Find("Park_PlazaTorosFences5");
            if (f5Root != null)
            {
                int onRoad = 0;
                for (int i = 0; i < f5Root.transform.childCount; i++)
                {
                    Transform c = f5Root.transform.GetChild(i);
                    if (IsOnHighway(c.position) ||
                        IsOnHighway(c.position + c.right * 2.4f) ||
                        IsOnHighway(c.position - c.right * 2.4f))
                    {
                        onRoad++;
                    }
                }
                sb.AppendLine($"Park_PlazaTorosFences5 total={f5Root.transform.childCount}, touching highway={onRoad}");
            }

            // 2. Posición de PlazaToros_Fence10_A_003
            GameObject a3 = GameObject.Find("PlazaToros_Fence10_A_003");
            if (a3 != null)
            {
                Vector3 p = a3.transform.position;
                sb.AppendLine($"PlazaToros_Fence10_A_003 pos={p}, right={a3.transform.right}, fwd={a3.transform.forward}");
            }

            // 3. Contar todas las islas de Areas:leisure
            GameObject leisureGo = GameObject.Find("Areas:leisure");
            if (leisureGo != null && leisureGo.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
            {
                Mesh mesh = mf.sharedMesh;
                int[] tris = mesh.triangles;
                Vector3[] verts = mesh.vertices;
                Transform tf = leisureGo.transform;
                int triCount = tris.Length / 3;

                Vector3[] wv = new Vector3[verts.Length];
                Dictionary<long, int> posMap = new Dictionary<long, int>();
                int[] cid = new int[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    wv[i] = tf.TransformPoint(verts[i]);
                    long k = QuantizeKey(wv[i]);
                    if (!posMap.TryGetValue(k, out int id)) { id = i; posMap[k] = id; }
                    cid[i] = id;
                }

                Dictionary<(int, int), List<int>> edgeToTris = new Dictionary<(int, int), List<int>>();
                for (int t = 0; t < triCount; t++)
                {
                    int a = cid[tris[t * 3]], b = cid[tris[t * 3 + 1]], c = cid[tris[t * 3 + 2]];
                    AddEdge(edgeToTris, a, b, t);
                    AddEdge(edgeToTris, b, c, t);
                    AddEdge(edgeToTris, c, a, t);
                }

                bool[] visited = new bool[triCount];
                int islandCount = 0;
                double totalArea = 0;
                for (int t = 0; t < triCount; t++)
                {
                    if (visited[t]) continue;
                    islandCount++;
                    Queue<int> q = new Queue<int>();
                    visited[t] = true;
                    q.Enqueue(t);
                    double area = 0;
                    while (q.Count > 0)
                    {
                        int cur = q.Dequeue();
                        Vector3 va = wv[tris[cur * 3]], vb = wv[tris[cur * 3 + 1]], vc = wv[tris[cur * 3 + 2]];
                        area += 0.5 * Vector3.Cross(vb - va, vc - va).magnitude;
                        int a = cid[tris[cur * 3]], b = cid[tris[cur * 3 + 1]], c = cid[tris[cur * 3 + 2]];
                        EnqueueUnvisited(edgeToTris, a, b, visited, q);
                        EnqueueUnvisited(edgeToTris, b, c, visited, q);
                        EnqueueUnvisited(edgeToTris, c, a, visited, q);
                    }
                    totalArea += area;
                }
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Areas:leisure totalTris={0}, islands={1}, totalArea={2:F0} m2",
                    triCount, islandCount, totalArea));
            }

            return sb.ToString();
        }

        private static bool IsOnHighway(Vector3 p)
        {
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, p.y + 20f, p.z), Vector3.down, 50f))
            {
                if (h.collider.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static void EnqueueUnvisited(Dictionary<(int, int), List<int>> map, int u, int v, bool[] visited, Queue<int> q)
        {
            var key = u < v ? (u, v) : (v, u);
            foreach (int nt in map[key])
            {
                if (!visited[nt]) { visited[nt] = true; q.Enqueue(nt); }
            }
        }

        public static string InspectPlazaTorosMarkers(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectAll(root, allGos);
            }

            List<GameObject> f10 = new List<GameObject>();
            List<GameObject> f5 = new List<GameObject>();

            foreach (GameObject go in allGos)
            {
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) continue;
                if (go.name.StartsWith("Park-Fence10_076", StringComparison.OrdinalIgnoreCase))
                {
                    f10.Add(go);
                }
                else if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go).IndexOf("Park-Fence5", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Transform p = go.transform.parent;
                    if (p == null || (p.name != "Park_Fences5" && p.name != "Park_CanovasSouthFences5"))
                    {
                        f5.Add(go);
                    }
                }
            }

            DumpGroup(sb, "PlazaToros Park-Fence10_076*", f10);
            DumpGroup(sb, "PlazaToros Park-Fence5", f5);

            if (f5.Count > 0)
            {
                Vector3 sample = f5[0].transform.position;
                sb.Append($"Colliders at f5[0] {sample}: ");
                foreach (RaycastHit h in Physics.RaycastAll(new Vector3(sample.x, 600f, sample.z), Vector3.down, 300f))
                {
                    Renderer r = h.collider.GetComponent<Renderer>();
                    string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "none";
                    sb.Append($"[{h.collider.name}:{mat}] ");
                }
                sb.AppendLine();
            }

            return sb.ToString();
        }

        public static string InspectRoadsAndColliders(string argsJson = null)
        {
            StringBuilder sb = new StringBuilder();

            // 1. Paradas LC
            GameObject stopsRoot = GameObject.Find("Stops");
            List<Vector2> stopPts = new List<Vector2>();
            if (stopsRoot != null)
            {
                for (int i = 0; i < stopsRoot.transform.childCount; i++)
                {
                    Vector3 p = stopsRoot.transform.GetChild(i).position;
                    stopPts.Add(new Vector2(p.x, p.z));
                }
            }
            sb.AppendLine($"Stops count: {stopPts.Count}");

            // 2. Borde de Ways:highway
            GameObject hw = GameObject.Find("Ways:highway");
            if (hw != null && hw.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
            {
                Mesh m = mf.sharedMesh;
                int[] tris = m.triangles;
                Vector3[] verts = m.vertices;
                Transform tf = hw.transform;

                Dictionary<long, int> canonical = new Dictionary<long, int>();
                int[] cid = new int[verts.Length];
                Vector3[] wv = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    wv[i] = tf.TransformPoint(verts[i]);
                    long k = QuantizeKey(wv[i]);
                    if (!canonical.TryGetValue(k, out int id)) { id = i; canonical[k] = id; }
                    cid[i] = id;
                }

                Dictionary<(int, int), int> edgeCount = new Dictionary<(int, int), int>();
                for (int t = 0; t < tris.Length / 3; t++)
                {
                    int a = cid[tris[t * 3]];
                    int b = cid[tris[t * 3 + 1]];
                    int c = cid[tris[t * 3 + 2]];
                    CountEdge(edgeCount, a, b);
                    CountEdge(edgeCount, b, c);
                    CountEdge(edgeCount, c, a);
                }

                double totalEdgeLen = 0;
                double nearRouteLen = 0;
                foreach (var kv in edgeCount)
                {
                    if (kv.Value != 1) continue;
                    Vector3 p1 = wv[kv.Key.Item1];
                    Vector3 p2 = wv[kv.Key.Item2];
                    float len = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z));
                    totalEdgeLen += len;
                    Vector2 mid = new Vector2((p1.x + p2.x) * 0.5f, (p1.z + p2.z) * 0.5f);
                    if (IsNearPolylineOrStops(mid, stopPts, 120f))
                    {
                        nearRouteLen += len;
                    }
                }
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Ways:highway totalBoundaryLen={0:F0}m | nearRoute(120m)={1:F0}m (est lamps @34m ~ {2})",
                    totalEdgeLen, nearRouteLen, Mathf.RoundToInt((float)nearRouteLen / 34f)));
            }

            // 3. Comprobar colliders en grupos Park_*
            string[] parkRoots =
            {
                "Park_Fences5", "Park_Fences10", "Park_PromenadeBenches",
                "Park_Vegetation", "Park_InteriorBenches",
                "Park_CanovasBorder", "Park_CanovasSouthBorder", "Park_CanovasSouthFences5"
            };
            foreach (string rn in parkRoots)
            {
                GameObject r = GameObject.Find(rn);
                if (r == null) continue;
                int total = r.transform.childCount;
                int withCol = 0;
                for (int i = 0; i < total; i++)
                {
                    if (r.transform.GetChild(i).GetComponentInChildren<Collider>() != null) withCol++;
                }
                sb.AppendLine($"  {rn}: {withCol}/{total} have colliders");
            }

            return sb.ToString();
        }

        private static void CountEdge(Dictionary<(int, int), int> map, int u, int v)
        {
            var k = u < v ? (u, v) : (v, u);
            map.TryGetValue(k, out int c);
            map[k] = c + 1;
        }

        private static bool IsNearPolylineOrStops(Vector2 p, List<Vector2> stops, float maxDist)
        {
            float sq = maxDist * maxDist;
            for (int i = 0; i < stops.Count; i++)
            {
                if ((p - stops[i]).sqrMagnitude <= sq) return true;
                if (i + 1 < stops.Count && DistancePointToSeg2D(p, stops[i], stops[i + 1]) <= maxDist) return true;
            }
            return false;
        }

        private static float DistancePointToSeg2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l = ab.sqrMagnitude;
            if (l < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            return Vector2.Distance(p, a + ab * t);
        }

        public static string InspectNewUserProps(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal)) continue;
                CollectAll(root, allGos);
            }

            List<GameObject> benches = new List<GameObject>();
            List<GameObject> bins = new List<GameObject>();
            List<GameObject> lamps7 = new List<GameObject>();
            List<GameObject> otherProps = new List<GameObject>();

            foreach (GameObject go in allGos)
            {
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) continue;
                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (string.IsNullOrEmpty(pp)) continue;

                if (pp.IndexOf("Park-Bench1", StringComparison.OrdinalIgnoreCase) >= 0) benches.Add(go);
                else if (pp.IndexOf("Park-Bin5", StringComparison.OrdinalIgnoreCase) >= 0) bins.Add(go);
                else if (pp.IndexOf("Park-Lamp7", StringComparison.OrdinalIgnoreCase) >= 0) lamps7.Add(go);
                else if (pp.StartsWith("Assets/Imported/Environment/FastMesh/", StringComparison.Ordinal) ||
                         pp.StartsWith("Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/", StringComparison.Ordinal) ||
                         pp.StartsWith("Assets/Imported/Environment/SimpleNaturePack/", StringComparison.Ordinal))
                {
                    otherProps.Add(go);
                }
            }

            DumpGroup(sb, "User Park-Bench1", benches);
            DumpGroup(sb, "User Park-Bin5", bins);
            DumpGroup(sb, "User Park-Lamp7", lamps7);
            DumpGroup(sb, "User Other Props", otherProps);

            return sb.ToString();
        }

        public static string InspectCanovasSouthFences(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal)) continue;
                CollectAll(root, allGos);
            }

            List<GameObject> fences = new List<GameObject>();
            foreach (GameObject go in allGos)
            {
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) continue;
                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (pp.IndexOf("Park-Fence5", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    fences.Add(go);
                }
            }

            DumpGroup(sb, "User Park-Fence5 (Canovas South)", fences);

            List<Vector3> loop = ExtractParkBoundaryLoop(new Vector3(1607f, 458f, 904f), out string info);
            sb.AppendLine($"South island: {info}");
            List<Vector3> simp = SimplifyClosedLoop(loop, 3.0f);
            sb.AppendLine($"Simplified ({simp.Count} pts):");
            for (int i = 0; i < simp.Count; i++)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  V[{0:D2}]: ({1:F2}, {2:F2})", i, simp[i].x, simp[i].z));
            }

            return sb.ToString();
        }

        public static string InspectCanovasZone(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectAll(root, allGos);
            }

            // Buscar objetos de FastMesh / Nature / SimpleNaturePack que NO estén bajo nuestros grupos Park_*
            List<GameObject> userProps = new List<GameObject>();
            foreach (GameObject go in allGos)
            {
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) continue;
                Transform p = go.transform.parent;
                if (p != null && p.name.StartsWith("Park_", StringComparison.Ordinal)) continue;

                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (pp.StartsWith("Assets/Imported/Environment/FastMesh/", StringComparison.Ordinal) ||
                    pp.StartsWith("Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/", StringComparison.Ordinal) ||
                    pp.StartsWith("Assets/Imported/Environment/SimpleNaturePack/", StringComparison.Ordinal))
                {
                    userProps.Add(go);
                }
            }

            sb.AppendLine($"User-placed props outside Park_*: {userProps.Count}");
            Vector3 sum = Vector3.zero;
            int validSum = 0;
            for (int i = 0; i < userProps.Count; i++)
            {
                GameObject g = userProps[i];
                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g);
                Vector3 pos = g.transform.position;
                Vector3 eul = g.transform.eulerAngles;
                Vector3 scl = g.transform.localScale;
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  [{0:D2}] {1} | prefab={2} | pos=({3:F2},{4:F2},{5:F2}) | euler=({6:F1},{7:F1},{8:F1}) | scale=({9:F2},{10:F2},{11:F2})",
                    i + 1, g.name, pp, pos.x, pos.y, pos.z, eul.x, eul.y, eul.z, scl.x, scl.y, scl.z));

                // Filtrar por zona de Cánovas (X < 1850 o Z > 550)
                if (pos.x < 1850f || pos.z > 550f)
                {
                    sum += pos;
                    validSum++;
                }
            }

            if (validSum > 0)
            {
                Vector3 seed = sum / validSum;
                List<Vector3> loop = ExtractParkBoundaryLoop(seed, out string islandInfo);
                sb.AppendLine($"Canovas seed={seed} -> {islandInfo}");
                if (loop.Count > 0)
                {
                    float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                    for (int i = 0; i < loop.Count; i++)
                    {
                        if (loop[i].x < minX) minX = loop[i].x;
                        if (loop[i].x > maxX) maxX = loop[i].x;
                        if (loop[i].z < minZ) minZ = loop[i].z;
                        if (loop[i].z > maxZ) maxZ = loop[i].z;
                    }
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "Canovas bbox: X=[{0:F1},{1:F1}] Z=[{2:F1},{3:F1}] | rawVerts={4}",
                        minX, maxX, minZ, maxZ, loop.Count));

                    List<Vector3> simp = SimplifyClosedLoop(loop, 3.0f);
                    sb.AppendLine($"Simplified (eps=3m): {simp.Count} pts");
                    for (int i = 0; i < simp.Count; i++)
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  V[{0:D2}]: ({1:F1}, {2:F1})", i, simp[i].x, simp[i].z));
                    }
                }
            }

            return sb.ToString();
        }

        public static string InspectCaminoAndFence5Stretch(string argsJson = null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            // 1. Inspeccionar colliders alrededor de Park-Fence10_001 (1865.84, 541.18) y Park-Bench1_001 (1872.83, 528.05)
            Vector2[] probePts = new[]
            {
                new Vector2(1865.84f, 541.18f),
                new Vector2(1872.83f, 528.05f),
                new Vector2(1880.10f, 508.41f),
                new Vector2(1885.96f, 492.59f),
                new Vector2(1842.65f, -3.56f),
                new Vector2(1845.00f, -3.56f),
            };
            foreach (Vector2 p in probePts)
            {
                sb.Append($"Probe ({p.x:F2},{p.y:F2}): ");
                foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, 600f, p.y), Vector3.down, 300f))
                {
                    Renderer r = h.collider.GetComponent<Renderer>();
                    string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "none";
                    sb.Append($"[{h.collider.name}:{mat}] ");
                }
                sb.AppendLine();
            }

            // 2. Listar Park-Fence5_001 .. Park-Fence5_026
            GameObject f5Root = GameObject.Find("Park_Fences5");
            if (f5Root != null)
            {
                sb.AppendLine($"Park_Fences5 total={f5Root.transform.childCount}");
                int lim = Mathf.Min(27, f5Root.transform.childCount);
                for (int i = 0; i < lim; i++)
                {
                    Transform c = f5Root.transform.GetChild(i);
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "  {0}: pos=({1:F2},{2:F2},{3:F2})",
                        c.name, c.position.x, c.position.y, c.position.z));
                }
            }

            return sb.ToString();
        }

        public static string UpgradeImportedMaterialsToUrp(string argsJson = null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpLit == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró el shader Universal Render Pipeline/Lit.\"}";
            }

            string[] folders = new[]
            {
                "Assets/Imported/Environment/FastMesh",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess",
                "Assets/Imported/Environment/SimpleNaturePack"
            };
            string[] guids = AssetDatabase.FindAssets("t:Material", folders);
            int upgraded = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;

                string shaderName = mat.shader.name;
                if (shaderName.StartsWith("Universal Render Pipeline", StringComparison.Ordinal))
                {
                    continue;
                }

                bool isUnlit = shaderName.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0;
                Color baseColor = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
                Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;

                if (isUnlit && urpUnlit != null)
                {
                    mat.shader = urpUnlit;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                    if (mat.HasProperty("_BaseMap") && mainTex != null)
                    {
                        mat.SetTexture("_BaseMap", mainTex);
                        mat.SetTextureScale("_BaseMap", mainScale);
                        mat.SetTextureOffset("_BaseMap", mainOffset);
                    }
                }
                else
                {
                    Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                    float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;
                    float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                    float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.2f;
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
                    if (mat.HasProperty("_BumpMap") && bumpMap != null)
                    {
                        mat.SetTexture("_BumpMap", bumpMap);
                        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                    }
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
                    if (Mathf.RoundToInt(mode) == 1)
                    {
                        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
                        mat.EnableKeyword("_ALPHATEST_ON");
                    }
                    else if (Mathf.RoundToInt(mode) >= 2)
                    {
                        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    }
                }

                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            AssetDatabase.SaveAssets();
            return $"{{\"status\":\"success\",\"upgradedMaterials\":{upgraded}}}";
        }

        public static string InspectParkIslandAndPromenade(string argsJson = null)
        {
            StringBuilder sb = new StringBuilder();

            // 1. Encontrar la isla conectada de Areas:leisure bajo (1920, 250) y muestrear puntos del parque
            Vector3[] probes = new[]
            {
                new Vector3(1920f, 450f, 250f),
                new Vector3(1900f, 450f, 100f),
                new Vector3(1900f, 450f, 400f),
                new Vector3(1870f, 440f, 0f),
                new Vector3(1890f, 455f, 535f),
            };
            foreach (Vector3 pr in probes)
            {
                sb.Append($"Probe ({pr.x},{pr.z}): ");
                foreach (RaycastHit h in Physics.RaycastAll(new Vector3(pr.x, 600f, pr.z), Vector3.down, 300f))
                {
                    Renderer r = h.collider.GetComponent<Renderer>();
                    string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "none";
                    sb.Append($"[{h.collider.name}:{mat}] ");
                }
                sb.AppendLine();
            }

            List<Vector3> loop = ExtractParkBoundaryLoop(new Vector3(1870f, 440f, 0f), out string islandInfo);
            sb.AppendLine(islandInfo);
            sb.AppendLine($"Boundary loop vertices: {loop.Count}");

            if (loop.Count > 0)
            {
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                double perim = 0;
                for (int i = 0; i < loop.Count; i++)
                {
                    Vector3 a = loop[i];
                    Vector3 b = loop[(i + 1) % loop.Count];
                    if (a.x < minX) minX = a.x;
                    if (a.x > maxX) maxX = a.x;
                    if (a.z < minZ) minZ = a.z;
                    if (a.z > maxZ) maxZ = a.z;
                    perim += Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                }
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Island bbox: X=[{0:F1},{1:F1}] Z=[{2:F1},{3:F1}] perimeter={4:F1}m",
                    minX, maxX, minZ, maxZ, perim));

                List<Vector3> simp = SimplifyClosedLoop(loop, 8.0f);
                sb.AppendLine($"Simplified loop ({simp.Count} pts):");
                for (int i = 0; i < simp.Count; i++)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  V[{0:D2}]: ({1:F1}, {2:F1})", i, simp[i].x, simp[i].z));
                }

                // Comprobar distancia mínima de los 7 Park-Fence5 al loop de Areas:leisure
                foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    List<GameObject> gos = new List<GameObject>();
                    CollectAll(root, gos);
                    foreach (GameObject g in gos)
                    {
                        if (PrefabUtility.GetOutermostPrefabInstanceRoot(g) == g &&
                            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g).IndexOf("Park-Fence5", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            float minD = float.MaxValue;
                            for (int i = 0; i < loop.Count; i++)
                            {
                                float d = DistancePointToSegmentXZ(g.transform.position, loop[i], loop[(i + 1) % loop.Count]);
                                if (d < minD) minD = d;
                            }
                            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0} distToLoop={1:F2}m", g.name, minD));
                        }
                    }
                }
            }

            // 2. Listar pasos de peatones en la zona del paseo [X: 1800..1950, Z: -30..560]
            GameObject cwRoot = GameObject.Find("Crosswalks");
            if (cwRoot != null)
            {
                sb.AppendLine("Crosswalks near promenade:");
                for (int i = 0; i < cwRoot.transform.childCount; i++)
                {
                    Transform cw = cwRoot.transform.GetChild(i);
                    Vector3 p = cw.position;
                    if (p.x >= 1800f && p.x <= 1950f && p.z >= -30f && p.z <= 560f)
                    {
                        sb.AppendLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "  {0} at ({1:F2},{2:F2},{3:F2})",
                            cw.name, p.x, p.y, p.z));
                    }
                }
            }

            return sb.ToString();
        }

        public static List<Vector3> ExtractParkBoundaryLoop(Vector3 seedWorldXz, out string info)
        {
            info = "";
            GameObject leisureGo = GameObject.Find("Areas:leisure");
            if (leisureGo == null)
            {
                info = "Areas:leisure not found";
                return new List<Vector3>();
            }

            MeshFilter mf = leisureGo.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                info = "Areas:leisure has no mesh";
                return new List<Vector3>();
            }

            Mesh mesh = mf.sharedMesh;
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            Transform tf = leisureGo.transform;

            int triCount = tris.Length / 3;
            Vector3[] worldVerts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                worldVerts[i] = tf.TransformPoint(verts[i]);
            }

            // Encontrar el triángulo más cercano al seed en XZ
            int seedTri = -1;
            float bestDist = float.MaxValue;
            for (int t = 0; t < triCount; t++)
            {
                Vector3 c = (worldVerts[tris[t * 3]] + worldVerts[tris[t * 3 + 1]] + worldVerts[tris[t * 3 + 2]]) / 3f;
                float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(seedWorldXz.x, seedWorldXz.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    seedTri = t;
                }
            }

            if (seedTri < 0)
            {
                info = "No seed triangle found";
                return new List<Vector3>();
            }

            // Mapa de vértices cuantizados para unir vértices duplicados por posición
            Dictionary<long, int> posToCanonical = new Dictionary<long, int>();
            int[] canonical = new int[verts.Length];
            for (int i = 0; i < worldVerts.Length; i++)
            {
                long key = QuantizeKey(worldVerts[i]);
                if (!posToCanonical.TryGetValue(key, out int cid))
                {
                    cid = i;
                    posToCanonical[key] = cid;
                }
                canonical[i] = cid;
            }

            // Adyacencia de triángulos por arista no dirigida
            Dictionary<(int, int), List<int>> edgeToTris = new Dictionary<(int, int), List<int>>();
            for (int t = 0; t < triCount; t++)
            {
                int a = canonical[tris[t * 3]];
                int b = canonical[tris[t * 3 + 1]];
                int c = canonical[tris[t * 3 + 2]];
                AddEdge(edgeToTris, a, b, t);
                AddEdge(edgeToTris, b, c, t);
                AddEdge(edgeToTris, c, a, t);
            }

            // BFS desde seedTri
            HashSet<int> islandTris = new HashSet<int>();
            Queue<int> q = new Queue<int>();
            islandTris.Add(seedTri);
            q.Enqueue(seedTri);
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int a = canonical[tris[cur * 3]];
                int b = canonical[tris[cur * 3 + 1]];
                int c = canonical[tris[cur * 3 + 2]];
                EnqueueNeighbors(edgeToTris, a, b, islandTris, q);
                EnqueueNeighbors(edgeToTris, b, c, islandTris, q);
                EnqueueNeighbors(edgeToTris, c, a, islandTris, q);
            }

            // Aristas de borde (pertenecen a exactamente 1 triángulo de la isla)
            Dictionary<int, List<int>> boundaryAdj = new Dictionary<int, List<int>>();
            int boundaryEdges = 0;
            foreach (int t in islandTris)
            {
                int[] v = { canonical[tris[t * 3]], canonical[tris[t * 3 + 1]], canonical[tris[t * 3 + 2]] };
                for (int e = 0; e < 3; e++)
                {
                    int u = v[e];
                    int w = v[(e + 1) % 3];
                    var key = u < w ? (u, w) : (w, u);
                    if (edgeToTris[key].Count == 1)
                    {
                        boundaryEdges++;
                        if (!boundaryAdj.TryGetValue(u, out var lu)) { lu = new List<int>(); boundaryAdj[u] = lu; }
                        if (!boundaryAdj.TryGetValue(w, out var lw)) { lw = new List<int>(); boundaryAdj[w] = lw; }
                        lu.Add(w);
                        lw.Add(u);
                    }
                }
            }

            info = string.Format(
                CultureInfo.InvariantCulture,
                "SeedTri={0} (dist={1:F2}m) | IslandTris={2} | BoundaryEdges={3}",
                seedTri, bestDist, islandTris.Count, boundaryEdges);

            // Trazar el bucle cerrado principal
            List<Vector3> loop = new List<Vector3>();
            if (boundaryAdj.Count == 0) return loop;

            int start = -1;
            foreach (int k in boundaryAdj.Keys) { start = k; break; }

            HashSet<int> visited = new HashSet<int>();
            int curr = start;
            int prev = -1;
            while (curr != -1)
            {
                visited.Add(curr);
                loop.Add(worldVerts[curr]);
                int next = -1;
                foreach (int nb in boundaryAdj[curr])
                {
                    if (nb != prev && !visited.Contains(nb))
                    {
                        next = nb;
                        break;
                    }
                }
                prev = curr;
                curr = next;
            }

            return loop;
        }

        private static List<Vector3> SimplifyClosedLoop(List<Vector3> pts, float epsilon)
        {
            if (pts.Count < 4) return new List<Vector3>(pts);
            // Encontrar el punto más lejano al primero para dividir en 2 cadenas abiertas
            int farIdx = 1;
            float maxD = -1f;
            for (int i = 1; i < pts.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(pts[0].x, pts[0].z), new Vector2(pts[i].x, pts[i].z));
                if (d > maxD) { maxD = d; farIdx = i; }
            }

            List<Vector3> chain1 = new List<Vector3>();
            for (int i = 0; i <= farIdx; i++) chain1.Add(pts[i]);
            List<Vector3> chain2 = new List<Vector3>();
            for (int i = farIdx; i < pts.Count; i++) chain2.Add(pts[i]);
            chain2.Add(pts[0]);

            List<Vector3> s1 = RdpOpen(chain1, epsilon);
            List<Vector3> s2 = RdpOpen(chain2, epsilon);

            List<Vector3> res = new List<Vector3>();
            for (int i = 0; i < s1.Count - 1; i++) res.Add(s1[i]);
            for (int i = 0; i < s2.Count - 1; i++) res.Add(s2[i]);
            return res;
        }

        private static List<Vector3> RdpOpen(List<Vector3> pts, float eps)
        {
            if (pts.Count <= 2) return new List<Vector3>(pts);
            int idx = -1;
            float maxD = 0f;
            for (int i = 1; i < pts.Count - 1; i++)
            {
                float d = DistancePointToSegmentXZ(pts[i], pts[0], pts[pts.Count - 1]);
                if (d > maxD) { maxD = d; idx = i; }
            }
            if (maxD > eps && idx > 0)
            {
                var left = RdpOpen(pts.GetRange(0, idx + 1), eps);
                var right = RdpOpen(pts.GetRange(idx, pts.Count - idx), eps);
                var res = new List<Vector3>(left.Count + right.Count - 1);
                res.AddRange(left);
                for (int i = 1; i < right.Count; i++) res.Add(right[i]);
                return res;
            }
            return new List<Vector3> { pts[0], pts[pts.Count - 1] };
        }

        private static float DistancePointToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 p2 = new Vector2(p.x, p.z);
            Vector2 a2 = new Vector2(a.x, a.z);
            Vector2 b2 = new Vector2(b.x, b.z);
            Vector2 ab = b2 - a2;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector2.Distance(p2, a2);
            float t = Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / lenSq);
            return Vector2.Distance(p2, a2 + ab * t);
        }

        private static long QuantizeKey(Vector3 p)
        {
            long x = Mathf.RoundToInt(p.x * 100f);
            long z = Mathf.RoundToInt(p.z * 100f);
            return (x << 32) ^ (uint)z;
        }

        private static void AddEdge(Dictionary<(int, int), List<int>> map, int u, int v, int tri)
        {
            var key = u < v ? (u, v) : (v, u);
            if (!map.TryGetValue(key, out var list))
            {
                list = new List<int>(2);
                map[key] = list;
            }
            list.Add(tri);
        }

        private static void EnqueueNeighbors(Dictionary<(int, int), List<int>> map, int u, int v, HashSet<int> visited, Queue<int> q)
        {
            var key = u < v ? (u, v) : (v, u);
            foreach (int nt in map[key])
            {
                if (visited.Add(nt)) q.Enqueue(nt);
            }
        }

        public static string InspectParkGeometry(string argsJson = null)
        {
            StringBuilder sb = new StringBuilder();

            // 1. Local bounds de los prefabs clave
            string[] keyPrefabs = new[]
            {
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence5.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence10.prefab",
                "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bench1.prefab"
            };
            foreach (string p in keyPrefabs)
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) { sb.AppendLine($"Missing: {p}"); continue; }
                MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
                Bounds lb = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds();
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Prefab {0}: localBounds center=({1:F3},{2:F3},{3:F3}) size=({4:F3},{5:F3},{6:F3})",
                    go.name, lb.center.x, lb.center.y, lb.center.z, lb.size.x, lb.size.y, lb.size.z));
            }

            // 2. Listar prefabs de vegetacion disponibles
            string[] vegGuids = AssetDatabase.FindAssets("t:Prefab", new[]
            {
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess",
                "Assets/Imported/Environment/SimpleNaturePack"
            });
            sb.AppendLine($"Vegetation prefabs count: {vegGuids.Length}");
            foreach (string g in vegGuids)
            {
                sb.AppendLine("  VEG: " + AssetDatabase.GUIDToAssetPath(g));
            }

            // 3. Muestrear el poligono de Areas:leisure en la zona del Parque del Principe (X: 1800..2200, Z: -50..600)
            int leisureHits = 0;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (float x = 1800f; x <= 2300f; x += 10f)
            {
                for (float z = -60f; z <= 600f; z += 10f)
                {
                    Vector3 o = new Vector3(x, 600f, z);
                    foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 300f))
                    {
                        if (h.collider.name.IndexOf("leisure", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            leisureHits++;
                            if (h.point.x < minX) minX = h.point.x;
                            if (h.point.x > maxX) maxX = h.point.x;
                            if (h.point.z < minZ) minZ = h.point.z;
                            if (h.point.z > maxZ) maxZ = h.point.z;
                            break;
                        }
                    }
                }
            }
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Areas:leisure hits in [1800..2300, -60..600]: {0}, bbox X=[{1:F1},{2:F1}] Z=[{3:F1},{4:F1}]",
                leisureHits, minX, maxX, minZ, maxZ));

            return sb.ToString();
        }

        public static string InspectParkElements(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Scene: {scene.name} ({scene.path})");

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectAll(root, allGos);
            }

            List<GameObject> fence5 = new List<GameObject>();
            List<GameObject> fence10 = new List<GameObject>();
            List<GameObject> bench1 = new List<GameObject>();

            foreach (GameObject go in allGos)
            {
                string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (string.IsNullOrEmpty(prefabPath)) continue;

                // Solo raíces de instancia de prefab
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) continue;

                if (prefabPath.IndexOf("Park-Fence5", StringComparison.OrdinalIgnoreCase) >= 0)
                    fence5.Add(go);
                else if (prefabPath.IndexOf("Park-Fence10", StringComparison.OrdinalIgnoreCase) >= 0)
                    fence10.Add(go);
                else if (prefabPath.IndexOf("Park-Bench1", StringComparison.OrdinalIgnoreCase) >= 0)
                    bench1.Add(go);
            }

            DumpGroup(sb, "Park-Fence5", fence5);
            DumpGroup(sb, "Park-Fence10", fence10);
            DumpGroup(sb, "Park-Bench1", bench1);

            // Inspeccionar colliders del terreno/parque alrededor del primer Park-Fence5
            if (fence5.Count > 0)
            {
                Vector3 sample = fence5[0].transform.position;
                sb.AppendLine($"Colliders near Park-Fence5[0] {sample}:");
                HashSet<string> seen = new HashSet<string>();
                for (float dx = -40f; dx <= 40f; dx += 5f)
                {
                    for (float dz = -40f; dz <= 40f; dz += 5f)
                    {
                        Vector3 o = new Vector3(sample.x + dx, sample.y + 30f, sample.z + dz);
                        foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 80f))
                        {
                            Renderer r = h.collider.GetComponent<Renderer>();
                            string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "none";
                            string key = $"{h.collider.name} | mat={mat}";
                            if (seen.Add(key))
                            {
                                sb.AppendLine($"  HIT: {key}");
                            }
                        }
                    }
                }
            }

            // Inspeccionar materiales no-URP en los 3 paquetes
            string[] folders = new[]
            {
                "Assets/Imported/Environment/FastMesh",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess",
                "Assets/Imported/Environment/SimpleNaturePack"
            };
            string[] guids = AssetDatabase.FindAssets("t:Material", folders);
            int nonUrpCount = 0;
            sb.AppendLine($"Materials in imported packs: {guids.Length}");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                string shaderName = mat.shader != null ? mat.shader.name : "null";
                if (!shaderName.StartsWith("Universal Render Pipeline", StringComparison.Ordinal))
                {
                    nonUrpCount++;
                    if (nonUrpCount <= 15)
                    {
                        sb.AppendLine($"  Non-URP: {path} (shader={shaderName})");
                    }
                }
            }
            sb.AppendLine($"Total Non-URP materials: {nonUrpCount}");

            return sb.ToString();
        }

        private static void DumpGroup(StringBuilder sb, string label, List<GameObject> list)
        {
            sb.AppendLine($"{label}: {list.Count}");
            for (int i = 0; i < list.Count; i++)
            {
                GameObject go = list[i];
                Vector3 p = go.transform.position;
                Vector3 e = go.transform.eulerAngles;
                Vector3 s = go.transform.localScale;
                Bounds b = ComputeWorldBounds(go);
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  [{0:D2}] {1} | pos=({2:F2},{3:F2},{4:F2}) | euler=({5:F1},{6:F1},{7:F1}) | scale=({8:F2},{9:F2},{10:F2}) | size=({11:F2},{12:F2},{13:F2})",
                    i + 1, go.name, p.x, p.y, p.z, e.x, e.y, e.z, s.x, s.y, s.z, b.size.x, b.size.y, b.size.z));
            }
        }

        private static Bounds ComputeWorldBounds(GameObject go)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static void CollectAll(GameObject go, List<GameObject> list)
        {
            list.Add(go);
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                CollectAll(t.GetChild(i).gameObject, list);
            }
        }
    }
}
