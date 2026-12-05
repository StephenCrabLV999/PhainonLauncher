using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private async Task<string> ManageRailRecords(WishArchive.Account account)
        {
            var store = new RailWishManual(State.RailWishManualPath); var entries = store.Load().ToList();
            string selectedUid = account?.Uid;
            // Close the list dialog before an editor opens: WinUI allows one ContentDialog at a time.
            while (true)
            {
                var list = new ListView { Height = 310, Width = 670, SelectionMode = ListViewSelectionMode.Single };
                foreach (var entry in entries.OrderByDescending(e => e.Time).ThenByDescending(e => e.Number))
                    list.Items.Add(new ListViewItem { Content = entry.Uid + " · " + entry.Time.ToString("yyyy-MM-dd") + "\n" + entry.PoolName + " · " + entry.Summary, Tag = entry, Padding = new Thickness(10) });
                int operation = 0;
                var body = Ui.Stack(); body.Children.Add(Ui.Text("补录与校正只保存在本机，导出官方抽卡备份时不包含这些记录。", 12, false, true)); body.Children.Add(list);
                var choice = new ComboBox { ItemsSource = new[] { "添加记录", "编辑所选记录", "删除所选记录", "校正可见卡池" }, SelectedIndex = 0, Width = 220 }; body.Children.Add(choice);
                if (await Dialog("星铁本地补录", body, "继续", "完成") != ContentDialogResult.Primary) return selectedUid;
                operation = choice.SelectedIndex; var old = (list.SelectedItem as ListViewItem)?.Tag as RailWishManual.Entry;
                int number = entries.Select(e => e.Number).DefaultIfEmpty(0).Max() + 1; RailWishManual.Entry updated = null;
                if (operation == 2)
                {
                    if (old == null) { ShowNotice("请先选择一条记录。", true); continue; }
                    if (await Dialog("删除补录", Ui.Text("确定删除这条本地记录？\n" + old.Summary), "删除") != ContentDialogResult.Primary) continue;
                    entries.Remove(old); store.Save(entries.ToArray()); continue;
                }
                if (operation == 1 && old == null) { ShowNotice("请先选择一条记录。", true); continue; }
                if (operation == 3 || operation == 1 && !string.IsNullOrEmpty(old.AnchorId))
                {
                    if (account == null) { ShowNotice("请先选择一个有官方记录的账号。", true); continue; }
                    updated = await CorrectRailNative(account, entries.ToArray(), operation == 1 ? old : null, operation == 1 ? old.Number : number);
                    if (updated != null && operation == 3) old = entries.FirstOrDefault(e => e.Uid == updated.Uid && e.AnchorId == updated.AnchorId);
                }
                else updated = await EditRailNative(operation == 1 ? old : null, selectedUid, operation == 1 ? old.Number : number);
                if (updated == null) continue; if (old != null && operation != 0) entries.Remove(old); entries.Add(updated); store.Save(entries.ToArray()); selectedUid = updated.Uid;
            }
        }
        private async Task<RailWishManual.Entry> EditRailNative(RailWishManual.Entry previous, string selectedUid, int number)
        {
            var form = Ui.Stack(2);
            var uid = new TextBox { Text = previous?.Uid ?? selectedUid ?? "", Width = 240, MaxLength = 19 };
            var periods = RailWishPeriod.All.Where(p => p.Start.Date <= DateTime.Today).ToArray();
            var savedPeriod = periods.FirstOrDefault(p => p.Key == previous?.Period); var recent = periods.LastOrDefault(p => !p.Collaboration);
            var version = new ComboBox { Width = 240, ItemsSource = periods.Select(p => p.Version).Reverse().Distinct().Concat(new[] { "自选日期" }).ToArray() };
            var phase = new ComboBox { Width = 240 }; var pool = new ComboBox { Width = 240 }; string[] poolTypes = WishArchive.WarpTypes;
            var date = new CalendarDatePicker { Width = 240, Date = previous?.Time.Date ?? DateTime.Today, MaxDate = DateTimeOffset.Now };
            var time = new TimePicker { ClockIdentifier = "24HourClock", Time = previous?.Time.TimeOfDay ?? TimeSpan.FromHours(12) };
            var seconds = new NumberBox { Minimum = 0, Maximum = 59, Value = previous?.Time.Second ?? 0, Width = 70 };
            void SetPeriod()
            {
                var selected = phase.SelectedItem as RailWishPeriod; if (selected != null) date.Date = selected.Start.Date;
                string prior = pool.SelectedIndex >= 0 && pool.SelectedIndex < poolTypes.Length ? poolTypes[pool.SelectedIndex] : previous?.Pool ?? "11";
                poolTypes = RailWishPeriod.PoolsFor(selected); pool.ItemsSource = poolTypes.Select(p => WishArchive.WarpNames[Array.IndexOf(WishArchive.WarpTypes, p)]).ToArray(); pool.SelectedIndex = Math.Max(0, Array.IndexOf(poolTypes, prior));
            }
            phase.SelectionChanged += (s, e) => SetPeriod();
            version.SelectionChanged += (s, e) => { var list = periods.Where(p => p.Version == version.SelectedItem as string).ToArray(); phase.ItemsSource = list; phase.IsEnabled = list.Length > 0; phase.SelectedIndex = list.Length > 0 ? 0 : -1; if (list.Length == 0) SetPeriod(); };
            version.SelectedItem = savedPeriod?.Version ?? (previous == null ? recent?.Version : "自选日期");
            if (savedPeriod != null || previous == null && recent != null) phase.SelectedItem = savedPeriod ?? recent;
            if (previous != null) date.Date = previous.Time.Date;
            pool.SelectionChanged += (s, e) => { if (previous == null && phase.SelectedItem is RailWishPeriod p && p.Version == "3.4" && pool.SelectedIndex >= 0 && RailWishPeriod.IsCollaborationPool(poolTypes[pool.SelectedIndex]) && date.Date?.Date < RailWishPeriod.FirstCollaboration.Start.Date) date.Date = RailWishPeriod.FirstCollaboration.Start.Date; };
            var kind = new ComboBox { ItemsSource = new[] { "角色", "光锥", "未出五星" }, Width = 240, SelectedIndex = previous?.Rank == 0 ? 2 : previous?.Kind == "光锥" ? 1 : 0 };
            var name = new AutoSuggestBox { Width = 240, Text = previous?.Name ?? "", PlaceholderText = "输入或搜索名称" };
            var items = WishArtwork.Shared.Value.RailItems().ToArray(); WishArtwork.Item known = items.FirstOrDefault(i => i.id == previous?.ItemId);
            var rank = new ComboBox { ItemsSource = new[] { "五星", "四星", "三星" }, Width = 240, SelectedIndex = previous?.Rank > 0 ? 5 - previous.Rank : 0 };
            var draws = new NumberBox { Minimum = 1, Maximum = 100000, Value = previous?.Draws ?? 1, Width = 240 };
            var up = new ComboBox { ItemsSource = new[] { "未知", "UP（未歪）", "非 UP（歪）" }, SelectedIndex = previous?.Featured.HasValue == true ? previous.Featured.Value ? 1 : 2 : 0, Width = 240 };
            void Status() { name.IsEnabled = rank.IsEnabled = kind.SelectedIndex < 2; up.IsEnabled = kind.SelectedIndex < 2 && rank.SelectedIndex == 0 && pool.SelectedIndex >= 0 && WishBanners.HasOdds(Game.Rail, poolTypes[pool.SelectedIndex]); }
            name.TextChanged += (s, e) => { if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return; known = null; name.ItemsSource = items.Where(i => i.kind == (kind.SelectedIndex == 0 ? "character" : "lightcone") && (i.DisplayName.Contains(name.Text, StringComparison.CurrentCultureIgnoreCase) || L10n.T(i.DisplayName).Contains(name.Text, StringComparison.CurrentCultureIgnoreCase))).Take(25).Select(i => L10n.T(i.DisplayName)).ToArray(); };
            name.SuggestionChosen += (s, e) => { known = items.FirstOrDefault(i => L10n.T(i.DisplayName) == (string)e.SelectedItem); if (known != null) rank.SelectedIndex = 5 - known.rank; };
            kind.SelectionChanged += (s, e) => Status(); rank.SelectionChanged += (s, e) => Status(); pool.SelectionChanged += (s, e) => Status(); Status();
            var clock = Ui.Horizontal(); clock.Children.Add(time); clock.Children.Add(Ui.Text("秒", 12)); clock.Children.Add(seconds);
            form.Children.Add(Ui.Row("账号 UID", uid)); form.Children.Add(Ui.Row("版本", version)); form.Children.Add(Ui.Row("卡池期数", phase)); form.Children.Add(Ui.Row("卡池", pool)); form.Children.Add(Ui.Row("日期", date)); form.Children.Add(Ui.Row("时间", clock)); form.Children.Add(Ui.Row("结果类型", kind)); form.Children.Add(Ui.Row("物品名称", name)); form.Children.Add(Ui.Row("星级", rank)); form.Children.Add(Ui.Row("抽数（含出货这一抽）", draws)); form.Children.Add(Ui.Row("当期 UP 判定", up));
            RailWishManual.Entry result = null; var scroll = Ui.Scroll(form); scroll.MaxHeight = 470; scroll.Width = 620;
            if (await Dialog(previous == null ? "添加星铁记录" : "编辑星铁记录", scroll, validate: () =>
            {
                string id = uid.Text.Trim(); if (id.Length < 6 || id.Length > 19 || id.Any(c => c < '0' || c > '9') || id[0] == '0') throw new ArgumentException("请输入有效的 UID。");
                if (!date.Date.HasValue || date.Date.Value.Date > DateTime.Today || pool.SelectedIndex < 0) throw new ArgumentException("请选择有效日期和卡池。");
                if (!double.IsFinite(draws.Value) || draws.Value != Math.Truncate(draws.Value) || draws.Value < 1 || draws.Value > 100000) throw new ArgumentException("抽数为 1–100000 的整数。");
                if (!double.IsFinite(seconds.Value) || seconds.Value < 0 || seconds.Value > 59) throw new ArgumentException("秒数为 0–59。");
                bool pending = kind.SelectedIndex == 2; string itemName = pending ? "" : name.Text.Trim(); if (!pending && (itemName.Length == 0 || itemName.Length > 100)) throw new ArgumentException("请选择或输入物品名称。");
                string category = pending ? "" : kind.SelectedIndex == 0 ? "角色" : "光锥";
                known = pending ? null : WishArtwork.Shared.Value.Match(Game.Rail, new WishArchive.Pull { ItemId = "", Name = itemName, ItemType = category });
                int stars = pending ? 0 : known?.rank ?? 5 - rank.SelectedIndex;
                result = new RailWishManual.Entry { Number = number, Uid = id, Pool = poolTypes[pool.SelectedIndex], ItemId = known?.id ?? "", Name = itemName, Kind = category, Rank = stars, Draws = (int)draws.Value,
                    Timestamp = date.Date.Value.Date.AddHours(time.Time.Hours).AddMinutes(time.Time.Minutes).AddSeconds((int)seconds.Value).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Period = (phase.SelectedItem as RailWishPeriod)?.Key,
                    Featured = stars == 5 && up.IsEnabled && up.SelectedIndex > 0 ? up.SelectedIndex == 1 : null };
                return true;
            }) != ContentDialogResult.Primary) return null; return result;
        }
        private sealed class RailCorrection
        {
            internal WishResult Result; internal RailWishPeriod Period; internal bool First;
            public override string ToString() => (First ? "最早可见 · " : "") + (Period == null ? Result.Time.ToString("yyyy-MM-dd") : Period.Version + " " + Period.Phase) + " · " + Result.Pool + " · " + (Result.Rank == 5 ? Result.Item : "期内进度");
        }
        private async Task<RailWishManual.Entry> CorrectRailNative(WishArchive.Account account, RailWishManual.Entry[] entries, RailWishManual.Entry previous, int number)
        {
            var history = WishResult.Analyze(Game.Rail, account.Records.Values.Concat(entries.Where(e => e.Uid == account.Uid && string.IsNullOrEmpty(e.AnchorId)).Select(e => e.ToPull())), account.Timezone);
            var official = history.Where(r => r.Pull.ManualDraws == 0).ToArray(); var choices = new List<RailCorrection>();
            foreach (var pool in official.GroupBy(r => r.Pull.Pool))
            { var periods = pool.GroupBy(r => RailWishPeriod.ForPull(r.Pull)).ToArray(); foreach (var period in periods)
                { var gold = period.Where(r => r.Rank == 5); var last = period.Last(); foreach (var r in last.Rank == 5 ? gold : gold.Concat(new[] { last })) choices.Add(new RailCorrection { Result = r, Period = period.Key, First = period == periods[0] }); } }
            if (previous != null) choices = choices.Where(c => c.Result.Pull.Id == previous.AnchorId).ToList();
            if (choices.Count == 0) { ShowNotice("当前账号没有可校正的官方记录。", true); return null; }
            var choice = new ComboBox { ItemsSource = choices.OrderByDescending(c => c.First).ThenByDescending(c => c.Result.Time).ToArray(), SelectedIndex = 0, Width = 600, IsEnabled = previous == null };
            var draws = new NumberBox { Minimum = 1, Maximum = 100000, Width = 180 }; var note = Ui.Text("", 12, false, true);
            void Update() { var current = (RailCorrection)choice.SelectedItem; int count = current.Result.Interval ?? current.Result.SinceGold; var existing = entries.FirstOrDefault(e => e.Uid == account.Uid && e.AnchorId == current.Result.Pull.Id); draws.Value = Math.Max(count, existing?.Draws ?? 0); note.Text = "已有 " + count + " 抽；填写从上次五星起的实际总抽数。"; }
            choice.SelectionChanged += (s, e) => Update(); Update(); var body = Ui.Stack(); body.Children.Add(choice); body.Children.Add(note); body.Children.Add(Ui.Row("实际抽数", draws));
            RailWishManual.Entry result = null;
            if (await Dialog("校正可见卡池", body, validate: () =>
            {
                var current = (RailCorrection)choice.SelectedItem; int minimum = current.Result.Interval ?? current.Result.SinceGold;
                if (!double.IsFinite(draws.Value) || draws.Value != Math.Truncate(draws.Value) || draws.Value < minimum || draws.Value > 100000) throw new ArgumentException("抽数不能小于已有记录，上限 100000。");
                result = new RailWishManual.Entry { Number = number, Uid = account.Uid, Pool = current.Result.Pull.Pool, AnchorId = current.Result.Pull.Id, Draws = (int)draws.Value, Period = current.Period?.Key, Timestamp = current.Result.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Name = current.Result.Rank == 5 ? current.Result.Item : "期内进度" }; return true;
            }) != ContentDialogResult.Primary) return null; return result;
        }
    }
}
