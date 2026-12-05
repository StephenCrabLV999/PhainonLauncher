using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Media;

namespace Phainon
{
    internal sealed class WishResult
    {
        private readonly WishArtwork.Item artwork;
        public readonly WishArchive.Pull Pull;
        public int Rank { get; private set; }
        public readonly bool IsNew;
        public readonly int? Interval;
        public readonly int SinceGold;
        public readonly bool? Featured;
        public readonly bool SmallGuarantee;
        private readonly int correctionDraws;

        public WishResult(WishArchive.Pull pull, WishArtwork.Item artwork, bool first, int? interval,
            int sinceGold, bool? featured, bool smallGuarantee, int correctionDraws)
        {
            Pull = pull;
            this.artwork = artwork;
            Rank = pull.Rank != 0 ? pull.Rank : artwork == null ? 0 : artwork.rank;
            IsNew = first;
            Interval = interval;
            SinceGold = sinceGold;
            Featured = featured;
            SmallGuarantee = smallGuarantee;
            this.correctionDraws = correctionDraws;
        }

        public string Item
        {
            get
            {
                if (Pull.Name.Length > 0) return Pull.Name;
                if (artwork != null) return artwork.DisplayName;
                return Pull.ItemId.Length > 0 ? "物品 " + Pull.ItemId : "未记录物品";
            }
        }
        public string ItemKey { get { return artwork != null ? artwork.id : Pull.ItemId.Length > 0
            ? Pull.ItemId : Pull.ItemType + "/" + Pull.Name; } }
        public bool? IsCharacter
        {
            get
            {
                if (artwork != null) return artwork.kind == "character";
                switch (Pull.ItemType.ToUpperInvariant())
                {
                    case "角色": case "CHARACTER": case "キャラクター": case "캐릭터": return true;
                    case "武器": case "WEAPON": case "光锥": case "光錐": case "LIGHT CONE":
                    case "光円錐": case "광추": return false;
                    default: return null;
                }
            }
        }
        public int Draws { get { return Math.Max(1, Pull.ManualDraws) + correctionDraws; } }
        public string Source { get { return correctionDraws > 0 ? "校正 +" + correctionDraws + " 抽"
            : Pull.ManualDraws > 0 ? "手动 · " + Draws + " 抽" : ""; } }
        public string Pool { get { return Pull.PoolName; } }
        public DateTime Time { get { return Pull.Time; } }
        public string RankLabel { get { return Rank == 0 ? "未识别" : Rank + "⭐"; } }
        public string NewLabel { get { return IsNew ? "new" : ""; } }
        public ImageSource Picture { get { return WishArtwork.Shared.Value.Image(artwork); } }
        public SolidColorBrush RankPaint { get { return Rank == 5 ? Gold : Rank == 4 ? Violet : null; } }
        internal static readonly SolidColorBrush Gold = Frozen("#D79538");
        internal static readonly SolidColorBrush Violet = Frozen("#A279E8");

        private static SolidColorBrush Frozen(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        internal static WishResult[] Analyze(Game game, IEnumerable<WishArchive.Pull> pulls, int timezone)
        {
            return Analyze(game, pulls, timezone, CancellationToken.None);
        }

        internal static WishResult[] Analyze(Game game, IEnumerable<WishArchive.Pull> pulls, int timezone, CancellationToken token)
        {
            return Analyze(game, pulls, timezone, token, DateTime.Now);
        }

        internal static WishResult[] Analyze(Game game, IEnumerable<WishArchive.Pull> pulls, int timezone, CancellationToken token, DateTime now)
        {
            token.ThrowIfCancellationRequested();
            var catalog = WishArtwork.Shared.Value;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var since = new Dictionary<string, int>(StringComparer.Ordinal);
            var previousFeatured = new Dictionary<string, bool>(StringComparer.Ordinal);
            var results = new List<WishResult>();
            var history = pulls.ToArray();
            var corrections = history.Where(pull => !string.IsNullOrEmpty(pull.CorrectionAnchor))
                .ToLookup(pull => pull.CorrectionAnchor, StringComparer.Ordinal);
            foreach (var pull in WishArchive.Ordered(history.Where(row => string.IsNullOrEmpty(row.CorrectionAnchor))))
            {
                if ((results.Count & 255) == 0) token.ThrowIfCancellationRequested();
                var entry = catalog.Match(game, pull, now);
                string id = entry == null ? pull.ItemId : entry.id;
                string identity = id.Length > 0 ? "id/" + id : pull.ItemType + "/" + pull.Name;
                bool first = (id.Length > 0 || pull.Name.Length > 0) && seen.Add(identity);
                int rank = pull.Rank != 0 ? pull.Rank : entry == null ? 0 : entry.rank;
                int distance;
                since.TryGetValue(pull.Pool, out distance);
                distance += Math.Max(1, pull.ManualDraws);
                int extra = corrections[pull.Id].Where(row => row.Pool == pull.Pool)
                    .Select(row => Math.Max(0, row.ManualDraws - distance)).DefaultIfEmpty(0).Max();
                distance += extra;
                bool prior;
                bool small = previousFeatured.TryGetValue(pull.Pool, out prior) && prior;
                bool? featured = rank == 5 ? WishBanners.Shared.Value.Featured(game, pull, id, timezone) : null;
                int? interval = rank == 5 ? (int?)(pull.ManualDraws > 0 ? pull.ManualDraws : distance) : null;
                results.Add(new WishResult(pull, entry, first, interval, rank == 5 ? 0 : distance, featured, small, extra));
                if (rank == 5 && featured.HasValue) previousFeatured[pull.Pool] = featured.Value;
                else if (rank == 5 || (rank == 0 && pull.ManualDraws == 0)) previousFeatured.Remove(pull.Pool);
                since[pull.Pool] = rank == 5 ? 0 : distance;
            }
            return results.ToArray();
        }
    }
}
