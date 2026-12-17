using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly Dictionary<Game, string> wishUids = new Dictionary<Game, string>();
        private int wishTab;
        private FrameworkElement WishPage()
        {
            wishGame = State.VisibleSupportedGame(wishGame ?? Model.Game, game => game.SupportsWishes);
            if (wishGame == null) return PageLayout("抽卡分析", "\uE9D9", HiddenGamesPlaceholder("当前展示的游戏没有可用抽卡分析，可在全部游戏中启用原神或崩坏·星穹铁道。"));
            Game target = wishGame;
            var archive = new WishArchive(State.WishArchivePath(target), target);
            var manualStore = new RailWishManual(State.RailWishManualPath);
            WishArchive.Account[] accounts = Array.Empty<WishArchive.Account>(); RailWishManual.Entry[] manual = Array.Empty<RailWishManual.Entry>();
            WishResult[] history = Array.Empty<WishResult>();
            var cancellation = new CancellationTokenSource();
            var panel = new Grid { RowSpacing = 12 }; for (int i = 0; i < 2; i++) panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); panel.RowDefinitions.Add(new RowDefinition());
            panel.Unloaded += (s, e) => cancellation.Cancel();
            var actions = new Grid { ColumnSpacing = 6, HorizontalAlignment = HorizontalAlignment.Left };
            var uid = new ComboBox { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "选择账号", DisplayMemberPath = "Uid" }; actions.Children.Add(uid);
            var progress = Ui.Text("正在读取记录…", 12, false, true);
            var resultHost = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            Grid.SetRow(resultHost, 2); panel.Children.Add(resultHost);
            var filters = new Grid { ColumnSpacing = 12 }; filters.ColumnDefinitions.Add(new ColumnDefinition()); filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filters.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); filters.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var filterBody = Ui.Stack(6); var fields = new Grid { ColumnSpacing = 6 };
            var start = new CalendarDatePicker { PlaceholderText = "起始年月", MinWidth = 0, DateFormat = "{year.full}-{month.integer(2)}", FontSize = 12 };
            var end = new CalendarDatePicker { PlaceholderText = "结束年月", MinWidth = 0, DateFormat = "{year.full}-{month.integer(2)}", FontSize = 12 };
            var clear = Ui.Button("清除年月筛选", () => { start.Date = end.Date = null; }); clear.Content = Ui.Icon("\uE894", 13); clear.MinWidth = 28; clear.Padding = new Thickness(3);
            var poolNames = new[] { "全部卡池（分池）", "全部卡池" }.Concat(WishArchive.Names(target)).ToArray();
            var pool = new ComboBox { ItemsSource = poolNames, SelectedIndex = 0 };
            var rank = new ComboBox { ItemsSource = new[] { "四星与五星", "全部星级", "五星", "四星", "三星", "未识别" }, SelectedIndex = 0 };
            var kind = new ComboBox { ItemsSource = new[] { "角色", target.IsRail ? "角色与光锥" : "角色与武器", target.IsRail ? "光锥" : "武器" }, SelectedIndex = State.WishItemFilter(target) };
            var query = new TextBox { PlaceholderText = "搜索角色 / 武器", FontSize = 13, Width = 190, Height = 34, Margin = new Thickness(7, 0, 0, 0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(query, "搜索角色或武器");
            ToolTipService.SetToolTip(query, "搜索角色、武器或物品编号");
            var filterSummary = Ui.Text("", 11, false, true);
            filterSummary.TextWrapping = TextWrapping.NoWrap; filterSummary.TextTrimming = TextTrimming.CharacterEllipsis;
            var filterButton = Ui.Button("筛选", () => _ = SafeAsync(async () =>
            {
                var poolDraft = new ComboBox { ItemsSource = poolNames.Select(L10n.T).ToArray(), SelectedIndex = pool.SelectedIndex, HorizontalAlignment = HorizontalAlignment.Stretch };
                var rankDraft = new ComboBox { ItemsSource = rank.Items.Cast<string>().Select(L10n.T).ToArray(), SelectedIndex = rank.SelectedIndex, HorizontalAlignment = HorizontalAlignment.Stretch };
                var kindDraft = new ComboBox { ItemsSource = kind.Items.Cast<string>().Select(L10n.T).ToArray(), SelectedIndex = kind.SelectedIndex, HorizontalAlignment = HorizontalAlignment.Stretch };
                var form = Ui.Stack(12); form.MinWidth = 300;
                form.Children.Add(Ui.Text("卡池", 13, true)); form.Children.Add(poolDraft);
                form.Children.Add(Ui.Text("星级", 13, true)); form.Children.Add(rankDraft);
                form.Children.Add(Ui.Text("物品类型", 13, true)); form.Children.Add(kindDraft);
                var reset = Ui.Button("重置筛选", () => { poolDraft.SelectedIndex = 0; rankDraft.SelectedIndex = 0; kindDraft.SelectedIndex = 1; });
                reset.MinHeight = 30; reset.Padding = new Thickness(8, 0, 8, 0); reset.HorizontalAlignment = HorizontalAlignment.Right;
                var caption = new Grid { ColumnSpacing = 12, MinWidth = 300 }; caption.ColumnDefinitions.Add(new()); caption.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                caption.Children.Add(Ui.Text("抽卡筛选", 21, true)); Grid.SetColumn(reset, 1); caption.Children.Add(reset);
                if (await Dialog("抽卡筛选", form, "应用", configure: dialog => dialog.Title = caption) != ContentDialogResult.Primary) return;
                pool.SelectedIndex = poolDraft.SelectedIndex; rank.SelectedIndex = rankDraft.SelectedIndex; kind.SelectedIndex = kindDraft.SelectedIndex;
            }), "\uE71C");
            FrameworkElement[] inputs = { start, end, clear, filterButton, filterSummary }; double[] widths = { L10n.Chinese ? 104 : 120, L10n.Chinese ? 104 : 120, 28, L10n.Chinese ? 96 : 128, 0 };
            for (int i = 0; i < inputs.Length; i++)
            {
                var input = inputs[i]; fields.ColumnDefinitions.Add(new ColumnDefinition { Width = widths[i] == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[i]) });
                input.MinWidth = 0; input.Height = i == 4 ? double.NaN : 34; input.HorizontalAlignment = HorizontalAlignment.Stretch;
                if (i == 4) input.VerticalAlignment = VerticalAlignment.Center;
                if (input is Control control) { control.FontSize = 12; control.Padding = new Thickness(6, 3, 6, 3); }
                Grid.SetColumn(input, i); fields.Children.Add(input);
            }
            fields.RowSpacing = 6;
            fields.SizeChanged += (s, e) =>
            {
                bool compact = e.NewSize.Width < (L10n.Chinese ? 390 : 450);
                if (Equals(fields.Tag, compact)) return; fields.Tag = compact;
                fields.ColumnDefinitions.Clear(); fields.RowDefinitions.Clear();
                for (int column = 0; column < (compact ? 2 : 5); column++) fields.ColumnDefinitions.Add(new ColumnDefinition { Width = compact ? new GridLength(1, GridUnitType.Star) : widths[column] == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[column]) });
                for (int row = 0; row < (compact ? 3 : 1); row++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int i = 0; i < inputs.Length; i++) { Grid.SetColumn(inputs[i], compact ? i % 2 : i); Grid.SetRow(inputs[i], compact ? i / 2 : 0); }
                Grid.SetColumnSpan(filterSummary, compact ? 2 : 1);
            };
            filterBody.Children.Add(fields);
            var latest = new ContentControl { Width = 242, VerticalContentAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            bool tabAnimating = false;
            var chartTabs = new Grid { ColumnSpacing = 5 }; var tabButtons = new List<Button>(); string[] tabNames = { "总览", "折线图", "出货柱状图", "卡片", "记录列表" };
            string[] tabIcons = { "\uE80F", "\uE9D2", "\uE9D5", "\uE8A5", "\uE8FD" };
            for (int i = 0; i < tabNames.Length; i++) { chartTabs.ColumnDefinitions.Add(new ColumnDefinition()); int tab = i; var button = Ui.Button(tabNames[i], () => _ = SelectChart(tab), tabIcons[i]); button.HorizontalAlignment = HorizontalAlignment.Stretch; button.MinHeight = 32; button.Padding = new Thickness(6, 2, 6, 2); Grid.SetColumn(button, i); chartTabs.Children.Add(button); tabButtons.Add(button); }
            filterBody.Children.Add(chartTabs);
            WishDisplay221.FitCommands(chartTabs);
            filters.Children.Add(filterBody); Grid.SetColumn(latest, 1); filters.Children.Add(latest); Grid.SetRow(filters, 1); panel.Children.Add(filters);
            var heading = Ui.Stack(3); heading.Children.Add(actions); heading.Children.Add(progress); panel.Children.Add(heading);
            bool reading = false; int analysisGeneration = 0;
            WishArchive.Account Selected() => uid.SelectedItem as WishArchive.Account;
            async Task Analyze()
            {
                int generation = ++analysisGeneration; var account = Selected();
                if (account == null) { history = Array.Empty<WishResult>(); Draw(); return; }
                wishUids[target] = account.Uid;
                var pulls = account.Records.Values.Concat(manual.Where(e => e.Uid == account.Uid).Select(e => e.ToPull())).ToArray();
                var analyzed = await Task.Run(() => WishResult.Analyze(target, pulls, account.Timezone, cancellation.Token), cancellation.Token);
                if (generation != analysisGeneration || cancellation.IsCancellationRequested) return; history = analyzed; Draw();
            }
            async Task Load(string preferred = null)
            {
                reading = true;
                var loaded = await Task.Run(() => (archive.Load(), target.IsRail ? manualStore.Load() : Array.Empty<RailWishManual.Entry>()));
                if (cancellation.IsCancellationRequested) return; accounts = loaded.Item1; manual = loaded.Item2;
                var local = manual.Select(e => e.Uid).Distinct().Except(accounts.Select(a => a.Uid)).Select(id => new WishArchive.Account { Uid = id, Language = "zh-cn", Timezone = RailWishManual.Timezone(id) });
                var all = accounts.Concat(local).OrderBy(a => a.Uid).ToArray(); uid.ItemsSource = all;
                wishUids.TryGetValue(target, out string previous); uid.SelectedItem = all.FirstOrDefault(a => a.Uid == (preferred ?? previous)) ?? all.FirstOrDefault(); reading = false;
                progress.Text = all.Length == 0 ? "先打开游戏内抽卡历史，再自动同步；也可导入已有 JSON 备份。" : "数据保存在本地，导出不包含星铁手动补录。";
                await Analyze();
            }
            async Task Sync(string link = null)
            {
                if (reading) return; reading = true; actions.IsHitTestVisible = false; actions.Opacity = .5;
                try
                {
                    var account = await WishSync.Fetch(target, State.GamePath(target), new Progress<string>(p => progress.Text = p), cancellation.Token, link);
                    if (account == null) { progress.Text = "未获取到记录，请打开游戏内历史后重试。"; return; }
                    int added = 0; await Task.Run(() => archive.Merge(new[] { account }, out added));
                    await Load(account.Uid); ShowNotice("同步完成，新增 " + added + " 条记录。");
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { progress.Text = error.Message; ShowNotice(error.Message, true); }
                finally { reading = false; actions.IsHitTestVisible = true; actions.Opacity = 1; }
            }
            var syncMenu = new MenuFlyout();
            var syncContent = Ui.Horizontal(8); syncContent.HorizontalAlignment = HorizontalAlignment.Center;
            syncContent.Children.Add(Ui.Icon("\uE895", 15)); syncContent.Children.Add(Ui.Label("自动同步", 13, true));
            var syncButton = new SplitButton { Content = syncContent, Flyout = syncMenu, MinHeight = 36, MinWidth = 150, Tag = "PhainonAccent", HorizontalContentAlignment = HorizontalAlignment.Center };
            syncButton.Loaded += (s, e) => Ui.PaintAccent(syncButton); Ui.PaintAccent(syncButton);
            syncButton.Click += (s, e) => _ = Sync(); actions.Children.Add(syncButton);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(syncButton, L10n.T("自动同步"));
            void SyncCommand(string title, string glyph, Func<Task> action)
            {
                var command = new MenuFlyoutItem { Text = L10n.T(title), Icon = Ui.Icon(glyph, 15) };
                command.Click += (s, e) => { if (!reading) _ = SafeAsync(action); }; syncMenu.Items.Add(command);
            }
            SyncCommand("从链接同步", "\uE71B", async () =>
            { var text = new TextBox { MinWidth = 300, PlaceholderText = "粘贴官方抽卡历史链接", AcceptsReturn = true, Height = 100 }; if (await Dialog("从链接同步", text, "同步") == ContentDialogResult.Primary) await Sync(text.Text.Trim()); });
            SyncCommand("导入 JSON", "\uE8B5", async () =>
            { string file = await PickFile(new[] { ".json" }); if (file == null) return; int added = 0; await Task.Run(() => archive.Import(file, out added)); await Load(); ShowNotice("已导入 " + added + " 条记录。"); });
            SyncCommand("导出当前 UID", "\uE898", async () =>
            {
                var account = Selected(); if (account == null || account.Records.Count == 0) { ShowNotice("当前账号没有可导出的官方记录。"); return; }
                string file = await SaveFile(target.ShortName + "-" + account.Uid); if (file == null) return;
                var protectedFiles = Game.All.Where(game => game.SupportsWishes).Select(g => State.WishArchivePath(g)).Concat(new[] { State.RailWishManualPath, State.PlayTimePath, Path.Combine(DataDirectory, "launcher.json"), Path.Combine(DataDirectory, "fps_config.json") });
                if (protectedFiles.Any(p => string.Equals(Path.GetFullPath(p), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase))) throw new IOException("请选择其他位置，避免覆盖本地存档或设置。");
                await Task.Run(() => archive.Export(file, new[] { account })); ShowNotice("已导出当前账号官方记录，手动补录保留在本地。");
            });
            if (target.IsRail) SyncCommand("本地补录", "\uE70F", async () => { string selected = await ManageRailRecords(Selected()); await Load(selected); });
            actions.Children.Add(Ui.Button("使用说明", () => _ = Dialog("抽卡分析使用方法", Ui.Text("1. 在游戏内打开祈愿/跃迁 → 查看详情 → 历史记录，并翻动几页。\n2. 星铁建议完全退出游戏，使缓存落盘，然后点击自动同步。也可使用官方历史链接。\n3. 导入 JSON 支持原有记录格式，自动去重并合并同账号数据。\n4. 选择游戏和 UID 查看对应记录，可按年月、卡池、星级和类型筛选。\n5. 星铁补录与校正仅存本地，不导出。\n6. 鼠标悬停折线图查看月份，点击锁定月份，再次点击切换，双击解除锁定。\n授权链接包含临时账号凭据，请勿转发。"), "知道了"), "\uE897"));
            uid.SelectionChanged += (s, e) => { if (!reading) _ = SafeAsync(Analyze); };
            WishResult[] Range()
            {
                DateTime from = start.Date.HasValue ? new DateTime(start.Date.Value.Year, start.Date.Value.Month, 1) : DateTime.MinValue;
                DateTime until = end.Date.HasValue ? new DateTime(end.Date.Value.Year, end.Date.Value.Month, 1).AddMonths(1) : DateTime.MaxValue;
                return history.Where(r => r.Time >= from && r.Time < until && (pool.SelectedIndex < 2 || r.Pull.Pool == WishArchive.Types(target)[pool.SelectedIndex - 2])).ToArray();
            }
            WishResult[] Filter() => Range().Where(r =>
                    (rank.SelectedIndex == 1 || rank.SelectedIndex == 0 && r.Rank >= 4 || rank.SelectedIndex >= 2 && r.Rank == (rank.SelectedIndex == 5 ? 0 : 7 - rank.SelectedIndex)) &&
                    (kind.SelectedIndex == 1 || kind.SelectedIndex == 0 && r.IsCharacter == true || kind.SelectedIndex == 2 && r.IsCharacter == false) &&
                    (query.Text.Length == 0 || r.Item.Contains(query.Text, StringComparison.CurrentCultureIgnoreCase) || L10n.T(r.Item).Contains(query.Text, StringComparison.CurrentCultureIgnoreCase) || r.Pull.ItemId.Contains(query.Text, StringComparison.Ordinal))).ToArray();
            void Draw()
            {
                filterSummary.Text = L10n.T(poolNames[Math.Max(0, pool.SelectedIndex)]) + " · " + L10n.T((string)rank.Items[Math.Max(0, rank.SelectedIndex)]) + " · " + L10n.T((string)kind.Items[Math.Max(0, kind.SelectedIndex)]);
                ToolTipService.SetToolTip(filterSummary, filterSummary.Text);
                filterButton.Background = Ui.Brush(pool.SelectedIndex != 0 || rank.SelectedIndex != 0 || kind.SelectedIndex != 1 ? IsLight ? "DCE5F4" : "3C4960" : IsLight ? "F0F0F0" : "383838");
                var gold = history.LastOrDefault(r => r.Rank == 5); latest.Content = LatestGold(gold);
                var selected = Filter();
                if (history.Length == 0) { resultHost.Content = Ui.Card(Ui.Text("暂无抽卡记录，请先同步、导入或补录。", 15)); return; }
                var range = Range();
                if (range.Length == 0 || selected.Length == 0 && wishTab == 4) { resultHost.Content = Ui.Card(Ui.Text("当前筛选没有记录。")); return; }
                var pending = query.Text.Length == 0 && rank.SelectedIndex <= 2 ? range.Where(r => WishDisplay221.PoolMatchesKind(r.Pull.Pool, kind.SelectedIndex)).ToArray() : Array.Empty<WishResult>();
                resultHost.Content = wishTab switch { 0 => WishOverviewNative(target, range), 1 => WishTrendNative(range, selected), 2 => WishGoldNative(target, selected, pending, pool.SelectedIndex == 0, false), 3 => WishGoldNative(target, selected, pending, pool.SelectedIndex == 0, true), _ => WishListNative(selected, pool.SelectedIndex == 0) };
            }
            pool.SelectionChanged += (s, e) => Draw(); rank.SelectionChanged += (s, e) => Draw(); kind.SelectionChanged += (s, e) => { State.SetWishItemFilter(target, kind.SelectedIndex); Draw(); }; query.TextChanged += (s, e) => Draw();
            start.DateChanged += (s, e) => Draw(); end.DateChanged += (s, e) => Draw();
            async Task SelectChart(int index)
            {
                wishTab = index; foreach (var button in tabButtons) button.Background = Ui.Brush(tabButtons.IndexOf(button) == index ? IsLight ? "E6E6E6" : "383838" : "00000000");
                if (tabAnimating) return; tabAnimating = true;
                try { await Ui.Fade(resultHost, 1, 0, State.TransitionMilliseconds / 2); Draw(); await Ui.Fade(resultHost, 0, 1, State.TransitionMilliseconds / 2, 8); }
                finally { tabAnimating = false; }
            }
            for (int i = 0; i < tabButtons.Count; i++) if (i == wishTab) tabButtons[i].Background = Ui.Brush(IsLight ? "E6E6E6" : "383838");
            for (int i = 0; i < actions.Children.Count; i++)
            {
                actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var action = (FrameworkElement)actions.Children[i]; Grid.SetColumn(action, i);
                action.MinWidth = i == 0 ? 180 : i == 1 ? 168 : 110;
                if (action is Control control) { control.FontSize = 12; control.Padding = new Thickness(7, 4, 7, 4); }
            }
            filters.SizeChanged += (s, e) =>
            {
                bool narrow = e.NewSize.Width < (L10n.Chinese ? 740 : 860); latest.Width = 242; latest.HorizontalAlignment = HorizontalAlignment.Right;
                filters.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : GridLength.Auto;
                Grid.SetColumnSpan(filterBody, narrow ? 2 : 1); Grid.SetRow(latest, narrow ? 1 : 0); Grid.SetColumn(latest, narrow ? 0 : 1); Grid.SetColumnSpan(latest, narrow ? 2 : 1);
                latest.Margin = new Thickness(0, narrow ? 10 : 0, 0, 0);
            };
            panel.Loaded += (s, e) => _ = SafeAsync(() => Load());
            return PageLayout("抽卡分析", "\uE9D9", panel, target, game => _ = SwitchGame(() => wishGame = game), headerExtra: query, gameFilter: game => game.SupportsWishes);
        }
        private FrameworkElement LatestGold(WishResult gold)
        {
            var grid = new Grid { ColumnSpacing = 10 }; grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = Ui.Stack(2); text.VerticalAlignment = VerticalAlignment.Center; var title = Ui.Text("最近出金", 17, true); title.LineHeight = 21; text.Children.Add(title);
            var name = Ui.Text(gold?.Item ?? "暂无记录", 12); name.LineHeight = 15; name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; text.Children.Add(name);
            if (gold != null) { var note = Ui.Text((gold.Interval ?? 1) + " 抽 · " + gold.Pool + " · " + gold.Time.ToString("MM/dd"), 10, false, true); note.LineHeight = 13; note.TextWrapping = TextWrapping.NoWrap; note.TextTrimming = TextTrimming.CharacterEllipsis; text.Children.Add(note); var image = Portrait(gold, 48); Grid.SetColumn(image, 1); grid.Children.Add(image); }
            grid.Children.Add(text); return Ui.Card(grid, 7);
        }
        private FrameworkElement WishOverviewNative(Game game, WishResult[] results)
        {
            int columns = game.IsRail ? 3 : 4;
            var body = Ui.Stack(14); var metrics = new Grid { ColumnSpacing = 10, RowSpacing = 10 }; for (int i = 0; i < columns; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
            var eligible = WishArchive.Types(game).Where(p => WishBanners.HasOdds(game, p)).ToArray();
            int count = 2 + eligible.Length; for (int i = 0; i < (count + columns - 1) / columns; i++) metrics.RowDefinitions.Add(new RowDefinition { Height = new GridLength(96) });
            for (int i = 0; i < count; i++)
            {
                string label, value, note;
                if (i == 0) { int total = results.Sum(r => r.Draws), limited = results.Where(r => WishBanners.IsLimitedPool(game, r.Pull.Pool)).Sum(r => r.Draws); label = "总抽数"; value = total.ToString("N0"); note = "限定 " + limited + " 抽 · 常驻 " + (total - limited) + " 抽"; }
                else if (i == 1)
                {
                    var gold = results.Where(r => r.Rank == 5).ToArray(); label = "五星记录"; value = gold.Length.ToString("N0");
                    var ch = gold.Where(r => r.IsCharacter == true).ToArray(); var gear = gold.Where(r => r.IsCharacter == false).ToArray();
                    int standard = ch.Count(r => WishBanners.IsStandardGold(game, r)), standardGear = gear.Count(r => WishBanners.IsStandardGold(game, r));
                    note = "限定角色 " + (ch.Length - standard) + " · 常驻角色 " + standard + "\n限定" + (game.IsRail ? "光锥 " : "武器 ") + (gear.Length - standardGear) + " · 常驻 " + standardGear;
                }
                else
                {
                    string type = eligible[i - 2]; label = WishArchive.Names(game)[Array.IndexOf(WishArchive.Types(game), type)] + "小保底不歪率";
                    var samples = results.Where(r => r.Pull.Pool == type && r.SmallGuarantee && r.Featured.HasValue).ToArray(); int wins = samples.Count(r => r.Featured == true);
                    value = samples.Length == 0 ? "—" : (wins / (double)samples.Length).ToString("P1"); note = samples.Length == 0 ? "暂无可判定样本" : wins + " / " + samples.Length + " 次";
                }
                var card = Ui.MetricCard(Ui.MetricContent(label, value, note)); Grid.SetColumn(card, i % columns); Grid.SetRow(card, i / columns); metrics.Children.Add(card);
            }
            body.Children.Add(metrics); var pools = Ui.Stack(9); pools.Children.Add(Ui.Heading("卡池统计", "\uE9D2", 17));
            foreach (string type in WishArchive.Types(game))
            {
                var selected = results.Where(r => r.Pull.Pool == type).ToArray(); if (selected.Length == 0) continue; var intervals = selected.Where(r => r.Interval.HasValue).Select(r => r.Interval.Value).ToArray();
                pools.Children.Add(Ui.Row(selected[0].Pool, Ui.Text(selected.Sum(r => r.Draws) + " 抽 · " + selected.Count(r => r.Rank == 5) + " 五星 / " + selected.Count(r => r.Rank == 4) + " 四星", 13, true),
                    "距上次五星 " + selected.Last().SinceGold + " 抽 · 平均间隔 " + (intervals.Length == 0 ? "—" : intervals.Average().ToString("F1")) + " 抽"));
            }
            body.Children.Add(Ui.Card(pools)); body.Children.Add(Ui.Text("统计按当前筛选；五星间隔按同池全部已保存记录计算，可跨月。缺少前序记录时按现有抽数累计。", 12, false, true)); return Ui.Scroll(body);
        }
        private FrameworkElement WishTrendNative(WishResult[] results, WishResult[] filtered)
        {
            var body = new Grid { RowSpacing = 12 }; body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition()); var switches = Ui.Horizontal(14); string[] names = { "抽数（左轴）", "五星（右轴）", "四星（右轴）" };
            var checks = names.Select(n => new CheckBox { Content = n, IsChecked = true }).ToArray(); foreach (var check in checks) switches.Children.Add(check); body.Children.Add(switches);
            var layout = new Grid { ColumnSpacing = 12 }; layout.ColumnDefinitions.Add(new ColumnDefinition()); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(244) });
            var host = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch }; var detail = Ui.Stack(9); layout.Children.Add(host); var detailScroll = Ui.Scroll(detail); Grid.SetColumn(detailScroll, 1); layout.Children.Add(detailScroll); var chartCard = Ui.Card(layout); Grid.SetRow(chartCard, 1); body.Children.Add(chartCard);
            DateTime first = new DateTime(results.First().Time.Year, results.First().Time.Month, 1), last = new DateTime(results.Last().Time.Year, results.Last().Time.Month, 1);
            var months = new List<DateTime>(); for (var m = first; m <= last; m = m.AddMonths(1)) months.Add(m);
            void Build()
            {
                var groups = months.Select(m => filtered.Where(r => r.Time >= m && r.Time < m.AddMonths(1)).ToArray()).ToArray();
                var totals = months.Select(m => results.Where(r => r.Time >= m && r.Time < m.AddMonths(1)).Sum(r => r.Draws)).ToArray();
                double[][] values = { totals.Select(t => checks[0].IsChecked == true ? (double)t : 0).ToArray(), groups.Select(a => checks[1].IsChecked == true ? (double)a.Count(r => r.Rank == 5) : 0).ToArray(), groups.Select(a => checks[2].IsChecked == true ? (double)a.Count(r => r.Rank == 4) : 0).ToArray() };
                var chart = new NativeChart(months.Select(m => m.ToString("yyyy-MM")).ToArray(), values, names, true);
                chart.Hover += index =>
                {
                    if (index < 0) return; var current = groups[index]; detail.Children.Clear(); detail.Children.Add(Ui.Text(months[index].ToString(L10n.Chinese ? "yyyy 年 MM 月" : "Y"), 17, true));
                    detail.Children.Add(Ui.Text(totals[index] + " 抽", 15, true));
                    var gold = current.Where(r => r.Rank == 5).ToArray(); var four = current.Where(r => r.Rank == 4).ToArray();
                    var goldHeading = Ui.Text("五星出货 · " + gold.Length, 13, true); goldHeading.Foreground = Ui.Brush("E3AD61"); detail.Children.Add(goldHeading);
                    if (gold.Length == 0) detail.Children.Add(Ui.Text("本月暂无五星记录", 11, false, true));
                    foreach (var pool in gold.GroupBy(r => r.Pull.Pool))
                    {
                        detail.Children.Add(Ui.Text(pool.First().Pool, 11, false, true));
                        foreach (var result in pool) { var row = Ui.Horizontal(7); row.Children.Add(Portrait(result, 27)); row.Children.Add(Ui.Text(result.Item, 12)); detail.Children.Add(row); }
                    }
                    var fourHeading = Ui.Text("四星出货 · " + four.Length, 13, true); fourHeading.Foreground = Ui.Brush("C2ADE4"); detail.Children.Add(fourHeading);
                    if (four.Length == 0) detail.Children.Add(Ui.Text("本月暂无四星记录", 11, false, true));
                    var portraits = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 39, ItemHeight = 39, MaximumRowsOrColumns = 6 };
                    foreach (var item in four.GroupBy(r => r.ItemKey))
                    {
                        var tile = new Grid { Width = 36, Height = 36 }; tile.Children.Add(Portrait(item.First(), 33));
                        ToolTipService.SetToolTip(tile, item.First().Item + (item.Count() > 1 ? " ×" + item.Count() : ""));
                        if (item.Count() > 1) tile.Children.Add(new Border { Child = Ui.Text(item.Count().ToString(), 9, true), Padding = new Thickness(3, 0, 3, 0), Background = Ui.Brush("E02A203B"), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom });
                        portraits.Children.Add(tile);
                    }
                    detail.Children.Add(portraits);
                };
                host.Content = chart; detail.Children.Clear(); detail.Children.Add(Ui.Text("悬停查看月份\n单击锁定，双击解除。", 12, false, true));
            }
            foreach (var check in checks) check.Click += (s, e) => Build(); Build(); return body;
        }
        private FrameworkElement WishGoldNative(Game game, WishResult[] results, WishResult[] progress, bool grouped, bool cards)
        {
            var layout = new Grid { RowSpacing = 8 };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); layout.RowDefinitions.Add(new RowDefinition());
            var fixedHeader = Ui.Stack(6); fixedHeader.Children.Add(Ui.Text("每次出五星的抽数", 16, true));
            var jumps = new CompactWrap221 { Spacing = 5 }; if (grouped) fixedHeader.Children.Add(jumps);
            layout.Children.Add(fixedHeader);
            var body = Ui.Stack(12); var scroll = Ui.Scroll(body); Grid.SetRow(scroll, 1); layout.Children.Add(scroll);
            var display = WishDisplay221.GoldRows(results, progress);
            var groups = grouped ? WishArchive.Types(game).Select(type => (Type: type, Rows: display.Where(row => row.Pull.Pool == type).ToArray())).ToArray() : new[] { (Type: "", Rows: display) };
            var jumpButtons = new Dictionary<string, Button>(); var sections = new Dictionary<string, FrameworkElement>();
            foreach (var item in groups)
            {
                string name = grouped ? WishDisplay221.PoolName(game, item.Type) : ""; var group = item.Rows;
                var block = Ui.Stack(10); if (grouped) block.Children.Add(Ui.Text(name, 16, true));
                if (grouped)
                {
                    var jump = Ui.Button(name, () => { if (sections.TryGetValue(item.Type, out var section)) scroll.ChangeView(null, section.TransformToVisual(body).TransformPoint(new Windows.Foundation.Point()).Y, null, State.TransitionMilliseconds == 0); });
                    jump.MinHeight = 30; jump.Height = 32; jump.MinWidth = 76; jump.Padding = new Thickness(10, 0, 10, 0);
                    if (jump.Content is TextBlock label) label.FontSize = 12;
                    jumps.Children.Add(jump); jumpButtons[item.Type] = jump;
                }
                if (group.Length == 0) block.Children.Add(Ui.Text("当前筛选没有记录。", 12, false, true));
                var cardGrid = new Grid { ColumnSpacing = 12, RowSpacing = 12 }; var cardTiles = new List<FrameworkElement>();
                foreach (var result in group)
                {
                    bool isPending = result.Rank != 5; int pulls = isPending ? result.SinceGold : result.Interval ?? result.Draws;
                    string color = pulls < 40 ? "51B88B" : pulls <= 74 ? "D9B449" : "DC6F70";
                    var grid = new Grid { ColumnSpacing = 13, Padding = new Thickness(0, 6, 0, 6) }; grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cards ? 62 : 52) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    grid.Children.Add(isPending ? Ui.Text("？", 30, true) : Portrait(result, cards ? 62 : 52));
                    var content = Ui.Stack(5);
                    var titleLine = new CompactWrap221 { Spacing = 8 }; titleLine.Children.Add(Ui.Text(isPending ? "尚未出五星" : result.Item, 16, true));
                    if (isPending && !grouped) titleLine.Children.Add(Ui.Text(result.Pool, 12, false, true));
                    content.Children.Add(titleLine);
                    var badges = Ui.Horizontal(6); badges.Children.Add(Ui.Text(result.Time.ToString("yyyy-MM-dd") + (isPending ? "" : " · 5⭐"), 11, false, true));
                    if (!isPending && result.IsNew) badges.Children.Add(Badge("new", "629B79"));
                    if (!isPending && result.Featured == false) badges.Children.Add(Badge("歪", "C14E5C"));
                    if (!isPending && pulls < 40) badges.Children.Add(Badge("超欧", "329D76"));
                    if (!isPending && pulls > 80) badges.Children.Add(Badge("超非", "C14E5C")); content.Children.Add(badges);
                    if (cards)
                    {
                        var tile = Ui.Stack(6); tile.HorizontalAlignment = HorizontalAlignment.Center;
                        var picture = isPending ? (FrameworkElement)Ui.Text("？", 36, true) : Portrait(result, 68); picture.HorizontalAlignment = HorizontalAlignment.Center; tile.Children.Add(picture);
                        tile.Children.Add(Ui.Text(isPending ? "尚未出五星" : result.Item, 16, true));
                        if (isPending && !grouped) tile.Children.Add(Ui.Text(result.Pool, 12, false, true));
                        var total = Ui.Text(pulls + " 抽", 24, true); total.Foreground = Ui.Brush(color); total.HorizontalAlignment = HorizontalAlignment.Center; tile.Children.Add(total);
                        var tags = Ui.Horizontal(5); if (!isPending && result.Featured == false) tags.Children.Add(Badge("歪", "C14E5C")); if (!isPending && result.IsNew) tags.Children.Add(Badge("new", "629B79"));
                        if (!isPending && pulls < 40) tags.Children.Add(Badge("超欧", "329D76")); if (!isPending && pulls > 80) tags.Children.Add(Badge("超非", "C14E5C")); tile.Children.Add(tags);
                        tile.Children.Add(Ui.Text(result.Time.ToString("yyyy-MM-dd") + (isPending ? "" : " · 5⭐"), 11, false, true));
                        var card = Ui.Card(tile, 13); cardTiles.Add(card); cardGrid.Children.Add(card); continue;
                    }
                    if (!cards)
                    {
                        var bar = new Grid { Height = 13, Background = Ui.Brush(IsLight ? "15000000" : "15FFFFFF"), CornerRadius = new CornerRadius(6) };
                        var fill = new Border { Background = Ui.Brush(color), HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(6) };
                        bar.Children.Add(fill); bar.SizeChanged += (s, e) => fill.Width = Math.Max(4, e.NewSize.Width * Math.Min(1, pulls / 90d)); content.Children.Add(bar);
                    }
                    var count = Ui.Text(pulls + " 抽", 18, true); count.Foreground = Ui.Brush(color); Grid.SetColumn(count, 2); grid.Children.Add(count); Grid.SetColumn(content, 1); grid.Children.Add(content); block.Children.Add(grid);
                }
                if (cards)
                {
                    int columns = 0;
                    cardGrid.SizeChanged += (s, e) =>
                    {
                        int count = Math.Clamp((int)(e.NewSize.Width / 195), 1, 6); if (count == columns) return; columns = count;
                        cardGrid.ColumnDefinitions.Clear(); cardGrid.RowDefinitions.Clear(); for (int c = 0; c < columns; c++) cardGrid.ColumnDefinitions.Add(new ColumnDefinition());
                        for (int r = 0; r < (cardTiles.Count + columns - 1) / columns; r++) cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                        for (int i = 0; i < cardTiles.Count; i++) { Grid.SetColumn(cardTiles[i], i % columns); Grid.SetRow(cardTiles[i], i / columns); }
                    };
                    block.Children.Add(cardGrid);
                }
                FrameworkElement section = cards ? block : Ui.Card(block); body.Children.Add(section); if (grouped) sections[item.Type] = section;
            }
            scroll.ViewChanged += (s, e) => {
                if (e.IsIntermediate || !grouped) return;
                string active = sections.LastOrDefault(item => item.Value.TransformToVisual(body).TransformPoint(new Windows.Foundation.Point()).Y <= scroll.VerticalOffset + 25).Key ?? sections.Keys.FirstOrDefault();
                foreach (var item in jumpButtons) item.Value.Background = Ui.Brush(item.Key == active ? IsLight ? "E6E6E6" : "383838" : "00000000");
            };
            return layout;
        }
        private static FrameworkElement Badge(string text, string color)
        { var label = Ui.Text(text, 10, true); label.Foreground = Ui.Brush("FFFFFF"); return new Border { Child = label, Background = Ui.Brush(color), Padding = new Thickness(6, 2, 6, 2), CornerRadius = new CornerRadius(4) }; }
        private static FrameworkElement Portrait(WishResult result, double size)
        { return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8), Background = Ui.Brush(result.Rank == 5 ? "BF8749" : result.Rank == 4 ? "AC94CC" : "666666"), Child = new Image { Source = Ui.Image(result.Picture, (int)(size * 2)), Stretch = Stretch.Uniform } }; }
        private FrameworkElement WishListNative(WishResult[] results, bool grouped)
        {
            var list = new ListView { SelectionMode = ListViewSelectionMode.None, ItemsSource = results.Reverse().Select(r => new WishListItem(r)).ToArray() };
            var itemStyle = new Style(typeof(ListViewItem)); itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch)); itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0))); itemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 36d)); list.ItemContainerStyle = itemStyle;
            if (grouped)
            {
                var source = new Microsoft.UI.Xaml.Data.CollectionViewSource { Source = results.Reverse().GroupBy(r => r.Pull.Pool).Select(g => new WishListGroup { Name = g.First().Pool, Items = g.Select(r => new WishListItem(r)).ToList() }).ToArray(), IsSourceGrouped = true, ItemsPath = new PropertyPath("Items") };
                list.ItemsSource = source.View;
                list.GroupStyle.Add(new GroupStyle { HeaderTemplate = (DataTemplate)XamlReader.Load("<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"{Binding Name}\" FontSize=\"16\" FontWeight=\"SemiBold\" Margin=\"8,12,0,8\"/></DataTemplate>") });
            }
            list.ItemTemplate = (DataTemplate)XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
              <Grid Height="36" Padding="4,0" BorderThickness="0,0,0,1" BorderBrush="#14888888">
                <Grid.ColumnDefinitions><ColumnDefinition Width="42"/><ColumnDefinition Width="1.55*"/><ColumnDefinition Width=".55*"/><ColumnDefinition Width=".48*"/><ColumnDefinition Width="1.15*"/><ColumnDefinition Width="1.55*"/><ColumnDefinition Width=".84*"/></Grid.ColumnDefinitions>
                <Border Width="28" Height="28" CornerRadius="4" Background="{Binding Color}"><Image Source="{Binding Image}" Stretch="Uniform"/></Border>
                <TextBlock Grid.Column="1" Text="{Binding Item}" FontSize="12" Margin="5,0,4,0" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
                <TextBlock Grid.Column="2" Text="{Binding Rank}" Foreground="{Binding Color}" FontSize="12" Margin="5,0,4,0" VerticalAlignment="Center"/>
                <TextBlock Grid.Column="3" Text="{Binding New}" Foreground="#85BCFF" FontSize="11" Margin="5,0,4,0" VerticalAlignment="Center"/>
                <TextBlock Grid.Column="4" Text="{Binding Pool}" FontSize="12" Margin="5,0,4,0" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
                <TextBlock Grid.Column="5" Text="{Binding Time}" FontSize="11" Margin="5,0,4,0" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
                <TextBlock Grid.Column="6" Text="{Binding Source}" FontSize="11" Opacity=".7" Margin="5,0,4,0" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
              </Grid>
            </DataTemplate>
            """);
            var table = new Grid(); table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); table.RowDefinitions.Add(new RowDefinition());
            var header = new Grid { Padding = new Thickness(4, 6, 4, 6), Background = Ui.Brush(IsLight ? "E6E6E6" : "383838") };
            double[] widths = { 42, 1.55, .55, .48, 1.15, 1.55, .84 }; string[] titles = { "图像", "物品", "星级", "首次", "卡池", "抽取时间", "补录" };
            for (int i = 0; i < widths.Length; i++) { header.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(42) : new GridLength(widths[i], GridUnitType.Star) }); var text = Ui.Label(titles[i], i == 0 ? 11 : 12, true); text.TextTrimming = TextTrimming.CharacterEllipsis; ToolTipService.SetToolTip(text, L10n.T(titles[i])); text.Margin = new Thickness(5, 0, 4, 0); Grid.SetColumn(text, i); header.Children.Add(text); }
            table.Children.Add(header); Grid.SetRow(list, 1); table.Children.Add(list); return table;
        }
    }
    internal sealed class WishListItem
    {
        private readonly WishResult row;
        public WishListItem(WishResult row) { this.row = row; }
        public string Title => L10n.T(row.Item) + (row.IsNew ? "  new" : "") + (row.Featured == false ? "  " + L10n.T("歪") : "");
        public string Item => L10n.T(row.Item);
        public string New => row.IsNew ? "new" : "";
        public string Pool => L10n.T(row.Pool);
        public string Time => row.Time.ToString("yyyy-MM-dd HH:mm:ss");
        public string Source => L10n.T(row.Source);
        public string Detail => Pool + " · " + row.Time.ToString("yyyy-MM-dd HH:mm:ss") + (row.Source.Length > 0 ? " · " + Source : "");
        public string Rank => L10n.T(row.RankLabel);
        public Brush Color => Ui.Brush(row.Rank == 5 ? "D49C56" : row.Rank == 4 ? "B69AD9" : "888888");
        public ImageSource Image => Ui.Image(row.Picture, 88);
    }
    internal sealed class WishListGroup
    {
        private string name;
        public string Name { get => L10n.T(name); set => name = value; }
        public List<WishListItem> Items { get; set; }
    }
}
