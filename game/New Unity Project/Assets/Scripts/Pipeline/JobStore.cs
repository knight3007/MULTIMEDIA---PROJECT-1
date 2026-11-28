using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MP1.Pipeline
{
    public sealed class JobStore
    {
        public readonly string Root;
        public JobStore(string root = null) { Root = root ?? Path.Combine(Application.persistentDataPath, "Jobs"); }
        static bool ActiveState(string state) => state == "starting" || state == "running";
        static string Sha(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        public static void WriteAtomic(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public void Save(ImportJob job)
        {
            if (job == null || !System.Text.RegularExpressions.Regex.IsMatch(job.job_id ?? "", "^[0-9a-f]{12}$"))
                throw new ArgumentException("Job ID không hợp lệ.");
            WriteAtomic(Path.Combine(Root, job.job_id + ".json"), JsonUtility.ToJson(job, true));
        }
        public ImportJob Load(string id)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(id ?? "", "^[0-9a-f]{12}$")) return null;
            try
            {
                var job = JsonUtility.FromJson<ImportJob>(File.ReadAllText(Path.Combine(Root, id + ".json"), Encoding.UTF8));
                if (job != null && job.service == null) job.service = "";
                return job != null && job.schema == 1 && job.job_id == id && DockerBridge.ValidContainer(job.container) ? job : null;
            }
            catch (Exception) { return null; }
        }
        public List<ImportJob> All()
        {
            var jobs = new List<ImportJob>();
            if (!Directory.Exists(Root)) return jobs;
            foreach (string path in Directory.GetFiles(Root, "*.json"))
            {
                var job = Load(Path.GetFileNameWithoutExtension(path));
                if (job != null) jobs.Add(job);
            }
            jobs.Sort((a, b) => string.CompareOrdinal(b.started_utc, a.started_utc));
            return jobs;
        }
        public ImportJob Active()
        {
            foreach (var job in All()) if (ActiveState(job.state)) return job;
            return null;
        }
        public ImportJob Create(string workbook, WorkbookPreview preview)
        {
            var active = Active();
            if (active != null) throw new InvalidOperationException("Đang xử lý: <noparse>" + active.workbook_name + "</noparse>");
            if (!DockerBridge.ValidWorkbook(workbook) || preview == null || !preview.Valid || string.IsNullOrEmpty(preview.PayloadSha))
                throw new ArgumentException("Tệp Excel chưa được kiểm tra hợp lệ.");
            string id = Guid.NewGuid().ToString("N").Substring(0, 12);
            var job = new ImportJob
            {
                job_id = id, container = "wordorbit-g009-" + id, workbook_path = Path.GetFullPath(workbook),
                workbook_name = Path.GetFileName(workbook), workbook_sha256 = Sha(workbook),
                payload_sha256 = preview.PayloadSha, item_count = preview.Rows.Count,
                started_utc = DateTime.UtcNow.ToString("o")
            };
            Save(job);
            return job;
        }
    }
}
