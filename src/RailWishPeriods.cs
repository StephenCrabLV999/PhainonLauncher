using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Phainon
{
    internal sealed class RailWishPeriod
    {
        internal readonly string Version, Phase;
        internal readonly DateTime Start;
        internal readonly bool Collaboration;
        internal string Key { get { return Version + "/" + Phase; } }
        public override string ToString() { return Phase + " · " + Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        private RailWishPeriod(string version, string phase, string day, bool collaboration, bool opensAtNoon)
        {
            Version = version;
            Phase = phase;
            Start = DateTime.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddHours(opensAtNoon ? 12 : 0);
            Collaboration = collaboration;
        }

        internal static readonly RailWishPeriod[] All = Create();
        internal static readonly RailWishPeriod FirstCollaboration = All.First(period => period.Collaboration);

        internal static bool IsCollaborationPool(string pool)
        {
            return pool == "21" || pool == "22";
        }

        internal static string[] PoolsFor(RailWishPeriod period)
        {
            if (period == null || !period.Collaboration &&
                (period.Version == FirstCollaboration.Version || period.Start >= FirstCollaboration.Start))
                return WishArchive.WarpTypes;
            return WishArchive.WarpTypes.Where(pool => IsCollaborationPool(pool) == period.Collaboration).ToArray();
        }

        internal static RailWishPeriod ForPull(WishArchive.Pull pull)
        {
            if (pull.Pool == "1" || pull.Pool == "2") return null;
            bool collaboration = IsCollaborationPool(pull.Pool);
            int id;
            if (collaboration && int.TryParse(pull.BannerId, out id))
            {
                if (id == 5001 || id == 5002 || id == 6001 || id == 6002)
                    return All.First(entry => entry.Collaboration && entry.Version == "3.4");
                if (id == 5003 || id == 5004 || id == 6003 || id == 6004)
                    return All.First(entry => entry.Collaboration && entry.Version == "4.4");
            }
            return All.LastOrDefault(entry => entry.Collaboration == collaboration && entry.Start <= pull.Time);
        }

        private static RailWishPeriod[] Create()
        {
            // The dates are server-local opening days, with special phases based on the official announcements.
            string[] versions = {
                "1.0 2023-04-26 2023-05-17", "1.1 2023-06-07 2023-06-28",
                "1.2 2023-07-19 2023-08-09", "1.3 2023-08-30 2023-09-20",
                "1.4 2023-10-11 2023-10-27", "1.5 2023-11-15 2023-12-06",
                "1.6 2023-12-27 2024-01-17", "2.0 2024-02-06 2024-02-29",
                "2.1 2024-03-27 2024-04-17", "2.2 2024-05-08 2024-05-29",
                "2.3 2024-06-19 2024-07-10", "2.4 2024-07-31 2024-08-21",
                "2.5 2024-09-10 2024-10-02", "2.6 2024-10-23 2024-11-13",
                "2.7 2024-12-04 2024-12-25", "3.0 2025-01-15 2025-02-05",
                "3.1 2025-02-26 2025-03-19", "3.2 2025-04-09 2025-04-30",
                "3.3 2025-05-21 2025-06-11", "3.4 2025-07-02 2025-07-23",
                "3.5 2025-08-13 2025-09-02", "3.6 2025-09-24 2025-10-15",
                "3.7 2025-11-05 2025-11-26", "3.8 2025-12-17 2026-01-07 2026-01-28",
                "4.0 2026-02-13 2026-03-03", "4.1 2026-03-25 2026-04-08",
                "4.2 2026-04-22 2026-05-13", "4.3 2026-06-01 2026-06-24",
                "4.4 2026-07-15 2026-08-05", "4.5 2026-08-26 2026-09-12",
                "4.6 2026-09-28 2026-10-21", "4.7 2026-11-11 2026-12-02"
            };
            var result = new List<RailWishPeriod>();
            foreach (string row in versions)
            {
                string[] fields = row.Split(' ');
                string[] phases = fields.Length == 4 ? new[] { "第一期", "第二期", "第三期" } : new[] { "上半", "下半" };
                for (int i = 1; i < fields.Length; i++)
                    result.Add(new RailWishPeriod(fields[0], phases[i - 1], fields[i], false, i > 1));
            }
            result.Add(new RailWishPeriod("3.4", "联动", "2025-07-11", true, true));
            result.Add(new RailWishPeriod("4.4", "联动", "2026-07-24", true, true));
            return result.OrderBy(period => period.Start).ToArray();
        }
    }
}
