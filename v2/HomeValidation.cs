using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Phainon
{
    internal static class HomeValidation
    {
        internal static void Run(string folder)
        {
            static void Assert(bool valid, string message) { if (!valid) throw new InvalidDataException(message); }
            string test = Path.Combine(folder, "home-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(test);
            Assert(GameNavigation.Parse(new[] { "--game", "genshin" }) == Game.Genshin, "Genshin navigation argument");
            Assert(GameNavigation.Parse(new[] { "--data-dir", test, "--game", "STARRAIL" }) == Game.Rail, "Star Rail navigation argument");
            Assert(GameNavigation.Parse(new[] { "--game", "zenless" }) == Game.Zenless, "Zenless navigation argument");
            Assert(GameNavigation.Parse(new[] { "--game", "petit" }) == Game.Petit, "Petit navigation argument");
            Assert(GameNavigation.Parse(new[] { "--game", "unknown" }) == null && GameNavigation.Parse(new[] { "--game" }) == null, "invalid navigation must not select a game");
            string gameFolder = Path.Combine(test, "game"); Directory.CreateDirectory(Path.Combine(gameFolder, "nested"));
            string executable = Path.Combine(gameFolder, "YuanShen.exe"); File.WriteAllBytes(executable, new byte[13]);
            string config = Path.Combine(gameFolder, "config.ini"); File.WriteAllText(config, "[General]\r\ngame_version=7.2.0\r\n");
            File.WriteAllBytes(Path.Combine(gameFolder, "nested", "data.bin"), new byte[31]);
            Assert(GameInstallation.Version(executable) == "7.2", "game version must come from local version config");
            Assert(GameInstallation.Version(Path.Combine(test, "missing.exe")) == "", "missing game version must remain unknown");
            Assert(GameInstallation.DirectoryPath(executable) == gameFolder, "directory shortcut must open the configured game's containing folder");
            bool missingDirectoryRejected = false;
            try { GameInstallation.DirectoryPath(Path.Combine(test, "missing.exe")); } catch (InvalidOperationException) { missingDirectoryRejected = true; }
            Assert(missingDirectoryRejected, "invalid game paths must not fall back to another directory");
            var size = GameInstallation.Measure(gameFolder, CancellationToken.None);
            Assert(size.Bytes == 44 + new FileInfo(config).Length && !size.Incomplete, "game size must include nested files");
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel(); bool stopped = false;
                try { GameInstallation.Measure(gameFolder, cancel.Token); } catch (OperationCanceledException) { stopped = true; }
                Assert(stopped, "closed game list must be able to cancel its size scan");
            }
            var state = new LauncherState(test, AppContext.BaseDirectory); string railBefore = state.GamePath(Game.Rail);
            Assert(state.VisibleGames.Length == 4, "all four games are visible by default");
            state.SetGameVisible(Game.Petit, false);
            state.SetGameVisible(Game.Genshin, false);
            Assert(new LauncherState(test, AppContext.BaseDirectory).VisibleGames.Length == 2 && state.VisibleGame(Game.Genshin) == Game.Rail, "hidden games must leave the visible list and selection must fall back");
            state.SetGameVisible(Game.Rail, false);
            Assert(state.VisibleGame(Game.Genshin) == Game.Zenless && state.VisibleSupportedGame(Game.Zenless, game => game.SupportsPlugins) == null && state.VisibleSupportedGame(Game.Zenless, game => game.SupportsWishes) == null, "Zenless alone must not fall back to Genshin plugin or wish data");
            state.SetGameVisible(Game.Zenless, false); Assert(state.VisibleGames.Length == 0 && state.VisibleGame(Game.Genshin) == null, "all games can be hidden without silently re-enabling one");
            foreach (var game in Game.All) state.SetGameVisible(game, true);
            state.SetGamePath(Game.Genshin, gameFolder);
            Assert(state.GamePath(Game.Genshin) == executable && state.GamePath(Game.Rail) == railBefore, "per-game path change must leave the other game unchanged");
            var preset = state.TouchPresets()[0];
            foreach (var game in Game.PluginGames)
            {
                bool touchAvailable = state.TouchUiSupported && state.TouchUiAvailable;
                state.SaveQuickGameSettings(game, "", game.IsRail ? 720 : 1, true, touchAvailable, preset.Id, preset, true);
                var quickState = new LauncherState(test, AppContext.BaseDirectory);
                Assert((int)LauncherState.Get(quickState.Profile, game.IsRail ? "FpsTargetSR" : "FpsTarget") == (game.IsRail ? 720 : 1), "quick FPS uses the same plugin profile and inclusive 1-720 bounds");
                Assert(true.Equals(LauncherState.Get(quickState.Profile, game.IsRail ? "UmlimitedFpsStarRail" : "UmlimitedFpsGenshin")), "quick unlimited FPS uses the original plugin mode");
                Assert((int)LauncherState.Get(quickState.Profile, game.IsRail ? "SRCustomResolutionWidth" : "LaunchOptions.CustomResolutionX") == preset.Width, "quick desktop resolution respects plugin dependency controllers");
                Assert(quickState.TouchPresetId(game) == preset.Id && quickState.UseTouchUi(game) == touchAvailable, "quick mobile preferences share the plugin touch settings");
            }
            string profileBeforeInvalid = File.ReadAllText(Path.Combine(test, "fps_config.json")); bool rejected = false;
            try { state.SaveQuickGameSettings(Game.Genshin, "", 721, false, false, "", null, false); } catch (ArgumentOutOfRangeException) { rejected = true; }
            Assert(rejected && File.ReadAllText(Path.Combine(test, "fps_config.json")) == profileBeforeInvalid, "invalid quick settings must not alter the plugin profile");
            string zenlessFolder = Path.Combine(test, "zenless"); Directory.CreateDirectory(zenlessFolder);
            string zenlessExe = Path.Combine(zenlessFolder, "ZenlessZoneZero.exe"); File.WriteAllBytes(zenlessExe, new byte[17]);
            state.SaveQuickGameSettings(Game.Zenless, zenlessFolder, 120, false, false, "", null, false); state.Select(Game.Zenless);
            var zenlessState = new LauncherState(test, AppContext.BaseDirectory);
            Assert(zenlessState.GamePath(Game.Zenless) == zenlessExe && zenlessState.SelectedGame == Game.Zenless && zenlessState.GamePath(Game.Rail) == "" && !zenlessState.UsePlugin(Game.Zenless) && !zenlessState.UseTouchUi(Game.Zenless), "Zenless selection and path must roundtrip separately");
            Assert(File.ReadAllText(Path.Combine(test, "fps_config.json")) == profileBeforeInvalid, "Zenless quick settings must not write the original plugin profile");
            bool unsupportedRejected = false;
            try { zenlessState.StartPlugin(Game.Zenless); } catch (InvalidOperationException) { unsupportedRejected = true; }
            Assert(unsupportedRejected && !Directory.Exists(Path.Combine(test, "IntegratedPlugin")), "Zenless must never start or deploy the original two-game component");
            unsupportedRejected = false;
            try { zenlessState.WishArchivePath(Game.Zenless); } catch (InvalidOperationException) { unsupportedRejected = true; }
            Assert(unsupportedRejected, "unsupported wish archives must not resolve to Genshin data");
            string screenshots = Path.Combine(zenlessFolder, "ZenlessZoneZero_Data", "ScreenShots"); Directory.CreateDirectory(screenshots); File.WriteAllBytes(Path.Combine(screenshots, "test.png"), new byte[1]);
            Assert(GameScreenshots.Resolve(zenlessExe) == screenshots, "screenshots must resolve the configured game's actual existing screenshot folder");
            var samples = Game.All.ToDictionary(game => game, game => Array.Empty<PlayTime.ProcessSample>());
            var clock = new PlayTime(Path.Combine(test, "zenless-time.json")); var now = DateTime.UtcNow;
            samples[Game.Zenless] = new[] { new PlayTime.ProcessSample { Key = "zenless-fixture/1", Start = now } };
            clock.Sample(now, TimeSpan.TicksPerSecond, samples); clock.Sample(now.AddSeconds(12), 13 * TimeSpan.TicksPerSecond, samples); clock.Save();
            var clockReload = new PlayTime(Path.Combine(test, "zenless-time.json")); clockReload.Load();
            Assert(clockReload.Sessions(Game.Zenless).Sum(item => item.Ticks) == 12 * TimeSpan.TicksPerSecond && clockReload.Sessions(Game.Genshin).Length == 0 && clockReload.Sessions(Game.Rail).Length == 0, "Zenless play-time accumulation and save must be independent");

            string desktop = Path.Combine(test, "desktop"); Directory.CreateDirectory(desktop);
            // A pre-existing unrelated game shortcut must survive creation of the new launcher shortcut.
            string existingPath = Path.Combine(desktop, "原神.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic existing = null;
            try
            {
                existing = shell.CreateShortcut(existingPath); existing.TargetPath = executable; existing.Description = "Existing game shortcut"; existing.Save();
            }
            finally { if (existing != null) Marshal.FinalReleaseComObject(existing); Marshal.FinalReleaseComObject(shell); }
            string before = Convert.ToBase64String(File.ReadAllBytes(existingPath));
            string genshinLink = GameDesktopShortcut.Create(Game.Genshin, Environment.ProcessPath, AppContext.BaseDirectory, test, desktop);
            Assert(genshinLink != existingPath && Convert.ToBase64String(File.ReadAllBytes(existingPath)) == before, "unrelated shortcut must not be overwritten");
            Assert(GameDesktopShortcut.Create(Game.Genshin, Environment.ProcessPath, AppContext.BaseDirectory, test, desktop) == genshinLink, "recreating an owned shortcut must not create duplicates");
            string railLink = GameDesktopShortcut.Create(Game.Rail, Environment.ProcessPath, AppContext.BaseDirectory, test, desktop);
            string zenlessLink = GameDesktopShortcut.Create(Game.Zenless, Environment.ProcessPath, AppContext.BaseDirectory, test, desktop);
            Assert(Path.GetFileName(railLink) == "崩坏·星穹铁道.lnk", "game shortcut should use its game name");
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (string file in new[] { genshinLink, railLink, zenlessLink })
            {
                dynamic link = null;
                try
                {
                    link = shell.CreateShortcut(file); string command = link.Arguments;
                    Game game = file == genshinLink ? Game.Genshin : file == railLink ? Game.Rail : Game.Zenless;
                    Assert((string)link.TargetPath == Environment.ProcessPath && command.StartsWith("--game " + GameNavigation.Key(game)) && !command.Contains("--launch"), "shortcut must only navigate through the launcher");
                    Assert(command.Contains("--data-dir \"" + test + "\"") && ((string)link.IconLocation).Contains(game.AssetName + ".ico"), "shortcut must preserve isolated data and game artwork");
                }
                finally { if (link != null) Marshal.FinalReleaseComObject(link); }
            }
            Marshal.FinalReleaseComObject(shell);
            File.WriteAllLines(Path.Combine(folder, "game-shortcut-fixtures.txt"), new[] { genshinLink, railLink, zenlessLink });
        }
    }
}
