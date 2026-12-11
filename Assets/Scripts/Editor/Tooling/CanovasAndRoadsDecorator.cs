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
    /// Completa bancos y papeleras en Cánovas, arbustos en Cánovas Sur, farolas Park-Lamp7 en rutas
    /// y añade colliders físicos a todos los elementos decorativos añadidos.
    /// </summary>
    public static class CanovasAndRoadsDecorator
    {
        private const string Bench1PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bench1.prefab";
        private const string Bin5PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Bin5.prefab";
        private const string Bush2PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 2 Variant.prefab";
        private const string Lamp7PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Lamp7.prefab";

        private const string Fence5PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence5.prefab";
        private const string Fence10PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence10.prefab";

        private const string Tree1PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 1 (1) Variant.prefab";
        private const string Tree2PrefabPath = "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/tree 2 (1) Variant.prefab";

        private static readonly string[] ExtraVegPrefabs =
        {
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 1 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/bush 2 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/berry bush 1 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/berry bush 2 Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 1 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 2 (2) Variant.prefab",
            "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/Nature Models/Prefabs/grass 3 (5) Variant.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_02.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Bush_03.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Flowers_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Flowers_02.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Grass_01.prefab",
            "Assets/Imported/Environment/SimpleNaturePack/Prefabs/Grass_02.prefab"
        };

        private const string Fence7PrefabPath = "Assets/Imported/Environment/FastMesh/Prefabs/Park/Park-Fence7.prefab";

        public static string NudgeFence7PerpendicularOffHighway(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject f7Root = GameObject.Find("Park_AdditionalFences7");
            if (f7Root == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Park_AdditionalFences7.\"}";
            }

            int n = f7Root.transform.childCount;
            int nudged = 0;
            int stillOnHighway = 0;

            for (int i = 0; i < n; i++)
            {
                Transform f = f7Root.transform.GetChild(i);
                if (!Fence7TouchesHighway(f.position, f.right)) continue;

                Vector2 perp = new Vector2(f.forward.x, f.forward.z).normalized;
                bool found = false;
                Vector2 bestPos = new Vector2(f.position.x, f.position.z);

                for (float d = 0.5f; d <= 10.0f; d += 0.5f)
                {
                    Vector2 cPos = new Vector2(f.position.x, f.position.z) + perp * d;
                    Vector2 cNeg = new Vector2(f.position.x, f.position.z) - perp * d;

                    bool okPos = !Fence7TouchesHighway(new Vector3(cPos.x, f.position.y, cPos.y), f.right);
                    bool okNeg = !Fence7TouchesHighway(new Vector3(cNeg.x, f.position.y, cNeg.y), f.right);

                    if (okPos && okNeg)
                    {
                        // Elegir el lado que esté sobre/junto a Areas:leisure
                        bestPos = IsNearLeisure2D(cPos, f.position.y, 1.5f) ? cPos : cNeg;
                        found = true;
                        break;
                    }
                    if (okPos)
                    {
                        bestPos = cPos;
                        found = true;
                        break;
                    }
                    if (okNeg)
                    {
                        bestPos = cNeg;
                        found = true;
                        break;
                    }
                }

                if (found)
                {
                    SampleTerrain(bestPos, out Vector3 hitPos, out _);
                    f.position = hitPos;
                    nudged++;
                }

                if (Fence7TouchesHighway(f.position, f.right))
                {
                    stillOnHighway++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"total\":{0},\"nudged\":{1},\"stillOnHighway\":{2}}}",
                n, nudged, stillOnHighway);
        }

        public static string FixFence7OffHighway(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject f7Root = GameObject.Find("Park_AdditionalFences7");
            if (f7Root == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Park_AdditionalFences7.\"}";
            }

            int n = f7Root.transform.childCount;
            int moved = 0;
            int stillOnHighway = 0;

            for (int i = 0; i < n; i++)
            {
                Transform f = f7Root.transform.GetChild(i);
                if (!Fence7TouchesHighway(f.position, f.right)) continue;

                // Buscar el punto de Areas:leisure más cercano y el punto libre de carretera más próximo
                Vector2 bestPos = new Vector2(f.position.x, f.position.z);
                float bestDist = float.MaxValue;
                bool found = false;

                // Muestreo radial hasta 22m para encontrar el borde de Areas:leisure fuera de Ways:highway
                for (float r = 0.5f; r <= 22.0f; r += 0.5f)
                {
                    for (int a = 0; a < 24; a++)
                    {
                        float ang = a * (Mathf.PI * 2f / 24f);
                        Vector2 cand = new Vector2(f.position.x + Mathf.Cos(ang) * r, f.position.z + Mathf.Sin(ang) * r);
                        if (IsOnHighway3D(new Vector3(cand.x, f.position.y, cand.y))) continue;

                        // Preferir puntos pegados a Areas:leisure
                        bool nearLeisure = IsNearLeisure2D(cand, f.position.y, 1.5f);
                        if (!nearLeisure) continue;

                        Vector2 right2 = new Vector2(f.right.x, f.right.z).normalized;
                        Vector3 candWorld = new Vector3(cand.x, f.position.y, cand.y);
                        if (Fence7TouchesHighway(candWorld, new Vector3(right2.x, 0f, right2.y))) continue;

                        if (r < bestDist)
                        {
                            bestDist = r;
                            bestPos = cand;
                            found = true;
                        }
                    }
                    if (found) break;
                }

                if (!found)
                {
                    // Fallback: cualquier punto cercano sin highway
                    for (float r = 0.5f; r <= 22.0f; r += 0.5f)
                    {
                        for (int a = 0; a < 24; a++)
                        {
                            float ang = a * (Mathf.PI * 2f / 24f);
                            Vector2 cand = new Vector2(f.position.x + Mathf.Cos(ang) * r, f.position.z + Mathf.Sin(ang) * r);
                            Vector3 candWorld = new Vector3(cand.x, f.position.y, cand.y);
                            if (!Fence7TouchesHighway(candWorld, f.right))
                            {
                                bestPos = cand;
                                found = true;
                                break;
                            }
                        }
                        if (found) break;
                    }
                }

                if (found)
                {
                    SampleTerrain(bestPos, out Vector3 hitPos, out _);
                    f.position = hitPos;
                    moved++;
                }

                if (Fence7TouchesHighway(f.position, f.right))
                {
                    stillOnHighway++;
                }
            }

            // Suavizar rotaciones de las vallas movidas según sus vecinas
            for (int i = 0; i < n; i++)
            {
                Transform f = f7Root.transform.GetChild(i);
                Vector3 prev = f7Root.transform.GetChild(Mathf.Max(0, i - 1)).position;
                Vector3 next = f7Root.transform.GetChild(Mathf.Min(n - 1, i + 1)).position;
                Vector2 dir2 = new Vector2(next.x - prev.x, next.z - prev.z);
                if (dir2.sqrMagnitude > 1e-4f)
                {
                    dir2.Normalize();
                    SampleTerrain(new Vector2(f.position.x, f.position.z), out Vector3 hp, out Vector3 hn);
                    Vector3 right = Vector3.ProjectOnPlane(new Vector3(dir2.x, 0f, dir2.y), hn).normalized;
                    if (right.sqrMagnitude < 1e-4f) right = new Vector3(dir2.x, 0f, dir2.y).normalized;
                    Vector3 fwd = Vector3.Cross(right, hn).normalized;
                    f.position = hp;
                    f.rotation = Quaternion.LookRotation(fwd, hn);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"total\":{0},\"moved\":{1},\"stillOnHighway\":{2}}}",
                n, moved, stillOnHighway);
        }

        private static bool Fence7TouchesHighway(Vector3 pos, Vector3 right)
        {
            return IsOnHighway3D(pos) ||
                   IsOnHighway3D(pos + right * 1.35f) ||
                   IsOnHighway3D(pos - right * 1.35f);
        }

        private static bool IsNearLeisure2D(Vector2 xz, float refY, float radius)
        {
            Vector2[] offsets =
            {
                Vector2.zero,
                new Vector2(radius, 0f), new Vector2(-radius, 0f),
                new Vector2(0f, radius), new Vector2(0f, -radius)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 o = new Vector3(xz.x + offsets[i].x, refY + 20f, xz.y + offsets[i].y);
                foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 50f))
                {
                    if (h.collider.name.IndexOf("leisure", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            return false;
        }

        public static string RebuildAdditionalFences7(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject f7Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence7PrefabPath);
            if (f7Prefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"Falta Park-Fence7.prefab.\"}";
            }

            GameObject f7Root = GetOrCreateCleanRoot("Park_AdditionalFences7");
            Vector2[] f7Ctrl =
            {
                new Vector2(903.15f, -440.27f), // (7)
                new Vector2(861.02f, -418.43f), // base
                new Vector2(843.52f, -440.20f), // (1)
                new Vector2(807.93f, -503.04f), // (2)
                new Vector2(782.67f, -523.61f), // (3)
                new Vector2(783.86f, -542.36f), // (4)
                new Vector2(784.22f, -550.34f), // (5)
                new Vector2(795.28f, -565.36f)  // (6)
            };
            int f7Count = PlaceFenceChainCatmullRom(f7Prefab, f7Root.transform, "Fence7_Curve", f7Ctrl, 2.85f, new Vector3(1.32f, 1.66f, 1.32f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return $"{{\"status\":\"success\",\"fence7Placed\":{f7Count}}}";
        }

        public static string DecorateAdditionalFences(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject f7Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence7PrefabPath);
            GameObject f10Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence10PrefabPath);
            GameObject f5Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence5PrefabPath);
            if (f7Prefab == null || f10Prefab == null || f5Prefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"Faltan prefabs Park-Fence5, Park-Fence7 o Park-Fence10.\"}";
            }

            // 1. Tramo curvo Park-Fence7 desde (7) hasta (6)
            DestroyByExactNames(scene, new[]
            {
                "Park-Fence7 (7)", "Park-Fence7", "Park-Fence7 (1)", "Park-Fence7 (2)",
                "Park-Fence7 (3)", "Park-Fence7 (4)", "Park-Fence7 (5)", "Park-Fence7 (6)"
            });

            GameObject f7Root = GetOrCreateCleanRoot("Park_AdditionalFences7");
            Vector2[] f7Ctrl =
            {
                new Vector2(903.15f, -440.27f), // (7)
                new Vector2(861.02f, -418.43f), // base
                new Vector2(843.52f, -440.20f), // (1)
                new Vector2(807.93f, -503.04f), // (2)
                new Vector2(782.67f, -523.61f), // (3)
                new Vector2(783.86f, -542.36f), // (4)
                new Vector2(784.22f, -550.34f), // (5)
                new Vector2(795.28f, -565.36f)  // (6)
            };
            int f7Count = PlaceFenceChainCatmullRom(f7Prefab, f7Root.transform, "Fence7_Curve", f7Ctrl, 2.85f, new Vector3(1.32f, 1.66f, 1.32f));

            // 2. Tramos Park-Fence10: (18)->(14) y (19)->(20)
            DestroyByExactNames(scene, new[]
            {
                "Park-Fence10_076 (18)", "Park-Fence10_076 (14)",
                "Park-Fence10_076 (19)", "Park-Fence10_076 (20)"
            });

            GameObject f10Root = GetOrCreateCleanRoot("Park_AdditionalFences10");
            const float f10Scale = 3.07f;
            const float f10Step = 7.05f;

            Vector2 p18 = new Vector2(615.81f, -503.55f);
            Vector2 dir18 = new Vector2(-Mathf.Cos(328.3f * Mathf.Deg2Rad), Mathf.Sin(328.3f * Mathf.Deg2Rad));
            Vector2 p14 = new Vector2(565.58f, -521.77f);
            Vector2 dir14 = new Vector2(-Mathf.Cos(312.3f * Mathf.Deg2Rad), Mathf.Sin(312.3f * Mathf.Deg2Rad));
            int f10A = PlaceFence10Hermite(f10Prefab, f10Root.transform, "Fence10_18_14", p18, dir18, p14, dir14, f10Step, f10Scale);

            Vector2 p19 = new Vector2(667.00f, -480.42f);
            Vector2 dir19 = new Vector2(-Mathf.Cos(23.6f * Mathf.Deg2Rad), Mathf.Sin(23.6f * Mathf.Deg2Rad));
            Vector2 p20 = new Vector2(627.82f, -443.60f);
            Vector2 dir20 = new Vector2(-Mathf.Cos(96.2f * Mathf.Deg2Rad), Mathf.Sin(96.2f * Mathf.Deg2Rad));
            int f10B = PlaceFence10Hermite(f10Prefab, f10Root.transform, "Fence10_19_20", p19, dir19, p20, dir20, f10Step, f10Scale);

            // 3. Tramo Park-Fence5 desde S005(1) -> S005(2) (esquina) -> S005(3)
            DestroyByExactNames(scene, new[]
            {
                "Park-Fence5_S005 (1)", "Park-Fence5_S005 (2)", "Park-Fence5_S005 (3)"
            });

            GameObject f5Root = GetOrCreateCleanRoot("Park_AdditionalFences5");
            Vector2 s1 = new Vector2(496.77f, -500.69f);
            Vector2 s2 = new Vector2(319.56f, -527.46f);
            Vector2 s3 = new Vector2(327.33f, -551.53f);

            int f5Side1 = PlaceFence5StraightMerged(f5Prefab, f5Root.transform, "Fence5_S1_S2", s1, s2, 10.95f, 4.47f);

            // Esquina sin fusionar pilares: iniciar lado 2 desde el extremo oeste de S005(2) + margen
            Vector2 dir12 = (s2 - s1).normalized;
            Vector2 cornerStart = s2 + dir12 * 6.975f;
            Vector2 dir23 = (s3 - cornerStart).normalized;
            Vector2 side2FirstCenter = cornerStart + dir23 * 6.975f;
            int f5Side2 = PlaceFence5StraightMerged(f5Prefab, f5Root.transform, "Fence5_S2_S3", side2FirstCenter, s3, 10.95f, 4.47f);

            EnsureCollidersOnAllAddedProps(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"fence7Placed\":{0},\"fence10_18_14\":{1},\"fence10_19_20\":{2},\"fence5Placed\":{3}}}",
                f7Count, f10A, f10B, f5Side1 + f5Side2);
        }

        private static int PlaceFenceChainCatmullRom(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2[] ctrl,
            float step,
            Vector3 scale)
        {
            List<Vector2> dense = new List<Vector2>();
            for (int seg = 0; seg < ctrl.Length - 1; seg++)
            {
                Vector2 p0 = seg == 0 ? ctrl[0] - (ctrl[1] - ctrl[0]) : ctrl[seg - 1];
                Vector2 p1 = ctrl[seg];
                Vector2 p2 = ctrl[seg + 1];
                Vector2 p3 = seg + 2 < ctrl.Length ? ctrl[seg + 2] : ctrl[ctrl.Length - 1] + (ctrl[ctrl.Length - 1] - ctrl[ctrl.Length - 2]);

                int sub = 25;
                int startI = seg == 0 ? 0 : 1;
                for (int i = startI; i <= sub; i++)
                {
                    dense.Add(CatmullRom(p0, p1, p2, p3, (float)i / sub));
                }
            }

            float totalLen = 0f;
            float[] cum = new float[dense.Count];
            for (int i = 1; i < dense.Count; i++)
            {
                totalLen += Vector2.Distance(dense[i - 1], dense[i]);
                cum[i] = totalLen;
            }

            int intervals = Mathf.Max(1, Mathf.RoundToInt(totalLen / step));
            int count = intervals + 1;
            for (int k = 0; k < count; k++)
            {
                float target = totalLen * ((float)k / intervals);
                int idx = 0;
                while (idx < cum.Length - 2 && cum[idx + 1] < target) idx++;
                float segLen = Mathf.Max(1e-4f, cum[idx + 1] - cum[idx]);
                float lt = Mathf.Clamp01((target - cum[idx]) / segLen);
                Vector2 pos = Vector2.Lerp(dense[idx], dense[idx + 1], lt);
                Vector2 dir = (dense[idx + 1] - dense[idx]).normalized;

                SampleTerrain(pos, out Vector3 hitPos, out Vector3 hitNormal);
                Vector3 right = Vector3.ProjectOnPlane(new Vector3(dir.x, 0f, dir.y), hitNormal).normalized;
                if (right.sqrMagnitude < 1e-4f) right = new Vector3(dir.x, 0f, dir.y).normalized;
                Vector3 fwd = Vector3.Cross(right, hitNormal).normalized;

                GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
                go.name = $"{prefix}_{k + 1:D3}";
                go.transform.position = hitPos;
                go.transform.rotation = Quaternion.LookRotation(fwd, hitNormal);
                go.transform.localScale = scale;
            }
            return count;
        }

        private static int PlaceFence5StraightMerged(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2 startCenter,
            Vector2 endCenter,
            float step,
            float scale)
        {
            Vector2 ab = endCenter - startCenter;
            float len = ab.magnitude;
            if (len < 1f) return 0;
            Vector2 dir = ab / len;
            int intervals = Mathf.Max(1, Mathf.RoundToInt(len / step));
            int count = intervals + 1;
            for (int k = 0; k < count; k++)
            {
                Vector2 pos = Vector2.Lerp(startCenter, endCenter, (float)k / intervals);
                SpawnFenceOnTerrain(prefab, parent, $"{prefix}_{k + 1:D3}", pos, dir, scale);
            }
            return count;
        }

        public static string FixPlazaTorosAndPopulateAllGreenZones(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            // 1. Corregir vallas Park_PlazaTorosFences5 para que ninguna pise Ways:highway
            int fencesRemoved = FixPlazaTorosFencesOffHighway(out int fencesNudged);

            // 2. Crear zona verde triangular junto a PlazaToros_Fence10_A_003 y poblarla con árboles y arbustos
            int triTrees = CreateAndPopulatePlazaTorosGreenTriangle(out int triBushes, out int triVerts);

            // 3. Poblar todas las zonas verdes de Cáceres (Areas:leisure) con árboles de Cánovas y vegetación variada
            int caceresTrees = PopulateAllCaceresLeisureZones(out int caceresFlora);

            EnsureCollidersOnAllAddedProps(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"fencesNudged\":{0},\"fencesRemoved\":{1},\"triVerts\":{2},\"triTrees\":{3},\"triBushes\":{4},\"caceresTrees\":{5},\"caceresFlora\":{6}}}",
                fencesNudged, fencesRemoved, triVerts, triTrees, triBushes, caceresTrees, caceresFlora);
        }

        private static int FixPlazaTorosFencesOffHighway(out int nudgedCount)
        {
            nudgedCount = 0;
            GameObject f5Root = GameObject.Find("Park_PlazaTorosFences5");
            if (f5Root == null || f5Root.transform.childCount == 0) return 0;

            Vector3 centroid = Vector3.zero;
            int n = f5Root.transform.childCount;
            for (int i = 0; i < n; i++) centroid += f5Root.transform.GetChild(i).position;
            centroid /= n;

            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < n; i++)
            {
                Transform f = f5Root.transform.GetChild(i);
                if (!FenceTouchesHighway(f.position, f.right)) continue;

                Vector2 inward = new Vector2(centroid.x - f.position.x, centroid.z - f.position.z).normalized;
                bool fixedPos = false;
                for (float step = 1.0f; step <= 8.0f; step += 1.0f)
                {
                    Vector2 candXz = new Vector2(f.position.x, f.position.z) + inward * step;
                    SampleTerrain(candXz, out Vector3 hitPos, out _);
                    if (!FenceTouchesHighway(hitPos, f.right))
                    {
                        f.position = hitPos;
                        nudgedCount++;
                        fixedPos = true;
                        break;
                    }
                }

                if (!fixedPos)
                {
                    toDestroy.Add(f.gameObject);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }
            return toDestroy.Count;
        }

        private static bool FenceTouchesHighway(Vector3 pos, Vector3 right)
        {
            return IsOnHighway3D(pos) ||
                   IsOnHighway3D(pos + right * 2.4f) ||
                   IsOnHighway3D(pos - right * 2.4f);
        }

        private static bool IsOnHighway3D(Vector3 p)
        {
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, p.y + 20f, p.z), Vector3.down, 50f))
            {
                if (h.collider.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static int CreateAndPopulatePlazaTorosGreenTriangle(out int bushCount, out int hullVertCount)
        {
            bushCount = 0;
            hullVertCount = 0;

            GameObject existing = GameObject.Find("PlazaToros_GreenTriangle");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            GameObject a3 = GameObject.Find("PlazaToros_Fence10_A_003");
            if (a3 == null) return 0;

            // Probar ambos lados de la valla A_003 para encontrar la parcela triangular cerrada por carreteras
            Vector2 seed = Vector2.zero;
            List<Vector2> regionPts = null;
            Vector2[] candidates =
            {
                new Vector2(a3.transform.position.x + a3.transform.forward.x * 10f, a3.transform.position.z + a3.transform.forward.z * 10f),
                new Vector2(a3.transform.position.x - a3.transform.forward.x * 10f, a3.transform.position.z - a3.transform.forward.z * 10f)
            };

            for (int c = 0; c < candidates.Length; c++)
            {
                if (IsRoadOrLeisureOrBuilding(candidates[c])) continue;
                var flooded = FloodFillOpenPatch(candidates[c], 2.0f, 80f, 1500);
                if (flooded.Count >= 10 && flooded.Count < 1400)
                {
                    seed = candidates[c];
                    regionPts = flooded;
                    break;
                }
            }

            if (regionPts == null || regionPts.Count < 3) return 0;

            List<Vector2> hull = ComputeConvexHull2D(regionPts);
            hullVertCount = hull.Count;
            if (hull.Count < 3) return 0;

            // Crear malla verde con el mismo material que Areas:leisure
            GameObject leisureGo = GameObject.Find("Areas:leisure");
            Material greenMat = leisureGo != null && leisureGo.TryGetComponent<MeshRenderer>(out var lmr)
                ? lmr.sharedMaterial
                : AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/Mat_Caceres_Nature.mat");

            GameObject greenGo = new GameObject("PlazaToros_GreenTriangle");
            MeshFilter mf = greenGo.AddComponent<MeshFilter>();
            MeshRenderer mr = greenGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = greenMat;

            Vector2 center2 = Vector2.zero;
            for (int i = 0; i < hull.Count; i++) center2 += hull[i];
            center2 /= hull.Count;

            Vector3[] verts = new Vector3[hull.Count + 1];
            SampleTerrain(center2, out Vector3 cHit, out _);
            verts[0] = cHit + Vector3.up * 0.06f;

            for (int i = 0; i < hull.Count; i++)
            {
                SampleTerrain(hull[i], out Vector3 vHit, out _);
                verts[i + 1] = vHit + Vector3.up * 0.06f;
            }

            int[] tris = new int[hull.Count * 3];
            for (int i = 0; i < hull.Count; i++)
            {
                int next = (i + 1) % hull.Count;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            Mesh mesh = new Mesh { name = "PlazaToros_GreenTriangleMesh" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;

            MeshCollider mc = greenGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // Poblar el interior del triángulo verde con árboles (como en Cánovas) y arbustos
            GameObject vegRoot = GetOrCreateCleanRoot("Park_PlazaTorosGreenVeg");
            GameObject tree1 = AssetDatabase.LoadAssetAtPath<GameObject>(Tree1PrefabPath);
            GameObject tree2 = AssetDatabase.LoadAssetAtPath<GameObject>(Tree2PrefabPath);
            List<GameObject> bushes = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                GameObject b = AssetDatabase.LoadAssetAtPath<GameObject>(ExtraVegPrefabs[i]);
                if (b != null) bushes.Add(b);
            }

            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < hull.Count; i++)
            {
                if (hull[i].x < minX) minX = hull[i].x;
                if (hull[i].x > maxX) maxX = hull[i].x;
                if (hull[i].y < minZ) minZ = hull[i].y;
                if (hull[i].y > maxZ) maxZ = hull[i].y;
            }

            System.Random rng = new System.Random(20261130);
            List<Vector2> treePts = new List<Vector2>();
            List<Vector2> bushPts = new List<Vector2>();

            for (int attempt = 0; attempt < 600 && treePts.Count < 18; attempt++)
            {
                Vector2 p = new Vector2(Mathf.Lerp(minX, maxX, (float)rng.NextDouble()), Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble()));
                if (!PointInHullWithMargin(p, hull, 2.5f)) continue;
                if (IsRoadOrLeisureOrBuilding(p)) continue;
                if (!HasMinDistance(p, treePts, 8.5f)) continue;

                GameObject pf = rng.Next(2) == 0 ? tree1 : tree2;
                float s = Mathf.Lerp(0.75f, 1.20f, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * 360f;
                SpawnPropOnTerrain(pf, vegRoot.transform, $"PlazaToros_Tree_{treePts.Count + 1:D3}", p, yaw, s);
                treePts.Add(p);
            }

            for (int attempt = 0; attempt < 800 && bushCount < 30; attempt++)
            {
                Vector2 p = new Vector2(Mathf.Lerp(minX, maxX, (float)rng.NextDouble()), Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble()));
                if (!PointInHullWithMargin(p, hull, 2.0f)) continue;
                if (IsRoadOrLeisureOrBuilding(p)) continue;
                if (!HasMinDistance(p, bushPts, 4.5f) || !HasMinDistance(p, treePts, 2.5f)) continue;

                GameObject pf = bushes[rng.Next(bushes.Count)];
                float s = Mathf.Lerp(0.75f, 1.25f, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * 360f;
                SpawnPropOnTerrain(pf, vegRoot.transform, $"PlazaToros_Bush_{bushCount + 1:D3}", p, yaw, s);
                bushPts.Add(p);
                bushCount++;
            }

            return treePts.Count;
        }

        private static int PopulateAllCaceresLeisureZones(out int floraCount)
        {
            floraCount = 0;
            GameObject leisureGo = GameObject.Find("Areas:leisure");
            if (leisureGo == null || !leisureGo.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) return 0;

            GameObject tree1 = AssetDatabase.LoadAssetAtPath<GameObject>(Tree1PrefabPath);
            GameObject tree2 = AssetDatabase.LoadAssetAtPath<GameObject>(Tree2PrefabPath);
            if (tree1 == null || tree2 == null) return 0;

            List<GameObject> floraPrefabs = new List<GameObject>();
            for (int i = 0; i < ExtraVegPrefabs.Length; i++)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(ExtraVegPrefabs[i]);
                if (pf != null) floraPrefabs.Add(pf);
            }

            GameObject root = GetOrCreateCleanRoot("Park_CaceresGreenVegetation");
            SpatialObstacleGrid obstacleGrid = BuildAllSceneObstaclesGrid();

            Mesh mesh = mf.sharedMesh;
            int[] tris = mesh.triangles;
            Vector3[] verts = mesh.vertices;
            Transform tf = leisureGo.transform;
            int triCount = tris.Length / 3;

            System.Random rng = new System.Random(20261201);
            int treeCount = 0;
            const int maxTrees = 1200;
            const int maxFlora = 1800;

            for (int t = 0; t < triCount; t++)
            {
                Vector3 va = tf.TransformPoint(verts[tris[t * 3]]);
                Vector3 vb = tf.TransformPoint(verts[tris[t * 3 + 1]]);
                Vector3 vc = tf.TransformPoint(verts[tris[t * 3 + 2]]);

                Vector2 a = new Vector2(va.x, va.z);
                Vector2 b = new Vector2(vb.x, vb.z);
                Vector2 c = new Vector2(vc.x, vc.z);
                float area = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;
                if (area < 12f) continue;

                // Árboles (mismos modelos que en Cánovas, tamaños variados)
                if (treeCount < maxTrees)
                {
                    int targetTrees = Mathf.Clamp(Mathf.RoundToInt(area / 550f), 0, 12);
                    if (targetTrees == 0 && area >= 120f && rng.NextDouble() < 0.35) targetTrees = 1;

                    for (int k = 0; k < targetTrees && treeCount < maxTrees; k++)
                    {
                        Vector2 p = SampleTriangle2D(a, b, c, rng);
                        if (HitsRoadOrBuilding(p)) continue;
                        if (obstacleGrid.HasConflict(p, 7.0f)) continue;

                        GameObject pf = rng.Next(2) == 0 ? tree1 : tree2;
                        float s = Mathf.Lerp(0.65f, 1.35f, (float)rng.NextDouble());
                        float yaw = (float)rng.NextDouble() * 360f;
                        SpawnPropOnTerrain(pf, root.transform, $"Caceres_Tree_{treeCount + 1:D4}", p, yaw, s);
                        obstacleGrid.AddCircle(p, 7.0f);
                        treeCount++;
                    }
                }

                // Vegetación variada (arbustos, flores, hierba, tamaños variados)
                if (floraCount < maxFlora && floraPrefabs.Count > 0)
                {
                    int targetFlora = Mathf.Clamp(Mathf.RoundToInt(area / 320f), 0, 18);
                    if (targetFlora == 0 && area >= 40f && rng.NextDouble() < 0.5) targetFlora = 1;

                    for (int k = 0; k < targetFlora && floraCount < maxFlora; k++)
                    {
                        Vector2 p = SampleTriangle2D(a, b, c, rng);
                        if (HitsRoadOrBuilding(p)) continue;
                        if (obstacleGrid.HasConflict(p, 3.2f)) continue;

                        GameObject pf = floraPrefabs[rng.Next(floraPrefabs.Count)];
                        float s = Mathf.Lerp(0.70f, 1.35f, (float)rng.NextDouble());
                        float yaw = (float)rng.NextDouble() * 360f;
                        SpawnPropOnTerrain(pf, root.transform, $"Caceres_Flora_{floraCount + 1:D4}", p, yaw, s);
                        obstacleGrid.AddCircle(p, 3.0f);
                        floraCount++;
                    }
                }
            }

            return treeCount;
        }

        private static SpatialObstacleGrid BuildAllSceneObstaclesGrid()
        {
            SpatialObstacleGrid grid = BuildObstacleGrid(new List<Vector2>());
            string[] extraGroups = { "Park_Streetlights", "Park_PlazaTorosFences10", "Park_PlazaTorosFences5", "Park_PlazaTorosGreenVeg" };
            foreach (string gn in extraGroups)
            {
                GameObject g = GameObject.Find(gn);
                if (g == null) continue;
                for (int i = 0; i < g.transform.childCount; i++)
                {
                    Vector3 p = g.transform.GetChild(i).position;
                    grid.AddCircle(new Vector2(p.x, p.z), 2.5f);
                }
            }
            return grid;
        }

        private static Vector2 SampleTriangle2D(Vector2 a, Vector2 b, Vector2 c, System.Random rng)
        {
            float r1 = Mathf.Sqrt((float)rng.NextDouble());
            float r2 = (float)rng.NextDouble();
            return (1f - r1) * a + (r1 * (1f - r2)) * b + (r1 * r2) * c;
        }

        private static void SpawnPropOnTerrain(GameObject prefab, Transform parent, string name, Vector2 xz, float yaw, float scale)
        {
            SampleTerrain(xz, out Vector3 hitPos, out Vector3 hitNormal);
            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, hitNormal) * Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        private static List<Vector2> FloodFillOpenPatch(Vector2 seed, float step, float maxRadius, int maxCells)
        {
            List<Vector2> pts = new List<Vector2>();
            HashSet<(int, int)> visited = new HashSet<(int, int)>();
            Queue<(int, int)> q = new Queue<(int, int)>();
            visited.Add((0, 0));
            q.Enqueue((0, 0));

            int[] dx = { 1, -1, 0, 0 };
            int[] dz = { 0, 0, 1, -1 };

            while (q.Count > 0 && pts.Count < maxCells)
            {
                var (ix, iz) = q.Dequeue();
                Vector2 p = seed + new Vector2(ix * step, iz * step);
                if (Vector2.Distance(p, seed) > maxRadius) continue;
                if (IsRoadOrLeisureOrBuilding(p)) continue;

                pts.Add(p);
                for (int d = 0; d < 4; d++)
                {
                    var nb = (ix + dx[d], iz + dz[d]);
                    if (visited.Add(nb)) q.Enqueue(nb);
                }
            }
            return pts;
        }

        private static bool IsRoadOrLeisureOrBuilding(Vector2 xz)
        {
            Vector3 o = new Vector3(xz.x, 600f, xz.y);
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 300f))
            {
                string n = h.collider.name;
                if (n.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("leisure", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("building", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static List<Vector2> ComputeConvexHull2D(List<Vector2> points)
        {
            if (points.Count <= 3) return new List<Vector2>(points);
            List<Vector2> pts = new List<Vector2>(points);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

            List<Vector2> lower = new List<Vector2>();
            foreach (var p in pts)
            {
                while (lower.Count >= 2 && Cross2D(lower[lower.Count - 2], lower[lower.Count - 1], p) <= 0f)
                    lower.RemoveAt(lower.Count - 1);
                lower.Add(p);
            }

            List<Vector2> upper = new List<Vector2>();
            for (int i = pts.Count - 1; i >= 0; i--)
            {
                var p = pts[i];
                while (upper.Count >= 2 && Cross2D(upper[upper.Count - 2], upper[upper.Count - 1], p) <= 0f)
                    upper.RemoveAt(upper.Count - 1);
                upper.Add(p);
            }

            lower.RemoveAt(lower.Count - 1);
            upper.RemoveAt(upper.Count - 1);
            lower.AddRange(upper);
            return lower;
        }

        private static float Cross2D(Vector2 o, Vector2 a, Vector2 b)
        {
            return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        }

        private static bool PointInHullWithMargin(Vector2 p, List<Vector2> hull, float margin)
        {
            bool inside = false;
            int n = hull.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((hull[i].y > p.y) != (hull[j].y > p.y)) &&
                    (p.x < (hull[j].x - hull[i].x) * (p.y - hull[i].y) / (hull[j].y - hull[i].y + 1e-6f) + hull[i].x))
                {
                    inside = !inside;
                }
            }
            if (!inside) return false;
            for (int i = 0; i < n; i++)
            {
                if (DistancePointToSeg2D(p, hull[i], hull[(i + 1) % n]) < margin) return false;
            }
            return true;
        }

        public static string DecoratePlazaDeToros(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            GameObject f10Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence10PrefabPath);
            GameObject f5Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fence5PrefabPath);
            if (f10Prefab == null || f5Prefab == null)
            {
                return "{\"status\":\"error\",\"message\":\"Faltan prefabs Park-Fence5 o Park-Fence10.\"}";
            }

            // 1. Rellenar tramos incompletos de Park-Fence10 en Plaza de Toros
            GameObject f10Root = GetOrCreateCleanRoot("Park_PlazaTorosFences10");
            int f10Count = 0;

            // Eliminar los marcadores que se van a rellenar (5, 6, 076, 1, 2, 7, 8)
            DestroyByExactNames(scene, new[]
            {
                "Park-Fence10_076 (5)", "Park-Fence10_076 (6)",
                "Park-Fence10_076", "Park-Fence10_076 (1)", "Park-Fence10_076 (2)",
                "Park-Fence10_076 (7)", "Park-Fence10_076 (8)"
            });

            const float f10Scale = 3.07f;
            const float f10Step = 7.05f;

            // Tramo A: línea recta de (5) a (6)
            f10Count += PlaceFence10Straight(
                f10Prefab, f10Root.transform, "PlazaToros_Fence10_A",
                new Vector2(1519.52f, -218.56f),
                new Vector2(1485.80f, -244.57f),
                f10Step, f10Scale);

            // Tramo B: curva de 076 -> 076(2) -> 076(1)
            f10Count += PlaceFence10Curve3Pts(
                f10Prefab, f10Root.transform, "PlazaToros_Fence10_B",
                new Vector2(1495.36f, -202.57f),
                new Vector2(1457.32f, -208.79f),
                new Vector2(1442.20f, -190.79f),
                f10Step, f10Scale);

            // Tramo C: curva de 076(7) a 076(8)
            Vector2 p7 = new Vector2(1366.48f, -312.89f);
            Vector2 dir7 = new Vector2(Mathf.Cos(141.3f * Mathf.Deg2Rad), -Mathf.Sin(141.3f * Mathf.Deg2Rad));
            Vector2 p8 = new Vector2(1211.41f, -357.78f);
            Vector2 dir8 = new Vector2(Mathf.Cos(192.9f * Mathf.Deg2Rad), -Mathf.Sin(192.9f * Mathf.Deg2Rad));
            f10Count += PlaceFence10Hermite(
                f10Prefab, f10Root.transform, "PlazaToros_Fence10_C",
                p7, dir7, p8, dir8, f10Step, f10Scale);

            // 2. Rodear zona triangular con Park-Fence5 (escala 1.87)
            // Eliminar los 6 marcadores Park-Fence5 colocados en Plaza de Toros
            List<GameObject> userF5 = new List<GameObject>();
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name.StartsWith("Park_", StringComparison.Ordinal)) continue;
                CollectPrefabMatches(r, "Park-Fence5", userF5);
            }
            for (int i = 0; i < userF5.Count; i++)
            {
                if (userF5[i] != null) UnityEngine.Object.DestroyImmediate(userF5[i]);
            }

            // 3 rectas definidas por los pares de marcadores del usuario
            Vector2 l1A = new Vector2(1449.30f, -423.93f);
            Vector2 l1B = new Vector2(1453.07f, -441.73f);
            Vector2 l2A = new Vector2(1367.40f, -459.90f);
            Vector2 l2B = new Vector2(1295.50f, -426.40f);
            Vector2 l3A = new Vector2(1320.57f, -374.94f);
            Vector2 l3B = new Vector2(1378.60f, -340.97f);

            LineIntersection2D(l1A, l1B - l1A, l2A, l2B - l2A, out Vector2 c12);
            LineIntersection2D(l2A, l2B - l2A, l3A, l3B - l3A, out Vector2 c23);
            LineIntersection2D(l3A, l3B - l3A, l1A, l1B - l1A, out Vector2 c31);

            GameObject f5Root = GetOrCreateCleanRoot("Park_PlazaTorosFences5");
            int f5Count = 0;
            const float f5Scale = 1.87f;
            const float f5FullLen = 5.834f;
            const float f5MergedStep = 4.58f;

            f5Count += PlaceFence5TriangleSide(f5Prefab, f5Root.transform, "PlazaToros_Fence5_Side1", c31, c12, f5FullLen, f5MergedStep, f5Scale);
            f5Count += PlaceFence5TriangleSide(f5Prefab, f5Root.transform, "PlazaToros_Fence5_Side2", c12, c23, f5FullLen, f5MergedStep, f5Scale);
            f5Count += PlaceFence5TriangleSide(f5Prefab, f5Root.transform, "PlazaToros_Fence5_Side3", c23, c31, f5FullLen, f5MergedStep, f5Scale);

            EnsureCollidersOnAllAddedProps(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"fence10Placed\":{0},\"fence5TrianglePlaced\":{1},\"removedF5Markers\":{2}}}",
                f10Count, f5Count, userF5.Count);
        }

        private static int PlaceFence10Straight(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2 start,
            Vector2 end,
            float step,
            float scale)
        {
            Vector2 ab = end - start;
            float len = ab.magnitude;
            Vector2 dir = ab / len;
            int intervals = Mathf.Max(1, Mathf.RoundToInt(len / step));
            int count = intervals + 1;
            for (int k = 0; k < count; k++)
            {
                Vector2 pos = Vector2.Lerp(start, end, (float)k / intervals);
                SpawnFenceOnTerrain(prefab, parent, $"{prefix}_{k + 1:D3}", pos, dir, scale);
            }
            return count;
        }

        private static int PlaceFence10Curve3Pts(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2 p0,
            Vector2 p1,
            Vector2 p2,
            float step,
            float scale)
        {
            // Muestreo denso de Catmull-Rom entre p0 -> p1 -> p2
            Vector2 pPrev = p0 - (p1 - p0);
            Vector2 pNext = p2 + (p2 - p1);
            List<Vector2> dense = new List<Vector2>();
            for (int i = 0; i <= 40; i++) dense.Add(CatmullRom(pPrev, p0, p1, p2, i / 40f));
            for (int i = 1; i <= 40; i++) dense.Add(CatmullRom(p0, p1, p2, pNext, i / 40f));
            return PlaceFence10AlongDenseCurve(prefab, parent, prefix, dense, step, scale);
        }

        private static int PlaceFence10Hermite(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2 p0,
            Vector2 dir0,
            Vector2 p1,
            Vector2 dir1,
            float step,
            float scale)
        {
            float chord = Vector2.Distance(p0, p1);
            Vector2 m0 = dir0.normalized * chord;
            Vector2 m1 = dir1.normalized * chord;
            List<Vector2> dense = new List<Vector2>();
            for (int i = 0; i <= 80; i++)
            {
                float t = i / 80f;
                float t2 = t * t;
                float t3 = t2 * t;
                Vector2 pt = (2f * t3 - 3f * t2 + 1f) * p0 +
                             (t3 - 2f * t2 + t) * m0 +
                             (-2f * t3 + 3f * t2) * p1 +
                             (t3 - t2) * m1;
                dense.Add(pt);
            }
            return PlaceFence10AlongDenseCurve(prefab, parent, prefix, dense, step, scale);
        }

        private static int PlaceFence10AlongDenseCurve(
            GameObject prefab,
            Transform parent,
            string prefix,
            List<Vector2> dense,
            float step,
            float scale)
        {
            float totalLen = 0f;
            float[] cum = new float[dense.Count];
            for (int i = 1; i < dense.Count; i++)
            {
                totalLen += Vector2.Distance(dense[i - 1], dense[i]);
                cum[i] = totalLen;
            }

            int intervals = Mathf.Max(1, Mathf.RoundToInt(totalLen / step));
            int count = intervals + 1;
            for (int k = 0; k < count; k++)
            {
                float target = totalLen * ((float)k / intervals);
                int idx = 0;
                while (idx < cum.Length - 2 && cum[idx + 1] < target) idx++;
                float segLen = Mathf.Max(1e-4f, cum[idx + 1] - cum[idx]);
                float lt = Mathf.Clamp01((target - cum[idx]) / segLen);
                Vector2 pos = Vector2.Lerp(dense[idx], dense[idx + 1], lt);
                Vector2 dir = (dense[idx + 1] - dense[idx]).normalized;
                SpawnFenceOnTerrain(prefab, parent, $"{prefix}_{k + 1:D3}", pos, dir, scale);
            }
            return count;
        }

        private static int PlaceFence5TriangleSide(
            GameObject prefab,
            Transform parent,
            string prefix,
            Vector2 a,
            Vector2 b,
            float fullLen,
            float mergedStep,
            float scale)
        {
            Vector2 ab = b - a;
            float len = ab.magnitude;
            if (len < 2f) return 0;
            Vector2 dir = ab / len;

            int count = Mathf.Max(1, Mathf.RoundToInt((len - 1.25f) / mergedStep));
            float startOff = fullLen * 0.5f;
            float endOff = len - fullLen * 0.5f;

            for (int k = 0; k < count; k++)
            {
                float dist = count == 1 || endOff <= startOff
                    ? len * 0.5f
                    : Mathf.Lerp(startOff, endOff, (float)k / (count - 1));
                Vector2 pos = a + dir * dist;
                SpawnFenceOnTerrain(prefab, parent, $"{prefix}_{k + 1:D3}", pos, dir, scale);
            }
            return count;
        }

        private static void SpawnFenceOnTerrain(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 xz,
            Vector2 dir2,
            float scale)
        {
            SampleTerrain(xz, out Vector3 hitPos, out Vector3 hitNormal);
            Vector3 right = Vector3.ProjectOnPlane(new Vector3(dir2.x, 0f, dir2.y), hitNormal).normalized;
            if (right.sqrMagnitude < 1e-4f) right = new Vector3(dir2.x, 0f, dir2.y).normalized;
            Vector3 fwd = Vector3.Cross(right, hitNormal).normalized;

            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.LookRotation(fwd, hitNormal);
            go.transform.localScale = Vector3.one * scale;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) +
                           (-p0 + p2) * t +
                           (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static bool LineIntersection2D(Vector2 p1, Vector2 d1, Vector2 p2, Vector2 d2, out Vector2 intersection)
        {
            float denom = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(denom) < 1e-5f)
            {
                intersection = (p1 + p2) * 0.5f;
                return false;
            }
            Vector2 diff = p2 - p1;
            float t = (diff.x * d2.y - diff.y * d2.x) / denom;
            intersection = p1 + d1 * t;
            return true;
        }

        private static void DestroyByExactNames(Scene scene, string[] names)
        {
            HashSet<string> set = new HashSet<string>(names, StringComparer.Ordinal);
            List<GameObject> toDestroy = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectByName(root, set, toDestroy);
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null) UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }
        }

        private static void CollectByName(GameObject go, HashSet<string> names, List<GameObject> result)
        {
            if (names.Contains(go.name))
            {
                result.Add(go);
                return;
            }
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) CollectByName(t.GetChild(i).gameObject, names, result);
        }

        public static string RunAll(string argsJson = null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return "{\"status\":\"error\",\"message\":\"No hay escena activa cargada.\"}";
            }

            DecorateCanovasBenchesBinsAndSouthBushes(
                out int canovasBenches,
                out int canovasBins,
                out int southBushes);

            int lampsPlaced = PlaceRouteStreetlights();
            int collidersAdded = EnsureCollidersOnAllAddedProps(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"canovasBenches\":{0},\"canovasBins\":{1},\"southBushes\":{2},\"lamps7\":{3},\"collidersAdded\":{4}}}",
                canovasBenches, canovasBins, southBushes, lampsPlaced, collidersAdded);
        }

        private static void DecorateCanovasBenchesBinsAndSouthBushes(
            out int totalBenches,
            out int totalBins,
            out int totalSouthBushes)
        {
            totalBenches = 0;
            totalBins = 0;
            totalSouthBushes = 0;

            GameObject benchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bench1PrefabPath);
            GameObject binPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bin5PrefabPath);
            GameObject bush2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bush2PrefabPath);
            if (benchPrefab == null || binPrefab == null || bush2Prefab == null) return;

            // Eliminar los marcadores sueltos de Park-Bench1 y Park-Bin5 fuera de Park_*
            DestroyUserPropsOutsideParkGroups("Park-Bench1");
            DestroyUserPropsOutsideParkGroups("Park-Bin5");

            GameObject root = GetOrCreateCleanRoot("Park_CanovasBenchesAndBins");
            GameObject southBushRoot = GetOrCreateCleanRoot("Park_CanovasSouthBushes2");

            // 1. Parte larga de Cánovas: dos lados paralelos al paseo (~10.5m hacia el interior)
            // Lado oeste: desde (1661.0, 962.0) hasta (1856.0, 1296.0)
            // Lado este: desplazado ligeramente hacia el oeste (-2.5m X) para no fusionarse con árboles/arbustos
            Vector2 mainWestStart = new Vector2(1661.0f, 962.0f);
            Vector2 mainWestEnd = new Vector2(1856.0f, 1296.0f);
            Vector2 mainEastStart = new Vector2(1686.5f, 957.5f);
            Vector2 mainEastEnd = new Vector2(1881.5f, 1289.5f);

            PlaceBenchBinLine(
                benchPrefab, binPrefab, root.transform, "CanovasMain_W",
                mainWestStart, mainWestEnd, inwardRight: true, skipPicnicZone: true,
                ref totalBenches, ref totalBins);

            PlaceBenchBinLine(
                benchPrefab, binPrefab, root.transform, "CanovasMain_E",
                mainEastStart, mainEastEnd, inwardRight: false, skipPicnicZone: true,
                ref totalBenches, ref totalBins);

            // 2. Cuadradito de Cánovas Sur: X=[1560..1662], Z=[798..914]
            // Lado oeste: (1571.0, 834.0) -> (1609.0, 899.0)
            // Lado este: (1606.0, 814.0) -> (1644.0, 879.0)
            Vector2 southWestStart = new Vector2(1571.0f, 834.0f);
            Vector2 southWestEnd = new Vector2(1609.0f, 899.0f);
            Vector2 southEastStart = new Vector2(1606.0f, 814.0f);
            Vector2 southEastEnd = new Vector2(1644.0f, 879.0f);

            PlaceBenchBinLine(
                benchPrefab, binPrefab, root.transform, "CanovasSouth_W",
                southWestStart, southWestEnd, inwardRight: true, skipPicnicZone: false,
                ref totalBenches, ref totalBins);

            PlaceBenchBinLine(
                benchPrefab, binPrefab, root.transform, "CanovasSouth_E",
                southEastStart, southEastEnd, inwardRight: false, skipPicnicZone: false,
                ref totalBenches, ref totalBins);

            // Arbustos bush 2 Variant en Cánovas Sur (igual que en la parte larga, ~11m de paso)
            totalSouthBushes += PlaceBush2Line(bush2Prefab, southBushRoot.transform, "CanovasSouth_Bush2_W", southWestStart, southWestEnd, 11.0f);
            totalSouthBushes += PlaceBush2Line(bush2Prefab, southBushRoot.transform, "CanovasSouth_Bush2_E", southEastStart, southEastEnd, 11.0f);
        }

        private static void PlaceBenchBinLine(
            GameObject benchPrefab,
            GameObject binPrefab,
            Transform parent,
            string prefix,
            Vector2 start,
            Vector2 end,
            bool inwardRight,
            bool skipPicnicZone,
            ref int benchCount,
            ref int binCount)
        {
            Vector2 ab = end - start;
            float len = ab.magnitude;
            if (len < 10f) return;

            Vector2 dir = ab / len;
            // Facing inward toward the center of the promenade
            Vector2 facing2 = inwardRight ? new Vector2(dir.y, -dir.x) : new Vector2(-dir.y, dir.x);

            // Ciclo de 35m: banco en 0m, banco en 17.5m, papelera en 24.5m (1 papelera cada 2 bancos)
            const float cycleLen = 35.0f;
            float d = 4.0f;
            while (d <= len - 4.0f)
            {
                TrySpawnBenchOrBin(benchPrefab, parent, $"{prefix}_Bench_{benchCount + 1:D3}", start + dir * d, facing2, skipPicnicZone, ref benchCount);
                if (d + 17.5f <= len - 4.0f)
                {
                    TrySpawnBenchOrBin(benchPrefab, parent, $"{prefix}_Bench_{benchCount + 1:D3}", start + dir * (d + 17.5f), facing2, skipPicnicZone, ref benchCount);
                }
                if (d + 24.5f <= len - 4.0f)
                {
                    TrySpawnBenchOrBin(binPrefab, parent, $"{prefix}_Bin_{binCount + 1:D3}", start + dir * (d + 24.5f), facing2, skipPicnicZone, ref binCount);
                }
                d += cycleLen;
            }
        }

        private static void TrySpawnBenchOrBin(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 xz,
            Vector2 facing2,
            bool skipPicnicZone,
            ref int counter)
        {
            if (skipPicnicZone && xz.x >= 1758f && xz.x <= 1806f && xz.y >= 1122f && xz.y <= 1186f)
            {
                return;
            }

            if (HitsRoadOrBuilding(xz)) return;

            SampleTerrain(xz, out Vector3 hitPos, out Vector3 hitNormal);
            Vector3 fwd = Vector3.ProjectOnPlane(new Vector3(facing2.x, 0f, facing2.y), hitNormal).normalized;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;

            GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            go.name = name;
            go.transform.position = hitPos;
            go.transform.rotation = Quaternion.LookRotation(fwd, hitNormal);
            go.transform.localScale = Vector3.one;
            counter++;
        }

        private static int PlaceBush2Line(
            GameObject bushPrefab,
            Transform parent,
            string prefix,
            Vector2 start,
            Vector2 end,
            float step)
        {
            Vector2 ab = end - start;
            float len = ab.magnitude;
            if (len < 4f) return 0;

            Vector2 dir = ab / len;
            int count = Mathf.Max(2, Mathf.FloorToInt(len / step) + 1);
            int placed = 0;

            for (int k = 0; k < count; k++)
            {
                float t = (float)k / (count - 1);
                Vector2 xz = Vector2.Lerp(start, end, t);
                if (HitsRoadOrBuilding(xz)) continue;

                SampleTerrain(xz, out Vector3 hitPos, out Vector3 hitNormal);
                Vector3 fwd = Vector3.ProjectOnPlane(new Vector3(dir.x, 0f, dir.y), hitNormal).normalized;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;

                GameObject go = PrefabUtility.InstantiatePrefab(bushPrefab, parent) as GameObject;
                go.name = $"{prefix}_{placed + 1:D3}";
                go.transform.position = hitPos;
                go.transform.rotation = Quaternion.LookRotation(fwd, hitNormal);
                go.transform.localScale = Vector3.one;
                placed++;
            }

            return placed;
        }

        private static int PlaceRouteStreetlights()
        {
            GameObject lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lamp7PrefabPath);
            GameObject hw = GameObject.Find("Ways:highway");
            GameObject stopsRoot = GameObject.Find("Stops");
            if (lampPrefab == null || hw == null || stopsRoot == null) return 0;

            if (!hw.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) return 0;

            DestroyUserPropsOutsideParkGroups("Park-Lamp7");
            GameObject root = GetOrCreateCleanRoot("Park_Streetlights");

            List<Vector2> stopPts = new List<Vector2>();
            for (int i = 0; i < stopsRoot.transform.childCount; i++)
            {
                Vector3 p = stopsRoot.transform.GetChild(i).position;
                stopPts.Add(new Vector2(p.x, p.z));
            }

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

            // Registrar aristas con su tercer vértice para conocer el lado exterior de la calzada
            Dictionary<(int, int), (int count, Vector3 a, Vector3 b, Vector3 opp)> edgeMap =
                new Dictionary<(int, int), (int, Vector3, Vector3, Vector3)>();

            for (int t = 0; t < tris.Length / 3; t++)
            {
                int ia = cid[tris[t * 3]];
                int ib = cid[tris[t * 3 + 1]];
                int ic = cid[tris[t * 3 + 2]];
                Vector3 va = wv[ia];
                Vector3 vb = wv[ib];
                Vector3 vc = wv[ic];
                AddEdgeInfo(edgeMap, ia, ib, va, vb, vc);
                AddEdgeInfo(edgeMap, ib, ic, vb, vc, va);
                AddEdgeInfo(edgeMap, ic, ia, vc, va, vb);
            }

            List<Vector2> placedPositions = new List<Vector2>();
            SpatialObstacleGrid obstacleGrid = BuildObstacleGrid(stopPts);
            Vector3 lampScale = new Vector3(1.34f, 2.32f, 1.34f);
            const float minLampSpacing = 28.0f;
            const float routeCorridorRadius = 110.0f;
            int placed = 0;

            foreach (var kv in edgeMap)
            {
                if (kv.Value.count != 1) continue;

                Vector2 a = new Vector2(kv.Value.a.x, kv.Value.a.z);
                Vector2 b = new Vector2(kv.Value.b.x, kv.Value.b.z);
                Vector2 opp = new Vector2(kv.Value.opp.x, kv.Value.opp.z);

                Vector2 ab = b - a;
                float edgeLen = ab.magnitude;
                if (edgeLen < 1.0f) continue;

                Vector2 mid = (a + b) * 0.5f;
                bool inCanovasCruz = mid.x >= 1400f && mid.x <= 2100f && mid.y >= 750f && mid.y <= 1600f;
                if (!inCanovasCruz && !IsNearRouteCorridor(mid, stopPts, routeCorridorRadius)) continue;

                // Normal exterior (apunta fuera de la calzada, en sentido opuesto al tercer vértice del triángulo)
                Vector2 dir = ab / edgeLen;
                Vector2 n1 = new Vector2(-dir.y, dir.x);
                if (Vector2.Dot(opp - mid, n1) > 0f) n1 = -n1;

                int samples = Mathf.Max(1, Mathf.FloorToInt(edgeLen / minLampSpacing));
                for (int s = 0; s < samples; s++)
                {
                    float t = samples == 1 ? 0.5f : (s + 0.5f) / samples;
                    Vector2 baseEdgePt = Vector2.Lerp(a, b, t);

                    if (!TryFindConflictFreeLampSpot(baseEdgePt, dir, n1, placedPositions, obstacleGrid, minLampSpacing, out Vector2 lampXz))
                    {
                        continue;
                    }

                    SampleTerrain(lampXz, out Vector3 hitPos, out Vector3 hitNormal);
                    Vector3 inwardFwd = Vector3.ProjectOnPlane(new Vector3(-n1.x, 0f, -n1.y), hitNormal).normalized;
                    if (inwardFwd.sqrMagnitude < 1e-4f) inwardFwd = Vector3.forward;

                    GameObject go = PrefabUtility.InstantiatePrefab(lampPrefab, root.transform) as GameObject;
                    go.name = $"Park-Lamp7_{placed + 1:D3}";
                    go.transform.position = hitPos;
                    go.transform.rotation = Quaternion.LookRotation(inwardFwd, hitNormal);
                    go.transform.localScale = lampScale;

                    placedPositions.Add(lampXz);
                    obstacleGrid.AddCircle(lampXz, 2.0f);
                    placed++;
                }
            }

            return placed;
        }

        private static bool TryFindConflictFreeLampSpot(
            Vector2 edgePt,
            Vector2 edgeDir,
            Vector2 outNormal,
            List<Vector2> placedLamps,
            SpatialObstacleGrid grid,
            float minSpacing,
            out Vector2 result)
        {
            float[] alongOffsets = { 0f, 4.5f, -4.5f, 9.0f, -9.0f };
            float[] outOffsets = { 1.25f, 2.0f, 0.85f };

            for (int oi = 0; oi < outOffsets.Length; oi++)
            {
                for (int ai = 0; ai < alongOffsets.Length; ai++)
                {
                    Vector2 cand = edgePt + edgeDir * alongOffsets[ai] + outNormal * outOffsets[oi];
                    if (!HasMinDistance(cand, placedLamps, minSpacing)) continue;
                    if (HitsRoadOrBuilding(cand)) continue;
                    if (grid.HasConflict(cand, 2.4f)) continue;

                    result = cand;
                    return true;
                }
            }

            result = default;
            return false;
        }

        private static SpatialObstacleGrid BuildObstacleGrid(List<Vector2> stopPts)
        {
            SpatialObstacleGrid grid = new SpatialObstacleGrid(10f);

            // 1. Paradas de autobús (Curb, Post, CanopyRoof, StopBayMarking)
            GameObject stopsRoot = GameObject.Find("Stops");
            if (stopsRoot != null)
            {
                for (int i = 0; i < stopsRoot.transform.childCount; i++)
                {
                    Transform stop = stopsRoot.transform.GetChild(i);
                    for (int c = 0; c < stop.childCount; c++)
                    {
                        Transform part = stop.GetChild(c);
                        if (part.name == "StopZone") continue;
                        Renderer r = part.GetComponent<Renderer>();
                        if (r != null)
                        {
                            grid.AddBoundsXZ(r.bounds, 2.0f);
                        }
                    }
                }
            }

            // 2. Pasos de peatones
            GameObject cwRoot = GameObject.Find("Crosswalks");
            if (cwRoot != null)
            {
                for (int i = 0; i < cwRoot.transform.childCount; i++)
                {
                    Transform cw = cwRoot.transform.GetChild(i);
                    for (int s = 0; s < cw.childCount; s++)
                    {
                        Vector3 p = cw.GetChild(s).position;
                        grid.AddCircle(new Vector2(p.x, p.z), 2.5f);
                    }
                }
            }

            // 3. Todos los grupos Park_* existentes (excepto Park_Streetlights que se reconstruye)
            string[] existingGroups =
            {
                "Park_Fences5", "Park_Fences10", "Park_PromenadeBenches",
                "Park_Vegetation", "Park_InteriorBenches",
                "Park_CanovasBorder", "Park_CanovasSouthBorder", "Park_CanovasSouthFences5",
                "Park_CanovasBenchesAndBins", "Park_CanovasSouthBushes2"
            };
            foreach (string gName in existingGroups)
            {
                GameObject g = GameObject.Find(gName);
                if (g == null) continue;
                for (int i = 0; i < g.transform.childCount; i++)
                {
                    Vector3 p = g.transform.GetChild(i).position;
                    grid.AddCircle(new Vector2(p.x, p.z), 1.8f);
                }
            }

            // 4. Props colocados manualmente por el usuario fuera de Park_*
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal) ||
                    root.name == "Stops" || root.name == "Crosswalks" ||
                    root.name == "Caceres_Environment" || root.name == "CampusBus")
                {
                    continue;
                }

                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
                if (!string.IsNullOrEmpty(pp) &&
                    (pp.StartsWith("Assets/Imported/Environment/FastMesh/", StringComparison.Ordinal) ||
                     pp.StartsWith("Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/", StringComparison.Ordinal) ||
                     pp.StartsWith("Assets/Imported/Environment/SimpleNaturePack/", StringComparison.Ordinal)))
                {
                    Vector3 p = root.transform.position;
                    grid.AddCircle(new Vector2(p.x, p.z), 2.0f);
                }
            }

            return grid;
        }

        private sealed class SpatialObstacleGrid
        {
            private readonly float _cellSize;
            private readonly Dictionary<long, List<(Vector2 center, float radius)>> _cells =
                new Dictionary<long, List<(Vector2, float)>>();

            public SpatialObstacleGrid(float cellSize)
            {
                _cellSize = cellSize;
            }

            public void AddBoundsXZ(Bounds b, float padding)
            {
                float r = Mathf.Max(b.extents.x, b.extents.z) + padding;
                AddCircle(new Vector2(b.center.x, b.center.z), r);
            }

            public void AddCircle(Vector2 center, float radius)
            {
                int minCx = Mathf.FloorToInt((center.x - radius) / _cellSize);
                int maxCx = Mathf.FloorToInt((center.x + radius) / _cellSize);
                int minCz = Mathf.FloorToInt((center.y - radius) / _cellSize);
                int maxCz = Mathf.FloorToInt((center.y + radius) / _cellSize);

                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    for (int cz = minCz; cz <= maxCz; cz++)
                    {
                        long k = ((long)cx << 32) ^ (uint)cz;
                        if (!_cells.TryGetValue(k, out var list))
                        {
                            list = new List<(Vector2, float)>();
                            _cells[k] = list;
                        }
                        list.Add((center, radius));
                    }
                }
            }

            public bool HasConflict(Vector2 p, float myRadius)
            {
                int cx = Mathf.FloorToInt(p.x / _cellSize);
                int cz = Mathf.FloorToInt(p.y / _cellSize);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        long k = ((long)(cx + dx) << 32) ^ (uint)(cz + dz);
                        if (!_cells.TryGetValue(k, out var list)) continue;
                        for (int i = 0; i < list.Count; i++)
                        {
                            float minD = list[i].radius + myRadius;
                            if ((p - list[i].center).sqrMagnitude < minD * minD)
                            {
                                return true;
                            }
                        }
                    }
                }
                return false;
            }
        }

        public static int EnsureCollidersOnAllAddedProps(Scene scene)
        {
            string[] targetRoots =
            {
                "Park_Fences5", "Park_Fences10", "Park_PromenadeBenches",
                "Park_Vegetation", "Park_InteriorBenches",
                "Park_CanovasBorder", "Park_CanovasSouthBorder", "Park_CanovasSouthFences5",
                "Park_CanovasBenchesAndBins", "Park_CanovasSouthBushes2", "Park_Streetlights",
                "Park_PlazaTorosFences10", "Park_PlazaTorosFences5",
                "Park_PlazaTorosGreenVeg", "Park_CaceresGreenVegetation",
                "Park_AdditionalFences7", "Park_AdditionalFences10", "Park_AdditionalFences5"
            };

            HashSet<string> processedPrefabs = new HashSet<string>();
            int addedCount = 0;

            foreach (string rootName in targetRoots)
            {
                GameObject root = GameObject.Find(rootName);
                if (root == null) continue;

                for (int i = 0; i < root.transform.childCount; i++)
                {
                    GameObject child = root.transform.GetChild(i).gameObject;
                    string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child);
                    if (!string.IsNullOrEmpty(pp) && processedPrefabs.Add(pp))
                    {
                        addedCount += AddMeshCollidersToPrefabAsset(pp);
                    }
                    else if (string.IsNullOrEmpty(pp))
                    {
                        addedCount += AddMeshCollidersToHierarchy(child);
                    }
                }
            }

            // También asegurar colliders en los props que colocó el usuario (Park-Fence2, Park-Table3, bush 2 Variant)
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal) ||
                    root.name == "Stops" || root.name == "Crosswalks" ||
                    root.name == "Caceres_Environment" || root.name == "CampusBus")
                {
                    continue;
                }

                string pp = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
                if (!string.IsNullOrEmpty(pp) &&
                    (pp.StartsWith("Assets/Imported/Environment/FastMesh/", StringComparison.Ordinal) ||
                     pp.StartsWith("Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess/", StringComparison.Ordinal) ||
                     pp.StartsWith("Assets/Imported/Environment/SimpleNaturePack/", StringComparison.Ordinal)))
                {
                    if (pp.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && processedPrefabs.Add(pp))
                    {
                        addedCount += AddMeshCollidersToPrefabAsset(pp);
                    }
                    else if (!pp.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    {
                        addedCount += AddMeshCollidersToHierarchy(root);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            return addedCount;
        }

        private static int AddMeshCollidersToPrefabAsset(string prefabPath)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                int added = AddMeshCollidersToHierarchy(contents);
                if (added > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                }
                return added;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static int AddMeshCollidersToHierarchy(GameObject go)
        {
            if (go.GetComponentInChildren<Collider>() != null)
            {
                return 0;
            }

            int added = 0;
            MeshFilter[] mfs = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i].sharedMesh == null) continue;
                if (mfs[i].GetComponent<Collider>() == null)
                {
                    MeshCollider mc = mfs[i].gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mfs[i].sharedMesh;
                    added++;
                }
            }
            return added;
        }

        private static void AddEdgeInfo(
            Dictionary<(int, int), (int count, Vector3 a, Vector3 b, Vector3 opp)> map,
            int u,
            int v,
            Vector3 va,
            Vector3 vb,
            Vector3 vOpp)
        {
            var key = u < v ? (u, v) : (v, u);
            if (map.TryGetValue(key, out var cur))
            {
                cur.count++;
                map[key] = cur;
            }
            else
            {
                map[key] = (1, va, vb, vOpp);
            }
        }

        private static bool IsNearRouteCorridor(Vector2 p, List<Vector2> stops, float radius)
        {
            float sq = radius * radius;
            for (int i = 0; i < stops.Count; i++)
            {
                if ((p - stops[i]).sqrMagnitude <= sq) return true;
                Vector2 next = stops[(i + 1) % stops.Count];
                if (DistancePointToSeg2D(p, stops[i], next) <= radius) return true;
            }
            return false;
        }

        private static bool IsNearStopStructure(Vector2 p, List<Vector2> stops, float radius)
        {
            float sq = radius * radius;
            for (int i = 0; i < stops.Count; i++)
            {
                if ((p - stops[i]).sqrMagnitude <= sq) return true;
            }
            return false;
        }

        private static bool HitsRoadOrBuilding(Vector2 xz)
        {
            Vector3 o = new Vector3(xz.x, 600f, xz.y);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 300f);
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("building", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void SampleTerrain(Vector2 xz, out Vector3 hitPos, out Vector3 hitNormal)
        {
            Vector3 o = new Vector3(xz.x, 600f, xz.y);
            RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 300f);
            float bestY = float.MinValue;
            hitPos = new Vector3(xz.x, 460f, xz.y);
            hitNormal = Vector3.up;

            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.name;
                if (n.IndexOf("Park-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Canovas", StringComparison.OrdinalIgnoreCase) >= 0)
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

        private static void DestroyUserPropsOutsideParkGroups(string prefabNamePart)
        {
            Scene scene = SceneManager.GetActiveScene();
            List<GameObject> toDestroy = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("Park_", StringComparison.Ordinal)) continue;
                CollectPrefabMatches(root, prefabNamePart, toDestroy);
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null) UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }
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
            for (int i = 0; i < t.childCount; i++) CollectPrefabMatches(t.GetChild(i).gameObject, namePart, result);
        }

        private static GameObject GetOrCreateCleanRoot(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            return new GameObject(name);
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

        private static float DistancePointToSeg2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l = ab.sqrMagnitude;
            if (l < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            return Vector2.Distance(p, a + ab * t);
        }

        private static long QuantizeKey(Vector3 p)
        {
            long x = Mathf.RoundToInt(p.x * 100f);
            long z = Mathf.RoundToInt(p.z * 100f);
            return (x << 32) ^ (uint)z;
        }
    }
}
