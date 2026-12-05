using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Phainon
{
    internal static class UpdatePackage222
    {
        internal sealed class Ticket
        {
            public string Version { get; set; }
            public string Channel { get; set; }
            public bool InstallOnStartup { get; set; }
            public bool DeferredForGame { get; set; }
            public string DeltaBaseVersion { get; set; }
        }
        internal sealed record Pending(GitHubUpdate221.Manifest Manifest, string File, Ticket Ticket);
        internal static DeltaUpdate221.Artifact Delta(Pending pending) => string.IsNullOrEmpty(pending.Ticket.DeltaBaseVersion) ? null : pending.Manifest.Deltas?.SingleOrDefault(item => item.BaseVersion == pending.Ticket.DeltaBaseVersion) ?? throw new InvalidDataException("差分更新来源版本无效。");
        internal static string Root(string data) => Path.Combine(data, "Updates");
        internal static string Folder(string data, string version)
        {
            _ = GitHubUpdate221.Number(version); string folder = Path.Combine(Root(data), version);
            NoLinks(folder); Directory.CreateDirectory(folder); return folder;
        }
        internal static void NoLinks(string path)
        {
            for (string item = Path.GetFullPath(path); item != null; item = Path.GetDirectoryName(item))
                if ((File.Exists(item) || Directory.Exists(item)) && (File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0) throw new IOException("更新目录不可为链接。");
        }
        internal static void Atomic(string file, byte[] bytes)
        {
            NoLinks(file); Directory.CreateDirectory(Path.GetDirectoryName(file)); string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, file, true); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        private static byte[] Read(string file, int limit)
        { NoLinks(file); if (new FileInfo(file).Length > limit) throw new InvalidDataException("更新清单过大。"); return File.ReadAllBytes(file); }
        internal static Pending Save(string data, GitHubUpdate221.Manifest manifest, bool deferred, DeltaUpdate221.Artifact delta = null, GitHubUpdate221.Source source = null)
        {
            string folder = Folder(data, manifest.Version), file = Path.Combine(folder, delta?.File ?? manifest.File);
            GitHubUpdate221.VerifyFile(GitHubUpdate221.Transport(manifest, delta), file);
            if (delta != null) DeltaUpdate221.Inspect(file, source ?? GitHubUpdate221.Configuration(), manifest, delta);
            Atomic(Path.Combine(folder, "update.json"), manifest.SignedJson); Atomic(Path.Combine(folder, "update.sig"), manifest.Signature);
            var pending = new Pending(manifest, file, new Ticket { Version = manifest.Version, Channel = manifest.Channel, DeferredForGame = deferred, DeltaBaseVersion = delta?.BaseVersion });
            SaveTicket(data, pending); return pending;
        }
        internal static void SaveTicket(string data, Pending pending) => Atomic(Path.Combine(Root(data), "pending.json"), JsonSerializer.SerializeToUtf8Bytes(pending.Ticket));
        internal static Pending Load(string data, GitHubUpdate221.Source source, string currentVersion)
        {
            string marker = Path.Combine(Root(data), "pending.json"); if (!File.Exists(marker)) return null;
            var ticket = JsonSerializer.Deserialize<Ticket>(Read(marker, 4096));
            if (ticket == null || ticket.Channel is not ("stable" or "preview")) throw new InvalidDataException("待安装更新记录无效。");
            if (GitHubUpdate221.Number(ticket.Version) <= GitHubUpdate221.Number(currentVersion)) return null;
            string folder = Folder(data, ticket.Version);
            var manifest = GitHubUpdate221.Verify(source, Read(Path.Combine(folder, "update.json"), 65536), Read(Path.Combine(folder, "update.sig"), 4096), ticket.Channel);
            if (manifest.Version != ticket.Version) throw new InvalidDataException("待安装更新记录无效。");
            var pending = new Pending(manifest, "", ticket); var delta = Delta(pending);
            if (delta != null && GitHubUpdate221.Number(delta.BaseVersion) != GitHubUpdate221.Number(currentVersion)) throw new InvalidDataException("差分更新来源版本无效。");
            string file = Path.Combine(folder, delta?.File ?? manifest.File); NoLinks(file); GitHubUpdate221.VerifyFile(GitHubUpdate221.Transport(manifest, delta), file);
            if (delta != null) DeltaUpdate221.Inspect(file, source, manifest, delta);
            return new Pending(manifest, file, ticket);
        }
        internal static void Cleanup(string root, string installedVersion)
        {
            if (!Directory.Exists(root)) return; NoLinks(root);
            foreach (string folder in Directory.GetDirectories(root))
            {
                if (!Version.TryParse(Path.GetFileName(folder), out _)) continue;
                if (GitHubUpdate221.Number(Path.GetFileName(folder)) > GitHubUpdate221.Number(installedVersion)) continue;
                NoLinks(folder);
                foreach (string name in new[] { "PhainonLauncher-" + Path.GetFileName(folder) + "-Setup.exe", "PhainonLauncher-" + Path.GetFileName(folder) + "-Setup.exe.part", "update.json", "update.sig" })
                { string file = Path.Combine(folder, name); if (File.Exists(file)) { NoLinks(file); File.Delete(file); } }
                foreach (string file in Directory.GetFiles(folder, "PhainonLauncher-*-to-" + Path.GetFileName(folder) + "-Delta.zip*"))
                { NoLinks(file); if (Path.GetFileName(file).EndsWith("-Delta.zip", StringComparison.Ordinal) || Path.GetFileName(file).EndsWith("-Delta.zip.part", StringComparison.Ordinal)) File.Delete(file); }
                if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            }
            string marker = Path.Combine(root, "pending.json");
            if (File.Exists(marker))
            {
                var ticket = JsonSerializer.Deserialize<Ticket>(Read(marker, 4096));
                if (ticket != null && GitHubUpdate221.Number(ticket.Version) <= GitHubUpdate221.Number(installedVersion)) File.Delete(marker);
            }
        }
    }
}
