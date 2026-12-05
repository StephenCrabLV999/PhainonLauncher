using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Authentication;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Phainon
{
    internal static partial class WishSync
    {
        private const string ChinaApi = "public-operation-hk4e.mihoyo.com";
        private const string GlobalApi = "public-operation-hk4e-sg.hoyoverse.com";
        private const string ApiPath = "/gacha_info/api/getGachaLog";
        private const string RailChinaApi = "public-operation-hkrpg.mihoyo.com";
        private const string RailGlobalApi = "public-operation-hkrpg-sg.hoyoverse.com";
        private const string RailApiPath = "/common/hkrpg_gacha_record/api/";
        private const string RailLegacyPath = "/common/gacha_record/api/";
        private const int PageSize = 20;
        private static readonly Regex CacheUrl = new Regex(
            @"https://(?:webstatic\.(?:mihoyo|hoyoverse)\.com|webstatic-sea\.hoyoverse\.com|gs\.hoyoverse\.com|public-operation-(?:hk4e|hkrpg)(?:\.mihoyo|-sg\.hoyoverse)\.com|api-takumi\.(?:mihoyo|miyoushe)\.com|api-os-takumi\.(?:mihoyo|hoyoverse)\.com)/[^\x00-\x20\x7f-\uffff""'<>]{1,8192}",
            RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, int> RegionOffsets = new Dictionary<string, int> {
            { "cn_gf01", 8 }, { "cn_qd01", 8 }, { "os_asia", 8 }, { "os_cht", 8 }, { "os_usa", -5 }, { "os_euro", 1 },
            { "prod_gf_cn", 8 }, { "prod_qd_cn", 8 }, { "prod_official_asia", 8 },
            { "prod_official_cht", 8 }, { "prod_official_usa", -5 }, { "prod_official_euro", 1 }
        };
        private static readonly Dictionary<string, string> DictionaryLanguages = new Dictionary<string, string> {
            { "zh-cn", "chs" }, { "zh-tw", "cht" }, { "ja", "jp" }, { "ko", "kr" },
            { "en", "en" }, { "de", "de" }, { "es", "es" }, { "fr", "fr" }, { "id", "id" },
            { "pt", "pt" }, { "ru", "ru" }, { "th", "th" }, { "vi", "vi" }, { "tr", "tr" }, { "it", "it" }
        };

        internal sealed class Session
        {
            public Game Game;
            public string Query, Host, Language, RailPath, Authorization;
            public int? Timezone;
            public long Timestamp;
            internal DateTime CacheStamp;
            internal long CacheSequence;
        }

        internal static Session FindSession(Game game, string executable, CancellationToken cancellation)
        { return FindSessions(game, executable, cancellation).First(); }

        internal static Session[] FindSessions(Game game, string executable, CancellationToken cancellation)
        {
            if (!File.Exists(executable))
                throw new InvalidDataException("请先在「设置 → 路径设置」保存正确的" + game.ShortName + "游戏路径。");

            string history = game.IsRail ? "跃迁 → 历史记录" : "祈愿 → 历史记录";
            string cacheRoot = Path.Combine(Path.GetDirectoryName(executable),
                Path.GetFileNameWithoutExtension(executable) + "_Data", "webCaches");
            if (!Directory.Exists(cacheRoot))
                throw new InvalidDataException("找不到抽卡缓存。请在游戏里打开「" + history + "」，等待列表载入。");
            var directories = new[] { cacheRoot }.Concat(Directory.EnumerateDirectories(cacheRoot)
                .Where(path => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0).Take(100));
            var files = directories.SelectMany(dir => new[] { Path.Combine(dir, @"Cache\Cache_Data"), Path.Combine(dir, "Cache_Data"), Path.Combine(dir, "Cache") })
                .Where(Directory.Exists)
                .SelectMany(dir => Directory.EnumerateFiles(dir))
                .Where(path => Regex.IsMatch(Path.GetFileName(path), @"^(?:data_[0-3]|f_[0-9a-f]{6,}|[0-9a-f]{16}_[0-9])$", RegexOptions.IgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).Select(path => new FileInfo(path))
                .OrderBy(file => file.Name == "data_2" ? 0 : 1).ThenByDescending(file => file.LastWriteTimeUtc).Take(300).ToArray();

            var sessions = new Dictionary<string, Session>(StringComparer.Ordinal); long sequence = 0;
            int readable = 0, unavailable = 0; long totalScanned = 0;
            foreach (FileInfo file in files)
            {
                cancellation.ThrowIfCancellationRequested();
                try
                {
                    using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                    {
                        if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        char[] block = new char[64 * 1024]; string tail = ""; int read; long scanned = 0;
                        while ((read = reader.Read(block, 0, block.Length)) > 0 && scanned < 256L * 1024 * 1024 && totalScanned < 512L * 1024 * 1024)
                        {
                            cancellation.ThrowIfCancellationRequested();
                            scanned += read; totalScanned += read; string cache = tail + new string(block, 0, read);
                            // Keep binary separators in UTF-8 caches. For UTF-16 ASCII URLs remove
                            // only the alternating zero byte; preserve the remaining terminator.
                            foreach (string decoded in new[] { cache, Regex.Replace(cache, @"(?<=[\x01-\x7f])\x00", "") })
                            foreach (Match match in CacheUrl.Matches(decoded))
                            {
                                Session candidate = ParseSession(game, match.Value);
                                if (candidate != null)
                                {
                                    string identity = candidate.Host + candidate.Query; Session existing;
                                    candidate.CacheStamp = file.LastWriteTimeUtc; candidate.CacheSequence = ++sequence;
                                    if (sessions.TryGetValue(identity, out existing)) { if (existing.CacheStamp <= candidate.CacheStamp) sessions[identity] = candidate; }
                                    else if (sessions.Count < 512) sessions.Add(identity, candidate);
                                }
                            }
                            tail = cache.Substring(Math.Max(0, cache.Length - 16384));
                        }
                        readable++;
                    }
                }
                catch (IOException) { unavailable++; }
                catch (UnauthorizedAccessException) { unavailable++; }
            }
            if (sessions.Count > 0) return sessions.Values.OrderByDescending(session => session.Timestamp > 0 ? DateTimeOffset.FromUnixTimeSeconds(session.Timestamp).UtcDateTime : session.CacheStamp).ThenByDescending(session => session.CacheSequence).ToArray();
            if (readable == 0 && unavailable > 0)
                throw new InvalidDataException("暂时无法读取抽卡缓存。请退出游戏后再试一次。");
            throw new InvalidDataException("未识别到抽卡历史。请重新打开游戏内的「" + history + "」，等列表显示后翻一页，再试同步。");
        }

        internal static Session ParseSession(Game target, string url)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(url) || url.Length > 8192 ||
                !Uri.TryCreate(url.Trim().Replace("&amp;", "&"), UriKind.Absolute, out uri) ||
                uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
            bool chinaPage = uri.Host == "webstatic.mihoyo.com";
            bool globalPage = uri.Host == "webstatic-sea.hoyoverse.com" || uri.Host == "webstatic.hoyoverse.com" || uri.Host == "gs.hoyoverse.com";
            bool china = chinaPage || (target.IsRail
                ? uri.Host == RailChinaApi || uri.Host == "api-takumi.mihoyo.com" || uri.Host == "api-takumi.miyoushe.com"
                : uri.Host == ChinaApi);
            bool global = globalPage || (target.IsRail
                ? uri.Host == RailGlobalApi || uri.Host == "api-os-takumi.hoyoverse.com" || uri.Host == "api-os-takumi.mihoyo.com"
                : uri.Host == GlobalApi);
            if (!china && !global) return null;
            bool isPage = chinaPage || globalPage;
            string railPath = null;
            if (target.IsRail)
            {
                railPath = uri.AbsolutePath.StartsWith(RailLegacyPath, StringComparison.Ordinal) ? RailLegacyPath : RailApiPath;
                if (isPage ? !Regex.IsMatch(uri.AbsolutePath, @"(?:^|/)hkrpg/(?:event|touch)/[a-z0-9/_-]*gacha[a-z0-9/_-]*/index\.html$")
                    : uri.AbsolutePath != railPath + "getGachaLog" && uri.AbsolutePath != railPath + "getLdGachaLog") return null;
            }
            else if (isPage ? !Regex.IsMatch(uri.AbsolutePath, @"(?:^|/)e20190909gacha(?:-[a-z0-9]+)?/index\.html$")
                : uri.AbsolutePath != ApiPath) return null;

            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            string query = uri.Query;
            if (query.Length == 0 && uri.Fragment.IndexOf('?') >= 0) query = uri.Fragment.Substring(uri.Fragment.IndexOf('?'));
            foreach (string pair in query.TrimStart('?').Split('&'))
            {
                int separator = pair.IndexOf('=');
                if (separator <= 0) continue;
                string key = pair.Substring(0, separator);
                if (!Regex.IsMatch(key, @"^[a-z0-9_]+$") || fields.ContainsKey(key)) return null;
                // Some cached webviews leave base64 '+' characters unescaped.
                fields.Add(key, Uri.UnescapeDataString(pair.Substring(separator + 1)));
            }
            string app, game, keyValue, region, language, time;
            int timezone;
            long timestamp = 0;
            if (!fields.TryGetValue("auth_appid", out app) || app != "webview_gacha" ||
                !fields.TryGetValue("authkey", out keyValue) || !Regex.IsMatch(keyValue, @"^[A-Za-z0-9+/_=-]+$") ||
                !fields.TryGetValue("game_biz", out game) || game != ((target.IsRail ? "hkrpg" : "hk4e") + (china ? "_cn" : "_global"))) return null;
            int? offset = null;
            if (fields.TryGetValue("region", out region) && region.Length > 0)
            {
                if (!RegionOffsets.TryGetValue(region, out timezone) || !MatchesRegion(target, china, region)) return null;
                offset = timezone;
            }
            else if (!target.IsRail) return null;
            if (fields.TryGetValue("timestamp", out time) &&
                (!long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out timestamp) ||
                    timestamp <= 0 || timestamp > DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds())) return null;
            if (!fields.TryGetValue("lang", out language) || !Regex.IsMatch(language, @"^[a-zA-Z]{2}(?:-[a-zA-Z]{2})?$"))
                fields["lang"] = language = "zh-cn";
            string[] paging = { "gacha_type", "page", "size", "end_id", "begin_id", "decide_item_id_list" };
            string[] railFields = { "authkey", "authkey_ver", "sign_type", "game_biz", "lang", "auth_appid", "region" };
            return new Session { Game = target, Host = target.IsRail ? (china ? RailChinaApi : RailGlobalApi) : (china ? ChinaApi : GlobalApi),
                Language = language.ToLowerInvariant(), RailPath = railPath, Authorization = keyValue,
                Timezone = offset, Timestamp = timestamp,
                Query = string.Join("&", fields.Where(pair => target.IsRail ? railFields.Contains(pair.Key) : !paging.Contains(pair.Key))
                    .Select(pair => pair.Key + "=" + Uri.EscapeDataString(pair.Value))) };
        }

        private static bool MatchesRegion(Game game, bool china, string region)
        {
            if (game.IsRail) return china ? region == "prod_gf_cn" || region == "prod_qd_cn"
                : region.StartsWith("prod_official_", StringComparison.Ordinal);
            return region.StartsWith(china ? "cn_" : "os_", StringComparison.Ordinal);
        }

        internal static async Task<WishArchive.Account> Fetch(Game game, string executable, IProgress<string> progress,
            CancellationToken cancellation, string link = null)
        {
            progress.Report(link == null ? "正在识别" + game.ShortName + "抽卡缓存…" : "正在验证官方抽卡历史链接…");
            using (var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false,
                SslProtocols = SslProtocols.Tls12,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate })
            using (var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 1024 * 1024 })
            {
                try
                {
                    Session session;
                    if (link != null) session = ParseSession(game, link);
                    else if (game.IsRail)
                    {
                        var candidates = await Task.Run(() => FindRailRequests(executable, cancellation), cancellation).ConfigureAwait(false);
                        session = await ValidateRailRequests(client, candidates, progress, cancellation).ConfigureAwait(false);
                    }
                    else
                    {
                        var candidates = await Task.Run(() => FindSessions(game, executable, cancellation), cancellation).ConfigureAwait(false);
                        session = null;
                        foreach (var candidate in candidates.Take(8))
                        {
                            cancellation.ThrowIfCancellationRequested();
                            try { await FetchPage(client, "https://" + candidate.Host + ApiPath + "?" + candidate.Query + "&gacha_type=301&page=1&size=1&end_id=0", cancellation).ConfigureAwait(false); session = candidate; break; }
                            catch (WishAuthorizationException) { }
                        }
                        if (session == null) throw new WishAuthorizationException();
                    }
                    if (session == null) throw new InvalidDataException("这不是可用的官方抽卡历史链接。");
                    return await FetchRecords(client, session, progress, cancellation).ConfigureAwait(false);
                }
                catch (WishAuthorizationException)
                {
                    throw new InvalidDataException(game.IsRail
                        ? "星铁跃迁授权已失效。请重新进入「跃迁 → 查看详情 → 历史记录」，多翻几页，完全退出游戏后再同步。"
                        : "服务器拒绝了祈愿授权。请用当前账号重新打开游戏内的历史记录，再试同步。");
                }
            }
        }

        private sealed class WishAuthorizationException : Exception { }

        internal static async Task<WishArchive.Account> FetchRecords(HttpClient client, Session session,
            IProgress<string> progress, CancellationToken cancellation)
        {
            WishArchive.Account account = null;
            var types = WishArchive.Types(session.Game);
            var names = WishArchive.Names(session.Game);
            for (int pool = 0; pool < types.Length; pool++)
            {
                string type = types[pool], endId = "0";
                string apiPath = session.Game.IsRail
                    ? session.RailPath + (type == "21" || type == "22" ? "getLdGachaLog" : "getGachaLog") : ApiPath;
                for (int page = 1; ; page++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    progress.Report("正在同步" + names[pool] + " · 第 " + page + " 页…");
                    string endpoint = "https://" + session.Host + apiPath + "?" + session.Query +
                        "&gacha_type=" + type + "&page=" + page.ToString(CultureInfo.InvariantCulture) +
                        "&size=" + PageSize + "&end_id=" + endId;
                    var result = await FetchPage(client, endpoint, cancellation).ConfigureAwait(false);
                    var rows = (IList)result["list"];
                    if (rows.Count == 0) break;
                    if (rows.Count > PageSize || page > 5000)
                        throw new InvalidDataException("祈愿接口返回的分页异常，请稍后重试。");
                    foreach (object entry in rows)
                    {
                        var row = entry as Dictionary<string, object>;
                        if (row == null) throw new InvalidDataException("祈愿接口返回了无法识别的记录。");
                        string uid = WishArchive.Number(WishArchive.Field(row, "uid"), "UID");
                        if (account == null)
                            account = new WishArchive.Account { Uid = uid,
                                Timezone = session.Game.IsRail ? RailTimezone(result, session, uid) : session.Timezone.Value,
                                Language = session.Language };
                        var record = WishArchive.ParsePull(row, account.Uid, true, session.Game);
                        if (record.Pool != type)
                            throw new InvalidDataException("祈愿接口返回的卡池类型与查询不一致。请刷新游戏内的历史记录后重试。");
                        if (!account.Records.ContainsKey(record.Id)) account.Records.Add(record.Id, record);
                    }
                    string next = WishArchive.Number(WishArchive.Field((Dictionary<string, object>)rows[rows.Count - 1], "id"), "记录编号");
                    if (endId != "0" && (next.Length > endId.Length ||
                        (next.Length == endId.Length && string.CompareOrdinal(next, endId) >= 0)))
                        throw new InvalidDataException("祈愿接口重复返回同一段记录。请刷新游戏内的历史记录后重试。");
                    endId = next;
                    await Task.Delay(450, cancellation).ConfigureAwait(false);
                }
                if (pool + 1 < types.Length)
                    await Task.Delay(450, cancellation).ConfigureAwait(false);
            }
            if (account != null)
                await FillItemIds(client, account, session.Game, progress, cancellation).ConfigureAwait(false);
            return account;
        }

        private static async Task<Dictionary<string, object>> FetchPage(HttpClient client, string endpoint, CancellationToken cancellation)
        {
            for (int attempt = 0; ; attempt++)
            {
                bool limited = false;
                try
                {
                    using (var response = await client.GetAsync(endpoint, cancellation).ConfigureAwait(false))
                    {
                        limited = (int)response.StatusCode == 429;
                        if (!limited && (int)response.StatusCode < 500)
                        {
                            if (!response.IsSuccessStatusCode)
                                throw new InvalidDataException("抽卡接口暂时不可用（HTTP " + (int)response.StatusCode + "）。");
                            var root = ReadObject(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                            string code = WishArchive.Field(root, "retcode"), message = WishArchive.Field(root, "message");
                            if (code == "0")
                            {
                                object data, list;
                                root.TryGetValue("data", out data);
                                var page = data as Dictionary<string, object>;
                                if (page == null || !page.TryGetValue("list", out list) || !(list is IList))
                                    throw new InvalidDataException("抽卡接口返回的记录列表格式有误。");
                                return page;
                            }
                            limited = code == "-110" || message.IndexOf("visit too frequently", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (!limited && (code == "-101" || code == "-100" || code == "-111" ||
                                message.IndexOf("authkey", StringComparison.OrdinalIgnoreCase) >= 0))
                                throw new WishAuthorizationException();
                            if (!limited) throw new InvalidDataException("抽卡接口拒绝了请求。请刷新游戏内的历史记录后重试。");
                        }
                    }
                }
                catch (HttpRequestException) { }
                catch (OperationCanceledException) { cancellation.ThrowIfCancellationRequested(); }
                if (attempt == 2)
                    throw new InvalidDataException(limited ? "同步请求过于频繁，请稍后再试。" : "连接抽卡接口失败，请检查网络后重试。");
                await Task.Delay(5000, cancellation).ConfigureAwait(false);
            }
        }

        private static async Task FillItemIds(HttpClient client, WishArchive.Account account, Game game,
            IProgress<string> progress, CancellationToken cancellation)
        {
            var missing = account.Records.Values.Where(record => record.ItemId.Length == 0).ToArray();
            if (missing.Length == 0) return;
            string language;
            if (!DictionaryLanguages.TryGetValue(account.Language, out language) &&
                !DictionaryLanguages.TryGetValue(account.Language.Split('-')[0], out language)) return;
            progress.Report("正在补全 UIGF 物品编号…");
            try
            {
                using (var response = await client.GetAsync("https://api.uigf.org/dict/" +
                    (game.IsRail ? "starrail/" : "genshin/") + language + ".json",
                    cancellation).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode) return;
                    var items = ReadObject(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    foreach (var entry in missing)
                    {
                        string id = WishArchive.Field(items, entry.Name);
                        if (Regex.IsMatch(id, @"^[1-9][0-9]{0,18}$")) entry.ItemId = id;
                    }
                }
            }
            catch (HttpRequestException) { }
            catch (InvalidDataException) { }
            catch (OperationCanceledException) { cancellation.ThrowIfCancellationRequested(); }
        }

        private static Dictionary<string, object> ReadObject(string json)
        {
            try
            {
                var result = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (result != null) return result;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            throw new InvalidDataException("服务器返回了无法读取的数据。");
        }
    }
}
