using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using MP1.Content;
using MP1.Pipeline;
using NUnit.Framework;

namespace MP1.Tests
{
    public class G009PipelineTests
    {
        sealed class FakeRunner : IProcessRunner
        {
            public readonly List<string> Calls = new List<string>();
            public readonly List<TimeSpan> Timeouts = new List<TimeSpan>();
            public readonly Queue<ProcResult> Results = new Queue<ProcResult>();
            public Task<ProcResult> Run(string file, IReadOnlyList<string> args, IDictionary<string, string> env, string workingDir, TimeSpan timeout)
            {
                Calls.Add(file + " " + string.Join(" ", args));
                Timeouts.Add(timeout);
                return Task.FromResult(Results.Dequeue());
            }
        }
        string root;
        [SetUp] public void SetUp() { root = Path.Combine(Path.GetTempPath(), "g009-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root); }
        [TearDown] public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); PipelineServices.Reset(); }
        static ProcResult Ok(string stdout = "") => new ProcResult { Stdout = stdout };
        string Workbook(string name = "từ 日本.xlsx")
        {
            string path = Path.Combine(root, name);
            File.WriteAllText(path, "fixture");
            return path;
        }
        string Repo()
        {
            File.WriteAllText(Path.Combine(root, "compose.yaml"), "services: {}");
            return root;
        }
        static WorkbookPreview Preview() => new WorkbookPreview { Valid = true, PayloadSha = "abc", Rows = new List<object> { new Dictionary<string, object>() } };

        [Test]
        public async Task DesktopCommandsAndContainerCount()
        {
            var fake = new FakeRunner(); var bridge = new DockerBridge(fake, Repo());
            fake.Results.Enqueue(Ok("27.0"));
            Assert.IsTrue(await bridge.EngineRunning());
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            Assert.IsTrue((await bridge.StartDesktop()).Ok);
            Assert.IsTrue((await bridge.StopDesktop()).Ok);
            fake.Results.Enqueue(Ok("abc\r\n\ndef\n"));
            Assert.AreEqual(2, await bridge.RunningContainers());
            fake.Results.Enqueue(new ProcResult { ExitCode = 1 });
            Assert.AreEqual(-1, await bridge.RunningContainers());
            CollectionAssert.AreEqual(new[] { "docker info --format {{.ServerVersion}}", "docker desktop start", "docker desktop stop", "docker ps -q", "docker ps -q" }, fake.Calls);
            Assert.AreEqual(TimeSpan.FromMinutes(5), fake.Timeouts[1]);
            Assert.AreEqual(TimeSpan.FromMinutes(5), fake.Timeouts[2]);
        }

        [Test]
        public void IdleStopRequiresNoJobNoContainersAndFiveMinutes()
        {
            var now = DateTime.UtcNow;
            var idle = TimeSpan.FromMinutes(AiIdleStopper.IdleMinutes);
            Assert.IsFalse(AiIdleStopper.ShouldStop(now - idle, now, true, 0, idle));
            Assert.IsFalse(AiIdleStopper.ShouldStop(now - idle, now, false, 1, idle));
            Assert.IsFalse(AiIdleStopper.ShouldStop(now - idle, now, false, -1, idle));
            Assert.IsFalse(AiIdleStopper.ShouldStop(now - idle + TimeSpan.FromSeconds(1), now, false, 0, idle));
            Assert.IsTrue(AiIdleStopper.ShouldStop(now - idle, now, false, 0, idle));
            Assert.IsTrue(AiIdleStopper.ShouldStop(now - idle - TimeSpan.FromMinutes(1), now, false, 0, idle));
        }

        [Test]
        public void ArgumentsFollowWindowsRules()
        {
            Assert.AreEqual("\"\"", SystemProcessRunner.QuoteWindowsArg(""));
            Assert.AreEqual("\"a b\"", SystemProcessRunner.QuoteWindowsArg("a b"));
            Assert.AreEqual("\"a\\\"b\"", SystemProcessRunner.QuoteWindowsArg("a\"b"));
            Assert.AreEqual("\"a b\\\\\"", SystemProcessRunner.QuoteWindowsArg("a b\\"));
            Assert.AreEqual("日本語", SystemProcessRunner.QuoteWindowsArg("日本語"));
            Assert.AreEqual("a \"b c\"", SystemProcessRunner.JoinArgs(new[] { "a", "b c" }));
        }
        [Test]
        public void JsonRoundTripsStrictTree()
        {
            var tree = new Dictionary<string, object> { ["quote"] = "a\"\\\n日本", ["array"] = new List<object> { 1L, true, null, 2.5 } };
            var parsed = (Dictionary<string, object>)StrictJson.Parse(JsonText.Write(tree));
            Assert.AreEqual(tree["quote"], parsed["quote"]);
            Assert.AreEqual(4, ((List<object>)parsed["array"]).Count);
        }
        [Test]
        public async Task EnvironmentAndValidationHandleFailures()
        {
            var fake = new FakeRunner();
            var bridge = new DockerBridge(fake, Repo());
            fake.Results.Enqueue(new ProcResult { StartError = "missing" });
            Assert.AreEqual("Không tìm thấy Docker.", (await bridge.CheckEnvironment()).Reason);
            fake.Results.Enqueue(new ProcResult { ExitCode = 1 });
            Assert.AreEqual("Docker Desktop chưa chạy.", (await bridge.CheckEnvironment()).Reason);
            fake.Results.Enqueue(Ok("1")); fake.Results.Enqueue(new ProcResult { ExitCode = 1 });
            StringAssert.Contains("Chưa build image", (await bridge.CheckEnvironment()).Reason);
            string wb = Workbook();
            fake.Results.Enqueue(Ok("{\"valid\":true,\"rows\":[{}],\"diagnostics\":[],\"normalized_payload_sha256\":\"abc\"}"));
            Assert.IsTrue((await bridge.Validate(wb)).Valid);
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stdout = "{\"valid\":false,\"rows\":[],\"diagnostics\":[{}],\"normalized_payload_sha256\":\"abc\"}" });
            Assert.IsFalse((await bridge.Validate(wb)).Valid);
            fake.Results.Enqueue(Ok("garbage"));
            Assert.IsNotNull((await bridge.Validate(wb)).Error);
            StringAssert.Contains("/input/từ 日本.xlsx", fake.Calls[fake.Calls.Count - 1]);
        }
        [Test]
        public async Task GuardsAndInspectProtectForeignContainers()
        {
            var fake = new FakeRunner(); var bridge = new DockerBridge(fake, Repo());
            Assert.IsFalse(DockerBridge.ValidContainer("other"));
            Assert.IsFalse(DockerBridge.ValidRunDir("../run"));
            Assert.IsFalse(DockerBridge.ValidName(".."));
            Assert.IsNotNull((await bridge.Stop("other")).StartError);
            Assert.IsNotNull((await bridge.MakeForm("../", "pack", "form.json")).StartError);
            Assert.AreEqual(0, fake.Calls.Count);
            string name = "wordorbit-g009-abcdef123456";
            fake.Results.Enqueue(Ok("running|0")); Assert.AreEqual(ContainerStatus.Running, (await bridge.Inspect(name)).Status);
            fake.Results.Enqueue(Ok("exited|1")); Assert.AreEqual(1, (await bridge.Inspect(name)).ExitCode);
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stderr = "No such object" }); Assert.AreEqual(ContainerStatus.Missing, (await bridge.Inspect(name)).Status);
        }
        [Test]
        public async Task StartFailureIsReturned()
        {
            Repo(); var fake = new FakeRunner(); var bridge = new DockerBridge(fake, root);
            var job = new JobStore(Path.Combine(root, "jobs")).Create(Workbook(), Preview());
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok()); fake.Results.Enqueue(new ProcResult { ExitCode = 3 });
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stderr = "failed" });
            Assert.IsFalse((await bridge.StartJob(job)).Ok);
            Assert.IsNotNull((await bridge.StartJob(new ImportJob { container = "foreign" })).StartError);
            Assert.AreEqual(4, fake.Calls.Count);
        }
        [Test]
        public void StorePersistsAndSkipsCorruptAndDuplicate()
        {
            var store = new JobStore(Path.Combine(root, "jobs"));
            var job = store.Create(Workbook(), Preview());
            Assert.AreEqual(job.job_id, new JobStore(store.Root).Load(job.job_id).job_id);
            Assert.Throws<InvalidOperationException>(() => store.Create(job.workbook_path, Preview()));
            File.WriteAllText(Path.Combine(store.Root, "bad.json"), "{");
            Assert.AreEqual(1, store.All().Count);
            job.state = "failed"; store.Save(job);
            Assert.AreEqual("failed", store.Load(job.job_id).state);
            Assert.IsFalse(Directory.GetFiles(store.Root, "*.tmp").Length > 0);
        }
        [Test]
        public async Task MonitorReconnectsFailsResumesAndCancels()
        {
            Repo(); var fake = new FakeRunner(); var bridge = new DockerBridge(fake, root);
            var store = new JobStore(Path.Combine(root, "jobs")); var job = store.Create(Workbook(), Preview());
            var monitor = new JobMonitor(bridge, store, Path.Combine(root, "docker-output"));
            fake.Results.Enqueue(Ok("running|0"));
            Assert.AreEqual("running", (await monitor.Refresh(new JobStore(store.Root).Load(job.job_id))).state);
            fake.Results.Enqueue(Ok("exited|1")); fake.Results.Enqueue(Ok("trace")); fake.Results.Enqueue(Ok());
            job = await monitor.Refresh(store.Load(job.job_id));
            Assert.AreEqual("failed", job.state);
            StringAssert.Contains("trace", job.last_error);
            job.run_id = "run-12345678-1234-1234-1234-123456789abc"; store.Save(job);
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok()); fake.Results.Enqueue(new ProcResult { ExitCode = 3 }); fake.Results.Enqueue(Ok());
            Assert.IsTrue((await monitor.Resume(job)).Ok);
            Assert.AreEqual(2, job.attempts);
            StringAssert.Contains("--resume", fake.Calls[fake.Calls.Count - 1]);
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok());
            Assert.IsTrue((await monitor.Cancel(job)).Ok);
            Assert.AreEqual("cancelled", store.Load(job.job_id).state);
        }
        [Test]
        public void DetectRunAndProgressReadRealCounts()
        {
            var store = new JobStore(Path.Combine(root, "jobs")); var job = store.Create(Workbook(), Preview());
            string output = Path.Combine(root, "docker-output"), run = Path.Combine(output, "run-12345678-1234-1234-1234-123456789abc");
            Directory.CreateDirectory(run);
            File.WriteAllText(Path.Combine(run, "import_manifest.json"), "{\"normalized_payload_sha256\":\"abc\"}");
            File.WriteAllText(Path.Combine(run, "processing_manifest.json"), "{\"items\":[{},{}]}");
            File.WriteAllText(Path.Combine(run, "image_selection_manifest.json"), "[{}]");
            File.WriteAllText(Path.Combine(run, "audio_manifest.json"), "{\"a\":{\"en\":{\"status\":\"ok\"},\"ja\":{\"status\":\"ok\"}},\"b\":{\"en\":{\"status\":\"ok\"}}}");
            Assert.AreEqual(Path.GetFileName(run), new JobMonitor(null, store, output).DetectRun(job));
            var progress = RunProgress.Read(run);
            Assert.AreEqual(2, progress.Total); Assert.AreEqual(1, progress.ImagesDone); Assert.AreEqual(1, progress.AudioDone);
        }
        [Test]
        public void ReviewFormPreservesBoundFields()
        {
            string path = Path.Combine(root, "review_form.json");
            File.WriteAllText(path, "{\"schema\":\"mp1_owner_pack_review_v1\",\"basis\":\"\",\"items\":[{\"item_id\":\"one\",\"image_sha256\":\"hash\",\"decision\":\"pending\"}]}");
            var form = ReviewForm.Load(path);
            Assert.Throws<InvalidOperationException>(() => form.Set("one", "approved", "pass", "pass", "pass", "pending", ""));
            form.Set("one", "rejected", "fail", "pending", "pending", "pending", "x");
            form.Save(path);
            var item = (Dictionary<string, object>)ReviewForm.Load(path).Items[0];
            Assert.AreEqual("one", item["item_id"]); Assert.AreEqual("hash", item["image_sha256"]);
            Assert.AreEqual("rejected", item["decision"]);
            Assert.AreEqual("review_form_2.json", ReviewForm.NextFreeName(root, "review_form.json"));
            form.Set("one", "approved", "pass", "pass", "pass", "pass", "");
            form.Save(path);
            Assert.AreEqual("approved", ((Dictionary<string, object>)ReviewForm.Load(path).Items[0])["decision"]);
        }
    }
}
