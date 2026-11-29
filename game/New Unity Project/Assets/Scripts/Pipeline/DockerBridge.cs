using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MP1.Content;

namespace MP1.Pipeline
{
    public sealed class PipelineEnv { public bool Ok; public string Reason; }
    public sealed class WorkbookPreview
    {
        public bool Valid;
        public List<object> Rows = new List<object>(), Diagnostics = new List<object>();
        public string PayloadSha, Error;
    }
    public enum ContainerStatus { Missing, Running, Exited, Other }
    public sealed class ContainerState { public ContainerStatus Status; public int ExitCode; public string Error; }

    public sealed class DockerBridge
    {
        public const string DesktopNotRunning = "Docker Desktop chưa chạy.";
        readonly IProcessRunner runner;
        readonly string repo, docker, outputRoot;
        static readonly Regex Container = new Regex(@"^wordorbit-g009-[0-9a-f]{12}$");
        static readonly Regex RunDir = new Regex(@"^run-[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$");
        static readonly Regex Name = new Regex(@"^[A-Za-z0-9_.-]+$");
        static readonly TimeSpan Short = TimeSpan.FromSeconds(30), Long = TimeSpan.FromMinutes(5);

        public DockerBridge(IProcessRunner runner, string repoRoot, string docker = "docker", string outputRoot = null)
        { this.runner = runner; repo = repoRoot; this.docker = docker; this.outputRoot = outputRoot ?? (repoRoot == null ? null : Path.Combine(repoRoot, "docker-output")); }
        public static bool ValidContainer(string name) => name != null && Container.IsMatch(name);
        public static bool ValidRunDir(string name) => name != null && RunDir.IsMatch(name);
        public static bool ValidName(string name) => name != null && name != "." && name != ".." && Name.IsMatch(name);
        public static bool ValidWorkbook(string path) =>
            !string.IsNullOrEmpty(path) && File.Exists(path) &&
            string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(path).IndexOfAny(new[] { '"', '\n', '\r', '\t' }) < 0 &&
            Array.TrueForAll(Path.GetFileName(path).ToCharArray(), c => !char.IsControl(c));
        static ProcResult Refused() => new ProcResult { StartError = "Đường dẫn hoặc tên không hợp lệ." };
        List<string> Compose(params string[] extra)
        {
            var args = new List<string> { "compose", "--project-directory", repo, "-f", Path.Combine(repo, "compose.yaml") };
            args.AddRange(extra);
            return args;
        }
        Task<ProcResult> Run(IReadOnlyList<string> args, IDictionary<string, string> env = null, TimeSpan? timeout = null) =>
            runner.Run(docker, args, env, repo, timeout ?? Short);
        public async Task<bool> EngineRunning() => (await Run(new[] { "info", "--format", "{{.ServerVersion}}" })).Ok;
        public Task<ProcResult> StartDesktop() => Run(new[] { "desktop", "start" }, timeout: Long);
        public Task<ProcResult> StopDesktop() => Run(new[] { "desktop", "stop" }, timeout: Long);
        public async Task<int> RunningContainers()
        {
            var result = await Run(new[] { "ps", "-q" });
            if (!result.Ok) return -1;
            return Array.FindAll((result.Stdout ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries), line => !string.IsNullOrWhiteSpace(line)).Length;
        }
        public async Task<PipelineEnv> CheckEnvironment()
        {
            if (string.IsNullOrEmpty(repo) || !File.Exists(Path.Combine(repo, "compose.yaml")))
                return new PipelineEnv { Reason = "Không tìm thấy compose.yaml." };
            var info = await Run(new[] { "info", "--format", "{{.ServerVersion}}" });
            if (info.StartError != null) return new PipelineEnv { Reason = "Không tìm thấy Docker." };
            if (!info.Ok) return new PipelineEnv { Reason = DesktopNotRunning };
            var image = await Run(new[] { "image", "inspect", "multimedia-project-1:local" });
            if (!image.Ok) return new PipelineEnv { Reason = "Chưa build image: docker compose build pipeline." };
            return new PipelineEnv { Ok = true };
        }
        IDictionary<string, string> Env(string workbook) => new Dictionary<string, string>
        {
            ["INPUT_DIR"] = Path.GetDirectoryName(Path.GetFullPath(workbook)),
            ["OUTPUT_DIR"] = outputRoot
        };
        static string Input(string workbook) => "/input/" + Path.GetFileName(workbook);
        static string Output(string run) => "/app/reports/EXCEL_FULL_PIPELINE_FINAL/" + run;
        public async Task<WorkbookPreview> Validate(string workbookPath)
        {
            var preview = new WorkbookPreview();
            if (string.IsNullOrEmpty(repo)) { preview.Error = "Không tìm thấy thư mục dự án."; return preview; }
            if (!ValidWorkbook(workbookPath)) { preview.Error = "Tệp Excel không hợp lệ."; return preview; }
            var r = await Run(Compose("run", "--rm", "--entrypoint", "python", "pipeline",
                "/app/collect data script/excel_vocabulary_importer.py", Input(workbookPath)), Env(workbookPath), Long);
            if (r.StartError != null || r.TimedOut || r.ExitCode > 1) { preview.Error = ShortError(r); return preview; }
            try
            {
                var o = (Dictionary<string, object>)StrictJson.Parse(r.Stdout);
                preview.Valid = o.TryGetValue("valid", out var valid) && valid is bool b && b;
                preview.Rows = (List<object>)o["rows"];
                preview.Diagnostics = (List<object>)o["diagnostics"];
                preview.PayloadSha = o["normalized_payload_sha256"] as string;
            }
            catch (Exception) { preview.Error = "Kết quả kiểm tra Excel không hợp lệ."; }
            return preview;
        }
        public async Task<ProcResult> StartJob(ImportJob job)
        {
            if (string.IsNullOrEmpty(repo) || job == null || !ValidContainer(job.container) || !ValidWorkbook(job.workbook_path) ||
                (!string.IsNullOrEmpty(job.run_id) && !ValidRunDir(job.run_id))) return Refused();
            bool gpu = false;
            if ((await CheckEnvironment()).Ok)
            {
                try
                {
                    var probe = await Run(new[] { "run", "--rm", "--gpus", "all", "--entrypoint", "python", "multimedia-project-1:local",
                        "-c", "import torch,sys;sys.exit(0 if torch.cuda.is_available() else 3)" }, timeout: TimeSpan.FromSeconds(60));
                    gpu = probe.Ok;
                }
                catch (Exception) { gpu = false; }
            }
            job.service = gpu ? "pipeline-gpu" : "pipeline";
            var a = job.service == "pipeline-gpu"
                ? Compose("--profile", "gpu", "run", "-d", "--name", job.container, job.service, Input(job.workbook_path))
                : Compose("run", "-d", "--name", job.container, job.service, Input(job.workbook_path));
            if (!string.IsNullOrEmpty(job.run_id)) { a.Add("--resume"); a.Add(Output(job.run_id)); }
            return await Run(a, Env(job.workbook_path), Long);
        }
        public async Task<ContainerState> Inspect(string name)
        {
            if (!ValidContainer(name)) return new ContainerState { Error = "Tên container không hợp lệ." };
            var r = await Run(new[] { "inspect", "--format", "{{.State.Status}}|{{.State.ExitCode}}", name });
            if (!r.Ok)
                return new ContainerState { Status = r.Stderr.IndexOf("No such", StringComparison.OrdinalIgnoreCase) >= 0 ? ContainerStatus.Missing : ContainerStatus.Other, Error = ShortError(r) };
            var parts = r.Stdout.Trim().Split('|');
            if (parts.Length != 2 || !int.TryParse(parts[1], out int code)) return new ContainerState { Status = ContainerStatus.Other, Error = "Trạng thái Docker không hợp lệ." };
            return new ContainerState { Status = parts[0] == "running" ? ContainerStatus.Running : parts[0] == "exited" ? ContainerStatus.Exited : ContainerStatus.Other, ExitCode = code };
        }
        public Task<ProcResult> Logs(string name, int tail) => ValidContainer(name) && tail > 0 && tail <= 1000
            ? Run(new[] { "logs", "--tail", tail.ToString(), name }) : Task.FromResult(Refused());
        public Task<ProcResult> Stop(string name) => ValidContainer(name) ? Run(new[] { "stop", name }) : Task.FromResult(Refused());
        public Task<ProcResult> Remove(string name) => ValidContainer(name) ? Run(new[] { "rm", name }) : Task.FromResult(Refused());
        Task<ProcResult> PromoteCommand(string run, string pack, params string[] suffix)
        {
            if (string.IsNullOrEmpty(repo) || !ValidRunDir(run) || !ValidName(pack) || Array.Exists(suffix, s => s == null)) return Task.FromResult(Refused());
            var a = Compose("run", "--rm", "--entrypoint", "python", "pipeline", "/app/collect data script/promote_reviewed_pack.py",
                Output(run) + "/" + pack + "/content_pack.json");
            a.AddRange(suffix);
            return Run(a, new Dictionary<string, string> { ["INPUT_DIR"] = repo, ["OUTPUT_DIR"] = outputRoot }, Long);
        }
        public Task<ProcResult> MakeForm(string runDirName, string packFolder, string formFile) =>
            ValidName(formFile) ? PromoteCommand(runDirName, packFolder, "--make-form", Output(runDirName) + "/" + formFile) : Task.FromResult(Refused());
        public Task<ProcResult> Promote(string runDirName, string packFolder, string formFile, string outFolder) =>
            ValidName(formFile) && ValidName(outFolder) ? PromoteCommand(runDirName, packFolder, "--review", Output(runDirName) + "/" + formFile,
                "--output", Output(runDirName) + "/" + outFolder) : Task.FromResult(Refused());
        public static string ShortError(ProcResult r)
        {
            if (r.StartError != null) return ExternalText(r.StartError);
            if (r.TimedOut) return "Hết thời gian chờ Docker.";
            string s = (r.Stderr ?? "").Trim();
            if (r.ExitCode == 2 && s.Contains("can't open file")) return "Image Docker cũ: chạy docker compose build pipeline.";
            return ExternalText(s.Length > 300 ? s.Substring(0, 300) : s);
        }
        public static string ExternalText(string value) => "<noparse>" + (value ?? "").Replace("</noparse>", "&lt;/noparse&gt;") + "</noparse>";
    }
}
