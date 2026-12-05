using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Phainon
{
    internal static class VersionCalendar23
    {
        internal static readonly TimeSpan Zone = TimeSpan.FromHours(8);
        internal static DateTimeOffset Now => DateTimeOffset.UtcNow.ToOffset(Zone);
        internal sealed record Rules(Game Game, string Seed, DateTime Date, int LowerDays, int LaunchYear, int Month, int Day, string Last = null);
        internal static readonly Rules[] Games = {
            new(Game.Genshin, "7.3", new DateTime(2026, 12, 16), 20, 2020, 9, 28),
            new(Game.Rail, "4.8", new DateTime(2026, 12, 23), 21, 2023, 4, 26),
            new(Game.Zenless, "3.4", new DateTime(2026, 12, 2), 21, 2024, 7, 4, "3.7")
        };
        internal sealed class Correction
        {
            public string Game { get; set; }
            public string Version { get; set; }
            public string Upper { get; set; }
            public string Lower { get; set; }
        }
        internal sealed class Period
        {
            internal string Version;
            internal DateTimeOffset Upper, Lower, End;
            internal bool Corrected, Shifted;
            internal DateTimeOffset At(int phase) => phase == 0 ? Upper : Lower;
        }
        internal static Rules For(Game game) => Games.Single(r => r.Game == game);
        internal static string Shift(string version, int offset)
        {
            var n = Version.Parse(version); int index = n.Major * 9 + n.Minor + offset;
            return index / 9 + "." + index % 9;
        }
        internal static DateTimeOffset Time(DateTime date, int hour = 0, int minute = 0) => new(DateTime.SpecifyKind(date.Date.AddHours(hour).AddMinutes(minute), DateTimeKind.Unspecified), Zone);
        internal static string Stored(DateTimeOffset value) => value.ToOffset(Zone).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
        private static DateTimeOffset Parse(string value)
        {
            if (!DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) throw new ArgumentException("请输入有效的日期和时间。");
            return new DateTimeOffset(DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified), Zone);
        }
        internal static Period[] Generate(Game game, DateTimeOffset now, IEnumerable<Correction> corrections)
        {
            var rules = For(game); var list = new List<Period>(); now = now.ToOffset(Zone);
            var edits = corrections.Where(c => c != null && c.Game == game.Id).GroupBy(c => c.Version).ToDictionary(g => g.Key, g => g.Last());
            int carriedDays = 0;
            // Includes the running version before a future seed and over two years of upcoming versions.
            int horizon = Math.Max(26, (int)Math.Ceiling((now.Date.AddYears(2) - rules.Date).TotalDays / 42) + 4);
            for (int i = rules.Last == null ? -1 : 0; i < horizon; i++)
            {
                string version = Shift(rules.Seed, i);
                if (rules.Last != null && Version.Parse(version) > Version.Parse(rules.Last)) break;
                DateTime expected = rules.Date.AddDays(i * 42 + carriedDays);
                var upper = Time(expected, 11); edits.TryGetValue(version, out var edit);
                bool shifted = carriedDays != 0;
                if (edit != null && !string.IsNullOrEmpty(edit.Upper))
                { upper = Parse(edit.Upper); carriedDays += (upper.Date - expected.Date).Days; }
                var lower = edit != null && !string.IsNullOrEmpty(edit.Lower) ? Parse(edit.Lower) : Time(upper.Date.AddDays(rules.LowerDays), game == Game.Genshin ? 18 : 12);
                if (game == Game.Zenless && version == "3.4" && string.IsNullOrEmpty(edit?.Lower)) lower = Time(new DateTime(2027, 1, 1), 12);
                if (lower <= upper || lower >= upper.AddDays(42)) throw new ArgumentException("下半开启时间必须晚于上半，且位于同一版本内。");
                list.Add(new Period { Version = version, Upper = upper, Lower = lower, End = upper.AddDays(42), Corrected = edit != null, Shifted = shifted });
            }
            for (int i = 0; i + 1 < list.Count; i++)
            { list[i].End = list[i + 1].Upper; if (list[i].Lower >= list[i].End) throw new ArgumentException("校正后的时间与相邻版本冲突。"); }
            return rules.Last != null ? list.ToArray() : list.Where(p => p.Upper.Date <= now.Date.AddYears(2) && p.End > now.AddDays(-42)).ToArray();
        }
        internal static (DateTimeOffset Date, int Number, bool Today) Anniversary(Game game, DateTimeOffset now)
        {
            var r = For(game); now = now.ToOffset(Zone); var date = Time(new DateTime(now.Year, r.Month, r.Day));
            if (date.Date < now.Date) date = date.AddYears(1);
            return (date, date.Year - r.LaunchYear, date.Date == now.Date);
        }
        internal static string Remaining(DateTimeOffset target, DateTimeOffset now)
        {
            if (target <= now) return L10n.T("已开启");
            long minutes = (long)Math.Ceiling((target - now).TotalMinutes);
            return string.Format(L10n.T("{0} 天 {1} 小时 {2} 分钟"), minutes / 1440, minutes / 60 % 24, minutes % 60);
        }
    }
    internal sealed partial class LauncherState
    {
        internal VersionCalendar23.Correction[] CalendarCorrections
        {
            get
            {
                try { return JsonSerializer.Deserialize<VersionCalendar23.Correction[]>(Convert.ToString(Get(settings, "CalendarCorrections23")) ?? "[]") ?? Array.Empty<VersionCalendar23.Correction>(); }
                catch (JsonException) { return Array.Empty<VersionCalendar23.Correction>(); }
            }
        }
        internal void SaveCalendarCorrections(IEnumerable<VersionCalendar23.Correction> entries) => ChangeSettings(new Dictionary<string, object> { { "CalendarCorrections23", JsonSerializer.Serialize(entries) } });
    }
}
