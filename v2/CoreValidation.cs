using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Phainon
{
    internal static class CoreValidation
    {
        internal static int Run(string folder)
        {
            var messages = new List<string>();
            void Assert(bool valid, string detail) { if (!valid) throw new InvalidDataException(detail); }
            try
            {
                string data = Path.Combine(folder, "ui-data"), test = Path.Combine(folder, "core-test-data"); Directory.CreateDirectory(test);
                foreach (string file in Directory.GetFiles(data, "*.json")) File.Copy(file, Path.Combine(test, Path.GetFileName(file)), true);
                var state = new LauncherState(test, AppContext.BaseDirectory);
                string fontData = Path.Combine(test, "font-default-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(fontData);
                var fontState = new LauncherState(fontData, AppContext.BaseDirectory);
                Assert(!fontState.ClearTextEnabled, "new settings must default to the bundled original font");
                fontState.SetClearTextEnabled(true);
                Assert(new LauncherState(fontData, AppContext.BaseDirectory).ClearTextEnabled, "saved system-font preference must survive upgrade/reload");
                fontState.SetClearTextEnabled(false);
                Assert(!new LauncherState(fontData, AppContext.BaseDirectory).ClearTextEnabled, "original-font preference must roundtrip");
                messages.Add("PASS: bundled original font is the default; both saved font choices survive reload.");
                using (var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "wish-baseline.json"))))
                {
                    int checkedRows = 0;
                    foreach (var account in document.RootElement.EnumerateArray())
                    {
                        Game game = account.GetProperty("Game").GetString() == "Rail" ? Game.Rail : Game.Genshin;
                        var archive = new WishArchive(state.WishArchivePath(game), game); var loaded = archive.Load();
                        var actual = WishResult.Analyze(game, loaded.First(a => a.Uid == account.GetProperty("Uid").GetString()).Records.Values, loaded.First(a => a.Uid == account.GetProperty("Uid").GetString()).Timezone);
                        var expected = account.GetProperty("Rows").EnumerateArray().ToArray(); Assert(actual.Length == expected.Length, "wish count mismatch");
                        for (int i = 0; i < actual.Length; i++)
                        {
                            var r = actual[i]; var e = expected[i];
                            Assert(r.Pull.Id == e.GetProperty("Id").GetString() && r.Rank == e.GetProperty("Rank").GetInt32() && r.SinceGold == e.GetProperty("SinceGold").GetInt32() && r.Draws == e.GetProperty("Draws").GetInt32() && r.Item == e.GetProperty("Item").GetString() && r.ItemKey == e.GetProperty("Key").GetString(), "wish result mismatch at " + i);
                            Assert(r.Interval == (e.GetProperty("Interval").ValueKind == JsonValueKind.Null ? null : e.GetProperty("Interval").GetInt32()) && r.Featured == (e.GetProperty("Featured").ValueKind == JsonValueKind.Null ? null : e.GetProperty("Featured").GetBoolean()) && r.SmallGuarantee == e.GetProperty("Small").GetBoolean() && r.IsNew == e.GetProperty("New").GetBoolean(), "wish odds or interval mismatch at " + i);
                            checkedRows++;
                        }
                        int added; archive.Merge(loaded, out added); Assert(added == 0 && archive.Load().Sum(a => a.Records.Count) == loaded.Sum(a => a.Records.Count), "wish merge must deduplicate");
                    }
                    messages.Add("PASS: " + checkedRows + " official wish rows match 1.5.1 (rarity, item, pity, new, featured and guarantee); lossless merge/deduplication.");
                }
                var play = new PlayTime(state.PlayTimePath); play.Load();
                using (var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "play-baseline.json"))))
                {
                    foreach (var expected in document.RootElement.EnumerateArray())
                    {
                        var game = expected.GetProperty("Game").GetString() == "Rail" ? Game.Rail : Game.Genshin;
                        var sessions = play.Sessions(game); Assert(sessions.Length == expected.GetProperty("Count").GetInt32(), "play session count mismatch");
                        var days = PlayTime.Days(sessions, expected.GetProperty("Start").GetInt32()); var rows = expected.GetProperty("Rows").EnumerateObject().ToArray(); Assert(days.Count == rows.Length, "play day count mismatch");
                        foreach (var row in rows) Assert(days[DateTime.Parse(row.Name)] == row.Value.GetInt64(), "play duration mismatch");
                    }
                    play.Save(); var reload = new PlayTime(state.PlayTimePath); reload.Load(); Assert(Game.All.All(g => reload.Sessions(g).Sum(s => s.Ticks) == play.Sessions(g).Sum(s => s.Ticks)), "play save roundtrip");
                    messages.Add("PASS: both games' play-time sessions, 00:00 / 04:00 day boundaries and save roundtrip match 1.5.1.");
                }
                var store = new RailWishManual(state.RailWishManualPath); var manual = store.Load(); store.Save(manual); var reread = store.Load();
                Assert(manual.Length == reread.Length && manual.Zip(reread).All(p => p.First.Timestamp == p.Second.Timestamp && p.First.Draws == p.Second.Draws && p.First.AnchorId == p.Second.AnchorId), "manual data roundtrip");
                messages.Add("PASS: Star Rail local manual and correction records retained separately.");
                var presets = state.TouchPresets(); state.SaveTouchPresets(presets); Assert(state.TouchPresets().Count == presets.Count, "preset roundtrip");
                foreach (var game in Game.PluginGames)
                {
                    string selected = state.TouchPresetId(game); var preset = presets.First(); state.SetTouchPreset(game, preset.Id); var profile = state.NewProfile(); state.ApplyTouchResolution(game, profile);
                    string width = game.IsRail ? "SRCustomResolutionWidth" : "LaunchOptions.CustomResolutionX", height = game.IsRail ? "SRCustomResolutionHeight" : "LaunchOptions.CustomResolutionY";
                    Assert((int)LauncherState.Get(profile, width) == preset.Width && (int)LauncherState.Get(profile, height) == preset.Height, "touch preset adapter"); state.SetTouchPreset(game, selected);
                }
                var testProfile = state.NewProfile(); LauncherState.Set(testProfile, "EnableSRGraphicOptionSet", false); LauncherState.Set(testProfile, "SRCustomResolutionWidth", 4321); state.ApplyPluginOptionRules(testProfile);
                Assert(Equals(LauncherState.Get(testProfile, "SRCustomResolutionWidth"), state.PluginDefault("SRCustomResolutionWidth")), "disabled child must reset default");
                state.SaveProfile(testProfile); var reloaded = new LauncherState(test, AppContext.BaseDirectory); Assert(reloaded.TouchPresets().Count == presets.Count, "settings profile roundtrip");
                messages.Add("PASS: resolution presets for both games and plugin dependency reset / settings roundtrip.");
                var keys = new[] { Windows.System.VirtualKey.Number1, Windows.System.VirtualKey.NumberPad2, Windows.System.VirtualKey.Enter, Windows.System.VirtualKey.PageUp, Windows.System.VirtualKey.PageDown };
                state.SetHomeShortcuts(keys); Assert(new LauncherState(test, AppContext.BaseDirectory).HomeShortcuts().SequenceEqual(keys), "legacy shortcut names must roundtrip");
                messages.Add("PASS: legacy digit, keypad, Enter and page navigation shortcut names migrate and roundtrip.");
                HomeValidation.Run(folder);
                Preferences21Validation.Run(folder);
                PetitValidation.Run(folder);
                messages.Add("PASS: Petit Planet catalog/path/settings/INI mapping, opt-in/no-helper behavior, original component isolation, independent timing, stale-process rejection and 256px icon.");
                messages.Add("PASS: 2.1 guide migration/skip/atomic validation, timing pause/resume, dominant wallpaper color/cache/contrast and full-resolution Zenless icon.");
                messages.Add("PASS: four-game catalog, visibility/all-hidden recovery, Zenless path/selection/play-time isolation and component guards, original quick FPS/resolution/mobile configuration, navigation, directory scan cancellation and game shortcuts.");
                if (ZenlessLaunchValidation.Run(folder)) messages.Add("PASS: locally compiled Zenless launch probe starts in the game directory, accumulates play time through real process polling, exits cleanly and deploys no plugin.");
                File.WriteAllLines(Path.Combine(folder, "core-validation.txt"), messages); return 0;
            }
            catch (Exception error) { messages.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "core-validation.txt"), messages); return 1; }
        }
    }
}
