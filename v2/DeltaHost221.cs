using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Phainon
{
    internal static class DeltaHost221
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
        internal sealed class Request
        {
            public string Target { get; set; }
            public string Data { get; set; }
            public string Version { get; set; }
            public string Channel { get; set; }
            public int ParentPid { get; set; }
            public long ParentStarted { get; set; }
            public bool Standalone { get; set; }
        }
        internal sealed class Fallback { public string Version { get; set; } public string Channel { get; set; } }
        internal static string Prepare(string data, string target, UpdatePackage222.Pending pending)
        {
            string host = Path.Combine(UpdatePackage222.Root(data), "Host-" + Guid.NewGuid().ToString("N")); UpdatePackage222.NoLinks(host); Directory.CreateDirectory(host);
            foreach (string relative in InstallerBackend.ManagedFiles(target))
            {
                string file = DeltaUpdate221.Owned(target, relative.Replace('\\', '/')), copy = DeltaUpdate221.Owned(host, relative.Replace('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(file, copy);
            }
            File.WriteAllLines(Path.Combine(host, ".phainon-delta-host"), new[] { "PhainonLauncher delta host" }.Concat(InstallerBackend.ManagedFiles(target)));
            using var self = Process.GetCurrentProcess();
            UpdatePackage222.Atomic(Path.Combine(host, "request.json"), JsonSerializer.SerializeToUtf8Bytes(new Request { Target = target, Data = data, Version = pending.Manifest.Version, Channel = pending.Manifest.Channel, ParentPid = self.Id, ParentStarted = self.StartTime.ToUniversalTime().Ticks }));
            return host;
        }
        internal static void CleanupHosts(string data)
        {
            string root = UpdatePackage222.Root(data); if (!Directory.Exists(root)) return; UpdatePackage222.NoLinks(root);
            foreach (string host in Directory.GetDirectories(root, "Host-*"))
            {
                try
                {
                    UpdatePackage222.NoLinks(host); string marker = Path.Combine(host, ".phainon-delta-host");
                    if (!File.Exists(marker) || new FileInfo(marker).Length > 1024 * 1024) continue;
                    string[] lines = File.ReadAllLines(marker); if (lines.FirstOrDefault() != "PhainonLauncher delta host") continue;
                    foreach (string relative in lines.Skip(1).Concat(new[] { "request.json" }))
                    { string file = DeltaUpdate221.Owned(host, relative.Replace('\\', '/')); if (File.Exists(file)) File.Delete(file); }
                    File.Delete(marker);
                    foreach (string directory in Directory.GetDirectories(host, "*", SearchOption.AllDirectories).OrderByDescending(path => path.Length)) { UpdatePackage222.NoLinks(directory); if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory); }
                    if (!Directory.EnumerateFileSystemEntries(host).Any()) Directory.Delete(host);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
            }
        }
        internal static GitHubUpdate221.Manifest ReadFallback(string data)
        {
            string file = Path.Combine(UpdatePackage222.Root(data), "delta-fallback.json"); if (!File.Exists(file)) return null; UpdatePackage222.NoLinks(file);
            if (new FileInfo(file).Length > 4096) throw new InvalidDataException("差分更新恢复记录无效。");
            var ticket = JsonSerializer.Deserialize<Fallback>(File.ReadAllBytes(file));
            if (ticket == null || ticket.Channel is not ("stable" or "preview")) throw new InvalidDataException("差分更新恢复记录无效。");
            string folder = UpdatePackage222.Folder(data, ticket.Version);
            byte[] raw = File.ReadAllBytes(Path.Combine(folder, "update.json")), signature = File.ReadAllBytes(Path.Combine(folder, "update.sig"));
            if (raw.Length > 65536 || signature.Length > 4096) throw new InvalidDataException("差分更新恢复记录无效。");
            var manifest = GitHubUpdate221.Verify(GitHubUpdate221.Configuration(), raw, signature, ticket.Channel);
            if (manifest.Version != ticket.Version) throw new InvalidDataException("差分更新恢复记录无效。");
            File.Delete(file); return GitHubUpdate221.Number(manifest.Version) > GitHubUpdate221.Number(App.Version) ? manifest : null;
        }
        internal static int Run(string requestFile)
        {
            Request request = null; bool safeToResume = true; string work = Path.Combine(Path.GetTempPath(), "PhainonDelta-" + Guid.NewGuid().ToString("N"));
            try
            {
                UpdatePackage222.NoLinks(requestFile); if (new FileInfo(requestFile).Length > 16384) throw new InvalidDataException("差分更新任务无效。");
                request = JsonSerializer.Deserialize<Request>(File.ReadAllBytes(requestFile));
                if (request == null || !InstallerBackend.MatchesInstalledCopy(request.Target)) throw new InvalidDataException("差分更新目标不是当前安装副本。");
                L10n.Initialize(new LauncherState(request.Data, request.Target).LanguagePreference);
                using (var parent = Process.GetProcesses().FirstOrDefault(process => process.Id == request.ParentPid))
                    if (parent != null && parent.StartTime.ToUniversalTime().Ticks == request.ParentStarted && !parent.WaitForExit(20000)) throw new IOException("启动器仍在运行，请退出后重试。");
                string actualVersion = FileVersionInfo.GetVersionInfo(Path.Combine(request.Target, "PhainonLauncher.exe")).ProductVersion;
                var source = GitHubUpdate221.Configuration(); var pending = UpdatePackage222.Load(request.Data, source, actualVersion);
                if (pending == null || pending.Manifest.Version != request.Version) throw new InvalidDataException("差分更新任务无效。");
                var delta = UpdatePackage222.Delta(pending); if (delta == null) throw new InvalidDataException("差分更新任务无效。");
                var state = new LauncherState(request.Data, request.Target); var games = new GameRuntime(); games.Poll(state);
                if (Game.All.Any(games.IsActive)) throw new IOException("游戏或插件仍在运行，更新将继续等待。");
                using (var running = InstallerBackend.FindRunning(request.Target))
                {
                    if (running != null)
                    {
                        if (!request.Standalone || MessageBox(IntPtr.Zero, L10n.T("是否退出启动器并继续安装？"), "PhainonLauncher", 0x24) != 6) throw new IOException("启动器仍在运行，请退出后重试。");
                        InstallerBackend.RequestExit(running);
                    }
                }
                if (request.Standalone)
                {
                    string backups = Path.Combine(request.Data, "Backups"); Directory.CreateDirectory(backups);
                    DataBackup.Export(request.Data, Path.Combine(backups, "before-delta-" + actualVersion + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".phainonbackup"));
                }
                safeToResume = false;
                DeltaUpdate221.Apply(pending.File, request.Target, work, source, pending.Manifest, delta,
                    () => InstallerBackend.RegisterDelta(request.Target, pending.Manifest.Version, Path.Combine(work, "registration")));
                safeToResume = true; Restart(request); return 0;
            }
            catch (Exception error)
            {
                Program.Log("Delta update " + error);
                if (request != null)
                {
                    // A successful rollback restores the exact old fingerprint before fallback is allowed.
                    try
                    {
                        string actualVersion = FileVersionInfo.GetVersionInfo(Path.Combine(request.Target, "PhainonLauncher.exe")).ProductVersion;
                        var pending = UpdatePackage222.Load(request.Data, GitHubUpdate221.Configuration(), actualVersion); var delta = pending == null ? null : UpdatePackage222.Delta(pending);
                        safeToResume = delta != null && DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(request.Target, true)) == delta.BaseFingerprint;
                        if (safeToResume)
                        {
                            if (request.Standalone) { App.DeltaFallbackRequest = request; return 42; }
                            UpdatePackage222.Atomic(Path.Combine(UpdatePackage222.Root(request.Data), "delta-fallback.json"), JsonSerializer.SerializeToUtf8Bytes(new Fallback { Version = request.Version, Channel = request.Channel }));
                            string marker = Path.Combine(UpdatePackage222.Root(request.Data), "pending.json"); if (File.Exists(marker)) File.Delete(marker);
                            Restart(request);
                        }
                    }
                    catch (Exception recovery) { Program.Log("Delta recovery " + recovery); }
                }
                if (!safeToResume)
                {
                    Program.Log("Delta recovery requires a complete installer. Backup retained at " + work);
                    MessageBox(IntPtr.Zero, L10n.T("差分更新未完成，请使用完整安装包恢复。现有备份已保留。"), "PhainonLauncher", 0x10);
                }
                return 1;
            }
        }
        private static void Restart(Request request)
        {
            var start = new ProcessStartInfo(Path.Combine(request.Target, "PhainonLauncher.exe")) { UseShellExecute = true, WorkingDirectory = request.Target };
            start.ArgumentList.Add("--data-dir"); start.ArgumentList.Add(request.Data); Process.Start(start);
        }
    }
}
