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

                _status = new LiveTestStatus
                {
                    state = "running",
                    startedAtUtc = DateTime.UtcNow.ToString("o")
                };
                Save(_status);

                _api = ScriptableObject.CreateInstance<TestRunnerApi>();
                _callbacks = new LiveCallbacks();
                _api.RegisterCallbacks(_callbacks);
                _api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }));

                return Save(_status);
            }
            catch (Exception ex)
            {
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

        private static string StatusPath =>
            Path.Combine(ProjectRoot, "Temp", StatusFileName);

        private static string ProjectRoot =>
            Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();

        private sealed class LiveCallbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                var status = new LiveTestStatus
                {
                    state = "completed",
                    total = result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount,
                    passed = result.PassCount,
                    failed = result.FailCount,
                    skipped = result.SkipCount,
                    inconclusive = result.InconclusiveCount,
                    duration = result.Duration,
                    startedAtUtc = _status != null ? _status.startedAtUtc : null,
                    finishedAtUtc = DateTime.UtcNow.ToString("o")
                };

                CollectFailures(result, status.failures);
                _status = status;
                Save(status);
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            private static void CollectFailures(ITestResultAdaptor node, List<LiveTestFailure> failures)
            {
                if (node.HasChildren)
                {
                    foreach (ITestResultAdaptor child in node.Children)
                    {
                        CollectFailures(child, failures);
                    }

                    return;
                }

                if (node.TestStatus == TestStatus.Failed)
                {
                    failures.Add(new LiveTestFailure
                    {
                        name = node.FullName,
                        message = node.Message
                    });
                }
            }
        }
    }
}
#endif
