using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace Phainon
{
    internal sealed class WishBanners
    {
        internal static readonly Lazy<WishBanners> Shared = new Lazy<WishBanners>(Load);
        private static readonly HashSet<string> GenshinStandardGold = new HashSet<string>(StringComparer.Ordinal) {
            "10000003", "10000016", "10000035", "10000041", "10000042", "10000069", "10000079", "10000109",
            "11501", "11502", "12501", "12502", "13502", "13505", "14501", "14502", "15501", "15502"
        };
        // Retain the launch roster even when later limited characters can appear off-banner.
        private static readonly HashSet<string> RailStandardGold = new HashSet<string>(StringComparer.Ordinal) {
            "1003", "1004", "1101", "1104", "1107", "1209", "1211",
            "23000", "23002", "23003", "23004", "23005", "23012", "23013"
        };

        public sealed class Entry
        {
            public string id { get; set; }
            public string pool { get; set; }
            public string start { get; set; }
            public string end { get; set; }
            public bool timezoneStart { get; set; }
            public bool timezoneEnd { get; set; }
            public string[] items { get; set; }
            internal DateTime Start, End;
        }

        public Entry[] genshin { get; set; }
        public Entry[] rail { get; set; }

        private static WishBanners Load()
        {
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Phainon.WishBanners")))
            {
                var data = new JavaScriptSerializer().Deserialize<WishBanners>(reader.ReadToEnd());
                foreach (var entry in data.genshin)
                {
                    entry.Start = DateTime.ParseExact(entry.start, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    entry.End = DateTime.ParseExact(entry.end, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                }
                return data;
            }
        }

        internal static bool HasOdds(Game game, string pool)
        {
            return game.IsRail ? pool == "11" || pool == "12" || pool == "21" || pool == "22"
                : pool == "301" || pool == "302";
        }

        internal static bool IsLimitedPool(Game game, string pool)
        {
            return HasOdds(game, pool) || (!game.IsRail && pool == "500");
        }

        internal static bool IsStandardGold(Game game, WishResult result)
        {
            return (game.IsRail ? RailStandardGold : GenshinStandardGold).Contains(result.ItemKey);
        }

        internal bool? Featured(Game game, WishArchive.Pull pull, string item, int timezone)
        {
            if (!HasOdds(game, pull.Pool)) return null;
            if (pull.ManualFeatured.HasValue) return pull.ManualFeatured;
            if (item.Length == 0) return null;
            if (game.IsRail)
            {
                var banner = rail.FirstOrDefault(entry => entry.id == pull.BannerId);
                return banner == null || banner.items.Length == 0 ? (bool?)null : banner.items.Contains(item);
            }
            var active = genshin.Where(entry => entry.pool == pull.Pool &&
                pull.Time >= entry.Start.AddHours(entry.timezoneStart ? timezone - 8 : 0) &&
                pull.Time < entry.End.AddHours(entry.timezoneEnd ? timezone - 8 : 0)).ToArray();
            return active.Length == 0 ? (bool?)null : active.Any(entry => entry.items.Contains(item));
        }
    }
}
