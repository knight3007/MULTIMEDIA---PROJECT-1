using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MP1.Pipeline;
using MP1.Content;
using MP1.Library;
using NUnit.Framework;

namespace MP1.Tests
{
    public class G009JobTests
    {
        sealed class FakeRunner : IProcessRunner
        {
            public readonly Queue<ProcResult> Results = new Queue<ProcResult>();
            public readonly List<IReadOnlyList<string>> Calls = new List<IReadOnlyList<string>>();
            public readonly List<IDictionary<string, string>> Environments = new List<IDictionary<string, string>>();
            public readonly List<TimeSpan> Timeouts = new List<TimeSpan>();
            public Task<ProcResult> Run(string file, IReadOnlyList<string> args, IDictionary<string, string> env, string workingDir, TimeSpan timeout)
            { Calls.Add(args.ToArray()); Environments.Add(env); Timeouts.Add(timeout); return Task.FromResult(Results.Dequeue()); }
        }
        string root, workbook;
        FakeRunner fake;
        DockerBridge bridge;
        JobStore store;
        JobMonitor monitor;
        static ProcResult Ok(string text = "") => new ProcResult { Stdout = text };
        void CpuEnvironment()
        {
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok()); fake.Results.Enqueue(new ProcResult { ExitCode = 3 });
        }
        [SetUp] public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "g009-job-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "compose.yaml"), "services: {}");
            workbook = Path.Combine(root, "Từ vựng 日本語.xlsx"); File.WriteAllText(workbook, "test");
            fake = new FakeRunner(); bridge = new DockerBridge(fake, root);
            store = new JobStore(Path.Combine(root, "jobs")); monitor = new JobMonitor(bridge, store, Path.Combine(root, "docker-output"));
        }
        [TearDown] public void TearDown() { PipelineServices.Reset(); if (Directory.Exists(root)) Directory.Delete(root, true); }
        ImportJob Job()
        {
            var preview = new WorkbookPreview { Valid = true, PayloadSha = "sha", Rows = new List<object> { new object() } };
            return store.Create(workbook, preview);
        }

        [Test] public void ImportedPackUsesWorkbookNameAndDuplicateTimestamp()
        {
            string output = Path.Combine(root, "output");
            var entry = new VocabularyLibraryController.Entry {
                ManifestPath = Path.Combine(output, "run-a", "content_pack", "content_pack.json"),
                Load = new PackLoadResult { Pack = new ContentPack { PackId = "pack-123456789abc", PackVersion = 1 } }
            };
            var jobs = new List<ImportJob> { new ImportJob { run_id = "run-a", workbook_name = "test_05_ui.xlsx", started_utc = "2026-11-29T10:20:00Z" } };
            Assert.AreEqual("test_05_ui", VocabularyLibraryController.DisplayName(entry, jobs, output));
            jobs.Add(new ImportJob { run_id = "run-b", workbook_name = "test_05_ui.xlsx" });
            StringAssert.StartsWith("test_05_ui · ", VocabularyLibraryController.DisplayName(entry, jobs, output));
            entry.ManifestPath = Path.Combine(root, "other", "content_pack.json");
            Assert.AreNotEqual("test_05_ui", VocabularyLibraryController.DisplayName(entry, jobs, output));
            Assert.AreNotEqual("test_05_ui", VocabularyLibraryController.DisplayName(entry, jobs, null));
        }

        [Test] public void JobLogBoundsLinesAndLineLength()
        {
            var lines = Enumerable.Repeat(new string('x', 300), 20).ToArray();
            var result = PipelineJobController.ShortLog(lines).TrimEnd().Split('\n');
            Assert.AreEqual(12, result.Length);
            Assert.LessOrEqual(result[0].TrimEnd('\r').Length, 180);
        }

        [Test] public async Task ComposeUsesOverriddenOutputRootForAllCalls()
        {
            string output = Path.Combine(root, "isolated-output");
            PipelineServices.RepoRootOverride = root;
            PipelineServices.OutputRootOverride = output;
            PipelineServices.Runner = fake;
            bridge = PipelineServices.Bridge();
            var job = Job();
            fake.Results.Enqueue(Ok("{\"valid\":true,\"rows\":[],\"diagnostics\":[],\"normalized_payload_sha256\":\"sha\"}"));
            CpuEnvironment(); fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            await bridge.Validate(workbook);
            await bridge.StartJob(job);
            const string run = "run-12345678-1234-1234-1234-123456789abc";
            await bridge.MakeForm(run, "pack", "review_form.json");
            await bridge.Promote(run, "pack", "review_form.json", "content_pack_reviewed");
            Assert.AreEqual(7, fake.Environments.Count);
            foreach (var env in fake.Environments.Where(e => e != null)) Assert.AreEqual(output, env["OUTPUT_DIR"]);
        }

        [Test] public async Task EnvironmentReportsDockerMissingStoppedAndImageMissing()
        {
            fake.Results.Enqueue(new ProcResult { StartError = "missing" });
            StringAssert.Contains("Docker", (await bridge.CheckEnvironment()).Reason);
            fake.Results.Enqueue(new ProcResult { ExitCode = 1 });
            StringAssert.Contains("chưa chạy", (await bridge.CheckEnvironment()).Reason);
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(new ProcResult { ExitCode = 1 });
            StringAssert.Contains("build image", (await bridge.CheckEnvironment()).Reason);
        }
        [Test] public async Task CheckEnvironmentNeverStartsContainer()
        {
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            Assert.IsTrue((await bridge.CheckEnvironment()).Ok);
            Assert.AreEqual(2, fake.Calls.Count);
            CollectionAssert.AreEqual(new[] { "info", "--format", "{{.ServerVersion}}" }, fake.Calls[0]);
            CollectionAssert.AreEqual(new[] { "image", "inspect", "multimedia-project-1:local" }, fake.Calls[1]);
            Assert.IsFalse(fake.Calls.Any(c => c.Contains("run")));
        }
        [Test] public async Task GpuProbeSelectsProfileWhenJobStarts()
        {
            var job = Job();
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            var env = await bridge.CheckEnvironment();
            Assert.IsTrue(env.Ok);
            Assert.AreEqual(2, fake.Calls.Count);
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            fake.Results.Enqueue(Ok());
            Assert.IsTrue((await bridge.StartJob(job)).Ok);
            CollectionAssert.AreEqual(new[] { "run", "--rm", "--gpus", "all", "--entrypoint", "python", "multimedia-project-1:local",
                "-c", "import torch,sys;sys.exit(0 if torch.cuda.is_available() else 3)" }, fake.Calls[4]);
            Assert.AreEqual(TimeSpan.FromSeconds(60), fake.Timeouts[4]);
            CollectionAssert.Contains(fake.Calls[5], "pipeline-gpu");
            int profile = fake.Calls[5].ToList().IndexOf("--profile");
            Assert.AreEqual("gpu", fake.Calls[5][profile + 1]);
            Assert.Less(profile, fake.Calls[5].ToList().IndexOf("run"));
            Assert.AreEqual("pipeline-gpu", job.service);
            Assert.AreEqual(1, fake.Calls.Count(c => c.Contains("--gpus")));
        }
        [TestCase(false)] [TestCase(true)]
        public async Task GpuProbeFailureKeepsEnvironmentReadyAndUsesCpu(bool startError)
        {
            var job = Job();
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            var env = await bridge.CheckEnvironment();
            Assert.IsTrue(env.Ok);
            Assert.AreEqual(2, fake.Calls.Count);
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            fake.Results.Enqueue(startError ? new ProcResult { StartError = "gpu unavailable" } : new ProcResult { ExitCode = 3 });
            fake.Results.Enqueue(Ok());
            Assert.IsTrue((await bridge.StartJob(job)).Ok);
            Assert.AreEqual("pipeline", job.service);
            CollectionAssert.Contains(fake.Calls[5], "pipeline");
            CollectionAssert.DoesNotContain(fake.Calls[5], "--profile");
        }
        [Test] public async Task ValidateUsesCpuServiceWithoutGpuProbe()
        {
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            Assert.IsTrue((await bridge.CheckEnvironment()).Ok);
            fake.Results.Enqueue(Ok("{\"valid\":true,\"rows\":[],\"diagnostics\":[],\"normalized_payload_sha256\":\"sha\"}"));
            Assert.IsTrue((await bridge.Validate(workbook)).Valid);
            CollectionAssert.Contains(fake.Calls[2], "pipeline");
            CollectionAssert.DoesNotContain(fake.Calls[2], "pipeline-gpu");
            Assert.IsFalse(fake.Calls.Any(c => c.Contains("--gpus")));
        }
        [Test] public void OldJobMissingServiceLoadsEmpty()
        {
            var job = Job();
            string path = Path.Combine(store.Root, job.job_id + ".json");
            string json = File.ReadAllText(path);
            StringAssert.Contains("\"service\"", json);
            File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(json, ",?\\s*\"service\"\\s*:\\s*\"\"", ""));
            Assert.AreEqual("", new JobStore(store.Root).Load(job.job_id).service);
        }
        [Test] public async Task InvalidJsonKeepsDiagnosticCoordinatesAndGarbageIsError()
        {
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stdout = "{\"valid\":false,\"rows\":[],\"diagnostics\":[{\"row\":4,\"column\":\"japanese\",\"code\":\"MISSING\",\"message\":\"trống\"}],\"normalized_payload_sha256\":\"sha\"}" });
            var invalid = await bridge.Validate(workbook);
            Assert.IsFalse(invalid.Valid); Assert.AreEqual(1, invalid.Diagnostics.Count);
            var d = (Dictionary<string, object>)invalid.Diagnostics[0];
            Assert.AreEqual(4L, d["row"]); Assert.AreEqual("japanese", d["column"]);
            fake.Results.Enqueue(Ok("garbage")); Assert.IsNotNull((await bridge.Validate(workbook)).Error);
            Assert.AreEqual("/input/Từ vựng 日本語.xlsx", fake.Calls[1].Last());
        }
        [Test] public async Task StartFailureCanBePersistedAndRestarted()
        {
            var job = Job(); CpuEnvironment(); fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stderr = "start failed" });
            var result = await bridge.StartJob(job);
            Assert.IsFalse(result.Ok);
            job.state = "failed"; job.last_error = DockerBridge.ShortError(result); store.Save(job);
            Assert.AreEqual("failed", new JobStore(store.Root).Load(job.job_id).state);
            StringAssert.Contains("start failed", job.last_error);
        }
        [Test] public async Task RefreshHandlesRunningSuccessAndFailureWithLogTail()
        {
            var job = Job(); fake.Results.Enqueue(Ok("running|0"));
            Assert.AreEqual("running", (await monitor.Refresh(job)).state);
            fake.Results.Enqueue(Ok("exited|1")); fake.Results.Enqueue(Ok("tail line")); fake.Results.Enqueue(Ok());
            Assert.AreEqual("failed", (await monitor.Refresh(job)).state);
            StringAssert.Contains("tail line", job.last_error);
            CollectionAssert.AreEqual(new[] { "logs", "--tail", "20", job.container }, fake.Calls[2]);
            job.state = "starting"; store.Save(job);
            fake.Results.Enqueue(Ok("exited|0")); fake.Results.Enqueue(Ok());
            Assert.AreEqual("succeeded", (await monitor.Refresh(job)).state);
        }
        [Test] public async Task MissingContainerUsesReportAfterRestart()
        {
            var job = Job(); job.run_id = "run-12345678-1234-1234-1234-123456789abc"; store.Save(job);
            string run = Path.Combine(root, "docker-output", job.run_id); Directory.CreateDirectory(run);
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stderr = "No such object" });
            Assert.AreEqual("interrupted", (await monitor.Refresh(new JobStore(store.Root).Load(job.job_id))).state);
            job.state = "starting"; store.Save(job); File.WriteAllText(Path.Combine(run, "execution_report.json"), "{}");
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stderr = "No such object" });
            Assert.AreEqual("succeeded", (await monitor.Refresh(new JobStore(store.Root).Load(job.job_id))).state);
        }
        [Test] public async Task CancelTouchesOnlyOwnedContainerAndResumeUsesContainerRunPath()
        {
            var job = Job(); job.run_id = "run-12345678-1234-1234-1234-123456789abc";
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            Assert.IsTrue((await monitor.Cancel(job)).Ok);
            CollectionAssert.AreEqual(new[] { "stop", job.container }, fake.Calls[0]);
            CollectionAssert.AreEqual(new[] { "rm", job.container }, fake.Calls[1]);
            CpuEnvironment(); fake.Results.Enqueue(Ok()); Assert.IsTrue((await monitor.Resume(job)).Ok);
            Assert.AreEqual(2, job.attempts);
            Assert.AreEqual("pipeline", new JobStore(store.Root).Load(job.job_id).service);
            CollectionAssert.Contains(fake.Calls[4], "--gpus");
            int resume = fake.Calls[5].ToList().IndexOf("--resume");
            Assert.AreEqual("/app/reports/EXCEL_FULL_PIPELINE_FINAL/" + job.run_id, fake.Calls[5][resume + 1]);
            Assert.AreEqual(1, fake.Calls[5].Count(a => a == "/input/Từ vựng 日本語.xlsx"));
            Assert.IsNotNull((await bridge.Stop("foreign")).StartError);
            Assert.IsNotNull((await bridge.Remove("foreign")).StartError);
            Assert.IsNotNull((await bridge.MakeForm("../run", "pack", "form.json")).StartError);
            Assert.IsFalse(DockerBridge.ValidWorkbook(Path.Combine(root, "other.csv")));
        }
    }
}
