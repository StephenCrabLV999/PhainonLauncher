using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace Phainon
{
    internal static class InstallerBackend
    {
        internal const string Product = "PhainonLauncher", Marker = ".phainon-install";
        private const string Registration = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PhainonLauncher";
        internal static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Product);
        internal static string CachedInstaller => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Product + "-Installer", "PhainonLauncher.Setup.exe");
        internal static string InstalledPath { get { using var key = Registry.CurrentUser.OpenSubKey(Registration); return key?.GetValue("InstallLocation") as string; } }
        internal static string InstallPath(string input)
        {
            string raw = Environment.ExpandEnvironmentVariables((input ?? "").Trim().Trim('"'));
            if (raw.Length == 2 && char.IsLetter(raw[0]) && raw[1] == ':') raw += "\\";
            if (raw.Length < 3 || !char.IsLetter(raw[0]) || raw[1] != ':' || raw[2] != '\\' && raw[2] != '/') throw new ArgumentException("请选择本机磁盘上的安装位置。");
            string absolute = Path.GetFullPath(raw); return string.Equals(absolute, Path.GetPathRoot(absolute), StringComparison.OrdinalIgnoreCase) ? Path.Combine(absolute, Product) : absolute.TrimEnd('\\', '/');
        }
        private static string OwnedPath(string target, string relative)
        {
            if (Path.IsPathRooted(relative) || relative.Split('\\', '/').Any(part => part.Length == 0 || part == "." || part == ".." || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException("安装记录中的路径无效。");
            target = Path.GetFullPath(target).TrimEnd('\\'); string full = Path.GetFullPath(Path.Combine(target, relative));
            if (!full.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("安装文件超出目标目录。");
            for (string parent = full; parent != null; parent = Path.GetDirectoryName(parent))
            {
                if ((Directory.Exists(parent) || File.Exists(parent)) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) throw new IOException("安装目录中存在链接，请选择实际文件夹。");
                if (string.Equals(parent, target, StringComparison.OrdinalIgnoreCase)) break;
            }
            return full;
        }
        internal static string[] ManagedFiles(string target)
        {
            string marker = OwnedPath(target, Marker); if (!File.Exists(marker)) return Array.Empty<string>();
            var lines = File.ReadAllLines(marker); if (lines.Length < 2 || lines[0] != Product) throw new InvalidDataException("此目录的安装记录无法读取。");
            foreach (var relative in lines.Skip(1)) OwnedPath(target, relative); return lines.Skip(1).ToArray();
        }
        internal static void InstallFiles(string source, string target, IProgress<int> progress = null)
        {
            source = Path.GetFullPath(source).TrimEnd('\\'); target = InstallPath(target);
            if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase) || source.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase) || target.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase)) throw new IOException("请选择独立于安装器临时目录的安装位置。");
            if (!File.Exists(Path.Combine(source, Product + ".exe")) || !File.Exists(Path.Combine(source, "resources.pri"))) throw new InvalidDataException("安装文件不完整，请重新打开安装包。");
            Directory.CreateDirectory(target); OwnedPath(target, Marker);
            var owned = new HashSet<string>(ManagedFiles(target), StringComparer.OrdinalIgnoreCase);
            string[] incoming = Directory.GetFiles(source, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(source, file)).ToArray();
            foreach (string relative in incoming)
            {
                string destination = OwnedPath(target, relative);
                if (Directory.Exists(destination) || File.Exists(destination) && !owned.Contains(relative)) throw new IOException("安装位置已有同名文件，请选择其他目录。");
            }
            string staging = Path.Combine(target, ".setup-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(staging);
            var written = new List<string>(); var backups = new List<(string Destination, string Backup)>(); bool cleanup = true;
            try
            {
                int count = 0;
                foreach (string relative in incoming)
                {
                    string copy = OwnedPath(staging, relative); Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(Path.Combine(source, relative), copy); progress?.Report(++count * 48 / incoming.Length);
                }
                File.WriteAllLines(Path.Combine(staging, Marker), new[] { Product }.Concat(incoming.OrderBy(value => value)));
                count = 0;
                foreach (string relative in incoming.Concat(new[] { Marker }))
                {
                    string destination = OwnedPath(target, relative), copy = OwnedPath(staging, relative); Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if (File.Exists(destination)) { string backup = Path.Combine(staging, Guid.NewGuid().ToString("N")); File.Replace(copy, destination, backup); backups.Add((destination, backup)); }
                    else { File.Move(copy, destination); written.Add(destination); }
                    progress?.Report(48 + ++count * 46 / (incoming.Length + 1));
                }
                foreach (string relative in owned.Except(incoming, StringComparer.OrdinalIgnoreCase))
                {
                    string obsolete = OwnedPath(target, relative); if (!File.Exists(obsolete)) continue;
                    string backup = Path.Combine(staging, Guid.NewGuid().ToString("N")); File.Move(obsolete, backup); backups.Add((obsolete, backup));
                }
            }
            catch
            {
                cleanup = false; foreach (var backup in backups.AsEnumerable().Reverse()) { if (File.Exists(backup.Destination)) File.Replace(backup.Backup, backup.Destination, null); else File.Move(backup.Backup, backup.Destination); } foreach (var file in written) File.Delete(file); cleanup = true; throw;
            }
            finally { if (cleanup && Directory.Exists(staging)) Directory.Delete(staging, true); }
        }
        internal static void RemoveInstalledFiles(string target, IProgress<int> progress = null)
        {
            target = InstallPath(target); var files = ManagedFiles(target);
            if (files.Length == 0) throw new IOException("未找到有效安装记录，请选择已安装的启动器。");
            string[] paths = files.Select(file => OwnedPath(target, file)).ToArray(); var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { target }; int count = 0;
            foreach (string path in paths)
            {
                if (File.Exists(path)) File.Delete(path);
                for (string parent = Path.GetDirectoryName(path); parent != null && !directories.Contains(parent); parent = Path.GetDirectoryName(parent)) directories.Add(parent);
                progress?.Report(++count * 80 / paths.Length);
            }
            File.Delete(OwnedPath(target, Marker)); foreach (string folder in directories.OrderByDescending(path => path.Length)) if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        }
        private static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Product + ".lnk");
        private static string StartMenuLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Product + ".lnk");
        internal static bool OwnShortcut(string file, string target)
        {
            if (!File.Exists(file)) return false; object shell = null, shortcut = null;
            try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); shortcut = ((dynamic)shell).CreateShortcut(file); return string.Equals((string)((dynamic)shortcut).TargetPath, target, StringComparison.OrdinalIgnoreCase); }
            finally { if (shortcut != null) Marshal.FinalReleaseComObject(shortcut); if (shell != null) Marshal.FinalReleaseComObject(shell); }
        }
        internal static bool HasDesktop(string target) => OwnShortcut(DesktopLink, Path.Combine(target, Product + ".exe"));
        internal static bool HasStartMenu(string target) => OwnShortcut(StartMenuLink, Path.Combine(target, Product + ".exe"));
        internal static void ValidateShortcuts(string target, bool desktop, bool menu)
        {
            string executable = Path.Combine(target, Product + ".exe");
            foreach (var entry in new[] { (DesktopLink, desktop), (StartMenuLink, menu) }) if (entry.Item2 && File.Exists(entry.Item1) && !OwnShortcut(entry.Item1, executable)) throw new IOException("已有其他程序的同名快捷方式，可取消创建该快捷方式后继续。");
        }
        private static void Shortcut(string file, string target, bool create)
        {
            bool owned = OwnShortcut(file, target); if (!create) { if (owned) File.Delete(file); return; }
            if (File.Exists(file) && !owned) throw new IOException("已有其他程序的同名快捷方式。");
            object shell = null, shortcut = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)); shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); shortcut = ((dynamic)shell).CreateShortcut(file); dynamic link = shortcut;
                link.TargetPath = target; link.WorkingDirectory = Path.GetDirectoryName(target); link.IconLocation = target + ",0"; if (owned) File.Delete(file); link.Save();
            }
            finally { if (shortcut != null) Marshal.FinalReleaseComObject(shortcut); if (shell != null) Marshal.FinalReleaseComObject(shell); }
        }
        internal static bool TrayPreferenceValue()
        {
            try { using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDirectory, "launcher.json"))); if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("CloseBehavior", out var behavior) && behavior.ValueKind == JsonValueKind.String) return behavior.GetString() == "Tray"; }
            catch (Exception exception) when (exception is IOException || exception is JsonException || exception is UnauthorizedAccessException) { }
            return TrayPreference.Enabled;
        }
        internal static void Register(string target, string bootstrap, bool desktop, bool menu, bool startup, bool tray, bool trayChanged)
        {
            if (!File.Exists(bootstrap)) throw new IOException("找不到安装包，请从完整安装包启动安装。");
            string launcher = Path.Combine(target, Product + ".exe"); Directory.CreateDirectory(Path.GetDirectoryName(CachedInstaller));
            InstallerRetention222.Stage(bootstrap, CachedInstaller, target, App.Version);
            using (var key = Registry.CurrentUser.CreateSubKey(Registration))
            {
                key.SetValue("DisplayName", Product); key.SetValue("DisplayVersion", App.Version); key.SetValue("InstallLocation", target); key.SetValue("DisplayIcon", launcher); key.SetValue("UninstallString", "\"" + CachedInstaller + "\" --uninstall"); key.SetValue("NoModify", 1); key.SetValue("NoRepair", 1);
            }
            StartupRegistration.SetEnabled(launcher, startup); TrayPreference.Set(tray); Shortcut(DesktopLink, launcher, desktop); Shortcut(StartMenuLink, launcher, menu);
            string preferences = Path.Combine(DataDirectory, "launcher.json");
            if (trayChanged || !File.Exists(preferences))
            {
                try { var values = File.Exists(preferences) ? JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(preferences)) ?? new Dictionary<string, object>() : new Dictionary<string, object>(); values["CloseBehavior"] = tray ? "Tray" : "Ask"; Directory.CreateDirectory(DataDirectory); string temporary = preferences + "." + Guid.NewGuid().ToString("N") + ".tmp"; File.WriteAllText(temporary, JsonSerializer.Serialize(values)); try { if (File.Exists(preferences)) File.Replace(temporary, preferences, null); else File.Move(temporary, preferences); } finally { if (File.Exists(temporary)) File.Delete(temporary); } }
                catch (JsonException) { /* Preserve malformed preferences for the launcher's existing recovery path. */ }
            }
            string legacyCache = Path.Combine(DataDirectory, "Installer", "PhainonLauncher.Setup.exe");
            if (File.Exists(legacyCache) && !string.Equals(legacyCache, bootstrap, StringComparison.OrdinalIgnoreCase)) try { File.Delete(legacyCache); } catch (IOException) { }
        }
        internal static bool MatchesInstalledCopy(string directory) => !string.IsNullOrEmpty(InstalledPath) && string.Equals(Path.GetFullPath(directory).TrimEnd('\\'), Path.GetFullPath(InstalledPath).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        internal static void RegisterDelta(string target, string version, string backup)
        {
            if (!MatchesInstalledCopy(target)) throw new IOException("差分更新目标不是当前安装副本。");
            Directory.CreateDirectory(backup); string[] suffixes = { "", ".previous.exe", ".receipt.json" };
            foreach (string suffix in suffixes) if (File.Exists(CachedInstaller + suffix)) { UpdatePackage222.NoLinks(CachedInstaller + suffix); File.Copy(CachedInstaller + suffix, Path.Combine(backup, "cache" + suffix)); }
            using var key = Registry.CurrentUser.OpenSubKey(Registration, true); object oldVersion = key?.GetValue("DisplayVersion"), oldCommand = key?.GetValue("UninstallString");
            if (key == null) throw new IOException("找不到卸载入口，请打开安装包选择卸载。");
            try
            {
                InstallerRetention222.Stage(Path.Combine(target, "PhainonLauncher.Uninstall.exe"), CachedInstaller, target, version);
                key.SetValue("DisplayVersion", version); key.SetValue("UninstallString", "\"" + CachedInstaller + "\" --uninstall");
            }
            catch
            {
                foreach (string suffix in suffixes)
                {
                    string previous = Path.Combine(backup, "cache" + suffix), destination = CachedInstaller + suffix;
                    if (File.Exists(previous)) File.Copy(previous, destination, true); else if (File.Exists(destination)) File.Delete(destination);
                }
                if (oldVersion != null) key.SetValue("DisplayVersion", oldVersion); if (oldCommand != null) key.SetValue("UninstallString", oldCommand); throw;
            }
        }
        internal static void OpenUninstaller()
        {
            using var key = Registry.CurrentUser.OpenSubKey(Registration); string command = key?.GetValue("UninstallString") as string;
            if (string.IsNullOrEmpty(command)) throw new IOException("找不到卸载入口，请打开安装包选择卸载。");
            string file = command.StartsWith('"') ? command.Split('"')[1] : command.Split(' ')[0];
            if (!File.Exists(file)) throw new IOException("卸载组件缺失，请重新打开安装包选择卸载。");
            Process.Start(new ProcessStartInfo(file, "--uninstall") { UseShellExecute = true });
        }
        internal static Process FindRunning(string target)
        {
            string executable = Path.Combine(target, Product + ".exe");
            Process candidate = null;
            foreach (var process in new[] { Product, Product + ".App" }.SelectMany(Process.GetProcessesByName))
            {
                try
                {
                    if (process.Id != Environment.ProcessId && (string.Equals(process.MainModule?.FileName, executable, StringComparison.OrdinalIgnoreCase) || string.Equals(process.MainModule?.FileName, Path.Combine(target, Product + ".App.exe"), StringComparison.OrdinalIgnoreCase)))
                    {
                        bool hasWindow = false; EnumWindows((window, parameter) => { GetWindowThreadProcessId(window, out int id); if (id == process.Id) hasWindow = true; return true; }, IntPtr.Zero);
                        if (hasWindow) { candidate?.Dispose(); return process; }
                        if (candidate == null) { candidate = process; continue; }
                    }
                }
                catch (Exception exception) when (exception is System.ComponentModel.Win32Exception || exception is InvalidOperationException) { }
                process.Dispose();
            }
            return candidate;
        }
        private delegate bool WindowCallback(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
        internal static void RequestExit(Process process)
        {
            if (process.HasExited) return; uint message = RegisterWindowMessage("PhainonLauncher.RequestExit");
            EnumWindows((window, parameter) => { GetWindowThreadProcessId(window, out int id); if (id == process.Id) PostMessage(window, message, IntPtr.Zero, IntPtr.Zero); return true; }, IntPtr.Zero);
            if (process.WaitForExit(500)) return; process.CloseMainWindow(); if (!process.WaitForExit(12000)) throw new IOException("启动器仍在运行，请退出后重试。");
        }
        internal static void RemovePersonalData(string directory)
        {
            directory = Path.GetFullPath(directory).TrimEnd('\\'); if (!Directory.Exists(directory)) return;
            if (directory == Path.GetPathRoot(directory)?.TrimEnd('\\') || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new IOException("无法验证数据目录。");
            var protectedFolders = new List<string>(); string preferences = Path.Combine(directory, "launcher.json");
            if (File.Exists(preferences))
            {
                try { using var document = JsonDocument.Parse(File.ReadAllText(preferences)); foreach (var game in Game.All) if (document.RootElement.TryGetProperty(game.PathKey, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())) protectedFolders.Add(Path.GetDirectoryName(Path.GetFullPath(value.GetString()))); }
                catch (JsonException) { }
            }
            bool Protected(string path) => protectedFolders.Any(folder => string.Equals(folder, path, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(path.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
            string[] files = { "launcher.json", "fps_config.json", "play-time.json", "genshin-wishes.json", "star-rail-wishes.json", "star-rail-manual-wishes.json", "winui-error.log", "launcher-custom.png", "launcher-custom.ico" };
            foreach (string path in Directory.EnumerateFiles(directory)) if (!Protected(path) && (files.Any(file => Path.GetFileName(path) == file || Path.GetFileName(path).StartsWith(file + ".", StringComparison.OrdinalIgnoreCase)) || Path.GetFileName(path).StartsWith("wallpaper-", StringComparison.OrdinalIgnoreCase))) File.Delete(path);
            foreach (string name in new[] { "IntegratedPlugin", "PetitFps", "ArtworkCache", "Cache", "Backups", "Logs", "Installer", "Updates" })
            {
                string folder = Path.Combine(directory, name); if (!Directory.Exists(folder) || Protected(folder)) continue; DeleteTree(folder);
            }
            if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
        }
        private static void DeleteTree(string directory)
        {
            foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
            {
                if (entry is DirectoryInfo folder) { if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) folder.Delete(); else DeleteTree(folder.FullName); }
                else entry.Delete();
            }
            Directory.Delete(directory);
        }
        internal static void FinishUninstall(string target, bool keepData, string bootstrap, int bootstrapPid)
        {
            string launcher = Path.Combine(target, Product + ".exe"); Shortcut(DesktopLink, launcher, false); Shortcut(StartMenuLink, launcher, false); StartupRegistration.SetEnabled(launcher, false); TrayPreference.Clear();
            if (!keepData) RemovePersonalData(DataDirectory);
            Registry.CurrentUser.DeleteSubKey(Registration, false);
            foreach (string suffix in new[] { ".previous.exe", ".receipt.json", ".new" })
            {
                string file = CachedInstaller + suffix;
                if (File.Exists(file)) { UpdatePackage222.NoLinks(file); File.Delete(file); }
            }
            if (File.Exists(CachedInstaller))
            {
                if (string.Equals(Path.GetFullPath(bootstrap ?? ""), CachedInstaller, StringComparison.OrdinalIgnoreCase) && bootstrapPid > 0)
                {
                    string retired = CachedInstaller + "." + Guid.NewGuid().ToString("N"); File.Move(CachedInstaller, retired);
                    string script = "Wait-Process -Id ([int]$env:PHAINON_RETIRE_PID) -ErrorAction SilentlyContinue\nRemove-Item -LiteralPath $env:PHAINON_RETIRE_FILE -ErrorAction SilentlyContinue";
                    var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script))) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                    start.Environment["PHAINON_RETIRE_PID"] = bootstrapPid.ToString(); start.Environment["PHAINON_RETIRE_FILE"] = retired; Process.Start(start);
                }
                else File.Delete(CachedInstaller);
            }
        }
    }
}
