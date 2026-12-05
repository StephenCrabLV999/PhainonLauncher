using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Phainon
{
    internal static class Validation22
    {
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder); var report = new List<string>();
            void Assert(bool value, string message) { if (!value) throw new InvalidDataException(message); }
            try
            {
                string data = Path.Combine(folder, "backup-source"); Directory.CreateDirectory(data); AppStorage.Initialize(data);
                var state = new LauncherState(data, AppContext.BaseDirectory);
                Assert(state.AfterGameLaunch == "None" && !state.RestoreAfterGame, "window behavior must preserve the previous default");
                foreach (string mode in new[] { "None", "Minimize", "Tray" }) { state.SetGameWindowBehavior(mode, true); state = new LauncherState(data, AppContext.BaseDirectory); Assert(state.AfterGameLaunch == mode && state.RestoreAfterGame, "window preferences must roundtrip"); }
                state.SetLanguage("ko-KR"); var draft = new OnboardingDraft(state) { AfterLaunch = "Minimize", RestoreWindow = false, Language = "ja-JP" }; state.ApplyOnboarding(draft);
                var saved = new LauncherState(data, AppContext.BaseDirectory); Assert(saved.AfterGameLaunch == "Minimize" && !saved.RestoreAfterGame && saved.LanguagePreference == "ja-JP" && !saved.NeedsOnboarding, "onboarding must save the same window and language settings");
                report.Add("PASS: window behavior defaults, all modes, restore preference and 2.2 onboarding save/reload.");
                foreach (string language in new[] { "en-US", "ja-JP", "ko-KR" })
                {
                    L10n.Initialize(language); Assert(L10n.T("开始游戏") != "开始游戏" && L10n.T("数据与存储") != "数据与存储", "normal UI strings must be localized");
                    Assert(!L10n.T("12 小时 34 分钟").Contains("小时") && !L10n.T("同步完成，新增 18 条记录。").Contains("记录"), "dynamic templates must translate complete sentences");
                    Assert(!L10n.T("限定角色 18 · 常驻角色 7").Contains("常驻"), "statistics templates must remain complete");
                    Assert(L10n.T("神里绫华") != "神里绫华", "artwork names must use the matching language");
                    Assert(L10n.T("启用原神插件") != "启用原神插件" && L10n.T("角色活动祈愿小保底不歪率") != "角色活动祈愿小保底不歪率", "game-specific plugin switches and odds titles must be localized");
                    if (language == "en-US") Assert(L10n.T("行秋") == "Xingqiu" && L10n.T("刻晴") == "Keqing", "deduplicated artwork aliases must not drop English names");
                    if (language == "ko-KR") Assert(L10n.T("行秋") == "행추", "deduplicated artwork aliases must retain Korean names");
                }
                L10n.Initialize("zh-CN"); report.Add("PASS: English/Japanese/Korean controls, complete dynamic templates and item-name localization; Chinese fallback.");
                string cacheFile = Path.Combine(AppStorage.Cache("Artwork"), "sample.png"); File.WriteAllText(cacheFile, "cache");
                string migrated = AppStorage.SelectCacheRoot(Path.Combine(folder, "cache-target")); AppStorage.MigrateCache(migrated);
                Assert(File.Exists(cacheFile) && File.ReadAllText(Path.Combine(migrated, "Artwork", "sample.png")) == "cache", "cache migration must retain the old copy and copy contents");
                state.SetStoragePreferences(migrated, true, 3, ""); Assert(new LauncherState(data, AppContext.BaseDirectory).CacheDirectory == migrated, "cache preference must survive reload");
                report.Add("PASS: cache migration retains old files and persists its next-start preference.");
                File.WriteAllText(Path.Combine(data, "star-rail-manual-wishes.json"), "{\"records\":[{\"Number\":1,\"Uid\":\"100000001\",\"Pool\":\"11\",\"ItemId\":\"1001\",\"Name\":\"Test\",\"Kind\":\"Character\",\"Rank\":5,\"Draws\":45,\"Timestamp\":\"2026-01-01 12:00:00\",\"Period\":\"test\"}]}");
                var timing = new PlayTime.Session { GameKey = Game.Petit.PathKey, Started = 638000000000000000, Processes = new[] { "123/638000000000000000" }, Spans = new List<PlayTime.Span> { new() { Start = 638000000000000000, End = 638000000600000000 } } };
                File.WriteAllText(Path.Combine(data, "play-time.json"), new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "sessions", new[] { timing } } }));
                File.WriteAllBytes(Path.Combine(data, "wallpaper-test.jpg"), new byte[] { 1, 2, 3, 4 });
                File.WriteAllText(Path.Combine(data, "fps_config.json"), "{}", new UTF8Encoding(true));
                string archive = Path.Combine(folder, "all-data.phainonbackup"); DataBackup.Export(data, archive); var manifest = DataBackup.Inspect(archive);
                Assert(manifest.Files.Any(f => f.Name == "star-rail-manual-wishes.json") && manifest.Files.Any(f => f.Name == "wallpaper-test.jpg") && !manifest.Files.Any(f => f.Name.Contains("Cache")), "full backup must include manual records/resources and exclude rebuildable cache");
                string restored = Path.Combine(folder, "restored"); Directory.CreateDirectory(restored); File.WriteAllText(Path.Combine(restored, "launcher.json"), "{\"GamePath\":\"local-game.exe\",\"CacheDirectory\":\"local-cache\"}");
                DataBackup.Restore(restored, archive, false, true);
                Assert(new RailWishManual(Path.Combine(restored, "star-rail-manual-wishes.json")).Load().Length == 1, "manual records must be restored");
                using (var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(restored, "launcher.json")))) Assert(json.RootElement.GetProperty("GamePath").GetString() == "local-game.exe", "restore must retain local paths when selected");
                DataBackup.Restore(restored, archive, true, true); DataBackup.Restore(restored, archive, true, true);
                Assert(new RailWishManual(Path.Combine(restored, "star-rail-manual-wishes.json")).Load().Length == 1, "repeated merges must not duplicate manual records");
                var times = new PlayTime(Path.Combine(restored, "play-time.json")); times.Load(); Assert(times.Sessions(Game.Petit).Sum(s => s.Ticks) == timing.Ticks, "repeated merges must not double-count playtime");
                Assert(Directory.GetFiles(Path.Combine(restored, "Backups"), "before-restore-*.phainonbackup").Length == 3, "each import must create a recovery backup");
                string invalid = Path.Combine(folder, "invalid.phainonbackup"); File.Copy(archive, invalid, true); using (var zip = ZipFile.Open(invalid, ZipArchiveMode.Update)) { using var writer = new StreamWriter(zip.CreateEntry("data/../outside.json").Open()); writer.Write("{}"); }
                bool refused = false; try { DataBackup.Restore(restored, invalid, false, false); } catch (InvalidDataException) { refused = true; } Assert(refused, "unlisted/traversal entries must be refused before data changes");
                report.Add("PASS: complete backup/restore includes Star Rail manual records and resources; local paths are preserved; repeated record merges do not duplicate manual entries or time; pre-import backups and invalid-archive rejection.");
                string game = Path.Combine(folder, "genshin", "GenshinImpact.exe"); Directory.CreateDirectory(Path.GetDirectoryName(game)); File.WriteAllBytes(game, new byte[0]);
                string cache = Path.Combine(Path.GetDirectoryName(game), "GenshinImpact_Data", "webCaches", "new-layout", "Cache", "Cache_Data"); Directory.CreateDirectory(cache);
                string url = "https://gs.hoyoverse.com/genshin/event/e20190909gacha-v3/index.html?auth_appid=webview_gacha&authkey=QUJD&game_biz=hk4e_global&region=os_asia&lang=en";
                Assert(WishSync.ParseSession(Game.Genshin, url)?.Host == "public-operation-hk4e-sg.hoyoverse.com", "new official global history host must resolve to the official API");
                using (var stream = File.Create(Path.Combine(cache, "data_2"))) { stream.SetLength(34L * 1024 * 1024); stream.Position = stream.Length; byte[] link = Encoding.Unicode.GetBytes(url + "\0"); stream.Write(link); }
                var found = WishSync.FindSession(Game.Genshin, game, CancellationToken.None); Assert(found.Language == "en", "large/UTF-16 caches and non-version directory names must be readable");
                using (var stream = new FileStream(Path.Combine(cache, "data_2"), FileMode.Append)) stream.Write(Encoding.Unicode.GetBytes(url.Replace("authkey=QUJD", "authkey=REVGRw") + "\0"));
                Assert(WishSync.FindSession(Game.Genshin, game, CancellationToken.None).Authorization == "REVGRw", "the latest URL must win when cache entries omit timestamps, while UTF-16 binary separators stay intact");
                Assert(WishSync.ParseSession(Game.Genshin, url.Replace("gs.hoyoverse.com", "gs.hoyoverse.com.example.org")) == null, "lookalike domains must not be accepted");
                report.Add("PASS: official gs.hoyoverse.com URL, 34 MiB UTF-16 cache, updated cache directory layout and lookalike-host rejection.");
                File.WriteAllLines(Path.Combine(folder, "validation-2.2.txt"), report); return 0;
            }
            catch (Exception error) { report.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "validation-2.2.txt"), report); return 1; }
            finally { L10n.Initialize("zh-CN"); }
        }
    }
}
