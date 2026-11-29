using System;
using System.IO;
using System.Linq;
using MP1.Content;
using MP1.Core;
using MP1.Dev;
using MP1.Game;
using MP1.Library;
using MP1.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.Pipeline
{
    public sealed class PipelineJobController : MonoBehaviour
    {
        [SerializeField] TMP_Text stateLabel, progressLabel, logLabel;
        [SerializeField] Button stopButton, resumeButton, playEnButton, playJaButton, backButton, freeRamButton;
        ImportJob job;
        JobStore store;
        JobMonitor monitor;
        bool busy, stopArmed, devCancelDone, devResumeDone, packLogged;
        string lastLogged;
        float nextPoll;
        string playPath, cachedPath;
        string ramMessage;
        bool playPartial;
        PackReport cachedReport;

        void Start()
        {
            if (freeRamButton == null)
            {
                // Existing serialized scene stays usable until G003Builder regenerates it.
                freeRamButton = Instantiate(backButton, backButton.transform.parent);
                freeRamButton.name = "FreeRam";
                Row(stopButton, 40, 260); Row(resumeButton, 310, 300);
                Row(playEnButton, 620, 160); Row(playJaButton, 790, 160);
                Row(backButton, 960, 260); Row(freeRamButton, 1230, 330);
            }
            freeRamButton.GetComponentInChildren<TMP_Text>().text = "Tắt AI (giải phóng RAM)";
            store = PipelineServices.Jobs();
            monitor = new JobMonitor(PipelineServices.Bridge(), store, PipelineServices.OutputRoot);
            job = store.Active() ?? store.All().FirstOrDefault();
            if (job?.state == "succeeded" && job.active_pack == null) LoadActivePack();
            stopButton.onClick.AddListener(Stop);
            resumeButton.onClick.AddListener(Resume);
            playEnButton.onClick.AddListener(() => Play(LearningMode.EnglishToVietnamese));
            playJaButton.onClick.AddListener(() => Play(LearningMode.JapaneseToVietnamese));
            backButton.onClick.AddListener(() => SceneNav.Load("VocabularyLibrary"));
            freeRamButton.onClick.AddListener(FreeRam);
            Show();
        }

        static void Row(Button button, float x, float width)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, -790);
            rect.sizeDelta = new Vector2(width, 64);
        }

        async void Update()
        {
            if (job == null || busy || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 2f;
            if (job.state == "running" || job.state == "starting")
            {
                busy = true;
                try
                {
                    await monitor.Refresh(job);
                    if (!this) return;
                    if (job.state == "running")
                    {
                        var logs = await PipelineServices.Bridge().Logs(job.container, 12);
                        if (this)
                        {
                            var lines = (logs.Stdout ?? "").TrimEnd().Split('\n');
                            logLabel.text = DockerBridge.ExternalText(string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 12))));
                        }
                    }
                    if (this && job.state == "succeeded") LoadActivePack();
                }
                catch (Exception e) { if (this) stateLabel.text = "Lỗi theo dõi: " + DockerBridge.ExternalText(e.Message); }
                finally { if (this) { busy = false; Show(); } }
            }
            else Show();
            if (job.state == "running" && !devCancelDone && DevArgs.Has(DevCommandLine.Args, "-g009Cancel") && stopButton.interactable)
            { devCancelDone = true; Stop(); Stop(); }
            if ((job.state == "failed" || job.state == "cancelled" || job.state == "interrupted") && !devResumeDone && DevArgs.Has(DevCommandLine.Args, "-g009Resume") && resumeButton.interactable)
            { devResumeDone = true; Resume(); }
        }

        void LoadActivePack()
        {
            if (!DockerBridge.ValidRunDir(job.run_id)) return;
            string run = Path.Combine(PipelineServices.OutputRoot, job.run_id);
            string report = Path.Combine(run, "execution_report.json");
            if (!File.Exists(report)) return;
            try
            {
                var obj = (System.Collections.Generic.Dictionary<string, object>)StrictJson.Parse(File.ReadAllText(report));
                if (!(obj.TryGetValue("active_content_pack", out var name) && name is string relative)) return;
                if (!DockerBridge.ValidName(relative)) return;
                string manifest = Path.GetFullPath(Path.Combine(run, relative, "content_pack.json"));
                if (!manifest.StartsWith(Path.GetFullPath(run) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;
                var loaded = ContentPackReader.Load(manifest);
                if (!loaded.Ok) { logLabel.text = "Pack kết quả không hợp lệ."; return; }
                job.active_pack = manifest; store.Save(job);
            }
            catch (Exception e) { logLabel.text = "Không đọc được báo cáo: " + DockerBridge.ExternalText(e.Message); }
        }

        void Show()
        {
            freeRamButton.interactable = !busy && PipelineServices.Jobs().Active() == null;
            if (job == null) { stateLabel.text = "Chưa có tác vụ nhập Excel."; progressLabel.text = ""; logLabel.text = ramMessage ?? ""; return; }
            string elapsed = DateTime.TryParse(job.started_utc, out var start) ? ((int)(DateTime.UtcNow - start.ToUniversalTime()).TotalSeconds) + " giây" : "—";
            stateLabel.text = "Tác vụ: " + State(job.state) + " · lần chạy " + job.attempts + " · " + elapsed;
            RunProgress progress = DockerBridge.ValidRunDir(job.run_id) ? RunProgress.Read(Path.Combine(PipelineServices.OutputRoot, job.run_id)) : null;
            string change = job.state + "|" + job.run_id + "|" + progress?.Stage;
            if (change != lastLogged)
            {
                lastLogged = change;
                Debug.Log($"G009_JOB job={job.job_id} container={job.container} service={job.service} state={job.state} run={job.run_id ?? "none"} stage={(progress == null ? "none" : progress.Stage.ToString())} items={Math.Max(progress?.ImagesDone ?? 0, progress?.AudioDone ?? 0)}/{progress?.Total ?? 0} images={progress?.ImagesDone ?? 0} audio={progress?.AudioDone ?? 0} attempts={job.attempts}");
            }
            progressLabel.text = progress == null ? "Đang tìm thư mục kết quả…" : $"{progress.Text} · tổng {progress.Total} · ảnh {progress.ImagesDone} · âm thanh {progress.AudioDone}";
            if (job.state == "failed" || job.state == "interrupted") logLabel.text = job.last_error ?? "Tác vụ bị gián đoạn.";
            if (progress != null && progress.Total > 0 && (job.state == "running" || job.state == "starting"))
                progressLabel.text += $"\nĐã xong {Math.Min(progress.DoneItems, progress.Total)}/{progress.Total} từ";
            // D-062: no manual review. Play the finished ready pack, or the early partial pack while the job runs (D-063).
            playPath = null; playPartial = false;
            if (job.state == "succeeded" && job.active_pack != null) playPath = job.active_pack;
            else if ((job.state == "running" || job.state == "starting") && progress?.PartialPack != null) { playPath = progress.PartialPack; playPartial = true; }
            PackReport r = Report(playPath);
            int min = playPartial ? GameConfig.PartialMinEligibleItems : GameConfig.Selected.MinEligibleItems;
            if (r != null && job.state == "succeeded")
            {
                if (!packLogged)
                {
                    packLogged = true;
                    string root = Path.GetFullPath(PipelineServices.OutputRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    string relative = playPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? playPath.Substring(root.Length) : "outside_output";
                    Debug.Log($"G009_PACK path={relative.Replace(Path.DirectorySeparatorChar, '/')} ready={r.Ready} needs_review={r.NeedsReview} failed={r.Failed}");
                }
                progressLabel.text += $"\nXong: {r.Ready} từ sẵn sàng" + (r.Failed + r.NeedsReview > 0 ? $" · {r.Failed + r.NeedsReview} từ lỗi kỹ thuật" : "");
            }
            else if (r != null) progressLabel.text += $" · có thể học ngay {r.Ready} từ, phần còn lại vẫn đang chạy";
            int en = r?.EligibleFor(LearningMode.EnglishToVietnamese) ?? 0, ja = r?.EligibleFor(LearningMode.JapaneseToVietnamese) ?? 0;
            playEnButton.interactable = !busy && r != null && en >= min;
            playJaButton.interactable = !busy && r != null && ja >= min;
            playEnButton.GetComponentInChildren<TMP_Text>().text = r == null ? "Học EN–VI" : $"Học EN–VI ({en})";
            playJaButton.GetComponentInChildren<TMP_Text>().text = r == null ? "Học JA–VI" : $"Học JA–VI ({ja})";
            stopButton.interactable = !busy && (job.state == "starting" || job.state == "running");
            resumeButton.interactable = !busy && (job.state == "failed" || job.state == "cancelled" || job.state == "interrupted");
            if (ramMessage != null) logLabel.text = ramMessage;
        }

        PackReport Report(string path)
        {
            if (path == null) return null;
            if (path == cachedPath) return cachedReport;
            var loaded = ContentPackReader.Load(path);
            cachedReport = loaded.Ok ? PackEligibility.Evaluate(loaded.Pack) : null;
            cachedPath = path;
            return cachedReport;
        }

        void Play(LearningMode mode)
        {
            var r = Report(playPath);
            if (r == null) return;
            LearningSession.Select(r, mode, playPartial); // the detached job keeps running while the player learns
            SceneNav.Load(GameEntry.SetupScene);
        }

        static string State(string state) => state == "running" ? "đang chạy" : state == "succeeded" ? "hoàn tất" : state == "failed" ? "thất bại" : state == "cancelled" ? "đã dừng" : state == "interrupted" ? "gián đoạn" : "đang khởi động";
        async void Stop()
        {
            if (!stopArmed) { stopArmed = true; stopButton.GetComponentInChildren<TMP_Text>().text = "Bấm lại để xác nhận dừng"; return; }
            busy = true; Show();
            var result = await monitor.Cancel(job);
            if (!this) return;
            busy = false; stopArmed = false;
            if (!result.Ok) logLabel.text = DockerBridge.ShortError(result);
            Show();
        }
        async void Resume()
        {
            busy = true; Show();
            var result = await monitor.Resume(job);
            if (!this) return;
            busy = false;
            if (!result.Ok) logLabel.text = DockerBridge.ShortError(result);
            Show();
        }
        async void FreeRam()
        {
            if (busy || PipelineServices.Jobs().Active() != null) return;
            busy = true; Show();
            try
            {
                if (PipelineServices.Jobs().Active() != null) return;
                var result = await PipelineServices.Bridge().StopDesktop();
                if (!this) return;
                if (result.Ok) AiIdleStopper.KnownRunning = false;
                ramMessage = result.Ok ? "Đã tắt AI, RAM đã được giải phóng." : DockerBridge.ShortError(result);
            }
            catch (Exception e) { if (this) ramMessage = DockerBridge.ExternalText(e.Message); }
            finally { if (this) { busy = false; Show(); } }
        }
    }
}
