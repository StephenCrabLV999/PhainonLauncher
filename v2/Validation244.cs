using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Phainon.Downloads;

namespace Phainon
{
    internal static class Validation244
    {
        internal static async Task<int> Run(string folder)
        {
            Directory.CreateDirectory(folder); AppStorage.Initialize(folder); var lines = new List<string>();
            void Check(bool ok, string reason) { if (!ok) throw new InvalidDataException(reason); lines.Add("PASS " + reason); }
            try
            {
                using (var stream = typeof(Validation244).Assembly.GetManifestResourceStream("Phainon.Guide"))
                using (var reader = new StreamReader(stream))
                    Check(System.Text.RegularExpressions.Regex.Matches(reader.ReadToEnd(), @"(?m)^# ").Count == 12, "Chinese guide contains twelve indexed functional categories");
                foreach (string language in new[] { "english", "japanese", "korean" })
                    Check(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "Locales", "UsageGuide-" + language + ".txt")), @"(?m)^# ").Count == 12, language + " guide has matching categories");
                var state = new LauncherState(Path.Combine(folder, "settings"), AppContext.BaseDirectory);
                for (int index = 0; index < 3; index++)
                {
                    var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--session-fixture-244") { UseShellExecute = false, CreateNoWindow = true });
                    typeof(LauncherState).GetProperty(nameof(LauncherState.PluginProcess)).SetValue(state, process);
                    await process.WaitForExitAsync(); state.ReleasePluginProcess(process);
                    Check(state.PluginProcess == null && !LauncherState.ProcessRunning(process), "exited shared session cleared before launch " + (index + 1));
                }
                var settings = state.NewProfile(); LauncherState.Set(settings, "EnableGenshinQuickClock", true); LauncherState.Set(settings, "ApplyGenshinLoadDll", false);
                LauncherState.Set(settings, "LaunchOptions.DllList", new[] { "custom.dll" }); state.SaveProfile(settings);
                var profile = (Dictionary<string, object>)typeof(LauncherState).GetMethod("PluginLaunchProfile", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(state, new object[] { Game.Genshin });
                var dlls = ((IEnumerable<object>)LauncherState.Get(profile, "LaunchOptions.DllList")).Cast<string>().ToArray();
                Check(dlls.Length == 1 && dlls[0].EndsWith("genshin_advan_72_quickadjclock.dll") && (bool)LauncherState.Get(profile, "ApplyGenshinLoadDll"), "clock component remains loaded independently of the new custom-DLL switch");
                Check(!(bool)LauncherState.Get(profile, "EnableGenshinMbUIWt") && !(bool)LauncherState.Get(profile, "LaunchOptions.UseMobileUI"), "plugin native mobile UI remains disabled in favor of existing TouchUI component");
                var p = PullSavings231.Normalize(new(), Game.Genshin);
                Check(p.Rules.Count(PullSavings231.VersionPlanRule) == 4 && p.Rules.Where(PullSavings231.VersionPlanRule).Select(r => r.Id).Distinct().Count() == 4, "version-plan rewards have one source of truth and remain distinct from ordinary sources");
                string game = Path.Combine(folder, "fixture-game"); Directory.CreateDirectory(Path.Combine(game, "ldiff")); Directory.CreateDirectory(Path.Combine(game, "chunk"));
                File.WriteAllText(Path.Combine(game, "YuanShen.exe"), "installed-game"); File.WriteAllText(Path.Combine(game, "screenshots.png"), "user-picture");
                File.WriteAllText(Path.Combine(game, "ldiff", "owned"), "patch"); File.WriteAllText(Path.Combine(game, "chunk", "owned.tmp"), "partial");
                File.WriteAllText(Path.Combine(game, "chunk", "unrelated"), "other-task"); File.WriteAllText(Path.Combine(game, "resources.zip"), "archive");
                var request = new DownloadRequest24 { Game = Game.Genshin.Id, InstallPath = game, Operation = "Predownload", ExpectedVersion = "7.3.0" };
                string manifest = Path.Combine(folder, "GameDownloads", "genshin.status.json.resources.json"); Directory.CreateDirectory(Path.GetDirectoryName(manifest));
                PredownloadFiles244.Save(manifest, request.TaskId, game, request.ExpectedVersion, new[] { "ldiff/owned", "chunk/owned", "resources.zip" });
                using (var downloads = new GameDownloads24(folder, false))
                {
                    downloads.Jobs[Game.Genshin.Id] = new() { Request = request, Status = new() { State = "Paused", Finished = 3 }, PreCompleted = "7.3.0" };
                    downloads.Pause(Game.Genshin); Check(File.Exists(Path.Combine(game, "ldiff", "owned")), "pause keeps predownload data");
                    await downloads.Cancel(Game.Genshin);
                    Check(downloads.Get(Game.Genshin).Status.State == "Canceled" && downloads.Get(Game.Genshin).PreCompleted == "", "cancel waits for cleanup and clears completed version");
                    Check(!File.Exists(Path.Combine(game, "ldiff", "owned")) && !File.Exists(Path.Combine(game, "chunk", "owned.tmp")) && !File.Exists(Path.Combine(game, "resources.zip")), "cancel deletes recorded archives, patches and partial chunks");
                    Check(File.ReadAllText(Path.Combine(game, "YuanShen.exe")) == "installed-game" && File.Exists(Path.Combine(game, "screenshots.png")) && File.Exists(Path.Combine(game, "chunk", "unrelated")), "cleanup preserves installed game, user images and unrelated resources");
                    downloads.Remember(Game.Genshin, new() { Available = true, LocalVersion = "7.2.0", Latest = "7.3.0", PreVersion = "7.4.0", PreAvailable = true });
                    Check(downloads.NeedsUpdate(Game.Genshin), "installed older version requires update");
                    downloads.Remember(Game.Genshin, new() { Available = true, LocalVersion = "7.3.0", Latest = "7.3.0", PreVersion = "7.4.0", PreAvailable = true });
                    Check(!downloads.NeedsUpdate(Game.Genshin) && downloads.NeedsAttention(Game.Genshin), "preload availability alone never replaces start with update");
                }
                foreach (string path in new[] { "../YuanShen.exe", "YuanShen.exe", "chunk/../../YuanShen.exe", "ldiff/../config.ini", "C:/Windows/file.zip" })
                {
                    bool rejected = false; try { PredownloadFiles244.Resolve(game, path); } catch (InvalidDataException) { rejected = true; }
                    Check(rejected, "cleanup rejects " + path);
                }
                File.WriteAllLines(Path.Combine(folder, "validation244.txt"), lines); return 0;
            }
            catch (Exception error) { File.WriteAllLines(Path.Combine(folder, "validation244.txt"), lines.Append("FAIL " + error)); return 1; }
        }
    }
}
