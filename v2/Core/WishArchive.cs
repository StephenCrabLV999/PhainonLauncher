using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Phainon
{
    internal sealed class WishArchive
    {
        internal static readonly string[] PoolTypes = { "301", "302", "500", "200", "100" };
        internal static readonly string[] PoolNames = { "角色活动祈愿", "武器活动祈愿", "集录祈愿", "常驻祈愿", "新手祈愿" };
        internal static readonly string[] WarpTypes = { "11", "12", "21", "22", "1", "2" };
        internal static readonly string[] WarpNames = { "角色活动跃迁", "光锥活动跃迁", "联动角色跃迁", "联动光锥跃迁", "常驻跃迁", "新手跃迁" };
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        private readonly string path;
        private readonly Game game;

        public WishArchive(string path, Game game)
        {
            this.path = path;
            this.game = game;
        }

        internal static string[] Types(Game game) { return game.IsRail ? WarpTypes : PoolTypes; }
        internal static string[] Names(Game game) { return game.IsRail ? WarpNames : PoolNames; }

        internal sealed class Account
        {
            public string Uid { get; set; }
            public int Timezone;
            public string Language;
            public readonly Dictionary<string, Pull> Records = new Dictionary<string, Pull>(StringComparer.Ordinal);

            public override string ToString()
            {
                return "UID " + Uid;
            }
        }

        internal sealed class Pull
        {
            public string Id, Type, BannerId, ItemId, Name, ItemType, Count;
            public int Rank;
            public int ManualDraws;
            public string CorrectionAnchor;
            public bool? ManualFeatured;
            public DateTime Time { get; set; }
            public string Pool { get { return Type == "400" ? "301" : Type; } }
            public string PoolName
            {
                get
                {
                    int index = Array.IndexOf(PoolTypes, Pool);
                    return index >= 0 ? PoolNames[index] : WarpNames[Array.IndexOf(WarpTypes, Pool)];
                }
            }
        }

        public Account[] Load()
        {
            return File.Exists(path) ? Read(path, true) : new Account[0];
        }

        public Account[] Import(string source, out int added)
        {
            return Merge(Read(source, false), out added);
        }

        public Account[] Merge(IEnumerable<Account> incoming, out int added)
        {
            incoming = incoming.Where(account => account.Records.Count > 0).ToArray();
            if (!incoming.Any())
                throw new InvalidDataException("文件中没有可导入的" + game.ShortName + "抽卡记录。");
            var accounts = Load().ToDictionary(account => account.Uid, StringComparer.Ordinal);
            added = 0;
            foreach (Account entry in incoming)
            {
                Account stored;
                if (!accounts.TryGetValue(entry.Uid, out stored))
                {
                    accounts.Add(entry.Uid, entry);
                    added += entry.Records.Count;
                    continue;
                }
                if (stored.Language.Length == 0) stored.Language = entry.Language;
                foreach (Pull record in entry.Records.Values)
                {
                    Pull existing;
                    if (stored.Records.TryGetValue(record.Id, out existing))
                    {
                        if (existing.Pool == record.Pool && (existing.ItemId == record.ItemId ||
                            existing.ItemId.Length == 0 || record.ItemId.Length == 0))
                        {
                            if (existing.ItemId.Length == 0) existing.ItemId = record.ItemId;
                            if (existing.Name.Length == 0) existing.Name = record.Name;
                            if (existing.ItemType.Length == 0) existing.ItemType = record.ItemType;
                            if (existing.Rank == 0) existing.Rank = record.Rank;
                            if (existing.BannerId.Length == 0) existing.BannerId = record.BannerId;
                        }
                        continue;
                    }
                    record.Time = record.Time.AddHours(stored.Timezone - entry.Timezone);
                    stored.Records.Add(record.Id, record);
                    added++;
                }
            }
            var merged = accounts.Values.OrderBy(account => account.Uid, StringComparer.Ordinal).ToArray();
            Save(path, merged);
            return merged;
        }

        public static IOrderedEnumerable<Pull> Ordered(IEnumerable<Pull> records)
        {
            return records.OrderBy(record => record.Time).ThenBy(record => record.Id.Length)
                .ThenBy(record => record.Id, StringComparer.Ordinal);
        }

        public void Export(string destination, IEnumerable<Account> accounts)
        {
            var entries = accounts.ToArray();
            if (entries.Any(account => account.Records.Values.Any(record => record.ItemId.Length == 0)))
                throw new InvalidDataException("部分记录还缺少 UIGF 所需的物品编号。请联网后重新同步，再试导出。");
            if (game.IsRail && entries.Any(account => account.Records.Values.Any(record => record.BannerId.Length == 0)))
                throw new InvalidDataException("部分记录还缺少 UIGF 所需的卡池编号。请同步或导入含卡池编号的备份后再试。");
            Save(destination, entries);
        }

        private void Save(string destination, IEnumerable<Account> accounts)
        {
            var info = new Dictionary<string, object> {
                { "export_timestamp", DateTimeOffset.UtcNow.ToUnixTimeSeconds() },
                { "export_app", "PhainonLauncher" },
                { "export_app_version", Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion },
                { "version", "v4.2" }
            };
            var entries = accounts.Select(account =>
            {
                var entry = new Dictionary<string, object> {
                    { "uid", account.Uid }, { "timezone", account.Timezone },
                    { "list", Ordered(account.Records.Values).Select(ExportPull).ToArray() }
                };
                if (account.Language.Length > 0) entry.Add("lang", account.Language);
                return entry;
            }).ToArray();
            LauncherState.WriteMap(destination, new Dictionary<string, object> {
                { "info", info }, { game.IsRail ? "hkrpg" : "hk4e", entries }
            }, Json);
        }

        private Dictionary<string, object> ExportPull(Pull record)
        {
            var row = new Dictionary<string, object> {
                { "id", record.Id }, { "gacha_type", record.Type },
                { "count", record.Count }, { "time", record.Time.ToString(TimeFormat, Invariant) }
            };
            if (game.IsRail)
            {
                if (record.BannerId.Length > 0) row.Add("gacha_id", record.BannerId);
            }
            else row.Add("uigf_gacha_type", record.Pool);
            if (record.ItemId.Length > 0) row.Add("item_id", record.ItemId);
            if (record.Rank > 0) row.Add("rank_type", record.Rank.ToString(Invariant));
            if (record.Name.Length > 0) row.Add("name", record.Name);
            if (record.ItemType.Length > 0) row.Add("item_type", record.ItemType);
            return row;
        }

        private Account[] Read(string source, bool allowMissingItemIds)
        {
            if (new FileInfo(source).Length > Json.MaxJsonLength * 4L)
                throw new InvalidDataException("UIGF 文件过大，请按 UID 分批导入。");
            Dictionary<string, object> root;
            try { root = Json.DeserializeObject(File.ReadAllText(source)) as Dictionary<string, object>; }
            catch (ArgumentException) { throw new InvalidDataException("文件不是有效的 JSON。"); }
            catch (InvalidOperationException) { throw new InvalidDataException("无法读取 JSON 结构。"); }
            if (root == null) throw new InvalidDataException("文件没有有效的 UIGF 根对象。");
            object entries;
            if (root.TryGetValue(game.IsRail ? "hkrpg" : "hk4e", out entries))
                return Rows(entries).Select(row => ParseAccount(row, row, "timezone", allowMissingItemIds))
                    .Where(account => account.Records.Count > 0).ToArray();
            object info;
            if (root.TryGetValue("info", out info) && root.ContainsKey("list"))
            {
                var legacy = info as Dictionary<string, object>;
                if (legacy != null && (game.IsRail
                    ? Regex.IsMatch(Field(legacy, "srgf_version"), @"^v?1\.0$", RegexOptions.IgnoreCase)
                    : Regex.IsMatch(Field(legacy, "uigf_version"), @"^v?[23]\.\d+$", RegexOptions.IgnoreCase)))
                {
                    var account = ParseAccount(root, legacy, "region_time_zone", allowMissingItemIds);
                    return account.Records.Count == 0 ? new Account[0] : new[] { account };
                }
            }
            throw new InvalidDataException(game.IsRail ? "请选择含星铁记录的 UIGF 4.x 或旧版 SRGF 文件。"
                : "请选择含原神记录的 UIGF 2.x、3.x 或 4.x 文件。");
        }

        private static IEnumerable<Dictionary<string, object>> Rows(object value)
        {
            var list = value as IList;
            if (list == null) throw new InvalidDataException("UIGF 文件中的记录列表格式有误。");
            foreach (object entry in list)
            {
                var row = entry as Dictionary<string, object>;
                if (row == null) throw new InvalidDataException("UIGF 记录必须为 JSON 对象。");
                yield return row;
            }
        }

        private Account ParseAccount(Dictionary<string, object> source, Dictionary<string, object> info,
            string timezoneKey, bool allowMissingItemIds)
        {
            string uid = Number(Field(info, "uid"), "UID");
            int timezone;
            string zone = Field(info, timezoneKey);
            if (zone.Length == 0 && timezoneKey == "region_time_zone")
                timezone = uid[0] == '6' ? -5 : uid[0] == '7' ? 1 : 8;
            else if (!int.TryParse(zone, NumberStyles.Integer, Invariant, out timezone) || timezone < -12 || timezone > 14)
                throw new InvalidDataException("UID " + uid + " 的时区格式有误。");
            var account = new Account { Uid = uid, Timezone = timezone, Language = Field(info, "lang").ToLowerInvariant() };
            object list;
            source.TryGetValue("list", out list);
            int index = 0;
            foreach (var row in Rows(list))
            {
                index++;
                try
                {
                    var record = ParsePull(row, uid, allowMissingItemIds, game);
                    if (!account.Records.ContainsKey(record.Id)) account.Records.Add(record.Id, record);
                }
                catch (InvalidDataException error)
                {
                    throw new InvalidDataException("UID " + uid + " 第 " + index + " 条记录有误。" + error.Message);
                }
            }
            return account;
        }

        internal static Pull ParsePull(Dictionary<string, object> row, string uid, bool allowMissingItemIds, Game game)
        {
            string recordUid = Field(row, "uid");
            if (recordUid.Length > 0 && Number(recordUid, "UID") != uid)
                throw new InvalidDataException("记录与账号的 UID 不一致。");
            string type = Field(row, "gacha_type");
            if (!Types(game).Contains(type) && (game.IsRail || type != "400"))
                throw new InvalidDataException("无法识别该游戏的卡池类型。");
            DateTime time;
            if (!DateTime.TryParseExact(Field(row, "time"), TimeFormat, Invariant, DateTimeStyles.None, out time))
                throw new InvalidDataException("抽取时间格式有误。");
            int rank;
            if (!int.TryParse(Field(row, "rank_type"), NumberStyles.None, Invariant, out rank) || rank < 3 || rank > 5) rank = 0;
            string count = Field(row, "count");
            string itemId = Field(row, "item_id"), name = Field(row, "name");
            string bannerId = game.IsRail ? Field(row, "gacha_id") : "";
            return new Pull {
                Id = Number(Field(row, "id"), "记录编号"), Type = type,
                BannerId = bannerId.Length == 0 ? "" : Number(bannerId, "卡池编号"),
                ItemId = allowMissingItemIds && itemId.Length == 0 && name.Length > 0 ? "" : Number(itemId, "物品编号"),
                Time = time, Rank = rank,
                Count = count.Length == 0 ? "1" : Number(count, "物品数量"),
                Name = name, ItemType = Field(row, "item_type")
            };
        }

        internal static string Number(string input, string label)
        {
            if (!Regex.IsMatch(input, @"^[0-9]{1,19}$"))
                throw new InvalidDataException(label + "缺失或格式有误。");
            string normalized = input.TrimStart('0');
            return normalized.Length > 0 ? normalized : "0";
        }

        internal static string Field(Dictionary<string, object> row, string key)
        {
            object value;
            return row.TryGetValue(key, out value) ? Convert.ToString(value, Invariant) : "";
        }
    }
}
