using System;
using System.IO;
using Microsoft.UI.Xaml;

namespace Phainon
{
    internal static class Program
    {
        internal static void Log(string message)
        {
            try
            {
                string data = Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher");
                Directory.CreateDirectory(data); File.AppendAllText(Path.Combine(data, "winui-error.log"), DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
            }
            catch { }
        }
        [STAThread]
        static void Main(string[] args)
        {
            if (Array.IndexOf(args, "--session-fixture-244") >= 0) return;
            int validation244 = Array.IndexOf(args, "--validate-244");
            if (validation244 >= 0 && validation244 + 1 < args.Length) { Environment.ExitCode = Validation244.Run(args[validation244 + 1]).GetAwaiter().GetResult(); return; }
            int live241=Array.IndexOf(args,"--validate-codes-live-241");
            if(live241>=0&&live241+1<args.Length){Environment.ExitCode=Validation241.Live(args[live241+1]);return;}
            int validation241=Array.IndexOf(args,"--validate-241");
            if(validation241>=0&&validation241+1<args.Length){Environment.ExitCode=Validation241.Run(args[validation241+1]);return;}
            int validation24 = Array.IndexOf(args, "--validate-24");
            if (validation24 >= 0 && validation24 + 1 < args.Length) { Environment.ExitCode = Validation24.Run(args[validation24 + 1]); return; }
            int data = Array.IndexOf(args, "--data-dir");
            if (data >= 0 && data + 1 < args.Length) Environment.SetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR", Path.GetFullPath(args[data + 1]));
            int deltaApply = Array.IndexOf(args, "--apply-delta-221");
            int deltaTests = Array.IndexOf(args, "--validate-delta-221");
            if (deltaTests >= 0 && deltaTests + 1 < args.Length) { Environment.ExitCode = DeltaValidation221.Run(args[deltaTests + 1]); return; }
            if (deltaApply >= 0 && deltaApply + 1 < args.Length) { int result = DeltaHost221.Run(args[deltaApply + 1]); if (result != 42) { Environment.ExitCode = result; return; } }
            int deltaBuild = Array.IndexOf(args, "--build-delta-221");
            if (deltaBuild >= 0 && deltaBuild + 1 < args.Length)
            {
                var request = System.Text.Json.JsonSerializer.Deserialize<DeltaUpdate221.BuildRequest>(File.ReadAllText(args[deltaBuild + 1]));
                try { var artifact = DeltaUpdate221.Build(request); File.WriteAllText(request.Output + ".metadata.json", System.Text.Json.JsonSerializer.Serialize(artifact)); }
                catch (Exception error) { File.WriteAllText(request.Output + ".error.txt", error.Message); Environment.ExitCode = 1; }
                return;
            }
            int releaseDelta231 = Array.IndexOf(args, "--validate-release-delta-231");
            if (releaseDelta231 >= 0 && releaseDelta231 + 1 < args.Length) { Environment.ExitCode = ReleaseDeltaValidation231.Run(args[releaseDelta231 + 1]); return; }
            int tests231 = Array.IndexOf(args, "--validate-231");
            if (tests231 >= 0 && tests231 + 1 < args.Length) { Environment.ExitCode = SavingsValidation231.Run(args[tests231 + 1]); return; }
            int tests23 = Array.IndexOf(args, "--validate-23");
            if (tests23 >= 0 && tests23 + 1 < args.Length) { Environment.ExitCode = Validation23.Run(args[tests23 + 1]); return; }
            int tests = Array.IndexOf(args, "--validate-core");
            int wishes221 = Array.IndexOf(args, "--prepare-wish-221");
            if (wishes221 >= 0 && wishes221 + 1 < args.Length) { Environment.ExitCode = WishValidation221.Prepare(args[wishes221 + 1]); return; }
            int tests22 = Array.IndexOf(args, "--validate-22");
            int updates221 = Array.IndexOf(args, "--validate-updates-221");
            int updates222 = Array.IndexOf(args, "--validate-updates-222");
            if (updates222 >= 0 && updates222 + 1 < args.Length) { Environment.ExitCode = UpdateValidation222.Run(args[updates222 + 1]); return; }
            if (updates221 >= 0 && updates221 + 1 < args.Length) { Environment.ExitCode = UpdateValidation221.Run(args[updates221 + 1]); return; }
            int published221 = Array.IndexOf(args, "--validate-published-update-221");
            if (published221 >= 0 && published221 + 1 < args.Length) { Environment.ExitCode = UpdateValidation221.Published(args[published221 + 1]); return; }
            int downloads22 = Array.IndexOf(args, "--validate-runtime-download");
            if (downloads22 >= 0 && downloads22 + 1 < args.Length) { int official = Array.IndexOf(args, "--official-cache"); Environment.ExitCode = RuntimeDownloadValidation22.Run(args[downloads22 + 1], official >= 0 && official + 1 < args.Length ? args[official + 1] : null); return; }
            int syncDiagnostic = Array.IndexOf(args, "--diagnose-genshin-sync");
            if (syncDiagnostic >= 0 && syncDiagnostic + 1 < args.Length) { Environment.ExitCode = WishSync.DiagnoseLocalGenshin(Path.GetFullPath(args[syncDiagnostic + 1]), Array.IndexOf(args, "--fetch-records") >= 0); return; }
            if (tests22 >= 0 && tests22 + 1 < args.Length) { Environment.ExitCode = Validation22.Run(Path.GetFullPath(args[tests22 + 1])); return; }
            if (tests >= 0 && tests + 1 < args.Length) { Environment.ExitCode = CoreValidation.Run(Path.GetFullPath(args[tests + 1])); return; }
            int setupTests = Array.IndexOf(args, "--validate-setup");
            if (setupTests >= 0 && setupTests + 1 < args.Length)
            {
                int payload = Array.IndexOf(args, "--validate-setup-source"), legacy = Array.IndexOf(args, "--validate-setup-legacy");
                Environment.ExitCode = InstallerValidation21.Run(Path.GetFullPath(args[setupTests + 1]), payload >= 0 && payload + 1 < args.Length ? args[payload + 1] : null, legacy >= 0 && legacy + 1 < args.Length ? args[legacy + 1] : null); return;
            }
            int petitSession = Array.IndexOf(args, "--petit-fps-session");
            if (petitSession >= 0 && petitSession + 1 < args.Length) { Environment.ExitCode = PetitFpsSession.Run(args[petitSession + 1]); return; }
            int session = Array.IndexOf(args, "--plugin-session");
            if (session >= 0 && session + 1 < args.Length) { Environment.ExitCode = LauncherState.RunPluginSession(args[session + 1]); return; }
            string dataRoot = Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher");
            Environment.SetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR", Path.GetFullPath(dataRoot));
            AppStorage.Initialize(dataRoot);
            string language = "system";
            try { using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dataRoot, "launcher.json"))); if (json.RootElement.TryGetProperty("Language", out var value)) language = value.GetString(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Text.Json.JsonException) { }
            L10n.Initialize(Environment.GetEnvironmentVariable("PHAINONLAUNCHER_LANGUAGE") ?? language);
            Environment.SetEnvironmentVariable("PHAINONLAUNCHER_LANGUAGE", null);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("Unhandled " + e.ExceptionObject);
            try
            {
                WinRT.ComWrappersSupport.InitializeComWrappers();
                Application.Start(p =>
                {
                    System.Threading.SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
                    new App();
                });
                App.CurrentInstance?.ReleaseInstance();
                if (App.RestartRequested)
                {
                    var start = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = true, WorkingDirectory = AppContext.BaseDirectory };
                    string folder = Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR");
                    if (!string.IsNullOrEmpty(folder)) start.Arguments = "--data-dir \"" + folder + "\"";
                    System.Diagnostics.Process.Start(start);
                }
            }
            catch (Exception error) { Log("Startup " + error); Environment.ExitCode = 1; }
        }
    }
}
