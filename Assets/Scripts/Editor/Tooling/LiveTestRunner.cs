#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Argumentos opcionales para filtrar la ejecución de tests EditMode.
    /// </summary>
    [Serializable]
    public sealed class LiveTestRunArgs
    {
        public string[] groupNames;
        public string[] testNames;
        public string[] categoryNames;
        public string[] excludeCategories;
        public string[] assemblyNames;
        public int maxMessageChars;
    }

    /// <summary>
    /// Resumen serializable de un test fallido.
    /// </summary>
    [Serializable]
    public sealed class LiveTestFailure
    {
        public string name;
        public string message;
    }

    /// <summary>
    /// Estado serializable de una ejecución de tests EditMode.
    /// </summary>
    [Serializable]
    public sealed class LiveTestStatus
    {
        public string state = "idle";
        public string filter;
        public int total;
        public int passed;
        public int failed;
        public int skipped;
        public int inconclusive;
        public double duration;
        public string startedAtUtc;
        public string finishedAtUtc;
        public string error;
        public List<LiveTestFailure> failures = new List<LiveTestFailure>();
    }

    /// <summary>
    /// Ejecuta la suite EditMode dentro del Editor abierto mediante TestRunnerApi.
    /// Expone métodos estáticos para la ejecución automatizada de pruebas EditMode.
    /// </summary>
    public static class LiveTestRunner
    {
        private const string StatusFileName = "live-tests-status.json";

        private static TestRunnerApi _api;
        private static LiveCallbacks _callbacks;
        private static LiveTestStatus _status = new LiveTestStatus();

        /// <summary>
        /// Lanza una ejecución de tests EditMode (no bloqueante).
        /// </summary>
        public static string RunEditMode(string argsJson)
        {
            try
            {
                if (_status != null && _status.state == "running")
                {
                    return Save(_status);
                }

                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return Fail("El Editor está en Play Mode. Sal del modo Play para ejecutar tests EditMode.");
                }

                LiveTestRunArgs args = ParseArgs(argsJson);
                string filterSummary = BuildFilterSummary(args);

                _status = new LiveTestStatus
                {
                    state = "running",
                    filter = filterSummary,
                    startedAtUtc = DateTime.UtcNow.ToString("o")
                };
                Save(_status);

                _api = ScriptableObject.CreateInstance<TestRunnerApi>();
                _callbacks = new LiveCallbacks(args.maxMessageChars);

                if (args.excludeCategories == null || args.excludeCategories.Length == 0)
                {
                    var filter = new Filter { testMode = TestMode.EditMode };
                    if (args.groupNames != null && args.groupNames.Length > 0)
                    {
                        filter.groupNames = args.groupNames;
                    }

                    if (args.testNames != null && args.testNames.Length > 0)
                    {
                        filter.testNames = args.testNames;
                    }

                    if (args.categoryNames != null && args.categoryNames.Length > 0)
                    {
                        filter.categoryNames = args.categoryNames;
                    }

                    if (args.assemblyNames != null && args.assemblyNames.Length > 0)
                    {
                        filter.assemblyNames = args.assemblyNames;
                    }

                    _api.RegisterCallbacks(_callbacks);
                    _api.Execute(new ExecutionSettings(filter));
                }
                else
                {
                    _api.RetrieveTestList(TestMode.EditMode, root =>
                    {
                        try
                        {
                            var matchedNames = new List<string>();
                            if (root != null)
                            {
                                CollectMatchedTests(
                                    root,
                                    args,
                                    parentExcluded: false,
                                    parentCategoryMatched: false,
                                    currentAssembly: null,
                                    matchedNames: matchedNames);
                            }

                            if (matchedNames.Count == 0)
                            {
                                _status.state = "completed";
                                _status.total = 0;
                                _status.finishedAtUtc = DateTime.UtcNow.ToString("o");
                                Save(_status);
                                CleanupRunnerDeferred();
                                return;
                            }

                            if (_api != null && _callbacks != null)
                            {
                                _api.RegisterCallbacks(_callbacks);
                                _api.Execute(new ExecutionSettings(new Filter
                                {
                                    testMode = TestMode.EditMode,
                                    testNames = matchedNames.ToArray()
                                }));
                            }
                        }
                        catch (Exception ex)
                        {
                            Fail(ex.ToString());
                            CleanupRunnerDeferred();
                        }
                    });
                }

                return Save(_status);
            }
            catch (Exception ex)
            {
                CleanupRunnerDeferred();
                return Fail(ex.ToString());
            }
        }

        /// <summary>
        /// Devuelve el estado actual de la última ejecución como JSON.
        /// </summary>
        public static string GetStatus(string argsJson)
        {
            try
            {
                if (File.Exists(StatusPath))
                {
                    var loaded = JsonUtility.FromJson<LiveTestStatus>(File.ReadAllText(StatusPath));
                    if (loaded != null)
                    {
                        _status = loaded;
                    }
                }
            }
            catch
            {
                // Si el fichero no se puede leer, se mantiene el estado en memoria.
            }

            return JsonUtility.ToJson(_status);
        }

        /// <summary>
        /// Reinicia el estado a idle (útil antes de una nueva tanda).
        /// </summary>
        public static string ResetStatus(string argsJson)
        {
            _status = new LiveTestStatus();
            Save(_status);
            return JsonUtility.ToJson(_status);
        }

        private static string Fail(string message)
        {
            _status = new LiveTestStatus
            {
                state = "error",
                error = message,
                finishedAtUtc = DateTime.UtcNow.ToString("o")
            };
            return Save(_status);
        }

        private static string Save(LiveTestStatus status)
        {
            try
            {
                string directory = Path.GetDirectoryName(StatusPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(StatusPath, JsonUtility.ToJson(status));
            }
            catch
            {
                // Persistir el estado es best-effort: nunca debe romper la ejecución de tests.
            }

            return JsonUtility.ToJson(status);
        }

        private static LiveTestRunArgs ParseArgs(string argsJson)
        {
            LiveTestRunArgs parsed = null;
            if (!string.IsNullOrWhiteSpace(argsJson))
            {
                try
                {
                    parsed = JsonUtility.FromJson<LiveTestRunArgs>(argsJson);
                }
                catch
                {
                    parsed = null;
                }
            }

            parsed ??= new LiveTestRunArgs();
            parsed.groupNames = NormalizeArray(parsed.groupNames);
            parsed.testNames = NormalizeArray(parsed.testNames);
            parsed.categoryNames = NormalizeArray(parsed.categoryNames);
            parsed.excludeCategories = NormalizeArray(parsed.excludeCategories);
            parsed.assemblyNames = NormalizeArray(parsed.assemblyNames);
            return parsed;
        }

        private static string[] NormalizeArray(string[] values)
        {
            if (values == null || values.Length == 0)
            {
                return null;
            }

            var cleaned = new List<string>(values.Length);
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    cleaned.Add(value.Trim());
                }
            }

            return cleaned.Count > 0 ? cleaned.ToArray() : null;
        }

        private static string BuildFilterSummary(LiveTestRunArgs args)
        {
            var parts = new List<string>();
            if (args.groupNames != null && args.groupNames.Length > 0)
            {
                parts.Add("group=" + string.Join(",", args.groupNames));
            }

            if (args.testNames != null && args.testNames.Length > 0)
            {
                parts.Add("test=" + string.Join(",", args.testNames));
            }

            if (args.categoryNames != null && args.categoryNames.Length > 0)
            {
                parts.Add("cat=" + string.Join(",", args.categoryNames));
            }

            if (args.excludeCategories != null && args.excludeCategories.Length > 0)
            {
                parts.Add("excl=" + string.Join(",", args.excludeCategories));
            }

            if (args.assemblyNames != null && args.assemblyNames.Length > 0)
            {
                parts.Add("asm=" + string.Join(",", args.assemblyNames));
            }

            return parts.Count > 0 ? string.Join("; ", parts) : "all";
        }

        private static void CollectMatchedTests(
            ITestAdaptor node,
            LiveTestRunArgs args,
            bool parentExcluded,
            bool parentCategoryMatched,
            string currentAssembly,
            List<string> matchedNames)
        {
            bool isExcluded = parentExcluded || HasAnyCategory(node.Categories, args.excludeCategories);
            if (isExcluded)
            {
                return;
            }

            bool categoryMatched = parentCategoryMatched || HasAnyCategory(node.Categories, args.categoryNames);

            string resolvedAssembly = currentAssembly;
            if (node.TypeInfo != null && node.TypeInfo.Assembly != null)
            {
                resolvedAssembly = node.TypeInfo.Assembly.GetName().Name;
            }
            else if (node.IsSuite && !string.IsNullOrEmpty(node.Name) &&
                     node.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                resolvedAssembly = Path.GetFileNameWithoutExtension(node.Name);
            }

            if (node.HasChildren)
            {
                foreach (ITestAdaptor child in node.Children)
                {
                    CollectMatchedTests(child, args, isExcluded, categoryMatched, resolvedAssembly, matchedNames);
                }

                return;
            }

            if (args.categoryNames != null && args.categoryNames.Length > 0 && !categoryMatched)
            {
                return;
            }

            if (args.groupNames != null && args.groupNames.Length > 0 && !MatchesAnySubstring(node, args.groupNames))
            {
                return;
            }

            if (args.testNames != null && args.testNames.Length > 0 && !MatchesAnyExact(node, args.testNames))
            {
                return;
            }

            if (args.assemblyNames != null && args.assemblyNames.Length > 0 && !MatchesAssembly(resolvedAssembly, args.assemblyNames))
            {
                return;
            }

            if (!string.IsNullOrEmpty(node.FullName))
            {
                matchedNames.Add(node.FullName);
            }
        }

        private static bool HasAnyCategory(string[] nodeCategories, string[] targetCategories)
        {
            if (nodeCategories == null || nodeCategories.Length == 0 ||
                targetCategories == null || targetCategories.Length == 0)
            {
                return false;
            }

            foreach (string nodeCat in nodeCategories)
            {
                foreach (string target in targetCategories)
                {
                    if (string.Equals(nodeCat, target, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool MatchesAnySubstring(ITestAdaptor node, string[] groupNames)
        {
            foreach (string group in groupNames)
            {
                if ((!string.IsNullOrEmpty(node.FullName) &&
                     node.FullName.IndexOf(group, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(node.Name) &&
                     node.Name.IndexOf(group, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesAnyExact(ITestAdaptor node, string[] testNames)
        {
            foreach (string testName in testNames)
            {
                if (string.Equals(node.FullName, testName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(node.Name, testName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesAssembly(string resolvedAssembly, string[] assemblyNames)
        {
            if (string.IsNullOrEmpty(resolvedAssembly))
            {
                return false;
            }

            foreach (string asm in assemblyNames)
            {
                string cleanAsm = asm.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileNameWithoutExtension(asm)
                    : asm;

                if (string.Equals(resolvedAssembly, cleanAsm, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void CleanupRunnerDeferred()
        {
            var api = _api;
            var callbacks = _callbacks;
            _api = null;
            _callbacks = null;

            EditorApplication.delayCall += () =>
            {
                if (api != null)
                {
                    if (callbacks != null)
                    {
                        api.UnregisterCallbacks(callbacks);
                    }

                    UnityEngine.Object.DestroyImmediate(api);
                }
            };
        }

        private static string StatusPath =>
            Path.Combine(ProjectRoot, "Temp", StatusFileName);

        private static string ProjectRoot =>
            Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();

        private sealed class LiveCallbacks : ICallbacks
        {
            private readonly int _maxMessageChars;

            public LiveCallbacks(int maxMessageChars)
            {
                _maxMessageChars = maxMessageChars;
            }

            public void RunStarted(ITestAdaptor testsToRun)
            {
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                var status = new LiveTestStatus
                {
                    state = "completed",
                    filter = _status != null ? _status.filter : null,
                    total = result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount,
                    passed = result.PassCount,
                    failed = result.FailCount,
                    skipped = result.SkipCount,
                    inconclusive = result.InconclusiveCount,
                    duration = result.Duration,
                    startedAtUtc = _status != null ? _status.startedAtUtc : null,
                    finishedAtUtc = DateTime.UtcNow.ToString("o")
                };

                CollectFailures(result, status.failures, _maxMessageChars);
                _status = status;
                Save(status);
                CleanupRunnerDeferred();
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            private static void CollectFailures(
                ITestResultAdaptor node,
                List<LiveTestFailure> failures,
                int maxMessageChars)
            {
                if (node.HasChildren)
                {
                    foreach (ITestResultAdaptor child in node.Children)
                    {
                        CollectFailures(child, failures, maxMessageChars);
                    }

                    return;
                }

                if (node.TestStatus == TestStatus.Failed)
                {
                    string message = node.Message ?? string.Empty;
                    message = message.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
                    if (maxMessageChars > 0 && message.Length > maxMessageChars)
                    {
                        message = message.Substring(0, maxMessageChars);
                    }

                    failures.Add(new LiveTestFailure
                    {
                        name = node.FullName,
                        message = message
                    });
                }
            }
        }
    }
}
#endif
