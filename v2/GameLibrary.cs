using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Phainon
{
    internal static class GameNavigation
    {
        internal static string Name(Game game) => game.Name;
        internal static string Key(Game game) => game.Id;
        internal static Game Parse(string[] args)
        {
            int index = Array.FindIndex(args, value => string.Equals(value, "--game", StringComparison.OrdinalIgnoreCase));
            if (index < 0 || index + 1 >= args.Length) return null;
            return Game.All.FirstOrDefault(game => string.Equals(Key(game), args[index + 1], StringComparison.OrdinalIgnoreCase));
        }
    }

    internal static class GameInstallation
    {
        internal readonly record struct Size(long Bytes, bool Incomplete);
        internal static string DirectoryPath(string executable)
        {
            if (!File.Exists(executable)) throw new InvalidOperationException("游戏路径不可用，请先配置有效的游戏程序。");
            return Path.GetDirectoryName(Path.GetFullPath(executable));
        }
        internal static void OpenDirectory(string executable)
        { Process.Start(new ProcessStartInfo(DirectoryPath(executable)) { UseShellExecute = true }); }
        internal static string Version(string executable)
        {
            if (!File.Exists(executable)) return "";
            try
            {
                string config = Path.Combine(Path.GetDirectoryName(executable), "config.ini");
                if (File.Exists(config))
                {
                    var match = Regex.Match(File.ReadAllText(config), @"(?m)^\s*game_version\s*=\s*(\d+\.\d+(?:\.\d+)*)");
                    if (match.Success)
                    {
                        var pieces = match.Groups[1].Value.Split('.').ToList();
                        while (pieces.Count > 2 && pieces.Last() == "0") pieces.RemoveAt(pieces.Count - 1);
                        return string.Join(".", pieces);
                    }
                }
                var fallback = Regex.Match(FileVersionInfo.GetVersionInfo(executable).ProductVersion ?? "", @"\d+\.\d+");
                return fallback.Success ? fallback.Value : "";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) { return ""; }
        }
        internal static Size Measure(string directory, CancellationToken token)
        {
            long bytes = 0; bool incomplete = false; var pending = new Stack<string>(); pending.Push(directory);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested(); string current = pending.Pop();
                try
                {
                    foreach (var item in new DirectoryInfo(current).EnumerateFileSystemInfos())
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            // Do not follow junctions or symbolic links outside the game directory.
                            if ((item.Attributes & FileAttributes.ReparsePoint) != 0) { incomplete = true; continue; }
                            if (item is DirectoryInfo) pending.Push(item.FullName);
                            else if (item is FileInfo file) bytes += file.Length;
                        }
                        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { incomplete = true; }
                    }
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { incomplete = true; }
            }
            return new Size(bytes, incomplete);
        }
        internal static string FormatSize(Size size)
        {
            double amount = size.Bytes; string[] units = { "B", "KB", "MB", "GB", "TB" }; int unit = 0;
            while (amount >= 1024 && unit < units.Length - 1) { amount /= 1024; unit++; }
            return amount.ToString(unit == 0 ? "0" : "0.##") + " " + units[unit] + (size.Incomplete ? "（已读取部分）" : "");
        }
    }

    internal static class GameScreenshots
    {
        internal static string Resolve(string executable)
        {
            string root = GameInstallation.DirectoryPath(executable);
            string data = Path.Combine(root, Path.GetFileNameWithoutExtension(executable) + "_Data");
            string[] candidates = { Path.Combine(root, "ScreenShot"), Path.Combine(root, "ScreenShots"), Path.Combine(data, "ScreenShots"), Path.Combine(data, "ScreenShot") };
            foreach (string folder in candidates)
            {
                try
                {
                    if (Directory.Exists(folder) && Directory.EnumerateFiles(folder).Any(file => new[] { ".png", ".jpg", ".jpeg", ".webp", ".bmp" }.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))) return folder;
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
            }
            return candidates.FirstOrDefault(Directory.Exists) ?? candidates[0];
        }
    }

    internal static class GameDesktopShortcut
    {
        private static string Description(Game game) => "通过 PhainonLauncher 打开" + GameNavigation.Name(game) + "启动页面";
        private static void Release(object value) { if (value != null && Marshal.IsComObject(value)) Marshal.FinalReleaseComObject(value); }
        internal static string Create(Game game, string executable, string applicationDirectory, string dataDirectory, string desktopDirectory)
        {
            if (!File.Exists(executable)) throw new FileNotFoundException("启动器程序不存在。", executable);
            Directory.CreateDirectory(desktopDirectory);
            object shellObject = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic shell = shellObject;
                string name = GameNavigation.Name(game), command = "--game " + GameNavigation.Key(game);
                if (!string.IsNullOrWhiteSpace(dataDirectory)) command += " --data-dir \"" + Path.GetFullPath(dataDirectory).TrimEnd('\\') + "\"";
                for (int suffix = 0; ; suffix++)
                {
                    string filename = name + (suffix == 0 ? "" : " - PhainonLauncher" + (suffix > 1 ? " (" + suffix + ")" : "")) + ".lnk";
                    string path = Path.Combine(desktopDirectory, filename);
                    object shortcutObject = null;
                    try
                    {
                        shortcutObject = shell.CreateShortcut(path); dynamic shortcut = shortcutObject;
                        if (File.Exists(path) && (string)shortcut.Description != Description(game)) continue;
                        shortcut.TargetPath = Path.GetFullPath(executable); shortcut.Arguments = command;
                        shortcut.WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(executable));
                        shortcut.IconLocation = Path.Combine(applicationDirectory, "Assets", game.AssetName + ".ico") + ",0";
                        shortcut.Description = Description(game); shortcut.WindowStyle = 1; shortcut.Save(); return path;
                    }
                    catch (COMException) when (File.Exists(path)) { continue; }
                    finally { Release(shortcutObject); }
                }
            }
            finally { Release(shellObject); }
        }
    }
}
