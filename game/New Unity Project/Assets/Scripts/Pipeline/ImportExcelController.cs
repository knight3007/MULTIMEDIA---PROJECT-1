using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MP1.Core;
using MP1.Dev;
using MP1.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.Pipeline
{
    public sealed class ImportExcelController : MonoBehaviour
    {
        [SerializeField] Button chooseButton, ackButton, startButton;
        [SerializeField] TMP_Text pathLabel, statusLabel, diagnosticsLabel, rowsLabel;
        [SerializeField] PlanetLoader loader;   // R9 scanner: boots with the system, scans with the workbook
        string workbook;
        WorkbookPreview preview;
        bool environmentOk, acknowledged, busy, checkingEnvironment = true;
        bool startingDesktop;
        int warnings;

        async void Start()
        {
            chooseButton.onClick.AddListener(() => { string path = WindowsFileDialog.ChooseXlsx(); if (path != null) SelectWorkbook(path); });
            ackButton.onClick.AddListener(() => { acknowledged = !acknowledged; UpdateButtons(); });
            startButton.onClick.AddListener(StartJob);
            UpdateButtons();
            Scanner(true, "KHỞI ĐỘNG HỆ THỐNG");
            var bridge = PipelineServices.Bridge();
            PipelineEnv environment;
            try
            {
                environment = await bridge.CheckEnvironment();
                if (!this) return;
                if (environment.Reason == DockerBridge.DesktopNotRunning)
                {
                    startingDesktop = true;
                    var started = await bridge.StartDesktop();
                    if (!this) return;
                    startingDesktop = false;
                    if (!started.Ok)
                    {
                        statusLabel.text = DockerBridge.ShortError(started) + " Hãy mở Docker Desktop thủ công.";
                        Scanner(false, "MẤT KẾT NỐI HỆ THỐNG");
                        return;
                    }
                    AiIdleStopper.KnownRunning = true;
                    environment = await bridge.CheckEnvironment();
                    if (!this) return;
                }
            }
            catch (Exception e) { if (this) { statusLabel.text = DockerBridge.ExternalText(e.Message) + " Hãy mở Docker Desktop thủ công."; Scanner(false, "MẤT KẾT NỐI HỆ THỐNG"); } return; }
            finally { if (this) { startingDesktop = false; checkingEnvironment = false; UpdateButtons(); } }
            environmentOk = environment.Ok;
            if (environment.Ok) AiIdleStopper.KnownRunning = true; // also when Docker was already running, so the idle stop covers it
            statusLabel.text = environment.Ok ? ReadyText : environment.Reason;
            Scanner(false, environment.Ok ? "HỆ THỐNG SẴN SÀNG" : "MẤT KẾT NỐI HỆ THỐNG");
            UpdateButtons();
            string selected = DevArgs.Get(DevCommandLine.Args, "-g009Workbook");
            if (selected != null) SelectWorkbook(selected);
        }

        void Update()
        {
            if (startingDesktop) statusLabel.text = "Đang khởi động hệ thống (Docker + AI)… " + "◐◓◑◒"[Mathf.FloorToInt(Time.unscaledTime * 4f) % 4];
        }

        public const string ReadyText = "Hệ thống sẵn sàng · chọn tệp Excel để quét tín hiệu.";

        void Scanner(bool busyScan, string caption)
        {
            if (loader == null) return;
            loader.Booting = busyScan; loader.Progress = 0f; loader.HidePercent = true; loader.Caption = caption;
        }

        public async void SelectWorkbook(string path)
        {
            workbook = path;
            preview = null; acknowledged = false; busy = true;
            pathLabel.text = DockerBridge.ExternalText(path);
            statusLabel.text = "Đang quét tệp Excel…";
            Scanner(true, "ĐANG QUÉT TÍN HIỆU");
            diagnosticsLabel.text = rowsLabel.text = "";
            UpdateButtons();
            WorkbookPreview result;
            try { result = await PipelineServices.Bridge().Validate(path); }
            catch (Exception e) { result = new WorkbookPreview { Error = e.Message }; }
            if (!this || workbook != path) return;
            preview = result; busy = false;
            var diag = new StringBuilder(); warnings = 0; int errors = 0;
            foreach (var raw in result.Diagnostics)
            {
                if (!(raw is Dictionary<string, object> d)) continue;
                if (Value(d, "severity") == "warning") warnings++; else if (Value(d, "severity") == "error") errors++;
                if (errors + warnings <= 30) diag.AppendLine("Dòng " + DockerBridge.ExternalText(Value(d, "row")) + " · cột " + DockerBridge.ExternalText(Value(d, "column")) + " · " + DockerBridge.ExternalText(Value(d, "code")) + " · " + DockerBridge.ExternalText(Value(d, "message")));
            }
            diagnosticsLabel.text = diag.ToString();
            var rows = new StringBuilder();
            for (int i = 0; i < Math.Min(12, result.Rows.Count); i++)
                if (result.Rows[i] is Dictionary<string, object> row)
                    rows.AppendLine(DockerBridge.ExternalText(Value(row, "english")) + " · " + DockerBridge.ExternalText(Value(row, "japanese")) + " · " + DockerBridge.ExternalText(Value(row, "vietnamese")) + " · " + DockerBridge.ExternalText(Value(row, "target_sense")));
            rowsLabel.text = rows.ToString();
            statusLabel.text = result.Error != null ? result.Error : $"{result.Rows.Count} dòng · {errors} lỗi · {warnings} cảnh báo";
            Scanner(false, result.Error == null && result.Valid ? $"PHÁT HIỆN {result.Rows.Count} TỪ VỰNG" : "TÍN HIỆU NHIỄU · CẦN SỬA TỆP");
            UpdateButtons();
            Debug.Log($"G009_VALIDATE valid={result.Valid} rows={result.Rows.Count} errors={errors} warnings={warnings} sha={(result.PayloadSha ?? "").Substring(0, Math.Min(12, (result.PayloadSha ?? "").Length))}");
            if (DevArgs.Has(DevCommandLine.Args, "-g009AutoStart") && startButton.interactable) StartJob();
        }

        static string Value(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var value) ? Convert.ToString(value) : "";

        async void StartJob()
        {
            if (!startButton.interactable) return;
            busy = true; UpdateButtons();
            try
            {
                var store = PipelineServices.Jobs();
                var job = store.Create(workbook, preview);
                var result = await PipelineServices.Bridge().StartJob(job);
                store.Save(job);
                if (!this) return;
                Debug.Log($"G009_START job={job.job_id} container={job.container} service={job.service} ok={result.Ok} error={(result.Ok ? "none" : result.StartError != null ? "start" : result.TimedOut ? "timeout" : "exit_" + result.ExitCode)}");
                if (!result.Ok)
                {
                    job.state = "failed"; job.last_error = DockerBridge.ShortError(result); store.Save(job);
                    statusLabel.text = "Không khởi chạy được: " + job.last_error;
                }
                else SceneNav.Load("PipelineJob");
            }
            catch (Exception e) { if (this) statusLabel.text = "Không thể tạo tác vụ: " + DockerBridge.ExternalText(e.Message); }
            finally { if (this) { busy = false; UpdateButtons(); } }
        }

        void UpdateButtons()
        {
            chooseButton.interactable = !checkingEnvironment && !busy && environmentOk;
            ackButton.GetComponentInChildren<TMP_Text>().text = acknowledged ? "Xác nhận cảnh báo: đã chọn" : "Xác nhận cảnh báo: chưa";
            ackButton.gameObject.SetActive(warnings > 0);
            ackButton.interactable = !checkingEnvironment && !busy;
            startButton.interactable = !checkingEnvironment && !busy && environmentOk && preview != null && preview.Valid && preview.Error == null && (warnings == 0 || acknowledged) && PipelineServices.Jobs().Active() == null;
        }
    }
}
