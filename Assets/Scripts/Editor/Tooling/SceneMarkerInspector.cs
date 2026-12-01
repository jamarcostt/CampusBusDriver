using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Stops;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Utilidad de inspección y análisis de marcadores de parada y pasos de peatones en la escena activa.
    /// </summary>
    public static class SceneMarkerInspector
    {
        public static string AnalyzeMarkers(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Scene: {scene.name} ({scene.path})");

            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectAll(root, allGos);
            }

            // 1. Paradas (solo Parada.prefab)
            List<GameObject> stopRoots = new List<GameObject>();
            foreach (GameObject go in allGos)
            {
                string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (prefabPath == "Assets/Prefabs/Parada.prefab")
                {
                    // Solo raíces (el padre no es otro Parada.prefab)
                    bool parentIsParada = go.transform.parent != null &&
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go.transform.parent.gameObject) == "Assets/Prefabs/Parada.prefab";
                    if (!parentIsParada)
                    {
                        stopRoots.Add(go);
                    }
                }
            }

            sb.AppendLine($"Parada roots (Parada.prefab): {stopRoots.Count}");
            for (int i = 0; i < stopRoots.Count; i++)
            {
                GameObject root = stopRoots[i];
                Vector3 pos = root.transform.position;
                bool isDouble = root.transform.childCount > 0;
                Vector3 pos2 = isDouble ? root.transform.GetChild(0).position : pos;
                Vector3 mid = (pos + pos2) * 0.5f;

                bool foundRoad = TryFindRoadDirection(mid, out Vector3 roadHit, out Vector3 roadNormal, out Vector3 rightDir, out float distToRoad);
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  [{0:D2}] {1} | double={2} | pos=({3:F2},{4:F2},{5:F2}) | roadFound={6} | distToRoad={7:F2} | right=({8:F2},{9:F2})",
                    i + 1, root.name, isDouble, mid.x, mid.y, mid.z, foundRoad, distToRoad, rightDir.x, rightDir.z));
            }

            // 2. Pasos de peatones (PasoPeatones.prefab)
            List<GameObject> pasoAll = new List<GameObject>();
            foreach (GameObject go in allGos)
            {
                string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (prefabPath == "Assets/Prefabs/PasoPeatones.prefab")
                {
                    pasoAll.Add(go);
                }
            }

            int paired = 0;
            List<GameObject> unpaired = new List<GameObject>();
            foreach (GameObject go in pasoAll)
            {
                bool hasParentPaso = go.transform.parent != null &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go.transform.parent.gameObject) == "Assets/Prefabs/PasoPeatones.prefab";
                if (hasParentPaso) continue;

                if (go.transform.childCount == 1)
                {
                    paired++;
                }
                else
                {
                    unpaired.Add(go);
                }
            }

            sb.AppendLine($"PasoPeatones total={pasoAll.Count}, parent-child pairs={paired}, unpaired={unpaired.Count}");
            foreach (GameObject go in pasoAll)
            {
                if (go.transform.childCount > 1)
                {
                    sb.AppendLine($"  EXTRA CHILDREN ({go.transform.childCount}): {go.name}");
                }
            }

            if (stopRoots.Count > 0)
            {
                Vector3 samplePos = stopRoots[0].transform.position;
                sb.AppendLine($"Sample hits around {samplePos}:");
                HashSet<string> seen = new HashSet<string>();
                for (float dx = -15f; dx <= 15f; dx += 3f)
                {
                    for (float dz = -15f; dz <= 15f; dz += 3f)
                    {
                        Vector3 origin = new Vector3(samplePos.x + dx, samplePos.y + 30f, samplePos.z + dz);
                        foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, 80f))
                        {
                            Renderer r = hit.collider.GetComponent<Renderer>();
                            string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "none";
                            string key = $"{hit.collider.name} | mat={mat}";
                            if (seen.Add(key))
                            {
                                sb.AppendLine($"  HIT: {key}");
                            }
                        }
                    }
                }
            }
            for (int i = 0; i + 1 < unpaired.Count; i += 2)
            {
                GameObject a = unpaired[i];
                GameObject b = unpaired[i + 1];
                float d = Vector3.Distance(
                    new Vector3(a.transform.position.x, 0f, a.transform.position.z),
                    new Vector3(b.transform.position.x, 0f, b.transform.position.z));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  Unpaired pair [{0}]: '{1}' <-> '{2}' distXZ={3:F2}m",
                    i / 2 + 1, a.name, b.name, d));
            }

            return sb.ToString();
        }

        public static bool TryFindRoadDirection(
            Vector3 refPos,
            out Vector3 nearestRoadHit,
            out Vector3 roadNormal,
            out Vector3 rightDir,
            out float nearestDist)
        {
            nearestRoadHit = refPos;
            roadNormal = Vector3.up;
            rightDir = Vector3.right;
            nearestDist = float.MaxValue;

            List<Vector3> asphaltHits = new List<Vector3>();
            Vector3 sumHits = Vector3.zero;

            // Muestreo en rejilla de 1.0m en un radio de 16m alrededor de refPos
            for (float dx = -16f; dx <= 16f; dx += 1.0f)
            {
                for (float dz = -16f; dz <= 16f; dz += 1.0f)
                {
                    Vector3 origin = new Vector3(refPos.x + dx, refPos.y + 25f, refPos.z + dz);
                    RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 60f);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        RaycastHit hit = hits[h];
                        string colName = hit.collider.name;
                        Renderer r = hit.collider.GetComponent<Renderer>();
                        string matName = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "";
                        bool isRoad = colName.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      matName.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!isRoad) continue;

                        asphaltHits.Add(hit.point);

                        float d = Vector2.Distance(new Vector2(refPos.x, refPos.z), new Vector2(hit.point.x, hit.point.z));
                        if (d < nearestDist)
                        {
                            nearestDist = d;
                            nearestRoadHit = hit.point;
                            roadNormal = hit.normal;
                        }
                    }
                }
            }

            if (asphaltHits.Count == 0)
            {
                return false;
            }

            // Centroide de la calzada dentro de 12m del punto de asfalto más cercano
            int countNear = 0;
            for (int i = 0; i < asphaltHits.Count; i++)
            {
                if (Vector2.Distance(new Vector2(nearestRoadHit.x, nearestRoadHit.z), new Vector2(asphaltHits[i].x, asphaltHits[i].z)) <= 12f)
                {
                    sumHits += asphaltHits[i];
                    countNear++;
                }
            }

            Vector3 centroid = countNear > 0 ? sumHits / countNear : nearestRoadHit;
            Vector3 dir = new Vector3(refPos.x - centroid.x, 0f, refPos.z - centroid.z);
            if (dir.sqrMagnitude < 1e-4f)
            {
                dir = new Vector3(refPos.x - nearestRoadHit.x, 0f, refPos.z - nearestRoadHit.z);
            }

            if (dir.sqrMagnitude >= 1e-4f)
            {
                rightDir = dir.normalized;
            }

            return true;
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
