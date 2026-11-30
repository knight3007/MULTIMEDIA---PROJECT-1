using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MP1.Content;
using MP1.Library;
using MP1.Pipeline;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MP1.Tests
{
    public class G009FlowTests
    {
        sealed class FakeRunner : IProcessRunner
        {
            public readonly Queue<ProcResult> Results = new Queue<ProcResult>();
            public readonly List<IReadOnlyList<string>> Calls = new List<IReadOnlyList<string>>();
            public Func<IReadOnlyList<string>, ProcResult> OnRun;
            public Task<ProcResult> Run(string file, IReadOnlyList<string> args, IDictionary<string, string> env, string workingDir, TimeSpan timeout)
            { Calls.Add(args.ToArray()); return Task.FromResult(OnRun != null ? OnRun(args) : Results.Dequeue()); }
        }
        string root, workbook;
        FakeRunner fake;
        static ProcResult Ok(string text = "") => new ProcResult { Stdout = text };
        static Button Button(string name) => UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == name);
        static TMP_Text Label(string name) => UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(t => t.name == name);
        [SetUp] public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "g009-flow-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "compose.yaml"), "services: {}");
            workbook = Path.Combine(root, "Từ vựng 日本語.xlsx"); File.WriteAllText(workbook, "fixture");
            fake = new FakeRunner(); PipelineServices.Runner = fake; PipelineServices.RepoRootOverride = root;
            PipelineServices.JobsRootOverride = Path.Combine(root, "jobs"); PipelineServices.OutputRootOverride = Path.Combine(root, "docker-output");
        }
        [TearDown] public void TearDown()
        {
            PipelineServices.Reset(); PackReviewController.ManifestPath = null;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 5f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), "timed out");
        }

        [UnityTest] public IEnumerator LibraryDisablesImportWhenDockerMissing()
        {
            fake.Results.Enqueue(new ProcResult { StartError = "missing" });
            yield return SceneManager.LoadSceneAsync("VocabularyLibrary");
            yield return WaitUntil(() => Label("ImportStatus").text.Contains("Không tìm thấy Docker"));
            Assert.IsFalse(Button("ImportExcel").interactable);
        }
        [UnityTest] public IEnumerator LibraryKeepsImportWhenDockerDesktopIsIdle()
        {
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stderr = "daemon not running" });
            yield return SceneManager.LoadSceneAsync("VocabularyLibrary");
            yield return WaitUntil(() => Label("ImportStatus").text.Contains("AI đang tắt"));
            Assert.IsTrue(Button("ImportExcel").interactable);
        }
        [UnityTest] public IEnumerator LibraryVisitOnlyChecksDockerPrerequisites()
        {
            fake.Results.Enqueue(Ok("1")); fake.Results.Enqueue(Ok("image"));
            yield return SceneManager.LoadSceneAsync("VocabularyLibrary");
            yield return WaitUntil(() => Label("ImportStatus").text == "Có thể nhập Excel.");
            Assert.AreEqual(2, fake.Calls.Count);
            Assert.IsFalse(fake.Calls.Any(c => c.Contains("run")));
        }
        [UnityTest] public IEnumerator ImportValidAndInvalidFlow()
        {
            fake.Results.Enqueue(Ok("1")); fake.Results.Enqueue(Ok("image"));
            yield return SceneManager.LoadSceneAsync("ImportExcel");
            yield return WaitUntil(() => Button("ChooseWorkbook").interactable && Label("ValidationStatus").text.Contains("sẵn sàng"));
            Assert.AreEqual(ImportExcelController.ReadyText, Label("ValidationStatus").text);
            Assert.AreEqual(2, fake.Calls.Count);
            Assert.IsFalse(fake.Calls.Any(c => c.Contains("--gpus") || c.Contains("run")));
            var controller = UnityEngine.Object.FindFirstObjectByType<ImportExcelController>();
            fake.Results.Enqueue(new ProcResult { ExitCode = 1, Stdout = "{\"valid\":false,\"rows\":[],\"diagnostics\":[{\"row\":3,\"column\":\"english\",\"code\":\"EMPTY\",\"severity\":\"error\",\"message\":\"trống\"}],\"normalized_payload_sha256\":\"sha\"}" });
            controller.SelectWorkbook(workbook);
            yield return WaitUntil(() => Label("Diagnostics").text.Contains("EMPTY"));
            Assert.IsFalse(Button("StartProcessing").interactable);
            fake.Results.Enqueue(Ok("{\"valid\":true,\"rows\":[{\"english\":\"apple\",\"japanese\":\"りんご\",\"vietnamese\":\"táo\"}],\"diagnostics\":[],\"normalized_payload_sha256\":\"sha\"}"));
            controller.SelectWorkbook(workbook);
            yield return WaitUntil(() => Button("StartProcessing").interactable);
            StringAssert.Contains("りんご", Label("PreviewRows").text);
        }
        [UnityTest] public IEnumerator ImportStartsDesktopOnceThenRechecks()
        {
            fake.Results.Enqueue(new ProcResult { ExitCode = 1 });
            fake.Results.Enqueue(Ok());
            fake.Results.Enqueue(Ok("27.0")); fake.Results.Enqueue(Ok("image"));
            yield return SceneManager.LoadSceneAsync("ImportExcel");
            yield return WaitUntil(() => Label("ValidationStatus").text.Contains("sẵn sàng"));
            Assert.AreEqual(1, fake.Calls.Count(c => c.SequenceEqual(new[] { "desktop", "start" })));
            CollectionAssert.AreEqual(new[] { "info", "desktop", "info", "image" }, fake.Calls.Select(c => c[0]).ToArray());
            Assert.IsTrue(Button("ChooseWorkbook").interactable);
        }
        [UnityTest] public IEnumerator FreeRamIsAvailableOnlyWithoutAnActiveJob()
        {
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return null;
            Assert.IsTrue(Button("FreeRam").interactable);
            fake.Results.Enqueue(Ok());
            Button("FreeRam").onClick.Invoke();
            yield return WaitUntil(() => Label("JobLog").text.Contains("Đã tắt AI"));
            CollectionAssert.AreEqual(new[] { "desktop", "stop" }, fake.Calls.Last());
        }
        [UnityTest] public IEnumerator JobDefaultsToProgressAndTogglesClippedLog()
        {
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return null;
            var scroll = UnityEngine.Object.FindFirstObjectByType<ScrollRect>(FindObjectsInactive.Include);
            Assert.IsNotNull(scroll);
            Assert.IsFalse(scroll.gameObject.activeSelf);
            Assert.IsNotNull(scroll.viewport.GetComponent<RectMask2D>());
            Button("ToggleLog").onClick.Invoke();
            Assert.IsTrue(scroll.gameObject.activeSelf);
            Assert.IsFalse(Label("JobProgress").gameObject.activeSelf);
            Button("ToggleLog").onClick.Invoke();
            Assert.IsFalse(scroll.gameObject.activeSelf);
        }
        [UnityTest] public IEnumerator MainMenuImportOpensExcel()
        {
            fake.OnRun = args => Ok("1");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null; // let MainMenuController.Start wire the listeners
            Button("Library").onClick.Invoke();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "ImportExcel");
            Assert.AreEqual("ImportExcel", SceneManager.GetActiveScene().name);
        }
        [UnityTest] public IEnumerator JobReconnectsRunsAndCanResumeAfterFailure()
        {
            var preview = new WorkbookPreview { Valid = true, PayloadSha = "sha", Rows = new List<object> { new object() } };
            var job = PipelineServices.Jobs().Create(workbook, preview);
            fake.Results.Enqueue(Ok("running|0")); fake.Results.Enqueue(Ok("working"));
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "running");
            Assert.IsFalse(Button("FreeRam").interactable);
            fake.Results.Enqueue(Ok("exited|1")); fake.Results.Enqueue(Ok("trace")); fake.Results.Enqueue(Ok());
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "failed", 6f);
            Assert.IsTrue(Button("ResumeJob").interactable);
            fake.Results.Enqueue(Ok("1")); fake.Results.Enqueue(Ok("image")); fake.Results.Enqueue(new ProcResult { ExitCode = 3 });
            fake.Results.Enqueue(Ok("container")); Button("ResumeJob").onClick.Invoke();
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "starting");
            Assert.AreEqual(2, PipelineServices.Jobs().Load(job.job_id).attempts);
            Assert.IsTrue(fake.Calls.Any(c => c.Contains("--gpus")));
            Assert.AreEqual("pipeline", PipelineServices.Jobs().Load(job.job_id).service);
        }
        [UnityTest] public IEnumerator JobCancelRequiresSecondClick()
        {
            var job = PipelineServices.Jobs().Create(workbook, new WorkbookPreview { Valid = true, PayloadSha = "sha", Rows = new List<object>() });
            fake.Results.Enqueue(Ok("running|0")); fake.Results.Enqueue(Ok());
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return WaitUntil(() => Button("StopJob").interactable);
            Button("StopJob").onClick.Invoke();
            Assert.AreNotEqual("cancelled", PipelineServices.Jobs().Load(job.job_id).state);
            fake.Results.Enqueue(Ok()); fake.Results.Enqueue(Ok()); Button("StopJob").onClick.Invoke();
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "cancelled");
            Assert.IsTrue(fake.Calls.Any(c => c.Count == 2 && c[0] == "stop" && c[1] == job.container));
        }
        [UnityTest] public IEnumerator JobRestartReconnectsAndReachesSuccess()
        {
            var job = PipelineServices.Jobs().Create(workbook, new WorkbookPreview { Valid = true, PayloadSha = "sha", Rows = new List<object>() });
            fake.Results.Enqueue(Ok("running|0")); fake.Results.Enqueue(Ok("working"));
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "running");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            fake.Results.Enqueue(Ok("exited|0")); fake.Results.Enqueue(Ok());
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "succeeded", 6f);
            Assert.IsFalse(Button("StopJob").interactable);
        }
        [UnityTest] public IEnumerator PartialPackLetsLearnerPlayWhileJobRuns()
        {
            string reviewed = ReviewedFixture();
            var job = PipelineServices.Jobs().Create(workbook, new WorkbookPreview { Valid = true, PayloadSha = "sha", Rows = new List<object>() });
            job.run_id = "run-12345678-1234-1234-1234-123456789abc";
            string run = Path.Combine(PipelineServices.OutputRoot, job.run_id);
            CopyTree(reviewed, Path.Combine(run, "content_pack_partial"));
            PipelineServices.Jobs().Save(job);
            fake.OnRun = args => Ok(args.Contains("inspect") ? "running|0" : "working");
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "running");
            Assert.IsFalse(Button("PlayNowEN").interactable, "no live_status yet");
            File.WriteAllText(Path.Combine(run, "live_status.json"), "{\"partial_pack\":\"content_pack_partial/content_pack.json\",\"partial_ready\":15,\"done_items\":15,\"total_items\":20,\"final_pack\":null}");
            yield return WaitUntil(() => Button("PlayNowEN").interactable, 6f);
            Assert.IsFalse(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Any(b => b.name == "ReviewPack"));
            Button("PlayNowEN").onClick.Invoke();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "VocabularyPreview");
            Assert.IsTrue(Button("PlayAfterReview").interactable);
            Assert.IsTrue(LearningSession.IsPartial);
            var preview = UnityEngine.Object.FindFirstObjectByType<MP1.Library.VocabularyPreviewController>();
            int cards = preview.Count;
            Assert.AreEqual(0, preview.GrowFrom(LearningSession.Report), "a rebuilt pack with no new words adds nothing");
            Assert.AreEqual(cards, preview.Count, "no duplicate cards");
            Assert.AreEqual("running", PipelineServices.Jobs().Load(job.job_id).state, "leaving the job screen never stops the job");
            Assert.IsFalse(fake.Calls.Any(c => c.Count > 0 && (c[0] == "stop" || c[0] == "rm")));
            LearningSession.Clear();
        }
        [UnityTest] public IEnumerator LiveStatusOutsideRunIsIgnored()
        {
            var job = PipelineServices.Jobs().Create(workbook, new WorkbookPreview { Valid = true, PayloadSha = "sha", Rows = new List<object>() });
            job.run_id = "run-12345678-1234-1234-1234-123456789abd";
            string run = Path.Combine(PipelineServices.OutputRoot, job.run_id); Directory.CreateDirectory(run);
            File.WriteAllText(Path.Combine(run, "live_status.json"), "{\"partial_pack\":\"../../evil/content_pack.json\",\"partial_ready\":9}");
            PipelineServices.Jobs().Save(job);
            fake.OnRun = args => Ok(args.Contains("inspect") ? "running|0" : "working");
            yield return SceneManager.LoadSceneAsync("PipelineJob");
            yield return WaitUntil(() => PipelineServices.Jobs().Load(job.job_id).state == "running");
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.IsFalse(Button("PlayNowEN").interactable);
            Assert.IsFalse(Button("PlayNowJA").interactable);
        }
        static string ReviewedFixture()
        {
            string repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository fixture not reachable");
            string reviewed = Path.Combine(repo, "reports", "EXCEL_15_SMOKE", "run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291", "content_pack_v47_reviewed");
            if (!File.Exists(Path.Combine(reviewed, "content_pack.json"))) Assert.Ignore("reviewed fixture absent");
            return reviewed;
        }
        [UnityTest] public IEnumerator ReviewPromotesOnlyApprovedItemsFromFixture()
        {
            string repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository fixture not reachable");
            string sourceRun = Path.Combine(repo, "reports", "EXCEL_15_SMOKE", "run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291");
            string source = Path.Combine(sourceRun, "content_pack_v46"), reviewed = Path.Combine(sourceRun, "content_pack_v47_reviewed");
            if (!File.Exists(Path.Combine(source, "content_pack.json")) || !File.Exists(Path.Combine(reviewed, "content_pack.json"))) Assert.Ignore("review fixtures absent");
            string run = Path.Combine(PipelineServices.OutputRoot, "run-12345678-1234-1234-1234-123456789abc");
            CopyTree(source, Path.Combine(run, "content_pack_v46"));
            string manifest = Path.Combine(run, "content_pack_v46", "content_pack.json");
            var before = PackEligibility.Evaluate(ContentPackReader.Load(manifest).Pack);
            Assert.AreEqual(0, before.Ready);
            fake.OnRun = args =>
            {
                int make = args.ToList().IndexOf("--make-form"), output = args.ToList().IndexOf("--output");
                if (make >= 0)
                {
                    var entries = before.Pack.Items.Select(i => (object)new Dictionary<string, object> {
                        ["item_id"] = i.ItemId, ["english"] = i.English, ["japanese"] = i.Japanese, ["vietnamese"] = i.Vietnamese,
                        ["current_status"] = i.Status, ["image_sha256"] = i.Image?.Sha256, ["audio_english_sha256"] = i.AudioEnglish?.Sha256,
                        ["audio_japanese_sha256"] = i.JapaneseAudio?.Sha256, ["decision"] = "pending", ["semantic_correctness"] = "pending",
                        ["image_relevance"] = "pending", ["image_visual_quality"] = "pending", ["audio_pronunciation"] = "pending", ["note"] = ""
                    }).ToList();
                    File.WriteAllText(Path.Combine(run, Path.GetFileName(args[make + 1])), JsonText.Write(new Dictionary<string, object> { ["schema"] = "mp1_owner_pack_review_v1", ["reviewer"] = "owner", ["basis"] = "", ["items"] = entries }));
                }
                if (output >= 0) CopyTree(reviewed, Path.Combine(run, Path.GetFileName(args[output + 1])));
                return Ok();
            };
            PackReviewController.ManifestPath = manifest;
            yield return SceneManager.LoadSceneAsync("PackReview");
            yield return null; // Start() wires the buttons on the first frame after load
            Assert.AreNotEqual("Không có mục đủ điều kiện duyệt.", Label("ReviewItem").text);
            foreach (string button in new[] { "Semantic", "Relevance", "Visual", "Pronunciation" }) Button(button).onClick.Invoke();
            Assert.IsTrue(Button("Approve").interactable);
            Button("Approve").onClick.Invoke(); Button("PromoteReviewed").onClick.Invoke();
            yield return WaitUntil(() => Label("ReviewResult").text.Contains("Đã tạo pack"));
            var after = PackEligibility.Evaluate(ContentPackReader.Load(VocabularyLibraryController.SelectAfterRescan).Pack);
            Assert.Greater(after.Ready, 0);
            Assert.AreEqual(after.Ready, after.EligibleEnglish);
            Assert.IsTrue(fake.Calls.Any(c => c.Contains("--make-form")) && fake.Calls.Any(c => c.Contains("--review")));
        }
        static void CopyTree(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            foreach (var dir in Directory.GetDirectories(source)) CopyTree(dir, Path.Combine(target, Path.GetFileName(dir)));
        }
    }
}
