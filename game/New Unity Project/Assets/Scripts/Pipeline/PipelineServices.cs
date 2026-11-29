using System.IO;
using MP1.Core;
using MP1.Dev;
using MP1.Library;

namespace MP1.Pipeline
{
    public static class PipelineServices
    {
        public static IProcessRunner Runner = new SystemProcessRunner();
        public static string RepoRootOverride, JobsRootOverride, OutputRootOverride;
        public static string RepoRoot => RepoRootOverride ?? VocabularyLibraryController.RepoRoot;
        public static string OutputRoot => OutputRootOverride ?? (DevArgs.Get(DevCommandLine.Args, "-g009OutputRoot") is string path ? Path.GetFullPath(path) : RepoRoot == null ? null : Path.Combine(RepoRoot, "docker-output"));
        public static DockerBridge Bridge() => new DockerBridge(Runner, RepoRoot, "docker", OutputRoot);
        public static JobStore Jobs() => new JobStore(JobsRootOverride ?? (DevArgs.Get(DevCommandLine.Args, "-g009JobsRoot") is string path ? Path.GetFullPath(path) : null));
        public static void Reset()
        {
            Runner = new SystemProcessRunner();
            AiIdleStopper.KnownRunning = false;
            RepoRootOverride = JobsRootOverride = OutputRootOverride = null;
        }
    }
}
