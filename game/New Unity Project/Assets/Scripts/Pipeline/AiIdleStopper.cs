using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MP1.Pipeline
{
    public sealed class AiIdleStopper : MonoBehaviour
    {
        public const int IdleMinutes = 5;
        public static bool Enabled = true;
        public static bool KnownRunning;
        DateTime lastActivityUtc = DateTime.UtcNow;
        bool polling, stopping, stopAttempted;

        public static bool ShouldStop(DateTime lastActivityUtc, DateTime nowUtc, bool anyJobActive, int runningContainers, TimeSpan idle) =>
            !anyJobActive && runningContainers == 0 && nowUtc - lastActivityUtc >= idle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!Enabled || !(PipelineServices.Runner is SystemProcessRunner)) return;
            var go = new GameObject("AiIdleStopper");
            DontDestroyOnLoad(go);
            go.AddComponent<AiIdleStopper>();
        }

        IEnumerator Start()
        {
            if (!Active) yield break;
            Probe();
            while (Active)
            {
                yield return new WaitForSecondsRealtime(30f);
                if (Active && KnownRunning && !polling && !stopping) Poll();
            }
        }

        async void Probe()
        {
            try { if (Active && await PipelineServices.Bridge().EngineRunning() && Active) KnownRunning = true; }
            catch (Exception e) { Debug.LogWarning("G009_AI_CHECK " + e.Message); }
        }

        bool Active => Enabled && PipelineServices.Runner is SystemProcessRunner;
        static bool PipelineScreen()
        {
            string scene = SceneManager.GetActiveScene().name;
            return scene == "ImportExcel" || scene == "PipelineJob" || scene == "PackReview";
        }

        async void Poll()
        {
            polling = true;
            try
            {
                bool jobActive = PipelineServices.Jobs().Active() != null;
                if (jobActive || PipelineScreen()) { lastActivityUtc = DateTime.UtcNow; stopAttempted = false; }
                if (!stopAttempted && !jobActive && !PipelineScreen() && DateTime.UtcNow - lastActivityUtc >= TimeSpan.FromMinutes(IdleMinutes))
                {
                    int containers = await PipelineServices.Bridge().RunningContainers();
                    if (Active && KnownRunning && ShouldStop(lastActivityUtc, DateTime.UtcNow, PipelineServices.Jobs().Active() != null, containers, TimeSpan.FromMinutes(IdleMinutes)))
                    {
                        stopAttempted = true;
                        await StopEngine();
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("G009_AI_IDLE " + e.Message); }
            finally { polling = false; }
        }

        async System.Threading.Tasks.Task StopEngine()
        {
            if (stopping) return;
            stopping = true;
            try
            {
                var result = await PipelineServices.Bridge().StopDesktop();
                if (result.Ok) KnownRunning = false;
                Debug.Log("G009_AI_STOP " + (result.Ok ? "ok" : DockerBridge.ShortError(result)));
            }
            finally { stopping = false; }
        }

        // Synchronous on purpose: async continuations do not run once the player quits. The stop command is
        // started detached and keeps running after the game exits.
        void OnApplicationQuit()
        {
            if (!Active || !KnownRunning || stopping || PipelineServices.Jobs().Active() != null) return;
            try
            {
                var ps = Docker("ps -q");
                ps.Start();
                string ids = ps.StandardOutput.ReadToEnd();
                if (!ps.WaitForExit(5000) || ps.ExitCode != 0 || ids.Trim().Length > 0) return;
                Docker("desktop stop").Start();
                Debug.Log("G009_AI_STOP quit");
            }
            catch (Exception e) { Debug.LogWarning("G009_AI_QUIT " + e.Message); }
        }

        static System.Diagnostics.Process Docker(string args) => new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo("docker", args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }
        };
    }
}
