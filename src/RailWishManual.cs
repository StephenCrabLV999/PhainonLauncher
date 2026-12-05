using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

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

    internal sealed partial class MainWindow
    {
        private void ManageRailWishes(RailWishManual store, WishArchive.Account selected, Action<string> changed)
        {
            string selectedUid = selected == null ? null : selected.Uid;
            var entries = store.Load();
            var dialog = WishManualDialog("星铁手动补录", 670, 455);
            var layout = new DockPanel { Margin = new Thickness(20) };
            var title = Label("星铁手动补录", 21, Ink, FontWeights.Bold);
            DockPanel.SetDock(title, Dock.Top);
            layout.Children.Add(title);
            var help = Label("按版本和期数补录，或选择已能看到的卡池来校正抽数。补录与校正保存在本地。", 12, Muted);
            help.TextWrapping = TextWrapping.Wrap;
            help.Margin = new Thickness(0, 6, 0, 12);
            DockPanel.SetDock(help, Dock.Top);
            layout.Children.Add(help);
            var footer = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(footer, Dock.Bottom);
            layout.Children.Add(footer);
            var table = new DataGrid {
                AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single,
                RowHeight = 33, Background = palette.Surface, Foreground = Ink, RowBackground = palette.Surface,
                HeadersVisibility = DataGridHeadersVisibility.Column
            };
            table.Columns.Add(new DataGridTextColumn { Header = "UID", Binding = new System.Windows.Data.Binding("Uid"), Width = 104 });
            table.Columns.Add(new DataGridTextColumn { Header = "日期", Binding = new System.Windows.Data.Binding("Time") { StringFormat = "yyyy-MM-dd" }, Width = 108 });
            table.Columns.Add(new DataGridTextColumn { Header = "卡池", Binding = new System.Windows.Data.Binding("PoolName"), Width = 114 });
            table.Columns.Add(new DataGridTextColumn { Header = "补录结果", Binding = new System.Windows.Data.Binding("Summary"),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            layout.Children.Add(table);
            Action populate = () => table.ItemsSource = entries.OrderByDescending(row => row.Time).ThenByDescending(row => row.Number).ToArray();
            Action<RailWishManual.Entry, RailWishManual.Entry> save = (old, updated) =>
            {
                var next = entries.Where(row => row != old).ToList();
                if (updated != null) next.Add(updated);
                store.Save(next.ToArray());
                entries = next.ToArray();
                populate();
                selectedUid = updated == null ? old.Uid : updated.Uid;
                changed(selectedUid);
            };
            var add = Action("添加记录", null, (s, e) => Run(() =>
            {
                int number = entries.Select(row => row.Number).DefaultIfEmpty(0).Max() + 1;
                var entry = EditRailWish(dialog, null, selectedUid, number);
                if (entry != null) save(null, entry);
            }));
            Emphasize(add);
            var correct = Action("校正可见卡池", null, (s, e) => Run(() =>
            {
                if (selected == null) return;
                int number = entries.Select(row => row.Number).DefaultIfEmpty(0).Max() + 1;
                var entry = CorrectRailWish(dialog, selected, entries, null, number);
                if (entry == null) return;
                var existing = entries.FirstOrDefault(row => row.Uid == entry.Uid && row.AnchorId == entry.AnchorId);
                save(existing, entry);
            }));
            correct.IsEnabled = selected != null && selected.Records.Count > 0;
            var edit = Action("编辑", null, (s, e) => Run(() =>
            {
                var old = table.SelectedItem as RailWishManual.Entry;
                if (old == null) return;
                var entry = string.IsNullOrEmpty(old.AnchorId) ? EditRailWish(dialog, old, old.Uid, old.Number)
                    : CorrectRailWish(dialog, selected, entries, old, old.Number);
                if (entry != null) save(old, entry);
            }));
            var remove = Action("删除", null, (s, e) => Run(() =>
            {
                var row = table.SelectedItem as RailWishManual.Entry;
                if (row == null) return;
                if (ConfirmLauncherDialog(dialog, "删除补录", "要删除这条补录吗？\n" + row.PoolName + " · " + row.Summary, "删除")) save(row, null);
            }));
            edit.IsEnabled = remove.IsEnabled = false;
            table.SelectionChanged += (s, e) =>
            {
                var entry = table.SelectedItem as RailWishManual.Entry;
                remove.IsEnabled = entry != null;
                edit.IsEnabled = entry != null && (string.IsNullOrEmpty(entry.AnchorId) || selected != null && entry.Uid == selected.Uid);
            };
            foreach (Button button in new[] { add, correct, edit, remove })
            {
                button.Margin = new Thickness(0, 0, 7, 0);
                footer.Children.Add(button);
            }
            var close = Action("完成", null, (s, e) => dialog.Close());
            close.IsCancel = true;
            footer.Children.Add(close);
            populate();
            dialog.Content = layout;
            ShowLauncherDialog(dialog);
        }

        private RailWishManual.Entry EditRailWish(Window owner, RailWishManual.Entry previous, string selectedUid, int number)
        {
            var dialog = WishManualDialog(previous == null ? "添加星铁记录" : "编辑星铁记录", 520, 620);
            dialog.Owner = owner;
            var form = new StackPanel { Margin = new Thickness(20) };
            form.Children.Add(Label(dialog.Title, 20, Ink, FontWeights.SemiBold));
            var uid = new TextBox { Text = selectedUid ?? "", Width = 240, MaxLength = 19 };
            var pool = new ComboBox { Width = 240 };
            var schedule = RailWishPeriod.All.Where(entry => entry.Start.Date <= DateTime.Today).ToArray();
            var savedPeriod = previous == null || previous.Period == null ? null : schedule.FirstOrDefault(entry => entry.Key == previous.Period);
            var recent = schedule.LastOrDefault(entry => !entry.Collaboration);
            const string custom = "自选日期";
            var version = new ComboBox { Width = 240, ItemsSource = schedule.Select(entry => entry.Version).Reverse().Distinct().Concat(new[] { custom }) };
            var phase = new ComboBox { Width = 240 };
            var date = new DatePicker { Width = 240, SelectedDate = previous == null ? DateTime.Today : previous.Time.Date,
                DisplayDateEnd = DateTime.Today };
            var time = new TextBox { Width = 240, MaxLength = 8, ToolTip = "24 小时制，时:分:秒",
                Text = previous == null ? "12:00:00" : previous.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture) };
            string[] poolOptions = WishArchive.WarpTypes;
            Action updatePeriod = () =>
            {
                var current = phase.SelectedItem as RailWishPeriod;
                if (current != null) date.SelectedDate = current.Start.Date;
                string previousPool = pool.SelectedIndex < 0 ? (previous == null ? "11" : previous.Pool) : poolOptions[pool.SelectedIndex];
                poolOptions = RailWishPeriod.PoolsFor(current);
                pool.ItemsSource = poolOptions.Select(type => WishArchive.WarpNames[Array.IndexOf(WishArchive.WarpTypes, type)]).ToArray();
                pool.SelectedIndex = Math.Max(0, Array.IndexOf(poolOptions, previousPool));
            };
            pool.SelectionChanged += (s, e) =>
            {
                var current = phase.SelectedItem as RailWishPeriod;
                var opening = RailWishPeriod.FirstCollaboration;
                if (previous == null && current != null && current.Version == opening.Version &&
                    date.SelectedDate == current.Start.Date && current.Start.Date < opening.Start.Date &&
                    pool.SelectedIndex >= 0 && RailWishPeriod.IsCollaborationPool(poolOptions[pool.SelectedIndex]))
                    date.SelectedDate = opening.Start.Date;
            };
            phase.SelectionChanged += (s, e) => updatePeriod();
            version.SelectionChanged += (s, e) =>
            {
                var options = schedule.Where(entry => entry.Version == version.SelectedItem as string).ToArray();
                phase.ItemsSource = options;
                phase.IsEnabled = options.Length > 0;
                phase.SelectedIndex = options.Length > 0 ? 0 : -1;
                if (options.Length == 0) updatePeriod();
            };
            version.SelectedItem = savedPeriod != null ? savedPeriod.Version : previous == null && recent != null ? recent.Version : custom;
            if (savedPeriod != null || previous == null && recent != null) phase.SelectedItem = savedPeriod ?? recent;
            if (previous != null) date.SelectedDate = previous.Time.Date;
            var kind = new ComboBox { Width = 240, ItemsSource = new[] { "角色", "光锥", "未出五星" },
                SelectedIndex = previous == null ? 0 : previous.Kind == "光锥" ? 1 : previous.Rank == 0 ? 2 : 0 };
            var items = WishArtwork.Shared.Value.RailItems().ToArray();
            var item = new ComboBox { Width = 240, IsEditable = true, IsTextSearchEnabled = true,
                DisplayMemberPath = "DisplayName", MaxDropDownHeight = 200 };
            item.Style = (Style)System.Windows.Application.Current.FindResource("WishEditableComboBox");
            System.Windows.Controls.TextSearch.SetTextPath(item, "DisplayName");
            var rank = new ComboBox { Width = 240, ItemsSource = new[] { "五星", "四星", "三星" },
                SelectedIndex = previous == null || previous.Rank == 0 ? 0 : 5 - previous.Rank };
            var draws = new TextBox { Width = 240, MaxLength = 6, Text = (previous == null ? 1 : previous.Draws).ToString(CultureInfo.InvariantCulture) };
            var up = new ComboBox { Width = 240, ItemsSource = new[] { "未知", "UP（未歪）", "非 UP（歪）" },
                SelectedIndex = previous == null || !previous.Featured.HasValue ? 0 : previous.Featured.Value ? 1 : 2 };
            Action updateItemsStatus = () => up.IsEnabled = kind.SelectedIndex < 2 && rank.SelectedIndex == 0 &&
                pool.SelectedIndex >= 0 && WishBanners.HasOdds(Game.Rail, poolOptions[pool.SelectedIndex]);
            Action updateItems = () =>
            {
                item.ItemsSource = items.Where(entry => entry.kind == (kind.SelectedIndex == 0 ? "character" : "lightcone")).ToArray();
                item.IsEnabled = rank.IsEnabled = kind.SelectedIndex < 2;
                updateItemsStatus();
            };
            kind.SelectionChanged += (s, e) => { item.Text = ""; updateItems(); };
            rank.SelectionChanged += (s, e) => updateItemsStatus();
            pool.SelectionChanged += (s, e) => updateItemsStatus();
            item.SelectionChanged += (s, e) => { var known = item.SelectedItem as WishArtwork.Item; if (known != null) rank.SelectedIndex = 5 - known.rank; };
            updateItems();
            if (previous != null) item.Text = previous.Name ?? "";
            form.Children.Add(HomeSettingsRow("账号 UID", uid));
            form.Children.Add(HomeSettingsRow("版本", version));
            form.Children.Add(HomeSettingsRow("卡池期数", phase));
            form.Children.Add(HomeSettingsRow("卡池", pool));
            form.Children.Add(HomeSettingsRow("日期", date));
            form.Children.Add(HomeSettingsRow("记录时间（时:分:秒）", time));
            form.Children.Add(HomeSettingsRow("结果类型", kind));
            form.Children.Add(HomeSettingsRow("物品名称（可输入）", item));
            form.Children.Add(HomeSettingsRow("星级", rank));
            form.Children.Add(HomeSettingsRow("抽数（含出货这一抽）", draws));
            form.Children.Add(HomeSettingsRow("当期 UP 判定", up));
            var error = Label("", 12, Error);
            error.TextWrapping = TextWrapping.Wrap;
            error.Margin = new Thickness(0, 8, 0, 0);
            form.Children.Add(error);
            RailWishManual.Entry result = null;
            var commit = Action("保存补录", null, (s, e) =>
            {
                int count;
                DateTime clock;
                string account = uid.Text.Trim();
                bool pending = kind.SelectedIndex == 2;
                string name = pending ? "" : item.Text.Trim();
                if (account.Length < 6 || account.Length > 19 || account.Any(c => c < '0' || c > '9') || account[0] == '0')
                    error.Text = "请输入有效的账号 UID。";
                else if (!date.SelectedDate.HasValue || date.SelectedDate.Value.Date > DateTime.Today || pool.SelectedIndex < 0)
                    error.Text = "请选择有效的日期和卡池。";
                else if (!DateTime.TryParseExact(time.Text.Trim(), new[] { "HH:mm:ss", "H:mm:ss" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.NoCurrentDateDefault, out clock))
                    error.Text = "请输入有效的 24 小时时间，例如 08:30:15。";
                else if (!int.TryParse(draws.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1 || count > 100000)
                    error.Text = "抽数请输入 1 到 100000。";
                else if (!pending && (name.Length == 0 || name.Length > 100))
                    error.Text = "请选择或输入物品名称。";
                else
                {
                    string category = pending ? "" : kind.SelectedIndex == 0 ? "角色" : "光锥";
                    var known = pending ? null : WishArtwork.Shared.Value.Match(Game.Rail,
                        new WishArchive.Pull { ItemId = "", Name = name, ItemType = category });
                    int stars = pending ? 0 : known == null ? 5 - rank.SelectedIndex : known.rank;
                    var period = phase.SelectedItem as RailWishPeriod;
                    result = new RailWishManual.Entry { Number = number, Uid = account, Pool = poolOptions[pool.SelectedIndex],
                        ItemId = known == null ? "" : known.id, Name = name, Kind = category, Rank = stars, Draws = count,
                        Period = period == null ? null : period.Key,
                        Timestamp = date.SelectedDate.Value.Date.Add(clock.TimeOfDay).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                        Featured = stars == 5 && up.IsEnabled && up.SelectedIndex != 0 ? (bool?)(up.SelectedIndex == 1) : null };
                    dialog.DialogResult = true;
                }
            });
            commit.IsDefault = true;
            commit.Margin = new Thickness(0, 12, 0, 0);
            commit.HorizontalAlignment = HorizontalAlignment.Right;
            Emphasize(commit);
            form.Children.Add(commit);
            dialog.Content = WishScroll(form);
            return ShowLauncherDialog(dialog) == true ? result : null;
        }

        private sealed class RailCorrectionChoice
        {
            internal readonly WishResult Result;
            internal readonly RailWishPeriod Period;
            internal readonly bool FirstVisible;
            internal int Draws { get { return Result.Interval ?? Result.SinceGold; } }
            internal RailCorrectionChoice(WishResult result, RailWishPeriod period, bool firstVisible)
            {
                Result = result;
                Period = period;
                FirstVisible = firstVisible;
            }
            public override string ToString()
            {
                string phase = Period == null ? Result.Time.ToString("yyyy-MM-dd") : Period.Version + " " + Period.Phase;
                return (FirstVisible ? "最早可见 · " : "") + phase + " · " + Result.Pool + " · " +
                    (Result.Rank == 5 ? Result.Item : "期内进度") + " · " + Result.Time.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        private static RailCorrectionChoice[] RailCorrectionChoices(WishArchive.Account account, RailWishManual.Entry[] entries,
            RailWishManual.Entry previous)
        {
            var history = WishResult.Analyze(Game.Rail, account.Records.Values.Concat(entries.Where(row => row.Uid == account.Uid &&
                string.IsNullOrEmpty(row.AnchorId)).Select(row => row.ToPull())), account.Timezone);
            var official = history.Where(row => row.Pull.ManualDraws == 0).ToArray();
            if (previous != null)
            {
                var anchor = official.FirstOrDefault(row => row.Pull.Id == previous.AnchorId);
                return anchor == null ? new RailCorrectionChoice[0] :
                    new[] { new RailCorrectionChoice(anchor, RailWishPeriod.ForPull(anchor.Pull), false) };
            }
            var choices = new List<RailCorrectionChoice>();
            foreach (var pool in official.GroupBy(row => row.Pull.Pool))
            {
                var periods = pool.GroupBy(row => RailWishPeriod.ForPull(row.Pull)).ToArray();
                foreach (var period in periods)
                {
                    var gold = period.Where(row => row.Rank == 5);
                    var last = period.Last();
                    var targets = last.Rank == 5 ? gold : gold.Concat(new[] { last });
                    choices.AddRange(targets.Select(row => new RailCorrectionChoice(row, period.Key, period == periods[0])));
                }
            }
            return choices.OrderByDescending(row => row.FirstVisible)
                .ThenBy(row => row.FirstVisible ? row.Result.Time : DateTime.MaxValue)
                .ThenByDescending(row => row.Result.Time).ToArray();
        }

        private RailWishManual.Entry CorrectRailWish(Window owner, WishArchive.Account account, RailWishManual.Entry[] entries,
            RailWishManual.Entry previous, int number)
        {
            if (account == null || previous != null && previous.Uid != account.Uid) return null;
            var choices = RailCorrectionChoices(account, entries, previous);
            if (choices.Length == 0) return null;
            var dialog = WishManualDialog("校正可见卡池", 650, 305);
            dialog.Owner = owner;
            var form = new StackPanel { Margin = new Thickness(20) };
            form.Children.Add(Label("校正可见卡池", 21, Ink, FontWeights.SemiBold));
            var help = Label("选择卡池内的一次五星或期内进度，填写从上一次五星起的实际抽数。新增抽数计入本地统计。", 12, Muted);
            help.TextWrapping = TextWrapping.Wrap;
            help.Margin = new Thickness(0, 6, 0, 6);
            form.Children.Add(help);
            var choice = new ComboBox { ItemsSource = choices, MinHeight = 33, MaxDropDownHeight = 270,
                IsEnabled = previous == null, Margin = new Thickness(0, 2, 0, 9) };
            var total = new TextBox { Width = 170, MaxLength = 6, MinHeight = 33 };
            var countLabel = Label("", 12, Muted);
            choice.SelectionChanged += (s, e) =>
            {
                var current = (RailCorrectionChoice)choice.SelectedItem;
                if (current == null) return;
                var existing = entries.FirstOrDefault(row => row.Uid == account.Uid && row.AnchorId == current.Result.Pull.Id);
                total.Text = (existing == null ? current.Draws : Math.Max(current.Draws, existing.Draws)).ToString(CultureInfo.InvariantCulture);
                countLabel.Text = "已有记录 " + current.Draws + " 抽";
            };
            choice.SelectedIndex = 0;
            form.Children.Add(choice);
            form.Children.Add(countLabel);
            form.Children.Add(HomeSettingsRow("实际抽数", total));
            var error = Label("", 12, Error);
            form.Children.Add(error);
            RailWishManual.Entry result = null;
            var submit = Action("保存校正", null, (s, e) =>
            {
                var current = (RailCorrectionChoice)choice.SelectedItem;
                int count;
                if (!int.TryParse(total.Text, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < current.Draws || count > 100000)
                {
                    error.Text = "请输入不低于已有记录的抽数，上限为 100000。";
                    return;
                }
                result = new RailWishManual.Entry { Number = number, Uid = account.Uid, Pool = current.Result.Pull.Pool,
                    AnchorId = current.Result.Pull.Id, Draws = count, Period = current.Period == null ? null : current.Period.Key,
                    Timestamp = current.Result.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    Name = current.Result.Rank == 5 ? current.Result.Item : "期内进度" };
                dialog.DialogResult = true;
            });
            submit.IsDefault = true;
            submit.HorizontalAlignment = HorizontalAlignment.Right;
            submit.Margin = new Thickness(0, 8, 0, 0);
            Emphasize(submit);
            form.Children.Add(submit);
            dialog.Content = form;
            return ShowLauncherDialog(dialog) == true ? result : null;
        }

        private Window WishManualDialog(string title, double width, double height)
        {
            return new Window { Owner = this, Title = title, Width = width, Height = height, MinHeight = 350,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Background = Canvas,
                Foreground = Ink, FontFamily = FontFamily, Resources = Resources };
        }
    }
}
