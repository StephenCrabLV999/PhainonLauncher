using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Phainon
{
    internal static class DeltaUpdate221
    {
        internal sealed class Artifact
        {
            public string BaseVersion { get; set; }
            public string File { get; set; }
            public long Size { get; set; }
            public string SHA256 { get; set; }
            public string BaseFingerprint { get; set; }
        }
        internal sealed class Entry
        {
            public string Path { get; set; }
            public long Size { get; set; }
            public string SHA256 { get; set; }
        }
        internal sealed class Package
        {
            public int Format { get; set; }
            public string Product { get; set; }
            public string BaseVersion { get; set; }
            public string TargetVersion { get; set; }
            public string PreviousFinalVersion { get; set; }
            public string Architecture { get; set; }
            public Entry[] BaseFiles { get; set; }
            public Entry[] TargetFiles { get; set; }
        }
        internal sealed class BuildRequest
        {
            public string BaseDirectory { get; set; }
            public string TargetDirectory { get; set; }
            public string PreviousFinalVersion { get; set; }
            public string PrivateKey { get; set; }
            public string Output { get; set; }
        }
        internal static bool HashValid(string hash) => hash != null && hash.Length == 64 && hash.All(Uri.IsHexDigit);
        internal static bool Allowed(string source, string target, string final)
        {
            var from = GitHubUpdate221.Number(source); var to = GitHubUpdate221.Number(target);
            if (from.Revision != 0 || to.Revision != 0) return false;
            if (from.Major == to.Major && from.Minor == to.Minor && to.Build == from.Build + 1) return true;
            if (string.IsNullOrEmpty(final)) return false;
            var last = GitHubUpdate221.Number(final);
            bool next = to.Major == from.Major && to.Minor == from.Minor + 1 || to.Major == from.Major + 1 && to.Minor == 0;
            return GitHubUpdate221.IsMajor(target) && next && last.Major == from.Major && last.Minor == from.Minor && last.Revision == 0 &&
                (GitHubUpdate221.IsMajor(source) || from == last);
        }
        internal static string FileName(string from, string to) => "PhainonLauncher-" + from + "-to-" + to + "-Delta.zip";
        internal static string Relative(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Contains('\\') || System.IO.Path.IsPathRooted(path) || path.Split('/').Any(part => part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) || path.StartsWith(".phainon-", StringComparison.OrdinalIgnoreCase) || path.StartsWith(".setup-", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("差分包包含无效路径。");
            return path;
        }
        internal static string Owned(string root, string relative)
        {
            Relative(relative); root = System.IO.Path.GetFullPath(root).TrimEnd('\\'); string file = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, relative.Replace('/', '\\')));
            if (!file.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("差分包包含无效路径。");
            UpdatePackage222.NoLinks(file); return file;
        }
        internal static string Hash(string file)
        { using var stream = System.IO.File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(stream)); }
        internal static Entry[] Snapshot(string folder, bool installed)
        {
            UpdatePackage222.NoLinks(folder);
            IEnumerable<string> paths = installed ? InstallerBackend.ManagedFiles(folder).Select(path => path.Replace('\\', '/')) : Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(path => System.IO.Path.GetRelativePath(folder, path).Replace('\\', '/')).Where(path => path != InstallerBackend.Marker);
            return paths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Select(path => { string file = Owned(folder, path); return new Entry { Path = path, Size = new FileInfo(file).Length, SHA256 = Hash(file) }; }).ToArray();
        }
        private static void ValidateEntries(Entry[] entries)
        {
            if (entries == null || entries.Length == 0 || entries.Length > 5000 || entries.GroupBy(entry => entry?.Path, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() != 1)) throw new InvalidDataException("差分包文件清单无效。");
            long total = 0;
            foreach (var entry in entries)
            {
                if (entry == null || entry.Size < 0 || entry.Size > 512L * 1024 * 1024 || (total += entry.Size) > 2L * 1024 * 1024 * 1024 || !HashValid(entry.SHA256)) throw new InvalidDataException("差分包文件清单无效。");
                Relative(entry.Path);
            }
        }
        internal static string Fingerprint(Entry[] entries)
        {
            ValidateEntries(entries);
            string canonical = string.Concat(entries.OrderBy(entry => entry.Path.ToLowerInvariant(), StringComparer.Ordinal).Select(entry => entry.Path.ToLowerInvariant() + "\t" + entry.Size.ToString(CultureInfo.InvariantCulture) + "\t" + entry.SHA256.ToUpperInvariant() + "\n"));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        }
        internal static bool Equal(Entry first, Entry second) => first.Size == second.Size && string.Equals(first.SHA256, second.SHA256, StringComparison.OrdinalIgnoreCase);
        internal static Entry[] Changed(Package package)
        { var previous = package.BaseFiles.ToDictionary(entry => entry.Path, StringComparer.OrdinalIgnoreCase); return package.TargetFiles.Where(entry => !previous.TryGetValue(entry.Path, out var old) || !Equal(old, entry)).ToArray(); }
        private static void SameEnvironment(Package package)
        {
            foreach (string path in new[] { "PhainonLauncher.runtimeconfig.json", "Assets/RuntimePackages22.json" })
            {
                var before = package.BaseFiles.FirstOrDefault(entry => entry.Path == path); var after = package.TargetFiles.FirstOrDefault(entry => entry.Path == path);
                if ((before == null) != (after == null) || before != null && !Equal(before, after)) throw new InvalidDataException("运行环境有变化，请使用完整安装包更新。");
            }
        }
        internal static void ValidateRelease(GitHubUpdate221.Manifest manifest)
        {
            if (manifest.Deltas == null || manifest.Deltas.Length == 0) return;
            if (manifest.Deltas.Length > 2 || manifest.Deltas.Any(delta => delta == null) || manifest.Deltas.GroupBy(delta => GitHubUpdate221.Number(delta.BaseVersion)).Any(group => group.Count() > 1)) throw new InvalidDataException("差分更新来源版本无效。");
            foreach (var delta in manifest.Deltas)
                if (!Allowed(delta.BaseVersion, manifest.Version, manifest.PreviousFinalVersion) || delta.File != FileName(delta.BaseVersion, manifest.Version) || delta.Size <= 0 || delta.Size >= manifest.Size || !HashValid(delta.SHA256) || !HashValid(delta.BaseFingerprint)) throw new InvalidDataException("差分更新来源版本无效。");
        }
        internal static Artifact Select(GitHubUpdate221.Manifest manifest, string installed, string currentVersion)
        {
            var candidate = manifest.Deltas?.SingleOrDefault(delta => GitHubUpdate221.Number(delta.BaseVersion) == GitHubUpdate221.Number(currentVersion));
            if (candidate == null) return null;
            try { return Fingerprint(Snapshot(installed, true)) == candidate.BaseFingerprint ? candidate : null; }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException || error is ArgumentException) { return null; }
        }
        private static byte[] Read(ZipArchiveEntry entry, int maximum)
        {
            if (entry == null || entry.Length > maximum) throw new InvalidDataException("差分包文件清单无效。");
            using var input = entry.Open(); using var output = new MemoryStream(); byte[] buffer = new byte[16384]; int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) > 0) { if (output.Length + count > maximum) throw new InvalidDataException("差分包文件清单无效。"); output.Write(buffer, 0, count); }
            return output.ToArray();
        }
        internal static Package Inspect(string archive, GitHubUpdate221.Source source, GitHubUpdate221.Manifest release, Artifact artifact)
        {
            if (artifact == null || release.Deltas == null || !release.Deltas.Any(delta => delta.File == artifact.File && delta.SHA256 == artifact.SHA256)) throw new InvalidDataException("差分更新来源版本无效。");
            using var zip = ZipFile.OpenRead(archive);
            if (zip.Entries.Count > 5002 || zip.Entries.GroupBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1) || zip.Entries.Any(entry => ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)) throw new InvalidDataException("差分包文件清单无效。");
            byte[] raw = Read(zip.GetEntry("delta.json"), 2 * 1024 * 1024), signature = Read(zip.GetEntry("delta.sig"), 4096);
            using var key = RSA.Create(); key.ImportFromPem(source.PublicKey);
            if (!key.VerifyData(raw, Convert.FromBase64String(Encoding.ASCII.GetString(signature)), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw new InvalidDataException("差分包签名校验失败。");
            var package = JsonSerializer.Deserialize<Package>(raw);
            if (package == null || package.Format != 1 || package.Product != "PhainonLauncher" || package.Architecture != "x64" || package.BaseVersion != artifact.BaseVersion || package.TargetVersion != release.Version || package.PreviousFinalVersion != release.PreviousFinalVersion || !Allowed(package.BaseVersion, package.TargetVersion, package.PreviousFinalVersion)) throw new InvalidDataException("差分更新来源版本无效。");
            ValidateEntries(package.BaseFiles); ValidateEntries(package.TargetFiles);
            SameEnvironment(package);
            if (Fingerprint(package.BaseFiles) != artifact.BaseFingerprint) throw new InvalidDataException("差分包基线校验失败。");
            var changes = Changed(package); var names = new HashSet<string>(changes.Select(entry => "files/" + entry.Path), StringComparer.Ordinal); names.Add("delta.json"); names.Add("delta.sig");
            if (zip.Entries.Count != names.Count || zip.Entries.Any(entry => !names.Contains(entry.FullName))) throw new InvalidDataException("差分包文件清单无效。");
            foreach (var item in changes) if (zip.GetEntry("files/" + item.Path)?.Length != item.Size) throw new InvalidDataException("差分包文件校验失败。");
            foreach (string required in new[] { "PhainonLauncher.exe", "PhainonLauncher.App.exe", "PhainonLauncher.dll", "PhainonLauncher.Uninstall.exe", "resources.pri" })
                if (!package.TargetFiles.Any(entry => entry.Path == required)) throw new InvalidDataException("差分包目标文件不完整。");
            return package;
        }
        internal static void Apply(string archive, string target, string work, GitHubUpdate221.Source source, GitHubUpdate221.Manifest release, Artifact artifact, Action register = null)
        {
            var package = Inspect(archive, source, release, artifact); target = InstallerBackend.InstallPath(target); work = System.IO.Path.GetFullPath(work);
            if (work.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase) || target.StartsWith(work + "\\", StringComparison.OrdinalIgnoreCase) || Directory.Exists(work)) throw new IOException("差分更新临时目录无效。");
            UpdatePackage222.NoLinks(work);
            string ActualVersion() => FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(target, "PhainonLauncher.exe")).ProductVersion;
            if (GitHubUpdate221.Number(ActualVersion()) != GitHubUpdate221.Number(package.BaseVersion) || Fingerprint(Snapshot(target, true)) != artifact.BaseFingerprint) throw new InvalidDataException("安装文件与差分包基线不匹配。");
            var drive = new DriveInfo(System.IO.Path.GetPathRoot(target)); long bytes = package.BaseFiles.Sum(entry => entry.Size) + package.TargetFiles.Sum(entry => entry.Size);
            if (drive.AvailableFreeSpace < bytes * 2 + 64L * 1024 * 1024) throw new IOException("磁盘空间不足，无法安全应用差分更新。");
            string before = System.IO.Path.Combine(work, "before"), incoming = System.IO.Path.Combine(work, "incoming"); Directory.CreateDirectory(before); Directory.CreateDirectory(incoming);
            bool committed = false, recoverable = true;
            try
            {
                foreach (var entry in package.BaseFiles)
                {
                    string original = Owned(target, entry.Path), backup = Owned(before, entry.Path); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backup)); System.IO.File.Copy(original, backup);
                    if (Hash(backup) != entry.SHA256) throw new InvalidDataException("差分包基线校验失败。");
                }
                var changed = new HashSet<string>(Changed(package).Select(entry => entry.Path), StringComparer.OrdinalIgnoreCase);
                using (var zip = ZipFile.OpenRead(archive))
                foreach (var entry in package.TargetFiles)
                {
                    string destination = Owned(incoming, entry.Path); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination));
                    if (changed.Contains(entry.Path)) { using var input = zip.GetEntry("files/" + entry.Path).Open(); using var output = System.IO.File.Create(destination); byte[] buffer = new byte[131072]; long copied = 0; int count; while ((count = input.Read(buffer, 0, buffer.Length)) > 0) { copied += count; if (copied > entry.Size) throw new InvalidDataException("差分包文件校验失败。"); output.Write(buffer, 0, count); } }
                    else System.IO.File.Copy(Owned(before, entry.Path), destination);
                    if (new FileInfo(destination).Length != entry.Size || Hash(destination) != entry.SHA256) throw new InvalidDataException("差分包文件校验失败。");
                }
                if (GitHubUpdate221.Number(FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(incoming, "PhainonLauncher.exe")).ProductVersion) != GitHubUpdate221.Number(package.TargetVersion) || GitHubUpdate221.Number(FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(incoming, "PhainonLauncher.Uninstall.exe")).ProductVersion) != GitHubUpdate221.Number(package.TargetVersion)) throw new InvalidDataException("差分包目标版本不匹配。");
                if (Fingerprint(Snapshot(target, true)) != artifact.BaseFingerprint) throw new InvalidDataException("安装文件与差分包基线不匹配。");
                InstallerBackend.InstallFiles(incoming, target); committed = true;
                if (Fingerprint(Snapshot(target, true)) != Fingerprint(package.TargetFiles)) throw new InvalidDataException("差分更新后校验失败。");
                register?.Invoke();
            }
            catch
            {
                if (committed)
                {
                    recoverable = false; InstallerBackend.InstallFiles(before, target);
                    if (Fingerprint(Snapshot(target, true)) != artifact.BaseFingerprint) throw new IOException("差分回滚未完成，请使用完整安装包恢复。");
                    recoverable = true;
                }
                throw;
            }
            finally { if (recoverable && Directory.Exists(work)) Directory.Delete(work, true); }
        }
        internal static Artifact Build(BuildRequest request, GitHubUpdate221.Source configuration = null)
        {
            string from = FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(request.BaseDirectory, "PhainonLauncher.exe")).ProductVersion;
            string to = FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(request.TargetDirectory, "PhainonLauncher.exe")).ProductVersion;
            if (!Allowed(from, to, request.PreviousFinalVersion)) throw new InvalidOperationException("仅支持相邻补丁，或从大版本首发版及指定最后补丁升级到下一大版本。");
            if (System.IO.Path.GetFileName(request.Output) != FileName(from, to)) throw new InvalidOperationException("差分包文件名与版本不匹配。");
            if (System.IO.File.Exists(request.Output)) throw new IOException("差分包已存在，请使用新输出位置。");
            var package = new Package { Format = 1, Product = "PhainonLauncher", BaseVersion = from, TargetVersion = to, PreviousFinalVersion = request.PreviousFinalVersion, Architecture = "x64", BaseFiles = Snapshot(request.BaseDirectory, false), TargetFiles = Snapshot(request.TargetDirectory, false) };
            SameEnvironment(package);
            byte[] raw = JsonSerializer.SerializeToUtf8Bytes(package);
            using var rsa = RSA.Create(); rsa.ImportFromPem(System.IO.File.ReadAllText(request.PrivateKey));
            using var publicKey = RSA.Create(); publicKey.ImportFromPem((configuration ?? GitHubUpdate221.Configuration()).PublicKey);
            if (!rsa.ExportSubjectPublicKeyInfo().SequenceEqual(publicKey.ExportSubjectPublicKeyInfo())) throw new InvalidOperationException("差分包签名密钥不匹配。");
            byte[] signature = Encoding.ASCII.GetBytes(Convert.ToBase64String(rsa.SignData(raw, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(request.Output)));
            using (var zip = ZipFile.Open(request.Output, ZipArchiveMode.Create))
            {
                using (var stream = zip.CreateEntry("delta.json").Open()) stream.Write(raw);
                using (var stream = zip.CreateEntry("delta.sig").Open()) stream.Write(signature);
                foreach (var entry in Changed(package)) zip.CreateEntryFromFile(Owned(request.TargetDirectory, entry.Path), "files/" + entry.Path, CompressionLevel.SmallestSize);
            }
            return new Artifact { BaseVersion = from, File = System.IO.Path.GetFileName(request.Output), Size = new FileInfo(request.Output).Length, SHA256 = Hash(request.Output), BaseFingerprint = Fingerprint(package.BaseFiles) };
        }
    }
}
