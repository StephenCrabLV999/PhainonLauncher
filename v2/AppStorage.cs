using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Phainon
{
    internal static class AppStorage
    {
        internal static string DataRoot { get; private set; }
        internal static string CacheRoot { get; private set; }
        internal static void Initialize(string data)
        {
            DataRoot = Path.GetFullPath(data); Directory.CreateDirectory(DataRoot);
            string requested = "";
            try { using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "launcher.json"))); if (doc.RootElement.TryGetProperty("CacheDirectory", out var value)) requested = value.GetString(); }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { }
            try { CacheRoot = string.IsNullOrWhiteSpace(requested) ? Path.Combine(data, "Cache") : ValidateDirectory(requested); Prepare(CacheRoot); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { CacheRoot = Path.Combine(data, "Cache"); Prepare(CacheRoot); }
        }
        private static void Prepare(string directory)
        { Directory.CreateDirectory(directory); File.WriteAllText(Path.Combine(directory, ".phainon-cache"), "PhainonLauncher cache v1"); }
        internal static string Cache(string area)
        {
            string root = CacheRoot ?? Path.Combine(Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher"), "Cache");
            string path = Path.Combine(root, area); Directory.CreateDirectory(path); return path;
        }
        internal static string ValidateDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory)) throw new IOException("请选择完整的本地目录。");
            string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            if (path == Path.GetPathRoot(path)?.TrimEnd('\\')) throw new IOException("请选择盘符下的文件夹。");
            for (string current = path; current != null; current = Path.GetDirectoryName(current))
                if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("请选择实际文件夹，不要使用目录链接。");
            Directory.CreateDirectory(path); string probe = Path.Combine(path, ".phainon-write-" + Guid.NewGuid().ToString("N"));
            using (File.Create(probe)) { } File.Delete(probe); return path;
        }
        internal static string SelectCacheRoot(string selected)
        { return ValidateDirectory(Path.Combine(selected, "PhainonLauncherCache")); }
        internal static void MigrateCache(string target)
        {
            target = ValidateDirectory(target); string source = Path.GetFullPath(CacheRoot);
            if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase)) return;
            if (target.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || source.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("新旧缓存目录不能互相包含。");
            Prepare(target);
            CopyOwned(source, target);
            string legacyArtwork = Path.Combine(DataRoot, "ArtworkCache");
            if (Directory.Exists(legacyArtwork)) CopyOwned(legacyArtwork, Path.Combine(target, "Artwork"));
        }
        private static void CopyOwned(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.EnumerateFiles(source))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                string destination = Path.Combine(target, Path.GetFileName(file)); if (!File.Exists(destination)) File.Copy(file, destination);
            }
            foreach (var child in Directory.EnumerateDirectories(source)) if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0) CopyOwned(child, Path.Combine(target, Path.GetFileName(child)));
        }
        internal static long Size(string folder)
        {
            long bytes = 0; if (!Directory.Exists(folder)) return 0;
            foreach (string file in Directory.EnumerateFiles(folder)) try { bytes += new FileInfo(file).Length; } catch (IOException) { }
            foreach (string child in Directory.EnumerateDirectories(folder)) if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0) bytes += Size(child);
            return bytes;
        }
    }
}
