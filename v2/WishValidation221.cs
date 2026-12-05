using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Phainon
{
    internal static class WishValidation221
    {
        internal static int Prepare(string folder)
        {
            Directory.CreateDirectory(folder); var report = new List<string>();
            try
            {
                var state = new LauncherState(folder, AppContext.BaseDirectory); state.CompleteOnboarding(); state.SetReleaseNoticeEnabled(false); state.SetUpdatePreferences(false, true); state.SetCloseBehavior("Exit"); state.SetLanguage("zh-CN");
                foreach (var game in new[] { Game.Genshin, Game.Rail })
                {
                    var account = new WishArchive.Account { Uid = "100000001", Timezone = 8, Language = "zh-cn" }; int index = 0;
                    foreach (string pool in WishArchive.Types(game))
                    {
                        bool weapon = pool is "302" or "12" or "22";
                        foreach (int rank in new[] { 5, 4, 3, 3, 3 })
                        {
                            string id = (++index).ToString();
                            account.Records[id] = new WishArchive.Pull { Id = id, Type = pool, BannerId = "", Name = weapon ? "测试武器／光锥" : "测试角色", ItemType = weapon ? game.IsRail ? "光锥" : "武器" : "角色", ItemId = (99000000 + rank * 1000 + int.Parse(pool)).ToString(), Count = "1", Rank = rank, Time = new DateTime(2026, 11, 1, 12, 0, 0).AddMinutes(index) };
                        }
                    }
                    var archive = new WishArchive(state.WishArchivePath(game), game); archive.Merge(new[] { account }, out _);
                    var analyzed = WishResult.Analyze(game, archive.Load()[0].Records.Values, 8); var rows = WishDisplay221.GoldRows(analyzed.Where(row => row.Rank >= 4).ToArray(), analyzed);
                    if (!WishArchive.Types(game).All(pool => rows.Count(row => row.Pull.Pool == pool) == 2)) throw new InvalidDataException("Each saved pool must show its gold result and independent pending progress.");
                    if (rows.Where(row => row.Rank != 5).Any(row => row.SinceGold != 4 || string.IsNullOrWhiteSpace(row.Pool))) throw new InvalidDataException("Pending values and pool names must stay independent and complete.");
                    if (state.WishItemFilter(game) != 1) throw new InvalidDataException("Both characters and weapons must be visible by default.");
                    state.SetWishItemFilter(game, 2); if (new LauncherState(folder, AppContext.BaseDirectory).WishItemFilter(game) != 2) throw new InvalidDataException("Game filter must persist independently."); state.SetWishItemFilter(game, 1);
                    report.Add("PASS: " + game.ShortName + " all " + WishArchive.Types(game).Length + " pools include gold and named pending rows; all-item defaults and independent filter persistence.");
                }
                File.WriteAllLines(Path.Combine(folder, "wish-display-validation.txt"), report); return 0;
            }
            catch (Exception error) { report.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "wish-display-validation.txt"), report); return 1; }
        }
    }
}
