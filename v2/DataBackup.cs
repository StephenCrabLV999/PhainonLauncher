using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Phainon
{
    internal static class DataBackup
    {
        private static readonly string[] DataNames = { "launcher.json", "fps_config.json", "genshin-wishes.json", "star-rail-wishes.json", "star-rail-manual-wishes.json", "play-time.json", "launcher-custom.png", "launcher-custom.ico", "redemption-profiles.json" };
        private static readonly object Gate = new();
        internal sealed class FileEntry { public string Name { get; set; } public long Size { get; set; } public string SHA256 { get; set; } }
        internal sealed class Manifest { public int Format { get; set; } public string Version { get; set; } public DateTime CreatedUtc { get; set; } public FileEntry[] Files { get; set; } }
        private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        private static JsonDocument ParseJson(byte[] bytes) => JsonDocument.Parse(bytes.AsMemory(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0));
        private static bool Managed(string name) => name == Path.GetFileName(name) && (DataNames.Contains(name, StringComparer.OrdinalIgnoreCase) || name.StartsWith("wallpaper-", StringComparison.Ordinal) && new[] { ".jpg", ".png", ".jpeg" }.Contains(Path.GetExtension(name).ToLowerInvariant()));
        internal static string BackupFolder(LauncherState state, string data) => string.IsNullOrWhiteSpace(state.BackupDirectory) ? Path.Combine(data, "Backups", "automatic") : state.BackupDirectory;
        internal static void Export(string data, string destination)
        {
            lock (Gate)
            {
                var entries = new List<FileEntry>(); string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
                    {
                        foreach (string file in Directory.EnumerateFiles(data).Where(file => Managed(Path.GetFileName(file))).OrderBy(Path.GetFileName))
                        {
                            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new IOException("备份文件不可为链接。");
                            byte[] bytes = File.ReadAllBytes(file);
                            if (Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase)) { using var check = ParseJson(bytes); }
                            string name = Path.GetFileName(file); var entry = zip.CreateEntry("data/" + name, CompressionLevel.Optimal);
                            using (var output = entry.Open()) output.Write(bytes);
                            entries.Add(new FileEntry { Name = name, Size = bytes.LongLength, SHA256 = Hash(bytes) });
                        }
                        var manifest = zip.CreateEntry("manifest.json"); using var stream = manifest.Open(); JsonSerializer.Serialize(stream, new Manifest { Format = 1, Version = App.Version, CreatedUtc = DateTime.UtcNow, Files = entries.ToArray() });
                    }
                    File.Move(temporary, destination, true);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
        }
        private static (Manifest Manifest, Dictionary<string, byte[]> Files) Read(string source)
        {
            using var zip = ZipFile.OpenRead(source);
            if (zip.Entries.Count > 2000 || zip.Entries.GroupBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1)) throw new InvalidDataException("备份文件清单无效。");
            var header = zip.GetEntry("manifest.json"); if (header == null || header.Length > 1024 * 1024) throw new InvalidDataException("不是有效的启动器备份。");
            Manifest manifest; using (var stream = header.Open()) manifest = JsonSerializer.Deserialize<Manifest>(stream);
            if (manifest == null || manifest.Format != 1 || manifest.Files == null || manifest.Files.Length == 0 || manifest.Files.Length > 1000) throw new InvalidDataException("备份版本不兼容或没有数据。");
            var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); long total = 0;
            foreach (var file in manifest.Files)
            {
                if (file == null || string.IsNullOrEmpty(file.Name) || !Managed(file.Name) || file.Name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || file.Size < 0 || file.Size > 128 * 1024 * 1024 || (total += file.Size) > 512 * 1024 * 1024) throw new InvalidDataException("备份包含无效路径或过大的文件。");
                var entry = zip.GetEntry("data/" + file.Name);
                if (entry == null || entry.Length != file.Size || result.ContainsKey(file.Name)) throw new InvalidDataException("备份缺少文件或包含重复数据。");
                using var stream = entry.Open(); using var output = new MemoryStream(); byte[] buffer = new byte[65536]; int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) != 0) { if (output.Length + read > file.Size) throw new InvalidDataException("备份解压大小无效。"); output.Write(buffer, 0, read); }
                byte[] bytes = output.ToArray(); if (bytes.LongLength != file.Size || Hash(bytes) != file.SHA256) throw new InvalidDataException("备份校验失败。");
                if (Path.GetExtension(file.Name).Equals(".json", StringComparison.OrdinalIgnoreCase)) { using var json = ParseJson(bytes); if (json.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("备份数据格式无效。"); }
                result.Add(file.Name, bytes);
            }
            if (zip.Entries.Count != result.Count + 1) throw new InvalidDataException("备份包含清单以外的文件。");
            return (manifest, result);
        }
        internal static Manifest Inspect(string source) => Read(source).Manifest;
        internal static void Restore(string data, string source, bool merge, bool keepLocalPaths)
        {
            lock (Gate)
            {
                var backup = Read(source); string stage = Path.Combine(data, ".restore-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage);
                string recovery = Path.Combine(data, "Backups", "before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6] + ".phainonbackup"); Directory.CreateDirectory(Path.GetDirectoryName(recovery)); Export(data, recovery);
                var oldFiles = Directory.EnumerateFiles(data).Where(file => Managed(Path.GetFileName(file))).ToDictionary(Path.GetFileName, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var file in oldFiles) File.WriteAllBytes(Path.Combine(stage, file.Key), file.Value);
                    if (merge) MergeRecords(stage, backup.Files);
                    else foreach (var file in backup.Files) File.WriteAllBytes(Path.Combine(stage, file.Key), file.Value);
                    if (keepLocalPaths && File.Exists(Path.Combine(stage, "launcher.json")))
                    {
                        var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(Path.Combine(stage, "launcher.json")));
                        var old = oldFiles.TryGetValue("launcher.json", out var json) ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(System.Text.Encoding.UTF8.GetString(json).TrimStart('\uFEFF')) : new();
                        foreach (string key in Game.All.Select(g => g.PathKey).Concat(new[] { "CacheDirectory", "BackupDirectory" })) { if (old.TryGetValue(key, out var value)) values[key] = value; else values.Remove(key); }
                        File.WriteAllText(Path.Combine(stage, "launcher.json"), JsonSerializer.Serialize(values));
                    }
                    // External resources are addressed by owned relative names; never restore an absolute archive path.
                    foreach (string file in Directory.EnumerateFiles(stage)) File.Move(file, Path.Combine(data, Path.GetFileName(file)), true);
                }
                catch
                {
                    foreach (string file in Directory.EnumerateFiles(data).Where(file => Managed(Path.GetFileName(file)))) if (!oldFiles.ContainsKey(Path.GetFileName(file))) File.Delete(file);
                    foreach (var file in oldFiles) File.WriteAllBytes(Path.Combine(data, file.Key), file.Value);
                    throw;
                }
                finally { foreach (string file in Directory.EnumerateFiles(stage)) File.Delete(file); Directory.Delete(stage); }
            }
        }
        private static void MergeRecords(string stage, Dictionary<string, byte[]> incoming)
        {
            foreach (var game in Game.PluginGames)
            {
                string name = game.IsRail ? "star-rail-wishes.json" : "genshin-wishes.json";
                if (!incoming.TryGetValue(name, out var data)) continue;
                string input = Path.Combine(stage, ".incoming-" + name); File.WriteAllBytes(input, data);
                try { var source = new WishArchive(input, game).Load(); new WishArchive(Path.Combine(stage, name), game).Merge(source, out _); }
                finally { File.Delete(input); }
            }
            if (incoming.TryGetValue("star-rail-manual-wishes.json", out var manual))
            {
                string file = Path.Combine(stage, "star-rail-manual-wishes.json"), input = Path.Combine(stage, ".incoming-manual.json"); File.WriteAllBytes(input, manual);
                try
                {
                    var records = new RailWishManual(file).Load().ToList(); int number = records.Count == 0 ? 0 : records.Max(e => e.Number);
                    string Identity(RailWishManual.Entry e) => JsonSerializer.Serialize(new { e.Uid, e.Pool, e.ItemId, e.Name, e.Kind, e.Rank, e.Draws, e.Timestamp, e.Period, e.AnchorId, e.Featured });
                    var identities = records.Select(Identity).ToHashSet(); foreach (var row in new RailWishManual(input).Load()) if (identities.Add(Identity(row))) { row.Number = ++number; records.Add(row); }
                    new RailWishManual(file).Save(records.ToArray());
                }
                finally { File.Delete(input); }
            }
            if (incoming.TryGetValue("play-time.json", out var timing))
            {
                string file = Path.Combine(stage, "play-time.json");
                var serializer = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
                var records = File.Exists(file) ? serializer.Deserialize<Dictionary<string, PlayTime.Session[]>>(File.ReadAllText(file))["sessions"].ToList() : new List<PlayTime.Session>();
                records.AddRange(serializer.Deserialize<Dictionary<string, PlayTime.Session[]>>(System.Text.Encoding.UTF8.GetString(timing).TrimStart('\uFEFF'))["sessions"]);
                var combined = records.GroupBy(e => e.GameKey + "|" + e.Started + "|" + string.Join(",", e.Processes.OrderBy(p => p))).Select(group =>
                {
                    var row = group.First(); var spans = new List<PlayTime.Span>(); foreach (var span in group.SelectMany(e => e.Spans).OrderBy(s => s.Start))
                    { if (spans.Count > 0 && span.Start <= spans[^1].End) spans[^1].End = Math.Max(spans[^1].End, span.End); else spans.Add(new PlayTime.Span { Start = span.Start, End = span.End }); }
                    return new PlayTime.Session { GameKey = row.GameKey, Started = row.Started, Processes = row.Processes, Spans = spans };
                }).ToArray(); File.WriteAllText(file, serializer.Serialize(new Dictionary<string, object> { { "sessions", combined } }));
            }
            if(incoming.TryGetValue("redemption-profiles.json",out var redemption))
            {
                var local=RedemptionCodes241.Preferences.Load(stage);var added=JsonSerializer.Deserialize<RedemptionCodes241.Preferences>(System.Text.Encoding.UTF8.GetString(redemption).TrimStart('\uFEFF'));
                foreach(var pair in added.Used??new())if(pair.Value)local.Used[pair.Key]=true;
                foreach(var pair in added.Profiles??new())local.Profiles.TryAdd(pair.Key,pair.Value);
                foreach(var pair in added.Regions??new())local.Regions.TryAdd(pair.Key,pair.Value);
                local.Save(stage);
            }
            // Merge preserves current preferences; missing preferences can be restored from the backup.
            foreach (var file in incoming) if (!File.Exists(Path.Combine(stage, file.Key))) File.WriteAllBytes(Path.Combine(stage, file.Key), file.Value);
        }
        internal static void Automatic(LauncherState state, string data)
        {
            if (!state.AutomaticBackups || !File.Exists(Path.Combine(data, "launcher.json"))) return;
            string folder = AppStorage.ValidateDirectory(BackupFolder(state, data)); string name = "Phainon-auto-" + DateTime.Now.ToString("yyyy-MM-dd") + ".phainonbackup";
            if (!File.Exists(Path.Combine(folder, name))) Export(data, Path.Combine(folder, name));
            foreach (string file in Directory.EnumerateFiles(folder, "Phainon-auto-*.phainonbackup").OrderByDescending(Path.GetFileName).Skip(state.BackupRetention)) File.Delete(file);
        }
    }
}
