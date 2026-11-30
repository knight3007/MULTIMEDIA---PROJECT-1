using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
        [SerializeField] Image progressBar;
        [SerializeField] PlanetLoader loader;   // R9: the job is a planet being loaded
        [SerializeField] Sprite[] planetSprites;
        [SerializeField] ScrollRect logScroll;
        [SerializeField] Button logToggle;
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
        bool logVisible;
        int queryDone, queryTotal;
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
            if (logToggle == null)
            {
                var panel = logLabel.transform.parent;
                logToggle = Instantiate(stopButton, panel);
                logToggle.name = "ToggleLog";
                logToggle.interactable = true;
                Row(logToggle, 40, 350);
                ((RectTransform)logToggle.transform).anchoredPosition = new Vector2(40, -695);
                logToggle.GetComponentInChildren<TMP_Text>().text = "Xem log chi tiết";

                var track = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
                track.transform.SetParent(panel, false);
                var trackRect = (RectTransform)track.transform;
                trackRect.anchorMin = trackRect.anchorMax = trackRect.pivot = new Vector2(0, 1);
                trackRect.anchoredPosition = new Vector2(40, -645);
                trackRect.sizeDelta = new Vector2(1500, 18);
                progressBar = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                progressBar.transform.SetParent(track.transform, false);
                progressBar.color = new Color32(75, 195, 183, 255);
                progressBar.type = Image.Type.Filled;
                progressBar.fillMethod = Image.FillMethod.Horizontal;
                var fillRect = progressBar.rectTransform;
                fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;

                var viewport = new GameObject("LogViewport", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
                viewport.transform.SetParent(panel, false);
                var viewRect = (RectTransform)viewport.transform;
                viewRect.anchorMin = viewRect.anchorMax = viewRect.pivot = new Vector2(0, 1);
                viewRect.anchoredPosition = new Vector2(40, -145);
                viewRect.sizeDelta = new Vector2(1500, 520);
                var content = new GameObject("LogContent", typeof(RectTransform)).GetComponent<RectTransform>();
                content.SetParent(viewRect, false);
                content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
                content.sizeDelta = new Vector2(1500, 0);
                logLabel.transform.SetParent(content, false);
                logLabel.rectTransform.anchorMin = logLabel.rectTransform.pivot = new Vector2(0, 1);
                logLabel.rectTransform.anchorMax = new Vector2(1, 1);
                logLabel.rectTransform.anchoredPosition = Vector2.zero;
                logLabel.rectTransform.sizeDelta = Vector2.zero;
                logLabel.textWrappingMode = TextWrappingModes.Normal;
                logScroll = viewport.GetComponent<ScrollRect>();
                logScroll.viewport = viewRect; logScroll.content = content;
                logScroll.horizontal = false; logScroll.movementType = ScrollRect.MovementType.Clamped;
                viewport.SetActive(false);
                var progressRect = progressLabel.rectTransform;
                progressRect.anchoredPosition = new Vector2(40, -145);
                progressRect.sizeDelta = new Vector2(1500, 475);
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
            logToggle.onClick.AddListener(() =>
            {
                logVisible = !logVisible;
                logScroll.gameObject.SetActive(logVisible);
                progressLabel.gameObject.SetActive(!logVisible);
                progressBar.transform.parent.gameObject.SetActive(!logVisible);
                logToggle.GetComponentInChildren<TMP_Text>().text = logVisible ? "Ẩn log" : "Xem log chi tiết";
            });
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
                            foreach (var line in lines)
                            {
                                var match = Regex.Match(line, @"\[QWEN\] query (\d+)/(\d+)");
                                if (match.Success && int.TryParse(match.Groups[1].Value, out var done) && int.TryParse(match.Groups[2].Value, out var total))
                                { queryDone = done; queryTotal = total; }
                            }
                            logLabel.text = ShortLog(lines);
                            var content = logScroll.content;
                            float height = logLabel.GetPreferredValues(logLabel.text, content.rect.width, 0).y;
                            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                            logLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                            logScroll.verticalNormalizedPosition = 0f;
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
            if (job == null)
            {
                stateLabel.text = "Chưa có tác vụ nhập Excel."; progressLabel.text = ""; progressBar.fillAmount = 0f; logLabel.text = ramMessage ?? "";
                if (loader != null) { loader.Booting = false; loader.Progress = 0f; loader.HidePercent = true; loader.Caption = "CHƯA CÓ HÀNH TINH NÀO ĐANG NẠP"; }
                return;
            }
            if (loader != null) loader.SetPlanet(VocabularyLibraryController.PlanetFor(job.job_id, planetSprites));   // the Library shows this pack with the same planet
            string elapsed = DateTime.TryParse(job.started_utc, out var start) ? ((int)(DateTime.UtcNow - start.ToUniversalTime()).TotalSeconds) + " giây" : "—";
            stateLabel.text = "Tác vụ: " + State(job.state) + " · lần chạy " + job.attempts + " · " + elapsed;
            RunProgress progress = DockerBridge.ValidRunDir(job.run_id) ? RunProgress.Read(Path.Combine(PipelineServices.OutputRoot, job.run_id)) : null;
            ShowProgress(progress, elapsed);
            string change = job.state + "|" + job.run_id + "|" + progress?.Stage;
            if (change != lastLogged)
            {
                lastLogged = change;
                Debug.Log($"G009_JOB job={job.job_id} container={job.container} service={job.service} state={job.state} run={job.run_id ?? "none"} stage={(progress == null ? "none" : progress.Stage.ToString())} items={Math.Max(progress?.ImagesDone ?? 0, progress?.AudioDone ?? 0)}/{progress?.Total ?? 0} images={progress?.ImagesDone ?? 0} audio={progress?.AudioDone ?? 0} attempts={job.attempts}");
            }
            if (job.state == "failed" || job.state == "interrupted") logLabel.text = job.last_error ?? "Tác vụ bị gián đoạn.";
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

        public static string ShortLog(string[] lines)
        {
            var text = new StringBuilder();
            for (int i = Math.Max(0, lines.Length - 12); i < lines.Length; i++)
            {
                string line = DockerBridge.ExternalText(lines[i].TrimEnd('\r'));
                text.AppendLine(line.Length > 180 ? line.Substring(0, 179) + "…" : line);
            }
            return text.ToString();
        }

        void ShowProgress(RunProgress p, string elapsed)
        {
            bool running = job.state == "running", finished = job.state == "succeeded";
            int total = Math.Max(p?.Total ?? 0, queryTotal);
            int query = Math.Min(queryDone, total);
            bool qwenDone = total > 0 && query >= total;
            bool imageDone = total > 0 && (p?.ImagesDone ?? 0) >= total;
            bool audioDone = total > 0 && (p?.AudioDone ?? 0) >= total;
            bool packDone = p?.PackBuilt == true || finished;
            string Stage(string name, bool done, bool active) => (done ? "<color=#83E2B1>✓</color> " : active ? "<color=#59D8FF>◉</color> " : "<color=#5F86A0>○</color> ") + name;
            string Head(string name) => $"<size=68%><color=#59D8FF>{name}</color></size>";
            progressLabel.text = $"Thời gian: {elapsed}\n" +
                Head("KHỞI ĐỘNG HỆ THỐNG") + "\n" +
                Stage("Bật Docker", running || finished, job.state == "starting") + "\n" +
                Stage("Làm nóng AI (Qwen)", queryDone > 0 || (p != null && p.Stage >= RunStage.Images), running && queryDone == 0) + "\n" +
                Head("NẠP HÀNH TINH TỪ TỆP EXCEL") + "\n" +
                Stage($"Quét tín hiệu từ vựng ({query}/{total})", qwenDone || finished, running && !qwenDone) + "\n" +
                Stage("Dựng bề mặt · chọn ảnh" + (total > 0 ? $" ({p?.ImagesDone ?? 0}/{total})" : ""), imageDone || finished, running && (p?.ImagesDone ?? 0) > 0 && !imageDone) + "\n" +
                Stage("Thu sóng âm thanh" + (total > 0 ? $" ({p?.AudioDone ?? 0}/{total})" : ""), audioDone || finished, running && (p?.AudioDone ?? 0) > 0 && !audioDone) + "\n" +
                Stage("Đưa vào Thư viện", packDone, running && (imageDone || audioDone) && !packDone) +
                "\n\nCó thể học ngay khi đủ 5 từ";
            float fraction = ((running || finished ? 1f : 0f) + (queryDone > 0 || finished ? 1f : 0f) +
                (total > 0 ? query / (float)total : 0f) + (total > 0 ? (p?.ImagesDone ?? 0) / (float)total : 0f) +
                (total > 0 ? (p?.AudioDone ?? 0) / (float)total : 0f) + (packDone ? 1f : 0f)) / 6f;
            progressBar.fillAmount = finished ? 1f : Mathf.Clamp01(fraction);
            if (loader != null)
            {
                bool booting = job.state == "starting" || (running && queryDone == 0 && (p?.ImagesDone ?? 0) == 0 && (p?.AudioDone ?? 0) == 0);
                loader.Booting = booting; loader.HidePercent = false; loader.Progress = finished ? 1f : Mathf.Clamp01(fraction);
                loader.Caption = finished ? "ĐÃ THÊM VÀO THƯ VIỆN" : booting ? "KHỞI ĐỘNG HỆ THỐNG" : running ? "ĐANG NẠP HÀNH TINH" : "TÍN HIỆU GIÁN ĐOẠN";
            }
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
            VocabularyPreviewController.ShowReviewItems = false;
            VocabularyPreviewController.ReviewItemIds = null;
            SceneNav.Load("VocabularyPreview");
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
