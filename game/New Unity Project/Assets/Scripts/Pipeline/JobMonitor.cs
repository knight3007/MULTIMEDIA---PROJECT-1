using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using MP1.Content;

namespace MP1.Pipeline
{
    public sealed class JobMonitor
    {
        readonly DockerBridge bridge;
        readonly JobStore store;
        readonly string outputRoot;
        public JobMonitor(DockerBridge bridge, JobStore store, string outputRoot)
        { this.bridge = bridge; this.store = store; this.outputRoot = outputRoot; }
        public string DetectRun(ImportJob job)
        {
            if (DockerBridge.ValidRunDir(job.run_id)) return job.run_id;
            if (!Directory.Exists(outputRoot)) return null;
            if (!DateTime.TryParse(job.started_utc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started)) return null;
            var matches = new List<string>();
            foreach (string dir in Directory.GetDirectories(outputRoot, "run-*"))
            {
                string name = Path.GetFileName(dir);
                if (!DockerBridge.ValidRunDir(name) || Directory.GetCreationTimeUtc(dir) < started.ToUniversalTime().AddSeconds(-10)) continue;
                try
                {
                    var manifest = (Dictionary<string, object>)StrictJson.Parse(File.ReadAllText(Path.Combine(dir, "import_manifest.json")));
                    if (manifest.TryGetValue("normalized_payload_sha256", out var hash) && (hash as string) == job.payload_sha256) matches.Add(name);
                }
                catch (Exception) { }
            }
            matches.Sort(StringComparer.Ordinal);
            return matches.Count == 0 ? null : matches[matches.Count - 1];
        }
        public static string DetectRun(string outputDir, ImportJob job) => new JobMonitor(null, null, outputDir).DetectRun(job);
        public async Task<ImportJob> Refresh(ImportJob job)
        {
            var state = await bridge.Inspect(job.container);
            job.run_id = DetectRun(job);
            if (state.Status == ContainerStatus.Running) job.state = "running";
            else if (state.Status == ContainerStatus.Exited)
            {
                job.exit_code = state.ExitCode;
                job.state = state.ExitCode == 0 ? "succeeded" : "failed";
                if (state.ExitCode != 0)
                {
                    var logs = await bridge.Logs(job.container, 20);
                    job.last_error = DockerBridge.ShortError(logs);
                    if (job.last_error == "<noparse></noparse>") job.last_error = DockerBridge.ExternalText(logs.Stdout);
                    if (job.last_error.Length > 2000) job.last_error = job.last_error.Substring(job.last_error.Length - 2000);
                }
                await bridge.Remove(job.container);
                job.finished_utc = DateTime.UtcNow.ToString("o");
            }
            else if (state.Status == ContainerStatus.Missing)
            {
                job.state = job.run_id != null && File.Exists(Path.Combine(outputRoot, job.run_id, "execution_report.json")) ? "succeeded" : "interrupted";
                job.finished_utc = DateTime.UtcNow.ToString("o");
            }
            else job.last_error = state.Error;
            store.Save(job);
            return job;
        }
        public async Task<ProcResult> Cancel(ImportJob job)
        {
            var stop = await bridge.Stop(job.container);
            if (!stop.Ok) return stop;
            var remove = await bridge.Remove(job.container);
            if (!remove.Ok) return remove;
            job.state = "cancelled";
            job.finished_utc = DateTime.UtcNow.ToString("o");
            store.Save(job);
            return remove;
        }
        public async Task<ProcResult> Resume(ImportJob job)
        {
            if (job.state != "failed" && job.state != "cancelled" && job.state != "interrupted")
                return new ProcResult { StartError = "Trạng thái không cho phép tiếp tục." };
            job.run_id = DetectRun(job);
            job.attempts++;
            job.state = "starting";
            job.last_error = null;
            job.finished_utc = null;
            store.Save(job);
            var result = await bridge.StartJob(job);
            if (!result.Ok) { job.state = "failed"; job.last_error = DockerBridge.ShortError(result); }
            store.Save(job);
            return result;
        }
    }
}
