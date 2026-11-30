using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Runtime.Stops;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Sustituye los marcadores temporales de paradas (cubos rojos) y pasos de peatones (bolas amarillas)
    /// en la escena activa por paradas funcionales de la línea LC y pasos de peatones con franjas blancas.
    /// </summary>
    public static class SceneMarkerReplacer
    {
        private const string ParadaPrefabPath = "Assets/Prefabs/Parada.prefab";
        private const string PasoPrefabPath = "Assets/Prefabs/PasoPeatones.prefab";

        public static string RefitCrosswalksToRoadEdges(string argsJson = null)
        {
            bool dryRun = !string.IsNullOrEmpty(argsJson) && argsJson.IndexOf("\"dryRun\":true", StringComparison.OrdinalIgnoreCase) >= 0;

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject crosswalksRoot = GameObject.Find("Crosswalks");
            if (crosswalksRoot == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró el objeto Crosswalks.\"}";
            }

            Material curbMat = GetOrLoadMaterial("Assets/Materials/Greybox/Mat_Curb_White.mat", new Color(0.96f, 0.96f, 0.96f));

            int total = crosswalksRoot.transform.childCount;
            int refitted = 0;
            int noRoadHit = 0;
            int totalStripes = 0;

            for (int i = 0; i < total; i++)
            {
                Transform cw = crosswalksRoot.transform.GetChild(i);
                if (cw.childCount < 2) continue;

                Transform first = cw.GetChild(0);
                Transform last = cw.GetChild(cw.childCount - 1);

                Vector3 aXz = new Vector3(first.position.x, 0f, first.position.z);
                Vector3 bXz = new Vector3(last.position.x, 0f, last.position.z);
                Vector3 dir = bXz - aXz;
                float len = dir.magnitude;
                if (len < 0.5f) continue;
                dir /= len;

                float refY = Mathf.Max(first.position.y, last.position.y);

                // Muestrear cada 0.20m desde -2m antes de la primera franja hasta +2m después de la última
                bool foundAny = false;
                Vector3 edgeStart = aXz;
                Vector3 edgeEnd = bXz;

                for (float d = -2.0f; d <= len + 2.0f; d += 0.20f)
                {
                    Vector3 sampleXz = aXz + dir * d;
                    if (HasHighwayAt(sampleXz, refY))
                    {
                        if (!foundAny)
                        {
                            edgeStart = sampleXz;
                            foundAny = true;
                        }
                        edgeEnd = sampleXz;
                    }
                }

                if (!foundAny)
                {
                    noRoadHit++;
                    continue;
                }

                float roadSpan = Vector3.Distance(edgeStart, edgeEnd);
                if (roadSpan < 1.0f)
                {
                    noRoadHit++;
                    continue;
                }

                if (dryRun)
                {
                    refitted++;
                    continue;
                }

                // Eliminar franjas anteriores
                for (int c = cw.childCount - 1; c >= 0; c--)
                {
                    UnityEngine.Object.DestroyImmediate(cw.GetChild(c).gameObject);
                }

                // Primera franja en edgeStart + 0.25m, última franja en edgeEnd - 0.25m (borde exacto de la calzada)
                float stripeThickness = 0.50f;
                float stripeLength = 3.20f;
                float stripeHeight = 0.03f;

                Vector3 innerStart = edgeStart + dir * (stripeThickness * 0.5f);
                Vector3 innerEnd = edgeEnd - dir * (stripeThickness * 0.5f);
                float innerLen = Vector3.Distance(innerStart, innerEnd);
                int count = Mathf.Max(2, Mathf.FloorToInt(innerLen / 1.0f) + 1);

                Vector3 stripeDir = Vector3.Cross(Vector3.up, dir).normalized;
                cw.position = (edgeStart + edgeEnd) * 0.5f;

                for (int k = 0; k < count; k++)
                {
                    float t = count == 1 ? 0.5f : (float)k / (count - 1);
                    Vector3 stripeXz = Vector3.Lerp(innerStart, innerEnd, t);
                    SampleSurfaceForCrosswalk(new Vector3(stripeXz.x, refY, stripeXz.z), out Vector3 hitPos, out Vector3 hitNormal);

                    Vector3 projForward = Vector3.ProjectOnPlane(stripeDir, hitNormal);
                    if (projForward.sqrMagnitude < 1e-4f)
                    {
                        projForward = stripeDir;
                    }

                    GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stripe.name = $"Stripe_{k + 1:D2}";
                    stripe.transform.SetParent(cw, true);
                    stripe.transform.position = hitPos + hitNormal * 0.025f;
                    stripe.transform.rotation = Quaternion.LookRotation(projForward.normalized, hitNormal);
                    stripe.transform.localScale = new Vector3(stripeThickness, stripeHeight, stripeLength);
                    stripe.GetComponent<Renderer>().sharedMaterial = curbMat;
                    UnityEngine.Object.DestroyImmediate(stripe.GetComponent<Collider>());
                }

                totalStripes += count;
                refitted++;
            }

            if (!dryRun)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"dryRun\":{0},\"totalCrosswalks\":{1},\"refitted\":{2},\"noRoadHit\":{3},\"totalStripes\":{4}}}",
                dryRun ? "true" : "false", total, refitted, noRoadHit, totalStripes);
        }

        private static bool HasHighwayAt(Vector3 xzPos, float refY)
        {
            Vector3 origin = new Vector3(xzPos.x, refY + 20f, xzPos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 50f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        public static string ReplaceAllMarkers(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            Material curbMat = GetOrLoadMaterial("Assets/Materials/Greybox/Mat_Curb_White.mat", new Color(0.96f, 0.96f, 0.96f));
            Material postMat = GetOrLoadMaterial("Assets/Materials/Greybox/Mat_Post_Orange.mat", new Color(1.0f, 0.627f, 0.0f));
            Material bayMat = GetOrLoadMaterial("Assets/Materials/Greybox/Mat_Stop_Bay_Yellow.mat", new Color(1.0f, 0.85f, 0.0f));

            // 1. Recopilar marcadores antes de modificar la jerarquía
            List<GameObject> allGos = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectAll(root, allGos);
            }

            List<GameObject> oldStopRoots = FindExistingStopRoots(allGos);
            List<GameObject> redStopRoots = FindRedStopRoots(allGos);
            List<(GameObject a, GameObject b)> crosswalkPairs = FindCrosswalkPairs(allGos, out int leftoverPasos);

            // 2. Eliminar paradas anteriores de la escena
            for (int i = 0; i < oldStopRoots.Count; i++)
            {
                if (oldStopRoots[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldStopRoots[i]);
                }
            }

            // 3. Crear nuevas paradas de la línea LC
            GameObject stopsRoot = GameObject.Find("Stops");
            if (stopsRoot == null)
            {
                stopsRoot = new GameObject("Stops");
            }

            int createdStops = 0;
            int doubleStops = 0;
            for (int i = 0; i < redStopRoots.Count; i++)
            {
                GameObject markerRoot = redStopRoots[i];
                if (markerRoot == null) continue;

                bool isDouble = markerRoot.transform.childCount > 0;
                Vector3 posA = markerRoot.transform.position;
                Vector3 posB = isDouble ? markerRoot.transform.GetChild(0).position : posA;

                CreateStopFromMarker(
                    stopsRoot,
                    i,
                    posA,
                    posB,
                    isDouble,
                    curbMat,
                    postMat,
                    bayMat);

                UnityEngine.Object.DestroyImmediate(markerRoot);
                createdStops++;
                if (isDouble) doubleStops++;
            }

            // 4. Crear pasos de peatones físicos con franjas blancas
            GameObject crosswalksRoot = GameObject.Find("Crosswalks");
            if (crosswalksRoot == null)
            {
                crosswalksRoot = new GameObject("Crosswalks");
            }

            int createdCrosswalks = 0;
            int totalStripes = 0;
            for (int i = 0; i < crosswalkPairs.Count; i++)
            {
                (GameObject objA, GameObject objB) = crosswalkPairs[i];
                if (objA == null || objB == null) continue;

                Vector3 posA = objA.transform.position;
                Vector3 posB = objB.transform.position;

                totalStripes += CreateCrosswalk(crosswalksRoot, i + 1, posA, posB, curbMat);

                // Desemparentar antes de destruir por si comparten jerarquía
                if (objB.transform.parent == objA.transform)
                {
                    objB.transform.SetParent(null, true);
                }
                UnityEngine.Object.DestroyImmediate(objA);
                UnityEngine.Object.DestroyImmediate(objB);
                createdCrosswalks++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"scene\":\"{0}\",\"oldStopsRemoved\":{1},\"stopsCreated\":{2},\"doubleStops\":{3},\"crosswalksCreated\":{4},\"stripesCreated\":{5},\"leftoverPasos\":{6}}}",
                scene.path, oldStopRoots.Count, createdStops, doubleStops, createdCrosswalks, totalStripes, leftoverPasos);
        }

        private static List<GameObject> FindExistingStopRoots(List<GameObject> allGos)
        {
            HashSet<GameObject> roots = new HashSet<GameObject>();
            for (int i = 0; i < allGos.Count; i++)
            {
                GameObject go = allGos[i];
                if (go.name == "Stops" && go.transform.parent == null)
                {
                    roots.Add(go);
                }

                StopZoneTrigger trigger = go.GetComponent<StopZoneTrigger>();
                if (trigger != null)
                {
                    GameObject stopRoot = trigger.transform.parent != null
                        ? trigger.transform.parent.gameObject
                        : trigger.gameObject;
                    if (stopRoot.transform.parent != null && stopRoot.transform.parent.name == "Stops")
                    {
                        roots.Add(stopRoot.transform.parent.gameObject);
                    }
                    else
                    {
                        roots.Add(stopRoot);
                    }
                }
            }
            return new List<GameObject>(roots);
        }

        private static List<GameObject> FindRedStopRoots(List<GameObject> allGos)
        {
            List<GameObject> list = new List<GameObject>();
            for (int i = 0; i < allGos.Count; i++)
            {
                GameObject go = allGos[i];
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) != ParadaPrefabPath)
                {
                    continue;
                }

                bool parentIsParada = go.transform.parent != null &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go.transform.parent.gameObject) == ParadaPrefabPath;
                if (!parentIsParada)
                {
                    list.Add(go);
                }
            }
            return list;
        }

        private static List<(GameObject a, GameObject b)> FindCrosswalkPairs(List<GameObject> allGos, out int leftoverCount)
        {
            List<(GameObject a, GameObject b)> pairs = new List<(GameObject, GameObject)>();
            HashSet<GameObject> consumed = new HashSet<GameObject>();
            List<GameObject> pasoAll = new List<GameObject>();

            for (int i = 0; i < allGos.Count; i++)
            {
                GameObject go = allGos[i];
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == PasoPrefabPath)
                {
                    pasoAll.Add(go);
                }
            }

            // 1. Pares padre-hijo explícitos
            for (int i = 0; i < pasoAll.Count; i++)
            {
                GameObject go = pasoAll[i];
                if (consumed.Contains(go)) continue;

                bool hasParentPaso = go.transform.parent != null &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go.transform.parent.gameObject) == PasoPrefabPath;
                if (hasParentPaso) continue;

                if (go.transform.childCount >= 1)
                {
                    GameObject child = go.transform.GetChild(0).gameObject;
                    pairs.Add((go, child));
                    consumed.Add(go);
                    consumed.Add(child);
                }
            }

            // 2. Restantes en orden secuencial de escena (pares contiguos sin emparentar)
            List<GameObject> remaining = new List<GameObject>();
            for (int i = 0; i < pasoAll.Count; i++)
            {
                if (!consumed.Contains(pasoAll[i]))
                {
                    remaining.Add(pasoAll[i]);
                }
            }

            for (int i = 0; i + 1 < remaining.Count; i += 2)
            {
                pairs.Add((remaining[i], remaining[i + 1]));
                consumed.Add(remaining[i]);
                consumed.Add(remaining[i + 1]);
            }

            leftoverCount = remaining.Count % 2;
            return pairs;
        }

        private static void CreateStopFromMarker(
            GameObject stopsRoot,
            int stopIndex,
            Vector3 posA,
            Vector3 posB,
            bool isDouble,
            Material curbMat,
            Material postMat,
            Material bayMat)
        {
            Vector3 mid = isDouble ? (posA + posB) * 0.5f : posA;
            bool roadFound = SceneMarkerInspector.TryFindRoadDirection(
                mid,
                out Vector3 nearestRoadHit,
                out Vector3 roadNormal,
                out Vector3 rightDir,
                out _);

            Vector3 up = roadFound ? roadNormal.normalized : Vector3.up;
            rightDir = Vector3.ProjectOnPlane(rightDir, up);
            if (rightDir.sqrMagnitude < 1e-4f)
            {
                rightDir = Vector3.right;
            }
            rightDir.Normalize();

            Vector3 forward;
            if (isDouble)
            {
                Vector3 ab = Vector3.ProjectOnPlane(posB - posA, up);
                if (ab.sqrMagnitude >= 1e-4f)
                {
                    forward = ab.normalized;
                    // En Unity, Cross(up, forward) es +right. Invertir forward si apunta al lado contrario.
                    if (Vector3.Dot(Vector3.Cross(up, forward), rightDir) < 0f)
                    {
                        forward = -forward;
                    }
                }
                else
                {
                    forward = Vector3.Cross(rightDir, up).normalized;
                }
            }
            else
            {
                // Cross(right, up) = forward tal que Cross(up, forward) = +right
                forward = Vector3.Cross(rightDir, up).normalized;
            }

            Quaternion rot = Quaternion.LookRotation(forward, up);

            // Muestrear la altura de la calzada en la posición de la bahía (3.55m hacia la calzada desde la marquesina)
            Vector3 baySampleXz = mid - rightDir * 3.55f;
            float roadY = SampleRoadHeight(baySampleXz, roadFound ? nearestRoadHit.y : mid.y);
            Vector3 stopParentPos = new Vector3(mid.x - rightDir.x * 6.80f, roadY, mid.z - rightDir.z * 6.80f);

            string stopId = $"LC-{stopIndex + 1:D2}";
            string stopName = $"Parada {stopIndex + 1:D2}";

            GameObject stopParent = new GameObject($"Stop_{stopId}");
            stopParent.transform.SetParent(stopsRoot.transform, false);
            stopParent.transform.position = stopParentPos;
            stopParent.transform.rotation = rot;

            float spanDist = isDouble ? Vector3.Distance(new Vector3(posA.x, 0f, posA.z), new Vector3(posB.x, 0f, posB.z)) : 0f;
            float bayLength = isDouble ? Mathf.Max(18.0f, spanDist + 10.0f) : 18.0f;
            float zoneLength = isDouble ? Mathf.Max(26.0f, spanDist + 18.0f) : 26.0f;

            // 1. Señalización horizontal de parada
            GameObject bayMarking = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bayMarking.name = "StopBayMarking";
            bayMarking.transform.SetParent(stopParent.transform, false);
            bayMarking.transform.localPosition = new Vector3(3.25f, 0.03f, 0f);
            bayMarking.transform.localRotation = Quaternion.identity;
            bayMarking.transform.localScale = new Vector3(3.5f, 0.02f, bayLength);
            bayMarking.GetComponent<Renderer>().sharedMaterial = bayMat;
            UnityEngine.Object.DestroyImmediate(bayMarking.GetComponent<Collider>());

            // 2. Acera física (Curb)
            GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curb.name = "Curb";
            curb.transform.SetParent(stopParent.transform, false);
            curb.transform.localPosition = new Vector3(5.30f, 0.15f, 0f);
            curb.transform.localRotation = Quaternion.identity;
            curb.transform.localScale = new Vector3(0.6f, 0.3f, bayLength);
            curb.GetComponent<Renderer>().sharedMaterial = curbMat;

            // 3. Marquesina(s) y poste(s)
            if (isDouble)
            {
                CreateShelter(stopParent.transform, posA, stopParent.transform, postMat, "_1");
                CreateShelter(stopParent.transform, posB, stopParent.transform, postMat, "_2");
            }
            else
            {
                CreateShelter(stopParent.transform, posA, stopParent.transform, postMat, "");
            }

            // 4. Zona de parada con trigger
            GameObject zoneGo = new GameObject("StopZone");
            zoneGo.transform.SetParent(stopParent.transform, false);
            zoneGo.transform.localPosition = new Vector3(2.50f, 2.5f, 0f);
            zoneGo.transform.localRotation = Quaternion.identity;

            BoxCollider zoneCollider = zoneGo.AddComponent<BoxCollider>();
            zoneCollider.isTrigger = true;
            zoneCollider.size = new Vector3(10f, 5f, zoneLength);

            StopZoneTrigger trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(
                stopIndex,
                stopId,
                stopName,
                curb.transform,
                curbTolerance: 2.0f,
                curb.GetComponent<Collider>(),
                busWidth: 2.5f,
                exitGraceSeconds: 2.0f,
                immediateExitSpeedKmh: 15.0f);

            SerializedObject triggerSo = new SerializedObject(trigger);
            triggerSo.FindProperty("_stopIndex").intValue = stopIndex;
            triggerSo.FindProperty("_stopId").stringValue = stopId;
            triggerSo.FindProperty("_stopName").stringValue = stopName;
            triggerSo.FindProperty("_curbMarker").objectReferenceValue = curb.transform;
            triggerSo.FindProperty("_curbCollider").objectReferenceValue = curb.GetComponent<Collider>();
            triggerSo.FindProperty("_curbTolerance").floatValue = 2.0f;
            triggerSo.FindProperty("_busWidth").floatValue = 2.5f;
            triggerSo.FindProperty("_exitGraceSeconds").floatValue = 2.0f;
            triggerSo.FindProperty("_immediateExitSpeedKmh").floatValue = 15.0f;
            triggerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateShelter(
            Transform stopParent,
            Vector3 markerWorldPos,
            Transform frame,
            Material postMat,
            string suffix)
        {
            float groundY = SampleGroundHeight(markerWorldPos, markerWorldPos.y);
            Vector3 localShelterBase = frame.InverseTransformPoint(new Vector3(markerWorldPos.x, groundY, markerWorldPos.z));

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post" + suffix;
            post.transform.SetParent(stopParent, false);
            post.transform.localPosition = new Vector3(6.80f, localShelterBase.y + 1.5f, localShelterBase.z);
            post.transform.localRotation = Quaternion.identity;
            post.transform.localScale = new Vector3(0.3f, 3.0f, 0.3f);
            post.GetComponent<Renderer>().sharedMaterial = postMat;

            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "CanopyRoof" + suffix;
            roof.transform.SetParent(stopParent, false);
            roof.transform.localPosition = new Vector3(6.80f, localShelterBase.y + 3.0f, localShelterBase.z);
            roof.transform.localRotation = Quaternion.identity;
            roof.transform.localScale = new Vector3(2.5f, 0.15f, 4.0f);
            roof.GetComponent<Renderer>().sharedMaterial = postMat;
        }

        private static int CreateCrosswalk(
            GameObject crosswalksRoot,
            int index,
            Vector3 posA,
            Vector3 posB,
            Material stripeMat)
        {
            Vector3 aXz = new Vector3(posA.x, 0f, posA.z);
            Vector3 bXz = new Vector3(posB.x, 0f, posB.z);
            Vector3 crossingVec = bXz - aXz;
            float crossingLen = crossingVec.magnitude;
            if (crossingLen < 0.5f)
            {
                return 0;
            }

            Vector3 crossingDir = crossingVec / crossingLen;
            Vector3 stripeDir = Vector3.Cross(Vector3.up, crossingDir).normalized;

            float stripeThickness = 0.50f;
            float stripeLength = 3.20f;
            float stripeHeight = 0.03f;
            int count = Mathf.Max(3, Mathf.FloorToInt(crossingLen / 1.0f));

            GameObject cwGo = new GameObject($"PasoPeatones_{index:D3}");
            cwGo.transform.SetParent(crosswalksRoot.transform, false);
            cwGo.transform.position = (posA + posB) * 0.5f;

            float refY = Mathf.Max(posA.y, posB.y);
            for (int k = 0; k < count; k++)
            {
                float t = (k + 0.5f) / count;
                Vector3 stripeXz = Vector3.Lerp(aXz, bXz, t);
                SampleSurfaceForCrosswalk(new Vector3(stripeXz.x, refY, stripeXz.z), out Vector3 hitPos, out Vector3 hitNormal);

                Vector3 projForward = Vector3.ProjectOnPlane(stripeDir, hitNormal);
                if (projForward.sqrMagnitude < 1e-4f)
                {
                    projForward = stripeDir;
                }

                GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = $"Stripe_{k + 1:D2}";
                stripe.transform.SetParent(cwGo.transform, true);
                stripe.transform.position = hitPos + hitNormal * 0.025f;
                stripe.transform.rotation = Quaternion.LookRotation(projForward.normalized, hitNormal);
                stripe.transform.localScale = new Vector3(stripeThickness, stripeHeight, stripeLength);
                stripe.GetComponent<Renderer>().sharedMaterial = stripeMat;
                UnityEngine.Object.DestroyImmediate(stripe.GetComponent<Collider>());
            }

            return count;
        }

        private static float SampleRoadHeight(Vector3 xzPos, float fallbackY)
        {
            Vector3 origin = new Vector3(xzPos.x, fallbackY + 25f, xzPos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 60f);
            float bestY = fallbackY;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!found || hits[i].point.y > bestY)
                    {
                        bestY = hits[i].point.y;
                        found = true;
                    }
                }
            }
            return found ? bestY : SampleGroundHeight(xzPos, fallbackY);
        }

        private static float SampleGroundHeight(Vector3 pos, float fallbackY)
        {
            Vector3 origin = new Vector3(pos.x, pos.y + 25f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 60f);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("Parada", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Paso", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Cube", StringComparison.OrdinalIgnoreCase) >= 0)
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

        private static void SampleSurfaceForCrosswalk(Vector3 pos, out Vector3 hitPos, out Vector3 hitNormal)
        {
            Vector3 origin = new Vector3(pos.x, pos.y + 20f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 50f);

            bool foundHighway = false;
            hitPos = pos;
            hitNormal = Vector3.up;

            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("Paso", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Sphere", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Parada", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                if (n.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!foundHighway || hits[i].point.y > hitPos.y)
                    {
                        hitPos = hits[i].point;
                        hitNormal = hits[i].normal;
                        foundHighway = true;
                    }
                }
                else if (!foundHighway)
                {
                    hitPos = hits[i].point;
                    hitNormal = hits[i].normal;
                }
            }
        }

        private static Material GetOrLoadMaterial(string assetPath, Color fallbackColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat != null)
            {
                return mat;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            mat.color = fallbackColor;
            return mat;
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
