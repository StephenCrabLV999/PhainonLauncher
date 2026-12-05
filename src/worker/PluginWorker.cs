using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Text;
using System.Globalization;
using UnlockFps;
using UnlockFps.Services;

internal static class PluginWorker
{
    private static int Main(string[] args)
    {
        bool touchStage = false;
        try
        {
            if (args.Length != 1 || (args[0] != "--check" && args[0] != "--run"))
                return 2;
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            if (args[0] == "--run")
            {
                var log = new StreamWriter("plugin-session.log", false) { AutoFlush = true };
                var writer = TextWriter.Synchronized(log);
                Console.SetOut(writer);
                Console.SetError(writer);
                Console.WriteLine("Plugin session " + DateTime.Now.ToString("s"));
            }
            var service = new ConfigService();
            if (!string.IsNullOrWhiteSpace(service.JsonLoadError))
                throw new InvalidDataException(service.JsonLoadError);

            var config = service.Config;
            using (var data = JsonDocument.Parse(File.ReadAllText("fps_config.json")))
            {
                // ConfigService in the supplied build reads older profiles with a 20 FPS floor.
                config.FpsTarget = ReadFps(data.RootElement, "FpsTarget");
                config.FpsTargetSR = ReadFps(data.RootElement, "FpsTargetSR");
            }
            if (args[0] == "--check")
            {
                WriteStatus("checked", config.FpsTarget + "," + config.FpsTargetSR);
                return 0;
            }

            bool rail = config.GameSelection;
            bool touch = false, plugins = true;
            if (File.Exists("session-options.json"))
            {
                using (var options = JsonDocument.Parse(File.ReadAllText("session-options.json")))
                {
                    touch = options.RootElement.GetProperty("TouchUi").GetBoolean();
                    plugins = options.RootElement.GetProperty("UsePlugin").GetBoolean();
                }
            }
            string path = rail ? config.LaunchOptions.SRGamePath : config.LaunchOptions.GamePath;
            if (!File.Exists(path)) throw new FileNotFoundException("游戏程序路径无效。", path);
            string name = Path.GetFileName(path);
            if (rail ? !name.Equals("StarRail.exe", StringComparison.OrdinalIgnoreCase) :
                !name.Equals("YuanShen.exe", StringComparison.OrdinalIgnoreCase) &&
                !name.Equals("GenshinImpact.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("游戏程序名称不受支持。");

            using (var exited = new ManualResetEvent(false))
            {
                EventHandler onExit = (sender, eventArgs) => exited.Set();
                using (var existing = FindGame(path))
                    if (existing != null) throw new InvalidOperationException("游戏已在运行，请退出游戏后再使用插件启动。");
                WriteStatus("starting", "");
                int? gameId = null;
                if (touch)
                {
                    touchStage = true;
                    gameId = StartTouchUi(path, rail, config);
                    Console.WriteLine("Touch UI initialized; plugin connection to PID " + gameId);
                    touchStage = false;
                    if (!plugins)
                    {
                        Observe(path, exited, config, rail, false);
                        WriteStatus("exited", "");
                        return 0;
                    }
                }
                IpcService.getStubPath(Path.Combine(AppContext.BaseDirectory, "Unlocker-YSR.dll"));
                if (rail)
                {
                    var game = new ProcessServiceSR(service);
                    ProcessServiceSR.GameExitRequested += onExit;
                    try
                    {
                        game.Start(path, config.SRCustomParam ?? string.Empty, touch, gameId);
                        Observe(path, exited, config, rail);
                    }
                    finally { ProcessServiceSR.GameExitRequested -= onExit; }
                }
                else
                {
                    using (var instance = new GameInstanceService(service))
                    {
                        var game = new ProcessService(service);
                        ProcessService.GameExitRequested += onExit;
                        try
                        {
                            if (config.WindowQueryUseEvent) instance.Start();
                            game.Start(touch, gameId);
                            Observe(path, exited, config, rail);
                        }
                        finally { ProcessService.GameExitRequested -= onExit; }
                    }
                }
            }
            WriteStatus("exited", "");
            return 0;
        }
        catch (Exception error)
        {
            WriteStatus("error", error.Message + (touchStage ? "\ntouch-error" : ""));
            return 1;
        }
    }

    private static int StartTouchUi(string path, bool rail, Config config)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "TouchUI");
        string executable = Path.Combine(folder, "TouchUILaunch.exe");
        if (!File.Exists(executable) || !File.Exists(Path.Combine(folder, "TouchUILaunch.dll")))
            throw new FileNotFoundException("TouchUI 组件不完整。");
        string extra = rail ? config.SRCustomParam ?? "" : "";
        if (!rail && config.LaunchOptions.UseCustomResolution)
            extra += " -screen-width " + config.LaunchOptions.CustomResolutionX.ToString(CultureInfo.InvariantCulture) +
                " -screen-height " + config.LaunchOptions.CustomResolutionY.ToString(CultureInfo.InvariantCulture);
        bool customFullscreen = rail ? config.EnableSRGraphicOptionSet : true;
        if (customFullscreen)
            extra += " -screen-fullscreen " + ((rail ? config.SRCustomFullScreen : config.LaunchOptions.Fullscreen) ? "1" : "0");
        if (rail && config.EnableSRGraphicOptionSet && config.EnableSRCustomResolutionSet)
            extra += " -screen-width " + config.SRCustomResolutionWidth.ToString(CultureInfo.InvariantCulture) +
                " -screen-height " + config.SRCustomResolutionHeight.ToString(CultureInfo.InvariantCulture);
        if (!rail && config.LaunchOptions.IsWindowBorderless) extra += " -popupwindow";
        if (!rail && config.LaunchOptions.IsExclusiveFullscreen) extra += " -window-mode exclusive";
        if (!rail && config.LaunchOptions.MonitorId > 0)
            extra += " -monitor " + config.LaunchOptions.MonitorId.ToString(CultureInfo.InvariantCulture);
        var arguments = (rail ? "--SR" : "--GI") + " --game " + Quote(path) + " --log";
        if (!string.IsNullOrWhiteSpace(extra)) arguments += " --extra " + Quote(extra.Trim());
        var output = new StringBuilder();
        var sync = new object();
        int gameId = 0;
        string firstError = null;
        string log = Path.Combine(AppContext.BaseDirectory, "touch-startup.log");
        File.WriteAllText(log, DateTime.Now.ToString("s") + "\n" + (rail ? "rail" : "genshin") + "\n");
        var start = new ProcessStartInfo(executable, arguments) {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        using (var helper = new Process { StartInfo = start })
        {
            DataReceivedEventHandler capture = (sender, e) =>
            {
                if (e.Data == null) return;
                lock (sync)
                {
                    if (output.Length < 24000) output.AppendLine(e.Data);
                    if (firstError == null && e.Data.StartsWith("ERROR:", StringComparison.Ordinal)) firstError = e.Data;
                    const string prefix = "Started game, PID ";
                    if (e.Data.StartsWith(prefix, StringComparison.Ordinal))
                        int.TryParse(e.Data.Substring(prefix.Length).Trim(), out gameId);
                    try { File.AppendAllText(log, e.Data + Environment.NewLine); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            };
            helper.OutputDataReceived += capture;
            helper.ErrorDataReceived += capture;
            if (!helper.Start()) throw new IOException("无法启动触屏组件。");
            helper.BeginOutputReadLine();
            helper.BeginErrorReadLine();
            if (!helper.WaitForExit(45000))
            {
                helper.Kill();
                helper.WaitForExit(3000);
                StopOwnedGame(path, gameId);
                throw new TimeoutException("触屏组件初始化超时，请查看 touch-startup.log。");
            }
            helper.WaitForExit();
            if (helper.ExitCode != 0)
            {
                StopOwnedGame(path, gameId);
                throw new InvalidOperationException(firstError ?? "触屏组件启动失败，退出代码 " + helper.ExitCode + "。");
            }
        }
        using (var game = FindGame(path))
        {
            if (game == null || gameId == 0 || game.Id != gameId)
                throw new InvalidOperationException("触屏组件未返回可用的游戏会话，请查看 touch-startup.log。");
            return gameId;
        }
    }

    private static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char character in value)
        {
            if (character == '\\') { slashes++; continue; }
            if (character == '"') result.Append('\\', slashes * 2 + 1);
            else result.Append('\\', slashes);
            result.Append(character);
            slashes = 0;
        }
        return result.Append('\\', slashes * 2).Append('"').ToString();
    }

    private static void StopOwnedGame(string path, int processId)
    {
        if (processId <= 0) return;
        try
        {
            using (var game = FindGame(path))
                if (game != null && game.Id == processId && !game.HasExited) game.Kill();
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private static int ReadFps(JsonElement root, string key)
    {
        JsonElement value;
        int number;
        if (!root.TryGetProperty(key, out value) || !value.TryGetInt32(out number))
            throw new InvalidDataException(key + " 缺少有效帧率。");
        return Math.Max(1, Math.Min(720, number));
    }

    private static void Observe(string path, WaitHandle exited, Config config, bool rail, bool plugins = true)
    {
        var waiting = Stopwatch.StartNew();
        while (waiting.Elapsed < TimeSpan.FromSeconds(45))
        {
            using (var game = FindGame(path))
            {
                if (game != null)
                {
                    string session = Guid.NewGuid().ToString("N");
                    string applied = null;
                    WriteStatus("running", (rail ? "rail" : "genshin") + "\n" +
                        Environment.ProcessId + "\n" + session + (plugins ? "\nplugin" : "\ntouch-only"));
                    while (!exited.WaitOne(300) && !game.HasExited)
                        if (plugins) ApplyLiveSettings(config, rail, session, ref applied);
                    if (!game.HasExited) game.WaitForExit();
                    // The original service owns its cleanup and can complete shortly after the game process.
                    exited.WaitOne(3000);
                    return;
                }
            }
            if (exited.WaitOne(150))
                throw new InvalidOperationException("插件启动流程已结束，未检测到游戏进程。");
        }
        throw new TimeoutException("等待游戏启动超时。");
    }

    private static void ApplyLiveSettings(Config config, bool rail, string session, ref string applied)
    {
        try
        {
            if (!File.Exists("live-settings.json")) return;
            using (var file = new FileStream("live-settings.json", FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var request = JsonDocument.Parse(file))
            {
                var values = request.RootElement;
                if (values.GetProperty("Session").GetString() != session) return;
                string id = values.GetProperty("Request").GetString();
                Guid requestId;
                if (!Guid.TryParseExact(id, "N", out requestId) || id == applied) return;
                int fps = values.GetProperty("Fps").GetInt32();
                if (fps < 1 || fps > 720) return;
                bool unlimited = values.GetProperty("Unlimited").GetBoolean();
                bool powerSave = values.GetProperty("PowerSave").GetBoolean();
                if (rail)
                {
                    config.FpsTargetSR = fps;
                    config.UmlimitedFpsStarRail = unlimited;
                    config.UsePowerSaveSR = powerSave;
                }
                else
                {
                    config.FpsTarget = fps;
                    config.UmlimitedFpsGenshin = unlimited;
                    config.UsePowerSave = powerSave;
                }
                File.WriteAllText("live-settings.result.tmp", requestId.ToString("N"));
                File.Move("live-settings.result.tmp", "live-settings.result", true);
                applied = id;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        catch (InvalidOperationException) { }
        catch (System.Collections.Generic.KeyNotFoundException) { }
        catch (FormatException) { }
    }

    private static Process FindGame(string path)
    {
        Process match = null;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        {
            try
            {
                if (match == null && !process.HasExited && process.MainModule != null &&
                    string.Equals(process.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                    match = process;
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            finally { if (process != match) process.Dispose(); }
        }
        return match;
    }

    private static void WriteStatus(string phase, string message)
    {
        File.WriteAllText("session.status.tmp", phase + Environment.NewLine + message);
        File.Move("session.status.tmp", "session.status", true);
    }
}
