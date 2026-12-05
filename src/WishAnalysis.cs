using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private static readonly string[] WishTabs = { "总览", "折线图", "出货柱状图", "卡片", "记录列表" };

        private void RenderWishAnalysis()
        {
            var page = new DockPanel { Margin = InteriorPageMargin };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            DockPanel.SetDock(header, Dock.Top);
            page.Children.Add(header);

            var games = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(games, Dock.Right);
            header.Children.Add(games);
            header.Children.Add(SectionTitle("抽卡分析", "\uE9D9", 29, FontWeights.Bold));
            var tabs = new Button[Game.All.Length];
            var views = new FrameworkElement[Game.All.Length];
            var content = new ContentControl { ClipToBounds = true, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch };
            int active = Array.IndexOf(Game.All, game);
            Action<int> show = index =>
            {
                active = index;
                if (views[index] == null) views[index] = CreateWishGameView(Game.All[index], page);
                content.Content = views[index];
                PaintWishTabs(tabs, index);
            };
            var select = AnimateTabs(() => active, show, content);
            for (int i = 0; i < Game.All.Length; i++)
            {
                int index = i;
                Game entry = Game.All[i];
                var tab = GameTab(entry, entry.Name, (s, e) => select(index));
                tabs[i] = tab;
                games.Children.Add(tab);
            }
            page.Children.Add(content);
            show(active);
            pageSlot.Content = page;
        }

        private FrameworkElement CreateWishGameView(Game target, FrameworkElement page)
        {
            var archive = new WishArchive(state.WishArchivePath(target), target);
            var manualStore = target.IsRail ? new RailWishManual(state.RailWishManualPath) : null;
            var accounts = new WishArchive.Account[0];
            var manualEntries = new RailWishManual.Entry[0];
            var layout = new DockPanel();
            var actions = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            var uid = WishSelector("抽卡账号 UID", 132);
            AddWishControl(actions, uid, true);
            Action<string> showAccounts = selected =>
            {
                var local = manualEntries.Select(row => row.Uid).Distinct(StringComparer.Ordinal)
                    .Except(accounts.Select(account => account.Uid), StringComparer.Ordinal)
                    .Select(id => new WishArchive.Account { Uid = id, Timezone = RailWishManual.Timezone(id), Language = "zh-cn" });
                SetWishAccounts(uid, accounts.Concat(local).OrderBy(account => account.Uid, StringComparer.Ordinal).ToArray(), selected);
            };
            var status = Label("", 13, Muted);
            status.TextWrapping = TextWrapping.Wrap;
            status.Margin = new Thickness(0, 0, 0, 8);
            status.Visibility = Visibility.Collapsed;
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            Action<string> report = message =>
            {
                status.Text = message;
                status.Visibility = message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            };

            CancellationTokenSource syncing = null, reading = null, analyzing = null;
            bool loaded = false, needsAnalysis = false, merging = false;
            var artworkRefresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            DateTime? nextArtwork = null;
            layout.Unloaded += (s, e) =>
            {
                artworkRefresh.Stop();
                if (syncing != null) syncing.Cancel();
                if (reading != null) reading.Cancel();
                if (analyzing != null) { needsAnalysis = true; analyzing.Cancel(); }
            };
            Button sync = null, fromLink = null;
            Action<string> beginSync = async link =>
            {
                if (!loaded || syncing != null) return;
                using (var operation = new CancellationTokenSource())
                {
                    syncing = operation;
                    sync.IsEnabled = false;
                    if (fromLink != null) fromLink.IsEnabled = false;
                    try
                    {
                        var progress = new Progress<string>(message =>
                        {
                            if (syncing == operation && !operation.IsCancellationRequested) report(message);
                        });
                        var account = await WishSync.Fetch(target, state.GamePath(target), progress, operation.Token, link);
                        if (operation.IsCancellationRequested) return;
                        if (account == null)
                        {
                            report("游戏接口暂未返回可同步的记录。较早的记录可从 JSON 备份导入。");
                            return;
                        }
                        int added;
                        merging = true;
                        actions.IsEnabled = false;
                        var merged = await Task.Run(() =>
                        {
                            int count;
                            var data = archive.Merge(new[] { account }, out count);
                            return Tuple.Create(data, count);
                        });
                        accounts = merged.Item1;
                        added = merged.Item2;
                        if (operation.IsCancellationRequested)
                        {
                            if (layout.IsLoaded) showAccounts(account.Uid);
                            else loaded = false;
                            return;
                        }
                        showAccounts(account.Uid);
                        var stored = accounts.First(entry => entry.Uid == account.Uid);
                        string result = target.ShortName + "同步完成，新增 " + added + " 条记录。";
                        report(stored.Records.Values.Any(pull => pull.ItemId.Length == 0)
                            ? result + " 部分记录暂缺物品编号，可以查看统计。"
                            : result);
                        SetStatus(result);
                    }
                    catch (OperationCanceledException) { }
                    catch (InvalidDataException error) { report(error.Message); }
                    catch (IOException) { report("无法读取缓存或保存抽卡记录。请检查游戏目录和启动器存档权限。"); }
                    catch (UnauthorizedAccessException) { report("无法访问抽卡缓存或启动器存档。请检查目录权限。"); }
                    catch (Exception) { report("同步抽卡记录时遇到错误，请重新打开游戏内的历史记录后再试。"); }
                    finally
                    {
                        syncing = null;
                        merging = false;
                        actions.IsEnabled = loaded;
                        sync.IsEnabled = true;
                        if (fromLink != null) fromLink.IsEnabled = true;
                    }
                }
            };
            sync = Action("自动同步", "\uE895", (s, e) => beginSync(null));
            Emphasize(sync);
            AddWishControl(actions, sync, false);
            if (target.IsRail)
            {
                fromLink = Action("从链接同步", null, (s, e) =>
                {
                    string link = AskWishLink();
                    if (link != null) beginSync(link);
                });
                AddWishControl(actions, fromLink, false);
                var manual = Action("手动补录", null, (s, e) => Run(() =>
                {
                    var selected = uid.SelectedItem as WishArchive.Account;
                    ManageRailWishes(manualStore, selected, changed =>
                    {
                        manualEntries = manualStore.Load();
                        showAccounts(changed);
                        SetStatus("星铁补录已更新。");
                    });
                }));
                AddWishControl(actions, manual, false);
            }
            var import = Action(target.IsRail ? "导入记录" : "导入 UIGF", null, (s, e) => Run(() =>
            {
                var picker = new OpenFileDialog { Title = target.IsRail ? "选择星铁 UIGF 或旧版 SRGF 备份"
                    : "选择小黑盒、芙芙启动器或其他工具的原神 UIGF 备份",
                    Filter = "抽卡记录|*.json", CheckFileExists = true };
                if (ShowFileDialog(picker) != true) return;
                var selected = uid.SelectedItem as WishArchive.Account;
                int added;
                accounts = archive.Import(picker.FileName, out added);
                showAccounts(selected == null ? null : selected.Uid);
                if (syncing == null) report("");
                SetStatus(target.ShortName + "导入完成，新增 " + added + " 条记录。");
            }));
            AddWishControl(actions, import, false);
            var export = Action("导出当前 UID", null, (s, e) => Run(() =>
            {
                var account = uid.SelectedItem as WishArchive.Account;
                if (account == null || account.Records.Count == 0) return;
                var picker = new SaveFileDialog { Title = "导出" + target.ShortName + "抽卡记录", Filter = "UIGF JSON|*.json",
                    FileName = target.ShortName + "-" + account.Uid + ".json", AddExtension = true };
                if (ShowFileDialog(picker) != true) return;
                if (Game.All.Any(entry => string.Equals(Path.GetFullPath(picker.FileName),
                    Path.GetFullPath(state.WishArchivePath(entry)), StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("请选择其他位置，避免覆盖本地抽卡存档。");
                if (string.Equals(Path.GetFullPath(picker.FileName), Path.GetFullPath(state.RailWishManualPath), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("请选择其他位置，避免覆盖星铁补录。");
                archive.Export(picker.FileName, new[] { account });
                SetStatus("抽卡记录已导出。");
            }));
            AddWishControl(actions, export, false);

            string history = target.IsRail ? "跃迁 → 查看详情 → 历史记录" : "祈愿 → 历史记录";
            string instructions = target.IsRail
                ? "在星铁中打开「" + history + "」，多翻几页，再完全退出游戏。回到这里点「自动同步」。已有工坊链接时，可点「从链接同步」。"
                : "保存原神游戏路径，在游戏内打开「" + history + "」，等列表载入后回来点「自动同步」。找不到新授权时，可重开游戏并翻页。";
            var guideBody = Label(instructions + "\n较早的记录可从 JSON 备份导入。", 13, Ink);
            guideBody.TextWrapping = TextWrapping.Wrap;
            guideBody.Margin = new Thickness(5, 7, 5, 0);
            var guide = new Expander { Header = "使用说明", Content = guideBody, Foreground = Ink,
                Margin = new Thickness(0, 0, 0, 10) };
            var heading = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            var cardColumn = new ColumnDefinition { Width = new GridLength(0) };
            heading.ColumnDefinitions.Add(cardColumn);
            for (int row = 0; row < 6; row++)
                heading.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heading.Children.Add(actions);
            Grid.SetRow(status, 1);
            Grid.SetColumnSpan(status, 2);
            heading.Children.Add(status);
            Grid.SetRow(guide, 2);
            Grid.SetColumnSpan(guide, 2);
            heading.Children.Add(guide);

            var latest = new ContentControl { Width = 242, HorizontalAlignment = HorizontalAlignment.Right,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            Grid.SetRow(latest, 5);
            Grid.SetColumnSpan(latest, 2);
            heading.Children.Add(latest);
            heading.SizeChanged += (s, e) =>
            {
                const double cardGap = 12;
                bool beside = e.NewSize.Width >= 635 + latest.Width + cardGap;
                cardColumn.Width = new GridLength(beside ? latest.Width + cardGap : 0);
                Grid.SetRow(latest, beside ? 3 : 5);
                Grid.SetRowSpan(latest, beside ? 2 : 1);
                Grid.SetColumn(latest, beside ? 1 : 0);
                Grid.SetColumnSpan(latest, beside ? 1 : 2);
                latest.Margin = beside ? new Thickness(cardGap, 0, 0, 0) : new Thickness(0, 8, 0, 0);
            };
            var filters = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            var from = new WishMonthPicker(this, "起始年月");
            var to = new WishMonthPicker(this, "结束年月");
            var pool = WishSelector("筛选卡池", 126, true);
            var rank = WishSelector("筛选星级", 114, true);
            var kind = WishSelector("筛选物品类型", 86, true);
            var search = new TextBox { MinWidth = 78, Height = 29, MinHeight = 0, Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 8, 4), ToolTip = "按名称或物品编号搜索" };
            AutomationProperties.SetName(search, "搜索抽卡物品");
            pool.ItemsSource = new[] { "全部卡池（分池）", "全部卡池" }.Concat(WishArchive.Names(target));
            pool.SelectedIndex = 0;
            rank.ItemsSource = new[] { "四星及五星", "全部星级", "5⭐", "4⭐", "3⭐", "未识别星级" };
            rank.SelectedIndex = 0;
            kind.ItemsSource = new[] { "全部物品", "仅角色", target.IsRail ? "仅光锥" : "仅武器" };
            kind.SelectedIndex = 1;
            foreach (Control child in new Control[] { from.Button, to.Button, pool, rank, kind, search })
                AddWishControl(filters, child, child == search);
            Grid.SetRow(filters, 3);
            heading.Children.Add(filters);
            DockPanel.SetDock(heading, Dock.Top);
            layout.Children.Add(heading);

            var tabBar = new Grid();
            var tabButtons = new Button[WishTabs.Length];
            var body = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch };
            int tab = 0;
            var trendSeries = new[] { true, true, true };
            WishResult[] records = new WishResult[0];
            Action refresh = () =>
            {
                if (!loaded || analyzing != null) return;
                var current = uid.SelectedItem as WishArchive.Account;
                export.IsEnabled = current != null && current.Records.Count != 0;
                filters.Visibility = tabBar.Visibility = latest.Visibility =
                    records.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                PaintWishTabs(tabButtons, tab);
                if (records.Length == 0)
                {
                    body.Content = WishEmpty("还没有" + target.ShortName + "抽卡记录",
                        "打开游戏内的「" + history + "」后点击「自动同步」，也可导入现有备份。");
                    return;
                }
                DateTime first = from.Month ?? DateTime.MinValue;
                DateTime last = to.Month.HasValue && to.Month.Value < new DateTime(9999, 12, 1)
                    ? to.Month.Value.AddMonths(1).AddTicks(-1) : DateTime.MaxValue;
                bool grouped = pool.SelectedIndex == 0;
                string selectedPool = pool.SelectedIndex < 2 ? "" : WishArchive.Types(target)[pool.SelectedIndex - 2];
                int selectedRank = rank.SelectedIndex;
                int selectedKind = kind.SelectedIndex;
                string query = search.Text.Trim();
                var range = records.Where(result => result.Time >= first && result.Time <= last &&
                    (selectedPool.Length == 0 || result.Pull.Pool == selectedPool)).ToArray();
                var filtered = range.Where(result =>
                    MatchesWishFilters(result, selectedRank, selectedKind) &&
                    (query.Length == 0 || result.Item.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    result.Pull.ItemId.IndexOf(query, StringComparison.Ordinal) >= 0)).ToArray();
                bool showPending = query.Length == 0 && (tab == 2 || tab == 3) && selectedRank <= 2;
                var pending = showPending ? range.Where(result => WishProgressPool(result.Pull.Pool, selectedKind)).ToArray() : new WishResult[0];
                bool showEmptyChart = tab == 1 && (range.Length > 0 || (from.Month.HasValue && to.Month.HasValue));
                bool showOverview = tab == 0 && range.Length > 0;
                if (filtered.Length == 0 && pending.Length == 0 && !showEmptyChart && !showOverview)
                {
                    body.Content = WishEmpty("没有符合条件的记录", "可以调整年月、卡池、星级或搜索词。");
                    return;
                }
                switch (tab)
                {
                    case 0: body.Content = WishOverview(target, range, records); break;
                    case 1: body.Content = WishLineChart(range, filtered, first, last, trendSeries); break;
                    case 2: body.Content = WishBars(target, filtered, grouped, pending); break;
                    case 3: body.Content = WishCards(target, filtered, grouped, pending); break;
                    default: body.Content = WishRecords(filtered, grouped); break;
                }
            };
            var selectView = AnimateTabs(() => tab, index => { tab = index; refresh(); }, body);
            for (int i = 0; i < WishTabs.Length; i++)
            {
                int index = i;
                var button = Action(WishTabs[i], null, (s, e) => selectView(index));
                tabButtons[i] = button;
                AddWishControl(tabBar, button, true);
            }
            Grid.SetRow(tabBar, 4);
            heading.Children.Add(tabBar);
            layout.Children.Add(body);

            Action analyze = async () =>
            {
                needsAnalysis = false;
                var account = uid.SelectedItem as WishArchive.Account;
                if (analyzing != null) analyzing.Cancel();
                if (account != null)
                {
                    var operation = new CancellationTokenSource();
                    analyzing = operation;
                    var local = manualEntries;
                    body.Content = WishEmpty("正在分析抽卡记录…", "可以切换账号或游戏。");
                    try
                    {
                        var calculated = await Task.Run(() =>
                        {
                            DateTime now = DateTime.Now;
                            var next = WishArtwork.Shared.Value.NextUnlock(target, now);
                            var results = WishResult.Analyze(target, account.Records.Values.Concat(
                                local.Where(entry => entry.Uid == account.Uid).Select(entry => entry.ToPull())),
                                account.Timezone, operation.Token, now);
                            return Tuple.Create(results, next);
                        }, operation.Token);
                        if (operation.IsCancellationRequested) return;
                        records = calculated.Item1;
                        nextArtwork = calculated.Item2;
                        if (nextArtwork.HasValue && layout.IsLoaded) artworkRefresh.Start();
                    }
                    catch (OperationCanceledException) { return; }
                    catch (Exception error)
                    {
                        if (operation.IsCancellationRequested) return;
                        records = new WishResult[0];
                        report(error.Message);
                    }
                    finally
                    {
                        if (analyzing == operation) analyzing = null;
                        operation.Dispose();
                    }
                }
                else
                {
                    artworkRefresh.Stop();
                    nextArtwork = null;
                    analyzing = null;
                    records = new WishResult[0];
                }
                latest.Content = WishLatestGold(records.LastOrDefault(result => result.Rank == 5));
                from.Suggested = to.Suggested = records.Length > 0 ? records[records.Length - 1].Time : DateTime.Today;
                refresh();
            };
            artworkRefresh.Tick += (s, e) =>
            {
                if (!nextArtwork.HasValue || DateTime.Now < nextArtwork.Value) return;
                artworkRefresh.Stop();
                analyze();
            };
            uid.SelectionChanged += (s, e) => analyze();
            from.Changed = () =>
            {
                if (from.Month.HasValue && to.Month.HasValue && from.Month.Value > to.Month.Value)
                    to.SetMonth(from.Month);
                refresh();
            };
            to.Changed = () =>
            {
                if (from.Month.HasValue && to.Month.HasValue && to.Month.Value < from.Month.Value)
                    from.SetMonth(to.Month);
                refresh();
            };
            pool.SelectionChanged += (s, e) => refresh();
            rank.SelectionChanged += (s, e) => refresh();
            kind.SelectionChanged += (s, e) => refresh();
            search.TextChanged += (s, e) => refresh();
            body.Content = WishEmpty("正在读取抽卡记录…", "可以切换游戏或返回其他页面。");
            filters.Visibility = tabBar.Visibility = latest.Visibility = Visibility.Collapsed;
            actions.IsEnabled = false;
            layout.Loaded += async (s, e) =>
            {
                if (merging) return;
                if (loaded)
                {
                    if (needsAnalysis) analyze();
                    else if (nextArtwork.HasValue) artworkRefresh.Start();
                    return;
                }
                if (reading != null) reading.Cancel();
                var operation = new CancellationTokenSource();
                reading = operation;
                try
                {
                    var saved = await Task.Run(() =>
                    {
                        var savedAccounts = archive.Load();
                        operation.Token.ThrowIfCancellationRequested();
                        return Tuple.Create(savedAccounts, manualStore == null ? new RailWishManual.Entry[0] : manualStore.Load());
                    }, operation.Token);
                    if (operation.IsCancellationRequested) return;
                    accounts = saved.Item1;
                    manualEntries = saved.Item2;
                    loaded = true;
                    actions.IsEnabled = true;
                    showAccounts(null);
                    refresh();
                }
                catch (OperationCanceledException) { }
                catch (Exception error)
                {
                    if (!operation.IsCancellationRequested)
                    {
                        loaded = true;
                        actions.IsEnabled = true;
                        body.Content = WishEmpty("无法读取抽卡记录", error.Message);
                        export.IsEnabled = false;
                    }
                }
                finally
                {
                    if (reading == operation) reading = null;
                    operation.Dispose();
                }
            };
            return layout;
        }

        private static bool MatchesWishFilters(WishResult result, int rank, int kind)
        {
            if (kind > 0 && result.IsCharacter != (kind == 1)) return false;
            if (rank <= 0) return result.Rank == 4 || result.Rank == 5;
            if (rank == 1) return true;
            return result.Rank == (rank == 5 ? 0 : 7 - rank);
        }

        private static bool WishProgressPool(string pool, int kind)
        {
            if (kind <= 0) return true;
            bool gear = pool == "302" || pool == "12" || pool == "22";
            bool characters = pool == "301" || pool == "11" || pool == "21";
            return kind == 1 ? !gear : !characters;
        }

        private static void AddWishControl(Grid row, Control control, bool stretch)
        {
            int column = row.ColumnDefinitions.Count;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            control.Margin = new Thickness(column == 0 ? 0 : 8, 0, 0, 0);
            if (control is Button && control.Height != 29) control.Padding = new Thickness(10, 5, 10, 5);
            Grid.SetColumn(control, column);
            row.Children.Add(control);
        }

        private void PaintWishTabs(Button[] buttons, int active)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Background = i == active ? palette.Selection : palette.Surface;
                buttons[i].BorderBrush = Line;
                buttons[i].Foreground = i == active ? Ink : Muted;
            }
        }

        private string AskWishLink()
        {
            var dialog = new Window { Owner = this, Title = "从星铁跃迁链接同步", Width = 530,
                SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Canvas, Foreground = Ink,
                FontFamily = FontFamily, Resources = Resources };
            var content = new StackPanel { Margin = new Thickness(20) };
            var help = Label("把游戏或星穹铁道工坊提供的跃迁历史链接粘贴到下方。", 13, Ink);
            help.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(help);
            var input = new TextBox { MaxLength = 8192, Margin = new Thickness(0, 10, 0, 10), MinHeight = 34 };
            AutomationProperties.SetName(input, "官方跃迁历史链接");
            content.Children.Add(input);
            var confirm = Action("同步", null, (s, e) => dialog.DialogResult = true);
            confirm.IsDefault = true;
            confirm.HorizontalAlignment = HorizontalAlignment.Right;
            Emphasize(confirm);
            content.Children.Add(confirm);
            dialog.Content = content;
            dialog.Loaded += (s, e) => input.Focus();
            return ShowLauncherDialog(dialog) == true ? input.Text.Trim() : null;
        }

        private static ComboBox WishSelector(string name, double width, bool compact = false)
        {
            var choice = new ComboBox { MinWidth = width, MinHeight = 34, Margin = new Thickness(0, 0, 8, 4) };
            if (compact)
            {
                choice.MinHeight = 0;
                choice.Height = 29;
                choice.Padding = new Thickness(7, 3, 22, 3);
            }
            AutomationProperties.SetName(choice, name);
            return choice;
        }

        private static void SetWishAccounts(ComboBox selector, WishArchive.Account[] accounts, string selected)
        {
            selector.ItemsSource = accounts;
            selector.SelectedItem = accounts.FirstOrDefault(account => account.Uid == selected) ?? accounts.FirstOrDefault();
        }

        private FrameworkElement WishEmpty(string title, string detail)
        {
            var content = new StackPanel();
            content.Children.Add(Label(title, 17, Ink, FontWeights.SemiBold));
            var text = Label(detail, 13, Muted);
            text.Margin = new Thickness(0, 7, 0, 0);
            text.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(text);
            var box = PanelBox(content, 18);
            box.VerticalAlignment = VerticalAlignment.Top;
            return box;
        }

        private static ScrollViewer WishScroll(FrameworkElement content)
        {
            var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly,
                PanningDeceleration = .0015, FocusVisualStyle = null };
            scroll.Resources.Add(typeof(ScrollBar), Application.Current.FindResource("VerticalOptionsScrollBar"));
            return scroll;
        }
    }
}
