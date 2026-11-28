using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace MP1.Pipeline
{
    public sealed class ProcResult
    {
        public int ExitCode;
        public string Stdout = "", Stderr = "";
        public bool TimedOut;
        public string StartError;
        public bool Ok => StartError == null && !TimedOut && ExitCode == 0;
    }

    public interface IProcessRunner
    {
        Task<ProcResult> Run(string file, IReadOnlyList<string> args, IDictionary<string, string> env, string workingDir, TimeSpan timeout);
    }

    public sealed class SystemProcessRunner : IProcessRunner
    {
        public static string JoinArgs(IReadOnlyList<string> args)
        {
            var result = new StringBuilder();
            foreach (string arg in args)
            {
                if (result.Length > 0) result.Append(' ');
                result.Append(QuoteWindowsArg(arg));
            }
            return result.ToString();
        }

        public static string QuoteWindowsArg(string arg)
        {
            if (arg == null) throw new ArgumentNullException(nameof(arg));
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
            var b = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') b.Append('\\', slashes * 2 + 1);
                else b.Append('\\', slashes);
                b.Append(c);
                slashes = 0;
            }
            b.Append('\\', slashes * 2);
            return b.Append('"').ToString();
        }

        public async Task<ProcResult> Run(string file, IReadOnlyList<string> args, IDictionary<string, string> env, string workingDir, TimeSpan timeout)
        {
            var result = new ProcResult();
            var info = new ProcessStartInfo(file, JoinArgs(args))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = workingDir
            };
            if (env != null) foreach (var pair in env) info.EnvironmentVariables[pair.Key] = pair.Value;
            using (var process = new Process { StartInfo = info })
            {
                var stdout = new StringBuilder();
                var stderr = new StringBuilder();
                process.OutputDataReceived += (s, e) => { if (e.Data != null) lock (stdout) stdout.AppendLine(e.Data); };
                process.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                try { process.Start(); }
                catch (Win32Exception e) { result.StartError = e.Message; return result; }
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                var exited = new TaskCompletionSource<bool>();
                process.EnableRaisingEvents = true;
                process.Exited += (s, e) => exited.TrySetResult(true);
                if (process.HasExited) exited.TrySetResult(true);
                if (await Task.WhenAny(exited.Task, Task.Delay(timeout)) != exited.Task)
                {
                    result.TimedOut = true;
                    try
                    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                        using (var tree = Process.Start(new ProcessStartInfo("taskkill", JoinArgs(new[] { "/T", "/F", "/PID", process.Id.ToString() }))
                        { UseShellExecute = false, CreateNoWindow = true }))
                            tree.WaitForExit();
#endif
                        if (!process.HasExited) process.Kill();
                    }
                    catch (InvalidOperationException) { }
                }
                process.WaitForExit();
                result.ExitCode = process.ExitCode;
                result.Stdout = stdout.ToString();
                result.Stderr = stderr.ToString();
            }
            return result;
        }
    }
}
