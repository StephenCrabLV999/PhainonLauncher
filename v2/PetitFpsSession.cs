using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Phainon
{
    internal sealed class PetitFpsSession : IDisposable
    {
        internal const string ToolHash = "7DD7CF9E47C3DFDBF28297B3F484CD91C7887625140AA85685222CE88BC27C5F";
        private readonly string directory;
        private readonly Process broker;
        private PetitFpsSession(string directory, Process broker) { this.directory = directory; this.broker = broker; }
        internal sealed class Request
        {
            public int GamePid { get; set; }
            public long GameStarted { get; set; }
            public string GamePath { get; set; }
            public int Target { get; set; }
            public bool KeepAlive { get; set; }
        }
        internal static string Configuration(int target, bool keepAlive)
        {
            if (target < 1 || target > 1000) throw new ArgumentOutOfRangeException(nameof(target));
            return "[Fps]\r\nValue = " + target + "\r\nKeepAlive = " + (keepAlive ? "1" : "0") + "\r\n";
        }
        internal static void VerifyTool(string file)
        {
            using var stream = File.OpenRead(file);
            if (Convert.ToHexString(SHA256.HashData(stream)) != ToolHash) throw new InvalidDataException("星布谷地解帧组件不完整，请重新安装启动器。");
        }
        internal static void EnsureSingleGame(int pid)
        {
            foreach (var process in Process.GetProcessesByName("PetitPlanet"))
                using (process) if (process.Id != pid && !process.HasExited)
                    throw new InvalidOperationException("检测到多个星布谷地进程。请只保留一个游戏进程后重新启动解帧。");
        }
        internal static PetitFpsSession Start(LauncherState state, Process game)
        {
            if (!state.PetitFpsEnabled) return null;
            VerifyTool(state.PetitFpsTool); EnsureSingleGame(game.Id);
            string directory = Path.Combine(state.PetitFpsDirectory, "sessions", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.Copy(state.PetitFpsTool, Path.Combine(directory, "PetitFps.exe"));
                File.WriteAllText(Path.Combine(directory, "fps.ini"), Configuration(state.PetitFpsTarget, state.PetitFpsKeepAlive), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(directory, "request.json"), JsonSerializer.Serialize(new Request
                {
                    GamePid = game.Id, GameStarted = game.StartTime.ToUniversalTime().Ticks,
                    GamePath = state.GamePath(Game.Petit), Target = state.PetitFpsTarget, KeepAlive = state.PetitFpsKeepAlive
                }));
                Status(directory, "waiting", "等待星布谷地画面就绪后应用解帧设置。");
                var start = new ProcessStartInfo(Environment.ProcessPath)
                {
                    UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = AppContext.BaseDirectory,
                    Arguments = "--petit-fps-session " + Convert.ToBase64String(Encoding.UTF8.GetBytes(directory))
                };
                var broker = Process.Start(start) ?? throw new IOException("无法启动星布谷地解帧会话。");
                return new PetitFpsSession(directory, broker);
            }
            catch { try { File.Delete(Path.Combine(directory, "PetitFps.exe")); } catch (IOException) { } throw; }
        }
        internal string[] ReadStatus()
        {
            try { return File.ReadAllLines(Path.Combine(directory, "session.status")); }
            catch (IOException) { return Array.Empty<string>(); }
        }
        internal bool HasExited { get { try { return broker.HasExited; } catch (InvalidOperationException) { return true; } } }
        public void Dispose() => broker.Dispose();
        private static void Status(string folder, string phase, string message)
        {
            string file = Path.Combine(folder, "session.status"), temporary = file + ".tmp";
            File.WriteAllText(temporary, phase + "\n" + message); File.Move(temporary, file, true);
        }
        internal static bool MatchesGame(Request request) => PlayTime.TryReadProcessIdentity(request.GamePid, out var path, out var started)
            && started.Ticks == request.GameStarted && string.Equals(path, request.GamePath, StringComparison.OrdinalIgnoreCase);
        internal static int Run(string argument)
        {
            string directory = null; Process helper = null;
            try
            {
                directory = Path.GetFullPath(Encoding.UTF8.GetString(Convert.FromBase64String(argument)));
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new IOException("解帧会话目录不可用。");
                var request = JsonSerializer.Deserialize<Request>(File.ReadAllText(Path.Combine(directory, "request.json")));
                if (request == null || request.Target < 1 || request.Target > 1000 ||
                    !string.Equals(Path.GetFileName(request.GamePath), "PetitPlanet.exe", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("解帧会话参数无效。");
                using var single = new Mutex(true, "Local\\PhainonLauncher.PetitFps", out bool first);
                if (!first) throw new InvalidOperationException("已有星布谷地解帧会话正在运行。");
                if (!MatchesGame(request)) { Status(directory, "ended", "游戏会话已结束。"); return 0; }
                string tool = Path.Combine(directory, "PetitFps.exe"); VerifyTool(tool);
                File.WriteAllText(Path.Combine(directory, "fps.ini"), Configuration(request.Target, request.KeepAlive), new UTF8Encoding(false));
                using var game = Process.GetProcessById(request.GamePid);
                var watch = Stopwatch.StartNew(); bool ready = false;
                while (!game.HasExited && watch.Elapsed < TimeSpan.FromSeconds(120))
                {
                    game.Refresh();
                    try { ready = game.MainWindowHandle != IntPtr.Zero && game.Modules.Cast<ProcessModule>().Any(module => string.Equals(module.ModuleName, "UnityPlayer.dll", StringComparison.OrdinalIgnoreCase)); }
                    catch (System.ComponentModel.Win32Exception) { ready = false; }
                    if (ready) break; Thread.Sleep(350);
                }
                if (game.HasExited) { Status(directory, "ended", "游戏会话已结束。"); return 0; }
                if (!ready) throw new TimeoutException("等待星布谷地画面就绪超时，解帧工具未启动。");
                if (game.WaitForExit(1500)) { Status(directory, "ended", "游戏会话已结束。"); return 0; }
                if (!MatchesGame(request)) throw new InvalidOperationException("游戏进程已变化，本次未应用解帧。");
                EnsureSingleGame(request.GamePid);
                var output = new StringBuilder(); object outputLock = new();
                void Receive(string line) { if (line != null) lock (outputLock) { if (output.Length < 131072) output.AppendLine(line); } }
                helper = Process.Start(new ProcessStartInfo(tool)
                {
                    WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                }) ?? throw new IOException("无法运行星布谷地解帧工具。");
                helper.OutputDataReceived += (s, e) => Receive(e.Data); helper.ErrorDataReceived += (s, e) => Receive(e.Data);
                helper.BeginOutputReadLine(); helper.BeginErrorReadLine();
                Status(directory, "running", request.KeepAlive ? "星布谷地解帧工具正在维持目标帧率。" : "星布谷地解帧工具已启动，等待写入结果。");
                watch.Restart();
                while (!helper.WaitForExit(250))
                {
                    if (game.HasExited) { helper.Kill(); helper.WaitForExit(3000); Status(directory, "ended", "游戏已退出，解帧工具已结束。"); return 0; }
                    if (!request.KeepAlive && watch.Elapsed > TimeSpan.FromSeconds(80)) throw new TimeoutException("解帧工具未及时完成，请检查游戏版本与工具兼容性。");
                }
                helper.WaitForExit(); string log; lock (outputLock) log = output.ToString();
                File.WriteAllText(Path.Combine(directory, "tool.log"), log);
                if (game.HasExited) { Status(directory, "ended", "游戏会话已结束。"); return 0; }
                if (helper.ExitCode != 0 || log.Contains("[x]", StringComparison.Ordinal) && !log.Contains("done.", StringComparison.Ordinal))
                    throw new IOException("星布谷地解帧工具未成功完成，请检查权限及游戏版本。日志：" + Path.Combine(directory, "tool.log"));
                if (!log.Contains("done.", StringComparison.Ordinal)) throw new IOException("工具未返回帧率写入确认，请查看本次解帧日志。");
                Status(directory, "applied", "星布谷地解帧工具已确认写入目标帧率 " + request.Target + "。"); return 0;
            }
            catch (Exception error)
            {
                if (directory != null && Directory.Exists(directory)) try { Status(directory, "error", error.Message); } catch (IOException) { }
                return 1;
            }
            finally
            {
                if (helper != null) { try { if (!helper.HasExited) { helper.Kill(); helper.WaitForExit(3000); } } catch (InvalidOperationException) { } helper.Dispose(); }
                if (directory != null) try { File.Delete(Path.Combine(directory, "PetitFps.exe")); } catch (IOException) { }
            }
        }
    }
}
