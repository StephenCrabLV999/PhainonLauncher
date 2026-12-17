using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Phainon.Downloads;

namespace Phainon
{
    internal sealed class GameDownloads24 : IDisposable
    {
        internal sealed class Job
        {
            public DownloadRequest24 Request { get; set; }
            public DownloadStatus24 Status { get; set; } = new();
            public string PreCompleted { get; set; } = "";
            public bool CancelRequested { get; set; }
            [JsonIgnore] internal Process Process;
            [JsonIgnore] internal bool Scheduled;
            [JsonIgnore] internal Task Completion;
            [JsonIgnore] internal Task Cleanup;
            [JsonIgnore] internal CancellationTokenSource QueueStop = new();
        }
        internal readonly Dictionary<string, Job> Jobs = new();
        internal readonly Dictionary<string, DownloadStatus24> Info = new();
        private readonly string folder, cache;
        private readonly SemaphoreSlim transferGate = new(1, 1), probeGate = new(1, 1);
        private readonly CancellationTokenSource lifetime = new();
        internal bool IsBusy => Jobs.Values.Any(j => j.Scheduled || j.Cleanup?.IsCompleted == false || LauncherState.ProcessRunning(j.Process));
        internal GameDownloads24(string data, bool minimal)
        {
            if (minimal) throw new InvalidOperationException("极简模式不初始化下载组件。");
            folder = Path.Combine(data, "GameDownloads"); cache = AppStorage.Cache("GameDownloads"); Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "tasks.json");
            if (File.Exists(file))
                try { foreach (var job in JsonSerializer.Deserialize<Job[]>(File.ReadAllText(file)) ?? Array.Empty<Job>()) if (job.Request != null && Game.All.Any(g => g.Id == job.Request.Game)) { if (job.Status.State is not ("Finish" or "Error" or "Canceled")) job.Status.State = "Paused"; Jobs[job.Request.Game] = job; } }
                catch (Exception e) { Program.Log("Restore game downloads: " + e.Message); }
            foreach (var game in Game.All.Where(game => Get(game)?.CancelRequested == true)) _ = RecoverCancellation(game);
        }
        private async Task RecoverCancellation(Game game)
        { try { await Cancel(game); } catch (Exception error) { Program.Log("Resume download cleanup " + game.Id + ": " + error.Message); } }
        internal static string NormalizeFolder(string path, Game game)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new IOException("请选择游戏下载目录。");
            string full = Path.GetFullPath(path.Trim());
            if (Path.TrimEndingDirectorySeparator(full) == Path.TrimEndingDirectorySeparator(Path.GetPathRoot(full))) full = Path.Combine(full, game.English.Replace(":", ""));
            string parent = Path.TrimEndingDirectorySeparator(full) + Path.DirectorySeparatorChar;
            foreach (string special in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Windows), AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
                if (!string.IsNullOrEmpty(special) && (string.Equals(Path.TrimEndingDirectorySeparator(full), Path.TrimEndingDirectorySeparator(Path.GetFullPath(special)), StringComparison.OrdinalIgnoreCase) || parent.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(special)) + "\\", StringComparison.OrdinalIgnoreCase) && special != Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))) throw new IOException("请使用独立的游戏目录，不能选系统或启动器目录。");
            return full;
        }
        internal static string Channel(string install)
        {
            string ini = Path.Combine(install, "config.ini");
            if (File.Exists(ini))
            {
                string text = File.ReadAllText(ini);
                if (text.Contains("_bilibili", StringComparison.OrdinalIgnoreCase) || System.Text.RegularExpressions.Regex.IsMatch(text, @"(?m)^channel\s*=\s*14\s*$")) return "bilibili";
                if (text.Contains("_global", StringComparison.OrdinalIgnoreCase) || text.Contains("_os", StringComparison.OrdinalIgnoreCase)) return "global";
            }
            return File.Exists(Path.Combine(install, "GenshinImpact.exe")) ? "global" : "cn";
        }
        internal DownloadRequest24 Request(Game game, string path, string operation, string channel, int audio = 0, int limit = 0) => new()
        { Game = game.Id, InstallPath = NormalizeFolder(path, game), Operation = operation, Channel = channel, Audio = audio, LimitMiB = limit, ParentPid = Environment.ProcessId, CachePath = cache };
        private string StatusPath(string id) => Path.Combine(folder, id + ".status.json");
        private Process Worker(DownloadRequest24 request, string status)
        {
            string executable = Path.Combine(AppContext.BaseDirectory, "DownloadEngine", "Phainon.DownloadWorker.exe");
            if (!File.Exists(executable)) throw new FileNotFoundException("下载组件缺失，请重新安装完整版本。", executable);
            string input = status + ".request.json"; File.WriteAllText(input, JsonSerializer.Serialize(request));
            if (File.Exists(status + ".pause")) File.Delete(status + ".pause");
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(executable) };
            start.ArgumentList.Add(input); start.ArgumentList.Add(status);
            return Process.Start(start) ?? throw new IOException("无法启动下载组件。");
        }
        internal async Task<DownloadStatus24> Probe(DownloadRequest24 request)
        {
            await probeGate.WaitAsync(lifetime.Token);
            string file = Path.Combine(folder, "probe-" + request.Game + ".json");
            try
            {
                request.Operation = "Probe";
                if (File.Exists(file)) File.Delete(file);
                using var p = Worker(request, file);
                try { using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token); timeout.CancelAfter(TimeSpan.FromSeconds(110)); await p.WaitForExitAsync(timeout.Token); }
                finally { if (!p.HasExited) { File.WriteAllText(file + ".pause", "pause"); try { p.Kill(true); } catch { } } }
                var result = Read(file) ?? throw new IOException("下载组件未返回资源信息。");
                if (result.State == "Error") throw new IOException(result.Error);
                return result;
            }
            finally { probeGate.Release(); }
        }
        internal void Remember(Game game, DownloadStatus24 info) { Info[game.Id] = info; }
        internal static DownloadStatus24 Read(string file)
        { try { return File.Exists(file) ? JsonSerializer.Deserialize<DownloadStatus24>(File.ReadAllText(file)) : null; } catch (IOException) { return null; } catch (JsonException) { return null; } }
        internal Job Get(Game game) => Jobs.GetValueOrDefault(game.Id);
        internal bool NeedsAttention(Game game)
        {
            if (!Info.TryGetValue(game.Id, out var info)) return false;
            bool newer = Version.TryParse(info.Latest, out var latest) && Version.TryParse(info.LocalVersion, out var local) && latest > local;
            return newer || info.PreAvailable && Get(game)?.PreCompleted != info.PreVersion;
        }
        internal void Start(DownloadRequest24 request)
        {
            if (lifetime.IsCancellationRequested) return;
            var game = Game.All.Single(g => g.Id == request.Game);
            var existing = Get(game); if (existing?.Scheduled == true || existing?.Cleanup?.IsCompleted == false || LauncherState.ProcessRunning(existing?.Process)) throw new IOException("该游戏已有下载任务。");
            var job = new Job { Request = request, Status = new DownloadStatus24 { State = "Queue" }, PreCompleted = existing?.PreCompleted ?? "", Scheduled = true };
            Jobs[request.Game] = job; Persist();
            job.Completion = Run(job);
        }
        private async Task Run(Job job)
        {
            bool entered = false;
            try
            {
                using var queued = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, job.QueueStop.Token);
                await transferGate.WaitAsync(queued.Token); entered = true;
                if (job.Status.State is "Paused" or "Canceled") return;
                string file = StatusPath(job.Request.Game);
                job.Status = new DownloadStatus24 { State = "Checking" }; if (File.Exists(file)) File.Delete(file);
                job.Request.ParentPid = Environment.ProcessId;
                job.Process = Worker(job.Request, file);
                await job.Process.WaitForExitAsync(lifetime.Token);
                job.Status = Read(file) ?? new DownloadStatus24 { State = "Error", Error = "下载进程退出，任务进度已保存。" };
                if (job.Status.State is "Running" or "Checking" or "Ready") job.Status.State = "Paused";
                if (job.Status.State == "Finish" && job.Request.Operation == "Predownload") job.PreCompleted = job.Status.PreVersion;
            }
            catch (OperationCanceledException) { job.Status.State = "Paused"; }
            catch (Exception error) { job.Status.State = "Error"; job.Status.Error = error.Message; }
            finally { if (job.CancelRequested) job.Status.State = "Cleaning"; job.Scheduled = false; if (job.Process?.HasExited == true) { job.Process.Dispose(); job.Process = null; } if (entered) transferGate.Release(); Persist(); }
        }
        internal void Poll()
        {
            foreach (var job in Jobs.Values)
                if (!job.CancelRequested && job.Process != null && !job.Process.HasExited && Read(StatusPath(job.Request.Game)) is DownloadStatus24 status) job.Status = status;
        }
        internal void Pause(Game game)
        {
            var job = Get(game); if (job == null) return;
            if (job.Status.State is "Finish" or "Canceled") return;
            job.Status.State = "Paused"; File.WriteAllText(StatusPath(game.Id) + ".pause", "pause"); Persist();
        }
        internal Task Cancel(Game game)
        {
            var job = Get(game); if (job == null || job.Status.State == "Canceled") return Task.CompletedTask;
            if (job.Cleanup?.IsCompleted == false) return job.Cleanup;
            return job.Cleanup = CancelCore(game, job);
        }
        private async Task CancelCore(Game game, Job job)
        {
            bool hadResources = job.Status.Finished > 0 || job.PreCompleted.Length > 0;
            job.CancelRequested = true; Pause(game); job.QueueStop.Cancel(); job.Status.State = "Cleaning"; Persist();
            try
            {
                if (job.Completion != null) await job.Completion.WaitAsync(TimeSpan.FromSeconds(45));
                if (LauncherState.ProcessRunning(job.Process)) throw new IOException("下载进程仍在退出，请稍后重试清理。");
                if (job.Request.Operation == "Predownload")
                {
                    string manifest = StatusPath(game.Id) + ".resources.json";
                    bool ownManifest = File.Exists(manifest) && JsonSerializer.Deserialize<PredownloadFiles244>(File.ReadAllText(manifest))?.TaskId == job.Request.TaskId;
                    if (!ownManifest && hadResources)
                    {
                        var request = JsonSerializer.Deserialize<DownloadRequest24>(JsonSerializer.Serialize(job.Request)); request.Operation = "ListPredownload";
                        using var planner = Worker(request, StatusPath(game.Id));
                        try { await planner.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(110)); }
                        catch { if (LauncherState.ProcessRunning(planner)) planner.Kill(true); throw; }
                        if (planner.ExitCode != 0 || !File.Exists(manifest)) throw new IOException("无法取得旧任务的预下载资源清单，请联网后重试取消。" + Read(StatusPath(game.Id))?.Error);
                        ownManifest = true;
                    }
                    if (ownManifest) await Task.Run(() => PredownloadFiles244.Clean(manifest, job.Request.TaskId, job.Request.InstallPath));
                    string ini = Path.Combine(job.Request.InstallPath, "config.ini");
                    if (File.Exists(ini))
                    {
                        string text = File.ReadAllText(ini);
                        string cleaned = System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^predownload\s*=.*(?:\r?\n|$)", "");
                        if (cleaned != text) { File.WriteAllText(ini + ".phainon.tmp", cleaned); File.Move(ini + ".phainon.tmp", ini, true); }
                    }
                    job.PreCompleted = "";
                }
                job.Status = new DownloadStatus24 { State = "Canceled" }; Persist();
            }
            catch (Exception error) { job.CancelRequested = false; job.Status.State = "Error"; job.Status.Error = error.Message; Persist(); throw; }
        }
        internal bool NeedsUpdate(Game game) => Info.TryGetValue(game.Id, out var info) && info.Available &&
            Version.TryParse(info.Latest, out var latest) && Version.TryParse(info.LocalVersion, out var local) && latest > local;
        private void Persist()
        { try { string file = Path.Combine(folder, "tasks.json"); File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(Jobs.Values.ToArray())); File.Move(file + ".tmp", file, true); } catch (IOException e) { Program.Log("Save downloads: " + e.Message); } }
        public void Dispose() { foreach (var game in Game.All) if (Get(game)?.Scheduled == true) Pause(game); lifetime.Cancel(); Persist(); }
    }
}
