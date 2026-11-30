using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MP1.Content;

namespace MP1.Pipeline
{
    public enum RunStage { Starting, Imported, Processing, Images, Audio, Quality, Pack, Report, Gallery }
    public sealed class RunProgress
    {
        public RunStage Stage;
        public string Text;
        public int Total, ImagesDone, AudioDone, DoneItems, PartialReady;
        public string PartialPack; // full path, validated; null until the job wrote a partial pack
        public bool PackBuilt, ReportPresent, GalleryPresent;
        static object ReadJson(string path)
        {
            try { return File.Exists(path) ? StrictJson.Parse(File.ReadAllText(path)) : null; }
            catch (Exception) { return null; }
        }
        /// <summary>R10 share of the job done for progress bars: images and audio per word, then the final pack.</summary>
        public float Fraction(int total) => total <= 0 ? 0f : Math.Min(1f, Math.Max(0f, (ImagesDone + AudioDone) / (2f * total) * 0.9f + (PackBuilt ? 0.1f : 0f)));

        public static RunProgress Read(string runDir)
        {
            var p = new RunProgress { Stage = RunStage.Starting, Text = "Đang khởi động" };
            if (!Directory.Exists(runDir)) return p;
            if (File.Exists(Path.Combine(runDir, "import_manifest.json"))) { p.Stage = RunStage.Imported; p.Text = "Đã nhập Excel"; }
            if (ReadJson(Path.Combine(runDir, "processing_manifest.json")) is Dictionary<string, object> processing &&
                processing.TryGetValue("items", out var items) && items is List<object> list)
            { p.Total = list.Count; p.Stage = RunStage.Processing; p.Text = "Đang xử lý"; }
            if (ReadJson(Path.Combine(runDir, "image_selection_manifest.json")) is List<object> images)
            { p.ImagesDone = images.Count; p.Stage = RunStage.Images; p.Text = "Đang chọn ảnh"; }
            if (ReadJson(Path.Combine(runDir, "audio_manifest.json")) is Dictionary<string, object> audio)
            {
                foreach (var value in audio.Values)
                    if (value is Dictionary<string, object> entry && entry.TryGetValue("en", out var en) &&
                        entry.TryGetValue("ja", out var ja) && en is Dictionary<string, object> enObj &&
                        ja is Dictionary<string, object> jaObj && enObj.ContainsKey("status") && jaObj.ContainsKey("status"))
                        p.AudioDone++;
                p.Stage = RunStage.Audio; p.Text = "Đang tạo âm thanh";
            }
            if (File.Exists(Path.Combine(runDir, "quality_report.json"))) { p.Stage = RunStage.Quality; p.Text = "Đã kiểm tra chất lượng"; }
            if (ReadJson(Path.Combine(runDir, "live_status.json")) is Dictionary<string, object> live)
            {
                p.DoneItems = Count(live, "done_items");
                p.PartialReady = Count(live, "partial_ready");
                p.PartialPack = SafeManifest(runDir, live.TryGetValue("partial_pack", out var pp) ? pp as string : null);
            }
            // The early partial pack (D-063) is not the finished pack.
            p.PackBuilt = Directory.GetFiles(runDir, "content_pack.json", SearchOption.AllDirectories)
                .Any(f => !Path.GetFileName(Path.GetDirectoryName(f)).StartsWith("content_pack_partial", StringComparison.OrdinalIgnoreCase));   // incl. .next/.old swap folders
            if (p.PackBuilt) { p.Stage = RunStage.Pack; p.Text = "Đã tạo pack"; }
            p.ReportPresent = File.Exists(Path.Combine(runDir, "execution_report.json"));
            if (p.ReportPresent) { p.Stage = RunStage.Report; p.Text = "Đã tạo báo cáo"; }
            p.GalleryPresent = File.Exists(Path.Combine(runDir, "final_review_gallery.html"));
            if (p.GalleryPresent) { p.Stage = RunStage.Gallery; p.Text = "Hoàn tất"; }
            return p;
        }

        static int Count(Dictionary<string, object> obj, string key)
        {
            if (!obj.TryGetValue(key, out var v)) return 0;
            try { long n = Convert.ToInt64(v); return n < 0 || n > 100000 ? 0 : (int)n; } catch (Exception) { return 0; }
        }

        /// <summary>live_status.json is untrusted: accept only "content_pack_partial/content_pack.json" inside the run dir.</summary>
        internal static string SafeManifest(string runDir, string relative)
        {
            if (relative != "content_pack_partial/content_pack.json") return null;
            string full = Path.GetFullPath(Path.Combine(runDir, "content_pack_partial", "content_pack.json"));
            string root = Path.GetFullPath(runDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) return null;
            if ((File.GetAttributes(Path.GetDirectoryName(full)) & FileAttributes.ReparsePoint) != 0) return null;
            return full;
        }
    }
}
