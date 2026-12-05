using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;



namespace Phainon
{
    internal sealed class RailWishManual
    {
        private readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        private readonly string path;

        public sealed class Entry
        {
            public int Number { get; set; }
            public string Uid { get; set; }
            public string Pool { get; set; }
            public string ItemId { get; set; }
            public string Name { get; set; }
            public string Kind { get; set; }
            public int Rank { get; set; }
            public int Draws { get; set; }
            public string Timestamp { get; set; }
            public string Period { get; set; }
            public string AnchorId { get; set; }
            public DateTime Time { get { return DateTime.ParseExact(Timestamp, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); } }
            public bool? Featured { get; set; }
            public string Summary { get { return string.IsNullOrEmpty(AnchorId)
                ? Draws + " 抽 · " + (string.IsNullOrEmpty(Name) ? "未出五星" : Name)
                : "校正为 " + Draws + " 抽 · " + Name; } }
            public string PoolName { get { return WishArchive.WarpNames[Array.IndexOf(WishArchive.WarpTypes, Pool)]; } }

            internal WishArchive.Pull ToPull()
            {
                return new WishArchive.Pull {
                    Id = "manual-" + Number.ToString("D10", CultureInfo.InvariantCulture), Type = Pool, BannerId = "",
                    ItemId = ItemId ?? "", Name = Name ?? "", ItemType = Kind ?? "", Rank = Rank,
                    Count = "1", ManualDraws = Draws, ManualFeatured = Featured, CorrectionAnchor = AnchorId,
                    Time = DateTime.SpecifyKind(Time, DateTimeKind.Unspecified)
                };
            }
        }

        internal RailWishManual(string path) { this.path = path; }

        internal Entry[] Load()
        {
            if (!File.Exists(path)) return new Entry[0];
            var root = Json.Deserialize<Dictionary<string, Entry[]>>(File.ReadAllText(path));
            Entry[] entries;
            if (root == null || !root.TryGetValue("records", out entries) || entries == null)
                throw new InvalidDataException("星铁补录文件格式有误。");
            return entries;
        }

        internal void Save(Entry[] entries)
        {
            LauncherState.WriteMap(path, new Dictionary<string, object> { { "records", entries } }, Json);
        }

        internal static int Timezone(string uid)
        {
            return uid[0] == '6' ? -5 : uid[0] == '7' ? 1 : 8;
        }
    }

}
