using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static partial class WishSync
    {
        internal sealed class RailRequest
        {
            public string Url;
            public Session Session;
        }

        private static IEnumerable<string> RailDataDirectories(string executable, string localLow)
        {
            const string prefix = "[Subsystems] Discovering subsystems at path ";
            string[] clients = { @"miHoYo\崩坏：星穹铁道", @"Cognosphere\Star Rail" };
            var logs = clients.SelectMany(client => new[] { "Player.log", "Player-prev.log" }
                .Select(name => new FileInfo(Path.Combine(localLow, client, name)))).Where(file => file.Exists)
                .OrderByDescending(file => file.LastWriteTimeUtc);
            foreach (var log in logs)
            {
                string dataDirectory = null;
                try
                {
                    using (var stream = new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                    {
                        for (int i = 0; i < 10 && !reader.EndOfStream; i++)
                        {
                            string line = reader.ReadLine();
                            if (!line.StartsWith(prefix, StringComparison.Ordinal)) continue;
                            string location = line.Substring(prefix.Length).Trim().Replace('/', Path.DirectorySeparatorChar);
                            if (Path.IsPathRooted(location) && Path.GetFileName(location) == "UnitySubsystems")
                                dataDirectory = Path.GetDirectoryName(location);
                            break;
                        }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
                if (dataDirectory != null && string.Equals(Path.GetFileName(dataDirectory), "StarRail_Data", StringComparison.OrdinalIgnoreCase))
                    yield return dataDirectory;
            }
            if (File.Exists(executable)) yield return Path.Combine(Path.GetDirectoryName(executable), "StarRail_Data");
        }

        private static string RailCachePath(string dataDirectory)
        {
            const string tail = @"Cache\Cache_Data\data_2";
            string root = Path.Combine(dataDirectory, "webCaches");
            if (!Directory.Exists(root)) return null;
            Version version;
            string versioned = Directory.EnumerateDirectories(root)
                .Select(path => new { Path = Path.Combine(path, tail),
                    Version = Version.TryParse(Path.GetFileName(path), out version) ? version : null })
                .Where(item => item.Version != null && File.Exists(item.Path))
                .OrderByDescending(item => item.Version).Select(item => item.Path).FirstOrDefault();
            string flat = Path.Combine(root, tail);
            return versioned ?? (File.Exists(flat) ? flat : null);
        }

        internal static RailRequest[] FindRailRequests(string executable, CancellationToken cancellation, string localLow = null)
        {
            localLow = localLow ?? Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "..", "LocalLow"));
            bool foundCache = false;
            foreach (string directory in RailDataDirectories(executable, localLow).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cancellation.ThrowIfCancellationRequested();
                string file = RailCachePath(directory);
                if (file == null) continue;
                foundCache = true;
                string snapshot;
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    if (stream.Length > 32 * 1024 * 1024) continue;
                    snapshot = reader.ReadToEnd();
                }
                var requests = RailRequests(snapshot).ToArray();
                if (requests.Length > 0) return requests;
            }
            throw new InvalidDataException((foundCache ? "星铁缓存里没有跃迁历史请求。" : "找不到星铁跃迁缓存。") +
                "请进入「跃迁 → 查看详情 → 历史记录」，多翻几页，完全退出游戏后再同步。");
        }

        private static IEnumerable<RailRequest> RailRequests(string snapshot)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string part in snapshot.Split(new[] { "1/0/" }, StringSplitOptions.None).Reverse())
            {
                if (!part.StartsWith("https://", StringComparison.Ordinal)) continue;
                int end = part.IndexOf('\0');
                string url = end < 0 ? part : part.Substring(0, end);
                Uri uri;
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                    !uri.AbsolutePath.EndsWith("/getGachaLog", StringComparison.Ordinal)) continue;
                var session = ParseSession(Game.Rail, url);
                if (session != null && seen.Add(uri.Host + uri.AbsolutePath + "/" + session.Authorization))
                    yield return new RailRequest { Url = url, Session = session };
            }
        }

        internal static async Task<Session> ValidateRailRequests(HttpClient client, RailRequest[] requests,
            IProgress<string> progress, CancellationToken cancellation)
        {
            foreach (var request in requests)
            {
                cancellation.ThrowIfCancellationRequested();
                progress.Report("正在验证星铁跃迁历史授权…");
                try
                {
                    var response = await FetchPage(client, request.Url, cancellation).ConfigureAwait(false);
                    int timezone;
                    if (TryRailTimezone(response, out timezone)) request.Session.Timezone = timezone;
                    return request.Session;
                }
                catch (WishAuthorizationException) { }
                await Task.Delay(350, cancellation).ConfigureAwait(false);
            }
            throw new WishAuthorizationException();
        }

        private static bool TryRailTimezone(Dictionary<string, object> response, out int offset)
        {
            if (int.TryParse(WishArchive.Field(response, "region_time_zone"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out offset) && offset >= -12 && offset <= 14) return true;
            return RegionOffsets.TryGetValue(WishArchive.Field(response, "region"), out offset);
        }

        private static int RailTimezone(Dictionary<string, object> response, Session session, string uid)
        {
            int offset;
            if (TryRailTimezone(response, out offset)) return offset;
            return session.Timezone ?? (uid[0] == '6' ? -5 : uid[0] == '7' ? 1 : 8);
        }
    }
}
