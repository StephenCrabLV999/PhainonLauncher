using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Phainon.Downloads
{
    public sealed class PredownloadFiles244
    {
        public string TaskId { get; set; } = "";
        public string InstallPath { get; set; } = "";
        public string Version { get; set; } = "";
        public string[] Files { get; set; } = Array.Empty<string>();
        public static void Save(string file, string task, string install, string version, IEnumerable<string> paths)
        {
            var manifest = new PredownloadFiles244 { TaskId = task, InstallPath = Path.GetFullPath(install), Version = version,
                Files = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray() };
            foreach (string path in manifest.Files) Resolve(install, path);
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(manifest)); File.Move(file + ".tmp", file, true);
        }
        public static string Resolve(string root, string relative)
        {
            string normal = relative.Replace('\\', '/'); var parts = normal.Split('/');
            bool chunk = parts.Length == 2 && parts[0] is "chunk" or "ldiff";
            bool archive = parts.Length == 1 && System.Text.RegularExpressions.Regex.IsMatch(normal, @"\.(zip|7z)(\.\d+)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if ((!chunk && !archive) || parts.Any(p => p.Length == 0 || p is "." or ".." || p.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-'))))
                throw new InvalidDataException("预下载资源清单包含无效路径。");
            string absoluteRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            if (absoluteRoot == Path.TrimEndingDirectorySeparator(Path.GetPathRoot(absoluteRoot))) throw new InvalidDataException("不能清理磁盘根目录。");
            string file = Path.GetFullPath(Path.Combine(absoluteRoot, relative));
            if (!file.StartsWith(absoluteRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("预下载资源超出游戏目录。");
            // Do not follow junctions or symlinks while deleting task resources.
            for (string parent = Path.GetDirectoryName(file); !string.IsNullOrEmpty(parent); parent = Path.GetDirectoryName(parent))
            {
                if (Directory.Exists(parent) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) throw new IOException("预下载资源目录包含链接，无法安全清理。");
                if (parent == Path.GetPathRoot(parent)) break;
            }
            return file;
        }
        public static void Clean(string manifestFile, string task, string install)
        {
            if (!File.Exists(manifestFile)) return;
            var manifest = JsonSerializer.Deserialize<PredownloadFiles244>(File.ReadAllText(manifestFile)) ?? throw new InvalidDataException("预下载清单无效。");
            if (manifest.TaskId != task || !string.Equals(Path.GetFullPath(install), Path.GetFullPath(manifest.InstallPath), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("预下载任务与资源清单不一致。");
            var files = manifest.Files.Select(path => Resolve(install, path)).ToArray();
            foreach (var file in files)
                foreach (string candidate in new[] { file, file + ".tmp" })
                {
                    if (!File.Exists(candidate)) continue;
                    if ((File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0) throw new IOException("预下载文件是链接，无法安全清理。");
                    File.Delete(candidate);
                }
            File.Delete(manifestFile);
        }
    }
}
