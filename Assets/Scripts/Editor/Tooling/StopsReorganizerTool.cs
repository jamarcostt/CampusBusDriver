using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Runtime.Stops;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Reorganiza, renombra y corrige las paradas de la línea LC y paradas ajenas a la línea
    /// en la escena integrada CaceresCampusIntegrated.unity.
    /// </summary>
    public static class StopsReorganizerTool
    {
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string GreyBayMatPath = "Assets/Materials/Environment/Mat_Stop_NonLine_Grey.mat";

        private static readonly string[] OrderedOriginalNames =
        {
            "Stop_LC-03",      // 01 -> LC-Plaza de América (parada taxis)
            "Stop_LC-01",      // 02 -> LC-Clara Campoamor (Múltiples)
            "Stop_LC-05",      // 03 -> LC-Av. Hernán Cortés 36
            "Stop_LC-06",      // 04 -> LC-Av. Delicias (fte. Pza. Toros)
            "Stop_LC-07",      // 05 -> LC-Av. Universidad (fte. Diocesano)
            "Stop_LC-08",      // 06 -> LC-Av. Universidad (Gasolinera)
            "Stop_LC-09",      // 07 -> LC-Av. Universidad (fte. Empresariales)
            "Stop_LC-10",      // 08 -> LC-Av. Universidad (C. Guardia Civil)
            "Stop_LC-11",      // 09 -> LC-Campus (fte. a Veterinaria)
            "Stop_LC-12",      // 10 -> LC-Campus (Politécnica)
            "Stop_LC-13 (1)",  // 11 -> LC-Campus (Derecho)
            "Stop_LC-14",      // 12 -> LC-Campus (Filosofía y Letras)
            "Stop_LC-13",      // 13 -> LC-Campus (Formación Profesorado)
            "Stop_LC-15",      // 14 -> LC-Campus (fte. a Politécnica)
            "Stop_LC-16",      // 15 -> LC-Campus (Veterinaria)
            "Stop_LC-17",      // 16 -> LC-Av. Universidad (Universidad Laboral) [fusionada con 18]
            "Stop_LC-19",      // 17 -> LC-Av. Universidad (Empresariales)
            "Stop_LC-20",      // 18 -> LC-Av. Universidad 25 (Urb. Las Candelas)
            "Stop_LC-21",      // 19 -> LC-Av. Universidad 1 (Colegio Diocesano)
            "Stop_LC-22",      // 20 -> LC-Av. Delicias (Plaza de Toros)
            "Stop_LC-23",      // 21 -> LC-Av. Hernán Cortés (frente nº38)
            "Stop_LC-02"       // 22 -> LC-Clara Campoamor (fte. a Múltiples)
        };

        public static string UpdateStopNamesAndNextStopHud(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            GameObject stopsRoot = FindRoot(scene, "Stops");
            if (stopsRoot == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Stops.\"}";
            }

            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            int updatedStops = 0;
            for (int i = 0; i < stopsRoot.transform.childCount && i < route.StopCount; i++)
            {
                Transform stopTr = stopsRoot.transform.GetChild(i);
                StopDefinition def = route.GetStop(i);
                StopZoneTrigger trigger = stopTr.GetComponentInChildren<StopZoneTrigger>(true);
                if (trigger != null)
                {
                    SerializedObject so = new SerializedObject(trigger);
                    so.FindProperty("_stopIndex").intValue = def.Order;
                    so.FindProperty("_stopId").stringValue = def.Id;
                    so.FindProperty("_stopName").stringValue = def.DisplayName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    updatedStops++;
                }
            }

            // Ensanchar Panel_NextStopLed y ajustar ligeramente el tamaño de fuente del LED
            GameObject canvas = FindRoot(scene, "Canvas_HUD");
            bool hudUpdated = false;
            if (canvas != null)
            {
                Transform ledPanel = canvas.transform.Find("Panel_NextStopLed");
                if (ledPanel is RectTransform rt)
                {
                    rt.sizeDelta = new Vector2(880f, rt.sizeDelta.y);
                    var tmps = ledPanel.GetComponentsInChildren<TMPro.TMP_Text>(true);
                    for (int i = 0; i < tmps.Length; i++)
                    {
                        if (tmps[i].name.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        tmps[i].fontSize = Mathf.Min(tmps[i].fontSize, 26f);
                        tmps[i].enableAutoSizing = true;
                        tmps[i].fontSizeMin = 16f;
                        tmps[i].fontSizeMax = 26f;
                    }
                    hudUpdated = true;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IntegratedScenePath);

            return $"{{\"status\":\"success\",\"updatedStops\":{updatedStops},\"hudUpdated\":{(hudUpdated ? "true" : "false")}}}";
        }

        public static string ReorganizeIntegratedStops(string argsJson = null)
        {
            Scene scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            GameObject stopsRoot = FindRoot(scene, "Stops");
            if (stopsRoot == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró el objeto Stops.\"}";
            }

            Material greyMat = GetOrCreateMaterial(GreyBayMatPath, new Color(0.55f, 0.57f, 0.60f, 1f));
            Material curbMat = GetOrLoadMaterial("Assets/Materials/Greybox/Mat_Curb_White.mat", new Color(0.96f, 0.96f, 0.96f));
            Material postMat = GetOrLoadMaterial("Assets/Materials/Greybox/Mat_Post_Orange.mat", new Color(1.0f, 0.627f, 0.0f));

            // 1. Crear contenedor para paradas físicas que no pertenecen a la línea LC
            GameObject nonLcRoot = FindRoot(scene, "NonLC_Stops");
            if (nonLcRoot == null)
            {
                nonLcRoot = new GameObject("NonLC_Stops");
            }

            // 1a. Convertir Stop_LC-04 en parada gris fuera de la línea LC
            Transform stop04 = stopsRoot.transform.Find("Stop_LC-04");
            if (stop04 != null)
            {
                ConvertStopToNonLineGrey(stop04, nonLcRoot.transform, "Stop_NonLC_01", greyMat);
            }

            // 1b. Convertir Cube (2) (cubo azul en Cánovas) en parada física gris fuera de la línea LC
            GameObject cube2 = FindRoot(scene, "Cube (2)");
            if (cube2 != null)
            {
                CreateNonLineStopFromMarker(cube2.transform.position, nonLcRoot.transform, "Stop_NonLC_02", greyMat, curbMat, postMat);
                UnityEngine.Object.DestroyImmediate(cube2);
            }

            // 2. Fusionar Stop_LC-18 dentro de Stop_LC-17 (dos marquesinas y zona amarilla más larga)
            Transform stop17 = stopsRoot.transform.Find("Stop_LC-17");
            Transform stop18 = stopsRoot.transform.Find("Stop_LC-18");
            if (stop17 != null && stop18 != null)
            {
                MergeStop18Into17(stop17, stop18);
                UnityEngine.Object.DestroyImmediate(stop18.gameObject);
            }

            // 3. Recopilar referencias a las 22 paradas en el orden exacto antes de renombrar
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            List<Transform> orderedTransforms = new List<Transform>(OrderedOriginalNames.Length);
            for (int i = 0; i < OrderedOriginalNames.Length; i++)
            {
                Transform tr = stopsRoot.transform.Find(OrderedOriginalNames[i]);
                if (tr == null)
                {
                    return $"{{\"status\":\"error\",\"message\":\"No se encontró '{OrderedOriginalNames[i]}' en Stops.\"}}";
                }
                orderedTransforms.Add(tr);
            }

            // 4. Reordenar, renombrar y configurar cada StopZoneTrigger según RouteDefinition
            for (int i = 0; i < orderedTransforms.Count; i++)
            {
                Transform stopTr = orderedTransforms[i];
                StopDefinition def = route.GetStop(i);

                stopTr.name = $"Stop_{def.Id}";
                stopTr.SetSiblingIndex(i);

                StopZoneTrigger trigger = stopTr.GetComponentInChildren<StopZoneTrigger>(true);
                Transform curb = stopTr.Find("Curb");
                if (trigger != null)
                {
                    Collider curbCol = curb != null ? curb.GetComponent<Collider>() : null;
                    trigger.Configure(
                        def.Order,
                        def.Id,
                        def.DisplayName,
                        curb,
                        curbTolerance: 2.0f,
                        curbCollider: curbCol,
                        busWidth: 2.5f,
                        exitGraceSeconds: 2.0f,
                        immediateExitSpeedKmh: 15.0f);

                    SerializedObject so = new SerializedObject(trigger);
                    so.FindProperty("_stopIndex").intValue = def.Order;
                    so.FindProperty("_stopId").stringValue = def.Id;
                    so.FindProperty("_stopName").stringValue = def.DisplayName;
                    if (curb != null)
                    {
                        so.FindProperty("_curbMarker").objectReferenceValue = curb;
                        so.FindProperty("_curbCollider").objectReferenceValue = curbCol;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IntegratedScenePath);

            return $"{{\"status\":\"success\",\"scene\":\"{IntegratedScenePath}\",\"lcStops\":{orderedTransforms.Count},\"nonLcStops\":{nonLcRoot.transform.childCount}}}";
        }

        private static void ConvertStopToNonLineGrey(Transform stopTr, Transform nonLcParent, string newName, Material greyMat)
        {
            stopTr.SetParent(nonLcParent, true);
            stopTr.name = newName;

            Transform zone = stopTr.Find("StopZone");
            if (zone != null)
            {
                UnityEngine.Object.DestroyImmediate(zone.gameObject);
            }

            Transform bay = stopTr.Find("StopBayMarking");
            if (bay != null && bay.TryGetComponent<Renderer>(out var r))
            {
                r.sharedMaterial = greyMat;
            }
        }

        private static void CreateNonLineStopFromMarker(
            Vector3 markerPos,
            Transform nonLcParent,
            string name,
            Material greyMat,
            Material curbMat,
            Material postMat)
        {
            bool foundRoad = SceneMarkerInspector.TryFindRoadDirection(
                markerPos,
                out Vector3 roadHit,
                out Vector3 roadNormal,
                out Vector3 rightDir,
                out _);

            Vector3 up = foundRoad ? roadNormal.normalized : Vector3.up;
            rightDir = Vector3.ProjectOnPlane(rightDir, up);
            if (rightDir.sqrMagnitude < 1e-4f) rightDir = Vector3.right;
            rightDir.Normalize();
            Vector3 forward = Vector3.Cross(rightDir, up).normalized;

            float roadY = foundRoad ? roadHit.y : markerPos.y;
            Vector3 stopParentPos = new Vector3(markerPos.x - rightDir.x * 6.80f, roadY, markerPos.z - rightDir.z * 6.80f);

            GameObject stopParent = new GameObject(name);
            stopParent.transform.SetParent(nonLcParent, false);
            stopParent.transform.position = stopParentPos;
            stopParent.transform.rotation = Quaternion.LookRotation(forward, up);

            GameObject bay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bay.name = "StopBayMarking";
            bay.transform.SetParent(stopParent.transform, false);
            bay.transform.localPosition = new Vector3(3.25f, 0.03f, 0f);
            bay.transform.localScale = new Vector3(3.5f, 0.02f, 18.0f);
            bay.GetComponent<Renderer>().sharedMaterial = greyMat;
            UnityEngine.Object.DestroyImmediate(bay.GetComponent<Collider>());

            GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curb.name = "Curb";
            curb.transform.SetParent(stopParent.transform, false);
            curb.transform.localPosition = new Vector3(5.30f, 0.15f, 0f);
            curb.transform.localScale = new Vector3(0.6f, 0.3f, 18.0f);
            curb.GetComponent<Renderer>().sharedMaterial = curbMat;

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(stopParent.transform, false);
            post.transform.localPosition = new Vector3(6.80f, 1.5f, 0f);
            post.transform.localScale = new Vector3(0.3f, 3.0f, 0.3f);
            post.GetComponent<Renderer>().sharedMaterial = postMat;

            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "CanopyRoof";
            roof.transform.SetParent(stopParent.transform, false);
            roof.transform.localPosition = new Vector3(6.80f, 3.0f, 0f);
            roof.transform.localScale = new Vector3(2.5f, 0.15f, 4.0f);
            roof.GetComponent<Renderer>().sharedMaterial = postMat;
        }

        private static void MergeStop18Into17(Transform stop17, Transform stop18)
        {
            Transform post17 = stop17.Find("Post");
            Transform roof17 = stop17.Find("CanopyRoof");
            Transform post18 = stop18.Find("Post");
            Transform roof18 = stop18.Find("CanopyRoof");

            Vector3 p17 = post17 != null ? post17.position : stop17.position;
            Vector3 p18 = post18 != null ? post18.position : stop18.position;
            float spanDist = Vector3.Distance(new Vector3(p17.x, 0f, p17.z), new Vector3(p18.x, 0f, p18.z));

            // Centrar Stop_LC-17 entre ambos postes manteniendo su orientación paralela a la calzada
            Vector3 mid = (stop17.position + stop18.position) * 0.5f;
            stop17.position = mid;

            float bayLength = Mathf.Max(26.0f, spanDist + 10.0f);
            float zoneLength = Mathf.Max(34.0f, spanDist + 18.0f);

            Transform bay = stop17.Find("StopBayMarking");
            if (bay != null)
            {
                bay.localScale = new Vector3(bay.localScale.x, bay.localScale.y, bayLength);
            }

            Transform curb = stop17.Find("Curb");
            if (curb != null)
            {
                curb.localScale = new Vector3(curb.localScale.x, curb.localScale.y, bayLength);
            }

            Transform zone = stop17.Find("StopZone");
            if (zone != null && zone.TryGetComponent<BoxCollider>(out var bc))
            {
                bc.size = new Vector3(bc.size.x, bc.size.y, zoneLength);
            }

            // Conservar ambas marquesinas como Post_1/CanopyRoof_1 y Post_2/CanopyRoof_2
            if (post17 != null)
            {
                post17.name = "Post_1";
                post17.position = p17;
            }
            if (roof17 != null)
            {
                Vector3 r17Pos = roof17.position;
                roof17.name = "CanopyRoof_1";
                roof17.position = new Vector3(p17.x, r17Pos.y, p17.z);
            }

            if (post18 != null)
            {
                post18.SetParent(stop17, true);
                post18.name = "Post_2";
                post18.localRotation = Quaternion.identity;
            }
            if (roof18 != null)
            {
                roof18.SetParent(stop17, true);
                roof18.name = "CanopyRoof_2";
                roof18.localRotation = Quaternion.identity;
            }
        }

        private static Material GetOrCreateMaterial(string assetPath, Color color)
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
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrLoadMaterial(string assetPath, Color fallbackColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            mat.color = fallbackColor;
            return mat;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == name) return go;
            }
            return null;
        }
    }
}
