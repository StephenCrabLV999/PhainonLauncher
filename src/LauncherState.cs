using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Input;

namespace Phainon
{
    internal sealed class Game
    {
        public readonly string Name, ShortName, English, ExeFilter, PathKey;
        public readonly bool IsRail;

        private Game(string name, string shortName, string english, string exeFilter, string pathKey, bool isRail)
        {
            Name = name;
            ShortName = shortName;
            English = english;
            ExeFilter = exeFilter;
            PathKey = pathKey;
            IsRail = isRail;
        }

        public static readonly Game Genshin = new Game("原神", "原神", "GENSHIN IMPACT",
            "YuanShen.exe;GenshinImpact.exe", "GamePath", false);
        public static readonly Game Rail = new Game("崩坏：星穹铁道", "星穹铁道", "HONKAI: STAR RAIL",
            "StarRail.exe", "SRGamePath", true);
        public static readonly Game[] All = { Genshin, Rail };
    }

    internal sealed partial class LauncherState
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private const string QuickClockFile = @"ulk_ysr_tools\genshin_advan_72_quickadjclock.dll";
        private static readonly string[] PluginFiles = {
            "PhainonPlugin.dll", "PhainonPlugin.runtimeconfig.json", "unlockfps_cli.dll",
            "Milki.Extensions.Threading.dll", "Unlocker-YSR.dll", "UtilityUlk1.dll", "wTE_ysr251210b.exe",
            @"ulk_ysr_tools\genshin_advan_tol.dll", @"ulk_ysr_tools\hksr_advan_tol.dll",
            QuickClockFile
        };

        private readonly string packageDir, pluginDir, settingsFile, profileFile;
        private const string PluginConfigName = "fps_config.json";
        private readonly Dictionary<string, object> factory, settings;
        public Dictionary<string, object> Profile { get; private set; }
        public string LoadNotice { get; private set; }
        public Process PluginProcess { get; private set; }
        public static bool ProcessRunning(Process process)
        {
            if (process == null) return false;
            try { return !process.HasExited; }
            catch (InvalidOperationException) { return false; }
        }
        public void ReleasePluginProcess(Process process)
        {
            if (process == null) return;
            if (object.ReferenceEquals(PluginProcess, process)) PluginProcess = null;
            process.Dispose();
        }
        public string WishArchivePath(Game entry)
        {
            return Path.Combine(Path.GetDirectoryName(settingsFile), entry.IsRail ? "star-rail-wishes.json" : "genshin-wishes.json");
        }
        public string RailWishManualPath { get { return Path.Combine(Path.GetDirectoryName(settingsFile), "star-rail-manual-wishes.json"); } }
        public string PlayTimePath { get { return Path.Combine(Path.GetDirectoryName(settingsFile), "play-time.json"); } }

        public LauncherState(string dataDir, string applicationDir)
        {
            packageDir = Path.Combine(applicationDir, "Plugin");
            pluginDir = Path.Combine(Path.GetFullPath(dataDir), "IntegratedPlugin");
            settingsFile = Path.Combine(dataDir, "launcher.json");
            profileFile = Path.Combine(dataDir, PluginConfigName);
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Phainon.DefaultProfile")))
                factory = ParseMap(reader.ReadToEnd());
            settings = ReadUserMap(settingsFile);
            Profile = Clone(factory);
            Merge(Profile, ReadUserMap(profileFile));
            MigrateTouchUiPreferences();
        }

        public Game SelectedGame
        {
            get { return Flag(settings, "StarRailSelected") ? Game.Rail : Game.Genshin; }
        }

        public void Select(Game game)
        {
            ChangeSettings(new Dictionary<string, object> { { "StarRailSelected", game.IsRail } });
        }

        public bool UsePlugin(Game game)
        {
            return Flag(settings, game.PathKey + "UsePlugin");
        }

        public void SetUsePlugin(Game game, bool value)
        {
            ChangeSettings(new Dictionary<string, object> { { game.PathKey + "UsePlugin", value } });
        }

        public bool SidebarCollapsed { get { return Flag(settings, "SidebarCollapsed"); } }
        public bool MinimalMode { get { return Flag(settings, "MinimalMode"); } }

        public void SetMinimalMode(bool enabled)
        {
            ChangeSettings(new Dictionary<string, object> { { "MinimalMode", enabled } });
        }

        public bool LaunchAreaOnRight { get { return !false.Equals(Get(settings, "LaunchAreaOnRight")); } }
        public bool HomeShortcutsEnabled { get { return !false.Equals(Get(settings, "HomeShortcutsEnabled")); } }
        public const int MinGameIconSize = 32, MaxGameIconSize = 96, MaxGameIconSpacing = 64;
        public int GameIconSize { get { return ReadLayoutNumber("GameIconSize", 45, MinGameIconSize, MaxGameIconSize); } }
        public int GameIconSpacing { get { return ReadLayoutNumber("GameIconSpacing", 15, 0, MaxGameIconSpacing); } }
        public int PlayDayStart(Game game) { return ReadLayoutNumber(game.PathKey + "PlayDayStart", 0, 0, 1439); }
        public bool ShowHomePlayTime(Game game) { return !false.Equals(Get(settings, game.PathKey + "ShowHomePlayTime")); }

        public void SetShowHomePlayTime(Game game, bool visible)
        {
            ChangeSettings(new Dictionary<string, object> { { game.PathKey + "ShowHomePlayTime", visible } });
        }

        private static readonly string[] AppearanceKeys = { "Home", "Plugin", "Wish", "PlayTime", "Toolbox", "Settings" };

        public int BackgroundTransparency { get { return ReadLayoutNumber("BackgroundTransparency", 31, 0, 100); } }
        public const int ThemeModuleTransparency = 40;
        public int DefaultModuleTransparency { get { return ReadLayoutNumber("DefaultModuleTransparency", -1, -1, 100); } }
        public int ModuleTransparency(int module)
        {
            return module < 0 ? -1 : ReadLayoutNumber(AppearanceKeys[module] + "Transparency", -1, -1, 100);
        }

        public void SetTransparency(int background, int global, int module, int value)
        {
            var values = new Dictionary<string, object> {
                { "BackgroundTransparency", background }, { "DefaultModuleTransparency", global }
            };
            if (module >= 0) values.Add(AppearanceKeys[module] + "Transparency", value);
            ChangeSettings(values);
        }

        public void ResetTransparency()
        {
            var values = AppearanceKeys.ToDictionary(key => key + "Transparency", key => (object)(-1));
            values.Add("BackgroundTransparency", 31);
            values.Add("DefaultModuleTransparency", -1);
            ChangeSettings(values);
        }

        public void SetPlayDayStart(Game game, int minutes)
        {
            ChangeSettings(new Dictionary<string, object> { { game.PathKey + "PlayDayStart", minutes } });
        }

        private int ReadLayoutNumber(string key, int fallback, int min, int max)
        {
            object value = Get(settings, key);
            return value is int ? Math.Max(min, Math.Min(max, (int)value)) : fallback;
        }

        public void SetGameIconLayout(bool onRight, int size, int spacing)
        {
            ChangeSettings(new Dictionary<string, object> {
                { "LaunchAreaOnRight", onRight },
                { "GameIconSize", Math.Max(MinGameIconSize, Math.Min(MaxGameIconSize, size)) },
                { "GameIconSpacing", Math.Max(0, Math.Min(MaxGameIconSpacing, spacing)) }
            });
        }

        public void SetHomeShortcutsEnabled(bool enabled)
        {
            ChangeSettings(new Dictionary<string, object> { { "HomeShortcutsEnabled", enabled } });
        }

        public Key[] HomeShortcuts()
        {
            var defaults = new[] { Key.A, Key.D, Key.Enter, Key.W, Key.S };
            var values = Get(settings, "HomeShortcuts") as object[];
            if (values == null || (values.Length != defaults.Length && values.Length != 3)) return defaults;
            var keys = (Key[])defaults.Clone();
            for (int i = 0; i < values.Length; i++)
                if (!Enum.TryParse(values[i] as string, out keys[i]) || !IsHomeShortcutKey(keys[i])) return defaults;
            if (values.Length == 3)
                for (int i = 3; i < keys.Length; i++)
                    if (Array.IndexOf(keys, keys[i], 0, i) >= 0)
                        keys[i] = new[] { Key.Up, Key.Down, Key.PageUp, Key.PageDown }.First(key => !keys.Contains(key));
            return keys.Distinct().Count() == keys.Length ? keys : defaults;
        }

        public static bool IsHomeShortcutKey(Key key)
        {
            return (key >= Key.A && key <= Key.Z) || (key >= Key.D0 && key <= Key.D9) ||
                (key >= Key.NumPad0 && key <= Key.Divide) || (key >= Key.F1 && key <= Key.F24) ||
                key == Key.Enter || key == Key.Space || key == Key.Left || key == Key.Right ||
                key == Key.Up || key == Key.Down || key == Key.PageUp || key == Key.PageDown;
        }

        public void SetHomeShortcuts(Key[] keys)
        {
            ChangeSettings(new Dictionary<string, object> {
                { "HomeShortcuts", keys == null ? null : keys.Select(key => key.ToString()).ToArray() }
            });
        }

        public bool ReleaseNoticeEnabled { get { return !false.Equals(Get(settings, "ReleaseNoticeEnabled")); } }

        public bool ShouldShowReleaseNotice(string version)
        {
            return ReleaseNoticeEnabled && !string.Equals(Get(settings, "LastSeenRelease") as string, version, StringComparison.Ordinal);
        }

        public void SetReleaseNoticeEnabled(bool enabled)
        {
            ChangeSettings(new Dictionary<string, object> { { "ReleaseNoticeEnabled", enabled } });
        }

        public void RecordReleaseNotice(string version, bool suppress)
        {
            var changes = new Dictionary<string, object> { { "LastSeenRelease", version } };
            if (suppress) changes.Add("ReleaseNoticeEnabled", false);
            ChangeSettings(changes);
        }

        public string CloseBehavior
        {
            get
            {
                string saved = Get(settings, "CloseBehavior") as string;
                if (saved == "Tray" || saved == "Exit" || saved == "Ask") return saved;
                return TrayPreference.Enabled ? "Tray" : "Ask";
            }
        }

        public void SetCloseBehavior(string value)
        {
            ChangeSettings(new Dictionary<string, object> { { "CloseBehavior", value } });
        }

        public void SetSidebarCollapsed(bool collapsed)
        {
            ChangeSettings(new Dictionary<string, object> { { "SidebarCollapsed", collapsed } });
        }

        public string ThemeMode { get { return Get(settings, "ThemeMode") as string ?? "Wallpaper"; } }
        public string ThemeColor { get { return Get(settings, "ThemeColor") as string ?? "#798CDC"; } }

        public void SetTheme(string mode, string color)
        {
            ChangeSettings(new Dictionary<string, object> { { "ThemeMode", mode }, { "ThemeColor", color } });
        }

        public int TransitionMilliseconds
        {
            get
            {
                object saved = Get(settings, "TransitionMilliseconds");
                return saved is int ? Math.Max(0, Math.Min(2000, (int)saved)) : 400;
            }
        }

        public void SetTransitionMilliseconds(int value)
        {
            if (value < 0 || value > 2000) throw new ArgumentOutOfRangeException("value");
            ChangeSettings(new Dictionary<string, object> { { "TransitionMilliseconds", value } });
        }

        public bool VeritasOverlayEnabled { get { return Flag(settings, "VeritasOverlayEnabled"); } }

        public void SetVeritasOverlayEnabled(bool enabled)
        {
            ChangeSettings(new Dictionary<string, object> { { "VeritasOverlayEnabled", enabled } });
        }

        public string ScreenshotDirectory(Game target)
        {
            return Path.Combine(Path.GetDirectoryName(RequirePath(target)), "ScreenShot");
        }

        public void OpenScreenshots(Game target)
        {
            string directory = ScreenshotDirectory(target);
            Directory.CreateDirectory(directory);
            using (var process = Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true })) { }
        }

        public string CustomIcon
        {
            get
            {
                string encoded = Get(settings, "CustomIcon") as string;
                return encoded ?? "";
            }
        }

        public int? SavedIconPreset
        {
            get { return Get(settings, "IconPreset") as int?; }
        }

        public void SetIcon(byte[] png, int preset = 0)
        {
            ChangeSettings(new Dictionary<string, object> {
                { "CustomIcon", png == null ? "" : Convert.ToBase64String(png) }, { "IconPreset", preset }
            });
        }

        public string WallpaperPath(Game game)
        {
            string name = Get(settings, game.PathKey + "Wallpaper") as string;
            if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name) return "";
            return Path.Combine(Path.GetDirectoryName(settingsFile), name);
        }

        public void SetWallpaper(Game game, byte[] image)
        {
            string key = game.PathKey + "Wallpaper";
            string old = WallpaperPath(game);
            string name = image == null ? "" : "wallpaper-" + Guid.NewGuid().ToString("N") + ".jpg";
            string path = Path.Combine(Path.GetDirectoryName(settingsFile), name);
            if (image != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image);
            }
            try
            {
                ChangeSettings(new Dictionary<string, object> { { key, name } });
            }
            catch
            {
                if (image != null) TryRemoveWallpaper(path);
                throw;
            }
            TryRemoveWallpaper(old);
        }

        private static void TryRemoveWallpaper(string path)
        {
            if (!Path.GetFileName(path).StartsWith("wallpaper-", StringComparison.Ordinal) || !File.Exists(path)) return;
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public string GamePath(Game game)
        {
            object saved;
            if (settings.TryGetValue(game.PathKey, out saved))
                return Convert.ToString(saved, CultureInfo.InvariantCulture);
            string original = Convert.ToString(Get(factory, "LaunchOptions." + game.PathKey));
            return File.Exists(original) ? original : "";
        }

        public static string NormalizePath(string path, Game game)
        {
            path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            if (path.Length == 0) return "";
            path = Path.GetFullPath(path);
            if (Directory.Exists(path))
            {
                string folder = path;
                path = game.ExeFilter.Split(';').Select(name => Path.Combine(folder, name))
                    .FirstOrDefault(File.Exists) ?? folder;
            }
            var names = game.ExeFilter.Split(';');
            if (!File.Exists(path) || !names.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException(game.Name + "请选择 " + string.Join(" / ", names) + " 或其所在文件夹。");
            return path;
        }

        public void SetPaths(string genshin, string rail)
        {
            ChangeSettings(new Dictionary<string, object> {
                { Game.Genshin.PathKey, NormalizePath(genshin, Game.Genshin) },
                { Game.Rail.PathKey, NormalizePath(rail, Game.Rail) }
            });
        }

        private void ChangeSettings(Dictionary<string, object> changes)
        {
            var updated = Clone(settings);
            Merge(updated, changes);
            WriteMap(settingsFile, updated);
            Merge(settings, changes);
        }

        public bool PluginAvailable
        {
            get { return PluginFiles.All(file => File.Exists(Path.Combine(packageDir, file))); }
        }

        public Dictionary<string, object> NewProfile()
        {
            return Clone(Profile);
        }

        internal object PluginDefault(string key)
        {
            return Get(factory, key);
        }

        internal void ApplyPluginOptionRules(Dictionary<string, object> profile)
        {
            foreach (string key in PluginOptionRules.ControlledKeys)
                if (!PluginOptionRules.IsEnabled(key, parent => true.Equals(Get(profile, parent))))
                    Set(profile, key, PluginDefault(key));
        }

        public void SaveProfile(Dictionary<string, object> profile)
        {
            WriteMap(profileFile, profile);
            Profile = Clone(profile);
        }

        public static string[] LivePluginKeys(Game game)
        {
            return game.IsRail ? new[] { "FpsTargetSR", "UmlimitedFpsStarRail", "UsePowerSaveSR" }
                : new[] { "FpsTarget", "UmlimitedFpsGenshin", "UsePowerSave" };
        }

        public string QueueLivePluginSettings(IEnumerable<string> changes, out int count)
        {
            count = 0;
            string[] status = PluginStatus();
            if (status.Length > 4 && status[4] == "touch-only") return null;
            Guid session;
            int pid;
            if (status.Length < 4 || status[0] != "running" || !Guid.TryParseExact(status[3], "N", out session) ||
                !int.TryParse(status[2], out pid)) return null;

            try
            {
                string executable;
                DateTime started;
                if (!PlayTime.TryReadProcessIdentity(pid, out executable, out started) ||
                    !string.Equals(Path.GetFileName(executable), "dotnet.exe", StringComparison.OrdinalIgnoreCase) ||
                    File.GetLastWriteTimeUtc(Path.Combine(pluginDir, "session.status")) < started)
                    return null;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }

            var keys = LivePluginKeys(status[1] == "rail" ? Game.Rail : Game.Genshin);
            string request = Guid.NewGuid().ToString("N");
            int fps;
            if (!int.TryParse(Convert.ToString(Get(Profile, keys[0]), CultureInfo.InvariantCulture), out fps)) return null;
            int applicable = changes.Count(keys.Contains);
            if (applicable == 0) return null;
            WriteMap(Path.Combine(pluginDir, "live-settings.json"), new Dictionary<string, object> {
                { "Session", session.ToString("N") }, { "Request", request }, { "Fps", Math.Max(1, Math.Min(720, fps)) },
                { "Unlimited", Flag(Profile, keys[1]) }, { "PowerSave", Flag(Profile, keys[2]) }
            });
            count = applicable;
            return request;
        }

        public bool LivePluginSettingsApplied(string request)
        {
            try { return File.ReadAllText(Path.Combine(pluginDir, "live-settings.result")) == request; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private Dictionary<string, object> PluginLaunchProfile(Game game)
        {
            var profile = NewProfile();
            // The legacy backend must never start its own mobile UI helper.
            Set(profile, "LaunchOptions.UseMobileUI", false);
            Set(profile, "EnableGenshinMbUIWt", false);
            Set(profile, "EnableStarRailMbUIWt", false);
            ApplyPluginOptionRules(profile);
            // 1.4.6 preview saved its desktop-fallback confirmations in the plugin profile.
            foreach (Game target in Game.All) profile.Remove("PhainonDesktopFallback" + target.PathKey);
            foreach (Game target in Game.All)
                Set(profile, "LaunchOptions." + target.PathKey, GamePath(target));
            Set(profile, "GameSelection", game.IsRail);
            bool quickClock = Flag(profile, "EnableGenshinQuickClock");
            profile.Remove("EnableGenshinQuickClock");
            if (!game.IsRail && quickClock)
            {
                const string key = "LaunchOptions.DllList";
                var entries = Get(profile, key) as IEnumerable<object> ?? new object[0];
                string clockPath = Path.Combine(pluginDir, QuickClockFile);
                string clockName = Path.GetFileName(clockPath);
                var dlls = entries.OfType<string>()
                    .Where(path => !string.Equals(Path.GetFileName(path), clockName, StringComparison.OrdinalIgnoreCase));
                if (!Flag(profile, "ApplyGenshinLoadDll")) dlls = new string[0];
                Set(profile, "ApplyGenshinLoadDll", true);
                Set(profile, key, dlls.Concat(new[] { clockPath }).ToArray());
            }
            return profile;
        }

        public Process LaunchDirect(Game game)
        {
            string path = RequirePath(game);
            return Process.Start(StartInfo(path, Path.GetDirectoryName(path)));
        }

        public Process StartPlugin(Game game, bool touchUi = false, bool usePlugin = true)
        {
            if (!PluginAvailable) throw new IOException("插件文件不完整。请保留程序目录中的 Plugin 文件夹。");
            if (FindPluginRuntime() == null) throw new IOException("找不到插件所需的 Microsoft .NET 8 x64 运行时。");
            if (ProcessRunning(PluginProcess))
                throw new InvalidOperationException("已有插件会话正在运行。");
            Mutex active;
            if (Mutex.TryOpenExisting(SessionMutex, out active))
            {
                active.Dispose();
                throw new InvalidOperationException("已有插件会话正在运行。");
            }
            RequirePath(game);
            if (touchUi) PrepareTouchUiComponent();

            var runtimeProfile = PluginLaunchProfile(game);
            if (touchUi) ApplyTouchResolution(game, runtimeProfile);

            foreach (string file in PluginFiles)
            {
                string target = Path.Combine(pluginDir, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(Path.Combine(packageDir, file), target, true);
            }
            WriteMap(Path.Combine(pluginDir, PluginConfigName), runtimeProfile);
            WriteMap(Path.Combine(pluginDir, "session-options.json"), new Dictionary<string, object> {
                { "TouchUi", touchUi }, { "UsePlugin", usePlugin }
            });
            File.WriteAllText(Path.Combine(pluginDir, @"ulk_ysr_tools\configysr.ini"),
                "[Configs]\r\nDisableAdvanceToolDLLError=" +
                (Flag(runtimeProfile, "DisableAdvanceToolDLLError") ? "1" : "0") + "\r\nTest=0\r\n");
            File.Delete(Path.Combine(pluginDir, "session.status"));
            ReleasePluginProcess(PluginProcess);
            var start = StartInfo(Assembly.GetExecutingAssembly().Location, pluginDir);
            start.Arguments = "--plugin-session " + Convert.ToBase64String(Encoding.UTF8.GetBytes(pluginDir));
            start.Verb = "runas";
            PluginProcess = Process.Start(start);
            return PluginProcess;
        }

        private const string SessionMutex = @"Local\PhainonLauncher.IntegratedPlugin";

        private static string FindPluginRuntime()
        {
            string system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
            string bundled = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Runtime");
            return FindPluginRuntime(system, bundled);
        }

        internal static string FindPluginRuntime(string system, string bundled)
        {
            foreach (string root in new[] { system, bundled })
            {
                string host = Path.Combine(root, "dotnet.exe");
                string shared = Path.Combine(root, @"shared\Microsoft.NETCore.App");
                if (!File.Exists(host) || !Directory.Exists(shared)) continue;
                foreach (string path in Directory.EnumerateDirectories(shared, "8.0.*"))
                {
                    Version version;
                    if (Version.TryParse(Path.GetFileName(path), out version) &&
                        File.Exists(Path.Combine(path, "hostpolicy.dll"))) return host;
                }
            }
            return null;
        }

        public static int RunPluginSession(string directoryArgument)
        {
            string pluginDir;
            try
            {
                pluginDir = Path.GetFullPath(Encoding.UTF8.GetString(Convert.FromBase64String(directoryArgument)));
                if (!File.Exists(Path.Combine(pluginDir, "PhainonPlugin.dll"))) return 2;
            }
            catch (FormatException) { return 2; }
            catch (ArgumentException) { return 2; }
            bool created;
            using (var active = new Mutex(true, SessionMutex, out created))
            {
                if (!created) return 2;
                try
                {
                    string dotnet = FindPluginRuntime();
                    if (dotnet == null) throw new IOException("找不到插件所需的 Microsoft .NET 8 x64 运行时。");
                    var start = new ProcessStartInfo(dotnet, "\"" + Path.Combine(pluginDir, "PhainonPlugin.dll") + "\" --run") {
                        UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = pluginDir
                    };
                    using (var child = Process.Start(start))
                    {
                        var startup = Stopwatch.StartNew();
                        Stopwatch failed = null;
                        bool ready = false;
                        while (!child.WaitForExit(350))
                        {
                            string[] status = ReadPluginStatus(pluginDir);
                            string phase = status.Length > 0 ? status[0] : "";
                            ready |= phase == "running";
                            if (phase == "error" && failed == null) failed = Stopwatch.StartNew();
                            bool timedOut = !ready && startup.Elapsed >= TimeSpan.FromSeconds(60);
                            if (!timedOut && (failed == null || failed.Elapsed < TimeSpan.FromSeconds(3))) continue;
                            try { child.Kill(); }
                            catch (InvalidOperationException) { }
                            child.WaitForExit(3000);
                            if (timedOut && failed == null)
                                File.WriteAllText(Path.Combine(pluginDir, "session.status"), "error\r\n等待插件启动结果超时。");
                            return 1;
                        }
                        return child.ExitCode;
                    }
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(pluginDir, "session.status"), "error\r\n" + error.Message);
                    return 1;
                }
            }
        }

        public string[] PluginStatus()
        {
            return ReadPluginStatus(pluginDir);
        }

        private static string[] ReadPluginStatus(string directory)
        {
            string file = Path.Combine(directory, "session.status");
            try { return File.Exists(file) ? File.ReadAllLines(file) : new string[0]; }
            catch (IOException) { return new string[0]; }
        }

        private string RequirePath(Game game)
        {
            string path = GamePath(game);
            if (!File.Exists(path)) throw new InvalidOperationException("请在「设置」中选择" + game.Name + "的游戏路径。");
            return NormalizePath(path, game);
        }

        private static ProcessStartInfo StartInfo(string exe, string workingDir)
        {
            return new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = workingDir };
        }

        public static object Get(Dictionary<string, object> profile, string key)
        {
            string[] parts = key.Split('.');
            var parent = parts.Length == 1 ? profile : (Dictionary<string, object>)profile[parts[0]];
            object result;
            parent.TryGetValue(parts[parts.Length - 1], out result);
            return result;
        }

        public static void Set(Dictionary<string, object> profile, string key, object value)
        {
            string[] parts = key.Split('.');
            var parent = parts.Length == 1 ? profile : (Dictionary<string, object>)profile[parts[0]];
            parent[parts[parts.Length - 1]] = value;
        }

        private static bool Flag(Dictionary<string, object> map, string key)
        {
            return true.Equals(Get(map, key));
        }

        private Dictionary<string, object> ReadUserMap(string path)
        {
            if (!File.Exists(path)) return new Dictionary<string, object>();
            try { return ReadMap(path); }
            catch (ArgumentException) { return Recover(path); }
            catch (InvalidOperationException) { return Recover(path); }
        }

        private Dictionary<string, object> Recover(string path)
        {
            string backup = path + "." + DateTime.Now.ToString("yyyyMMddHHmmssfff") + ".bak";
            File.Copy(path, backup);
            LoadNotice = "配置格式有误，已保留备份并载入默认值。";
            return new Dictionary<string, object>();
        }

        private static Dictionary<string, object> ReadMap(string path)
        {
            return ParseMap(File.ReadAllText(path));
        }

        private static Dictionary<string, object> ParseMap(string content)
        {
            var result = Json.DeserializeObject(content) as Dictionary<string, object>;
            if (result == null) throw new InvalidOperationException("配置文件必须是 JSON 对象。");
            return result;
        }

        private static Dictionary<string, object> Clone(Dictionary<string, object> map)
        {
            return (Dictionary<string, object>)Json.DeserializeObject(Json.Serialize(map));
        }

        private static void Merge(Dictionary<string, object> target, Dictionary<string, object> changes)
        {
            foreach (var item in changes)
            {
                var section = item.Value as Dictionary<string, object>;
                var existing = Get(target, item.Key) as Dictionary<string, object>;
                if (existing == null)
                    target[item.Key] = item.Value;
                else if (section != null)
                    Merge(existing, section);
            }
        }

        internal static void WriteMap(string path, Dictionary<string, object> map, JavaScriptSerializer serializer = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, (serializer ?? Json).Serialize(map) + Environment.NewLine, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
