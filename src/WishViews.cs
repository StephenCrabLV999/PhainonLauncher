using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Input;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly SolidColorBrush wishGoldText = new SolidColorBrush();
        private readonly SolidColorBrush wishPurpleText = new SolidColorBrush();
        private static readonly Brush WishGoldTile = ColorOf("#CE914D");
        private static readonly Brush WishPurpleTile = ColorOf("#B8A1DC");

        private FrameworkElement WishOverview(Game target, WishResult[] filtered, WishResult[] history)
        {
            var content = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            var totals = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 13) };
            string[] types = WishArchive.Types(target), names = WishArchive.Names(target);
            string[] eligible = types.Where(type => WishBanners.HasOdds(target, type)).ToArray();
            var labels = new[] { "总抽数", "五星记录", "角色池小保底不歪率",
                target.IsRail ? "光锥池小保底不歪率" : "武器池小保底不歪率" }
                .Concat(target.IsRail ? new[] { "联动角色小保底不歪率", "联动光锥小保底不歪率" } : new string[0]).ToArray();
            totals.Columns = target.IsRail ? 3 : 4;
            long totalDraws = filtered.Sum(row => (long)row.Draws);
            long limitedDraws = filtered.Where(row => WishBanners.IsLimitedPool(target, row.Pull.Pool)).Sum(row => (long)row.Draws);
            var fiveStars = filtered.Where(row => row.Rank == 5).ToArray();
            for (int i = 0; i < labels.Length; i++)
            {
                var value = new StackPanel();
                var caption = Label(labels[i], 13, Muted);
                caption.TextWrapping = TextWrapping.Wrap;
                value.Children.Add(caption);
                string metric, detail = "";
                if (i < 2)
                    metric = (i == 0 ? totalDraws : fiveStars.LongLength).ToString("N0");
                else
                {
                    string type = eligible[i - 2];
                    var judged = filtered.Where(row => row.Pull.Pool == type && row.SmallGuarantee && row.Featured.HasValue).ToArray();
                    int wins = judged.Count(row => row.Featured == true);
                    metric = judged.Length == 0 ? "—" : (wins / (double)judged.Length).ToString("P1");
                    detail = judged.Length == 0 ? "样本不足" : wins + " / " + judged.Length + " 次";
                }
                var count = Label(metric, 25, i == 0 ? Ink : wishGoldText, FontWeights.Bold);
                count.Margin = new Thickness(0, 5, 0, 0);
                value.Children.Add(count);
                if (i == 0)
                    detail = "限定 " + limitedDraws.ToString("N0") + " 抽 · 常驻 " + (totalDraws - limitedDraws).ToString("N0") + " 抽";
                if (i == 1)
                {
                    var characters = fiveStars.Where(row => row.IsCharacter == true).ToArray();
                    var gear = fiveStars.Where(row => row.IsCharacter == false).ToArray();
                    int standardCharacters = characters.Count(row => WishBanners.IsStandardGold(target, row));
                    int standardGear = gear.Count(row => WishBanners.IsStandardGold(target, row));
                    string gearName = target.IsRail ? "光锥" : "武器";
                    var charactersNote = Label("限定角色 " + (characters.Length - standardCharacters) + " · 常驻角色 " + standardCharacters, 11, Muted);
                    charactersNote.TextWrapping = TextWrapping.Wrap;
                    value.Children.Add(charactersNote);
                    detail = "限定" + gearName + " " + (gear.Length - standardGear) + " · 常驻" + gearName + " " + standardGear;
                    int unidentified = fiveStars.Length - characters.Length - gear.Length;
                    if (unidentified > 0) detail += " · 未识别 " + unidentified;
                }
                if (detail.Length > 0)
                {
                    var note = Label(detail, 11, Muted);
                    note.TextWrapping = TextWrapping.Wrap;
                    value.Children.Add(note);
                }
                var card = PanelBox(value, 13);
                card.Margin = new Thickness(0, 0, (i + 1) % totals.Columns == 0 ? 0 : 8, target.IsRail ? 7 : 0);
                totals.Children.Add(card);
            }
            content.Children.Add(totals);
            var pools = new StackPanel();
            pools.Children.Add(WishSummaryRow(new[] { "卡池", "总抽数", "五星 / 四星", "距最近五星", "平均五星间隔" }, true));
            DateTime cutoff = filtered[filtered.Length - 1].Time;
            for (int i = 0; i < types.Length; i++)
            {
                string pool = types[i];
                var selected = filtered.Where(row => row.Pull.Pool == pool).ToArray();
                var complete = selected.Where(row => row.Interval.HasValue).Select(row => row.Interval.Value).ToArray();
                var previous = history.LastOrDefault(row => row.Pull.Pool == pool && row.Time <= cutoff);
                pools.Children.Add(WishSummaryRow(new[] { names[i], selected.Sum(row => (long)row.Draws).ToString("N0"),
                    selected.Count(row => row.Rank == 5) + " / " + selected.Count(row => row.Rank == 4),
                    selected.Length == 0 ? "—" : previous.SinceGold + " 抽",
                    complete.Length == 0 ? "—" : complete.Average().ToString("F1") + " 抽" }, false));
            }
            content.Children.Add(PanelBox(pools, 11));
            var scope = Label("五星间隔按同池已保存的抽数计算，可跨月。距最近五星统计截至当前筛选结果的最后抽取时间。", 12, Muted);
            scope.Margin = new Thickness(0, 9, 0, 0);
            scope.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(scope);
            return WishScroll(content);
        }

        private FrameworkElement WishLatestGold(WishResult result)
        {
            var row = new DockPanel();
            if (result != null)
            {
                var portrait = WishThumbnail(result, 48);
                portrait.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(portrait, Dock.Right);
                row.Children.Add(portrait);
            }
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = Label("最近出金", 16, wishGoldText, FontWeights.Bold);
            title.TextAlignment = TextAlignment.Right;
            text.Children.Add(title);
            if (result == null)
            {
                var empty = Label("暂无五星记录", 12, Muted);
                empty.TextAlignment = TextAlignment.Right;
                text.Children.Add(empty);
            }
            else
            {
                var name = Label(result.Item, 13, Ink);
                name.TextAlignment = TextAlignment.Right;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.ToolTip = result.Item;
                text.Children.Add(name);
                string count = result.Interval.Value + " 抽";
                var details = Label(count + " · " + result.Pool + " · " +
                    result.Time.ToString("M'/'d", CultureInfo.InvariantCulture), 11, Muted);
                details.TextWrapping = TextWrapping.Wrap;
                details.TextAlignment = TextAlignment.Right;
                text.Children.Add(details);
            }
            row.Children.Add(text);
            return PanelBox(row, 8);
        }

        private FrameworkElement WishSummaryRow(string[] columns, bool header)
        {
            var row = new Grid { MinHeight = 35 };
            for (int i = 0; i < columns.Length; i++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? 1.3 : 1, GridUnitType.Star) });
                var text = Label(columns[i], 13, header ? Muted : Ink, header ? FontWeights.SemiBold : FontWeights.Normal);
                text.Margin = new Thickness(4, 3, 4, 3);
                if (i > 0) text.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(text, i);
                row.Children.Add(text);
            }
            return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, header ? 1 : .5), Child = row };
        }

        private FrameworkElement WishLineChart(WishResult[] records, WishResult[] filtered, DateTime first, DateTime last, bool[] visibleSeries)
        {
            DateTime start = first == DateTime.MinValue ? records[0].Time : first;
            DateTime end = last == DateTime.MaxValue ? records[records.Length - 1].Time : last;
            start = new DateTime(start.Year, start.Month, 1);
            end = new DateTime(end.Year, end.Month, 1);
            var months = filtered.ToLookup(result => new DateTime(result.Time.Year, result.Time.Month, 1));
            var totals = records.GroupBy(result => new DateTime(result.Time.Year, result.Time.Month, 1))
                .ToDictionary(group => group.Key, group => group.Sum(row => (long)row.Draws));
            int period = (end.Year - start.Year) * 12 + end.Month - start.Month + 1;
            var dates = period <= 360 ? Enumerable.Range(0, period).Select(offset => start.AddMonths(offset)).ToArray()
                : totals.Keys.Concat(new[] { start, end }).Distinct().OrderBy(date => date).ToArray();
            Brush[] colors = { palette.Accent, WishResult.Gold, WishResult.Violet };
            var values = dates.Select(date => new[] { totals.ContainsKey(date) ? totals[date] : 0,
                months[date].LongCount(row => row.Rank == 5), months[date].LongCount(row => row.Rank == 4) }).ToArray();
            var plot = new WishTrendPlot(dates, values, FontFamily, Muted, Line, colors, visibleSeries) { Cursor = Cursors.Hand };
            AutomationProperties.SetName(plot, "每月抽卡折线图");

            var detail = WishScroll(null);
            detail.Margin = new Thickness(12, 0, 0, 0);
            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition());
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(244) });
            Grid.SetColumn(detail, 1);
            layout.Children.Add(detail);

            var content = new DockPanel();
            var legend = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            string[] names = { "每月总抽数", "五星获取量", "四星获取量" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var toggle = new CheckBox { Content = WishLegend(names[i], colors[i]), IsChecked = visibleSeries[i],
                    VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 6) };
                AutomationProperties.SetName(toggle, names[i]);
                toggle.Checked += (s, e) => plot.SetSeriesVisible(index, true);
                toggle.Unchecked += (s, e) => plot.SetSeriesVisible(index, false);
                legend.Children.Add(toggle);
            }
            DockPanel.SetDock(legend, Dock.Top);
            content.Children.Add(legend);
            content.Children.Add(plot);
            layout.Children.Add(content);

            int selected = -1;
            bool pinned = false;
            var mode = Label("悬停查看 · 单击锁定", 11, Muted);
            Action<int> showMonth = index =>
            {
                if (index < 0 || index == selected) return;
                selected = index;
                plot.SelectMonth(index);
                detail.Content = WishMonthDetails(dates[index], months[dates[index]].ToArray(), values[index][0], mode);
                detail.ScrollToTop();
            };
            plot.MouseMove += (s, e) => { if (!pinned) showMonth(plot.MonthAt(e.GetPosition(plot))); };
            plot.MouseLeftButtonDown += (s, e) =>
            {
                int index = plot.MonthAt(e.GetPosition(plot));
                if (index < 0) return;
                pinned = !pinned;
                showMonth(index);
                mode.Text = pinned ? "月份已锁定 · 单击解除" : "悬停查看 · 单击锁定";
            };
            showMonth(dates.Length - 1);
            return PanelBox(layout, 13);
        }

        private FrameworkElement WishMonthDetails(DateTime date, WishResult[] records, long total, TextBlock mode)
        {
            var content = new StackPanel();
            content.Children.Add(Label(date.ToString("yyyy 年 M 月", CultureInfo.InvariantCulture), 17, Ink, FontWeights.Bold));
            var summary = Label(total.ToString("N0") + " 抽", 15, wishGoldText, FontWeights.SemiBold);
            summary.Margin = new Thickness(0, 3, 0, 4);
            content.Children.Add(summary);
            var previous = mode.Parent as Panel;
            if (previous != null) previous.Children.Remove(mode);
            content.Children.Add(mode);
            var gold = records.Where(row => row.Rank == 5).Reverse().ToArray();
            var goldHeading = Label("五星出货 · " + gold.Length, 13, Ink, FontWeights.SemiBold);
            goldHeading.Margin = new Thickness(0, 11, 0, 4);
            content.Children.Add(goldHeading);
            foreach (var pool in gold.GroupBy(row => row.Pool))
            {
                content.Children.Add(Label(pool.Key, 11, Muted));
                foreach (var result in pool)
                {
                    var row = new DockPanel { Margin = new Thickness(0, 3, 0, 4) };
                    var icon = WishThumbnail(result, 27);
                    icon.Margin = new Thickness(0, 0, 6, 0);
                    row.Children.Add(icon);
                    var name = Label(result.Item, 12, Ink);
                    name.TextWrapping = TextWrapping.Wrap;
                    row.Children.Add(name);
                    content.Children.Add(row);
                }
            }
            var four = records.Where(row => row.Rank == 4).ToArray();
            var fourHeading = Label("四星出货 · " + four.Length, 13, Ink, FontWeights.SemiBold);
            fourHeading.Margin = new Thickness(0, 9, 0, 4);
            content.Children.Add(fourHeading);
            var icons = new WrapPanel();
            foreach (var group in four.GroupBy(row => row.ItemKey))
            {
                var item = group.First();
                int count = group.Count();
                var tile = new Grid { Width = 36, Height = 36, Margin = new Thickness(0, 0, 4, 4),
                    ToolTip = item.Item + " · " + count + " 次" };
                tile.Children.Add(WishThumbnail(item, 33));
                if (count > 1)
                {
                    var badge = WishBadge(count.ToString(CultureInfo.InvariantCulture), WishCountBadge);
                    badge.HorizontalAlignment = HorizontalAlignment.Right;
                    badge.VerticalAlignment = VerticalAlignment.Bottom;
                    badge.Margin = new Thickness(0);
                    badge.Padding = new Thickness(3, 0, 3, 0);
                    tile.Children.Add(badge);
                }
                icons.Children.Add(tile);
            }
            content.Children.Add(icons);
            return PanelBox(content, 10);
        }

        private FrameworkElement WishLegend(string title, Brush color)
        {
            var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
            item.Children.Add(new Border { Width = 10, Height = 10, Background = color, CornerRadius = new CornerRadius(3),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            item.Children.Add(Label(title, 13, Ink));
            return item;
        }

        private static readonly Brush WishEarly = ColorOf("#27834F");
        private static readonly Brush WishMiddle = ColorOf("#E6B73E");
        private static readonly Brush WishLate = ColorOf("#C74752");
        private static readonly Brush WishCountBadge = ColorOf("#604395");

        private sealed class WishDisplay
        {
            public WishResult Result;
            public bool Pending;
            public int Count { get { return Pending ? Result.SinceGold : Result.Interval.GetValueOrDefault(); } }
        }

        private static WishDisplay[] WishDisplays(IEnumerable<WishResult> records, WishResult[] pending)
        {
            var completed = records.Select(row => new WishDisplay { Result = row });
            var ongoing = pending.GroupBy(row => row.Pull.Pool).Select(pool => pool.Last())
                .Where(row => row.SinceGold > 0).Select(row => new WishDisplay { Result = row, Pending = true });
            return completed.Concat(ongoing).OrderByDescending(row => row.Result.Time)
                .ThenByDescending(row => row.Result.Pull.Id.Length).ThenByDescending(row => row.Result.Pull.Id, StringComparer.Ordinal)
                .ThenByDescending(row => row.Pending).ToArray();
        }

        private FrameworkElement WishBars(Game target, WishResult[] records, bool grouped, WishResult[] pending)
        {
            var results = WishDisplays(records.Where(row => row.Rank == 5), pending);
            if (results.Length == 0) return WishEmpty("当前筛选范围内没有五星记录", "调整星级或年月可查看其他记录。");
            int maximum = results.Max(row => row.Count);
            var container = new DockPanel();
            var heading = Label("每次出五星的抽数", 15, Ink, FontWeights.SemiBold);
            heading.Margin = new Thickness(0, 0, 0, 6);
            DockPanel.SetDock(heading, Dock.Top);
            container.Children.Add(heading);
            var rows = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            var scroll = WishScroll(rows);
            var anchors = new Dictionary<string, TextBlock>(StringComparer.Ordinal);
            foreach (var section in WishSections(target, results, grouped))
            {
                if (grouped)
                {
                    var anchor = WishPoolHeading(section[0].Result.Pool);
                    anchors.Add(section[0].Result.Pull.Pool, anchor);
                    rows.Children.Add(anchor);
                }
                foreach (var display in section)
                {
                    var result = display.Result;
                    int count = display.Count;
                    var row = new Grid { MinHeight = 46, ToolTip = result.Pool + " · " + result.Time.ToString("yyyy-MM-dd HH:mm:ss") };
                    double[] columns = { 47, 141, 0, 65, 88 };
                    foreach (double column in columns)
                        row.ColumnDefinitions.Add(new ColumnDefinition { Width = column == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(column) });
                    row.Children.Add(WishThumbnail(display.Pending ? null : result, 39));
                    var name = WishItemLabel(result, display.Pending ? "等待出金" : null);
                    Grid.SetColumn(name, 1);
                    row.Children.Add(name);
                    var track = new Grid { Height = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
                    track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(count, GridUnitType.Star) });
                    track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(maximum - count, GridUnitType.Star) });
                    var rail = new Border { Background = palette.Selection, CornerRadius = new CornerRadius(6) };
                    Grid.SetColumnSpan(rail, 2);
                    track.Children.Add(rail);
                    track.Children.Add(new Border { Background = display.Pending ? Muted : count < 40 ? WishEarly : count <= 74 ? WishMiddle : WishLate,
                        CornerRadius = new CornerRadius(6) });
                    Grid.SetColumn(track, 2);
                    row.Children.Add(track);
                    var value = Label(count + " 抽", 13, Ink, FontWeights.Bold);
                    value.TextAlignment = TextAlignment.Right;
                    Grid.SetColumn(value, 3);
                    row.Children.Add(value);
                    var tags = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7, 0, 0, 0) };
                    if (!display.Pending && count < 40) tags.Children.Add(WishBadge("超欧", WishEarly));
                    if (!display.Pending && count > 80) tags.Children.Add(WishBadge("超非", WishLate));
                    if (!display.Pending && result.Featured == false) tags.Children.Add(WishBadge("歪", WishLate));
                    Grid.SetColumn(tags, 4);
                    row.Children.Add(tags);
                    rows.Children.Add(row);
                }
            }
            if (grouped)
            {
                var jumps = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                var types = WishArchive.Types(target);
                var names = WishArchive.Names(target);
                for (int i = 0; i < types.Length; i++)
                {
                    TextBlock anchor;
                    bool available = anchors.TryGetValue(types[i], out anchor);
                    var jump = Action(names[i], null, (s, e) =>
                        scroll.ScrollToVerticalOffset(anchor.TranslatePoint(new Point(0, 0), rows).Y));
                    jump.MinHeight = 27;
                    jump.Padding = new Thickness(7, 2, 7, 2);
                    jump.Margin = new Thickness(0, 0, 5, 4);
                    jump.IsEnabled = available;
                    jumps.Children.Add(jump);
                }
                DockPanel.SetDock(jumps, Dock.Top);
                container.Children.Add(jumps);
            }
            container.Children.Add(scroll);
            return PanelBox(container, 13);
        }

        private Border WishBadge(string label, Brush background)
        {
            return new Border { Background = background, CornerRadius = new CornerRadius(5),
                Child = Label(label, 11, Brushes.White, FontWeights.Bold),
                Padding = new Thickness(5, 2, 5, 2), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        }

        private TextBlock WishPoolHeading(string pool)
        {
            var title = Label(pool, 14, Ink, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 8, 0, 6);
            return title;
        }

        private static IEnumerable<WishDisplay[]> WishSections(Game target, WishDisplay[] rows, bool grouped)
        {
            if (!grouped) return new[] { rows };
            var pools = rows.ToLookup(row => row.Result.Pull.Pool, StringComparer.Ordinal);
            return WishArchive.Types(target).Where(pools.Contains).Select(pool => pools[pool].ToArray());
        }

        private FrameworkElement WishCards(Game target, WishResult[] records, bool grouped, WishResult[] pending)
        {
            var results = WishDisplays(records, pending);
            if (results.Length == 0) return WishEmpty("当前范围内没有符合条件的记录", "可调整星级和物品类型筛选。");
            var sections = new StackPanel();
            var scroll = WishScroll(sections);
            var groups = WishSections(target, results, grouped).ToArray();
            int group = 0, offset = 0;
            WrapPanel cards = null;
            bool queued = false;
            Action queue = () =>
            {
                if (queued || group >= groups.Length || scroll.VerticalOffset + scroll.ViewportHeight + 250 < scroll.ExtentHeight) return;
                queued = true;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
                {
                    queued = false;
                    if (!scroll.IsLoaded) return;
                    for (int count = 0; count < 24 && group < groups.Length; count++)
                    {
                        var section = groups[group];
                        if (offset == 0)
                        {
                            if (grouped) sections.Children.Add(WishPoolHeading(section[0].Result.Pool));
                            cards = new WrapPanel { Margin = new Thickness(0, 0, 8, 0) };
                            sections.Children.Add(cards);
                        }
                        cards.Children.Add(WishResultCard(section[offset++]));
                        if (offset == section.Length) { group++; offset = 0; }
                    }
                }));
            };
            scroll.Loaded += (s, e) => queue();
            scroll.ScrollChanged += (s, e) => queue();
            return scroll;
        }

        private Border WishResultCard(WishDisplay display)
        {
            var result = display.Result;
            var card = new StackPanel { Width = 110 };
            var portrait = WishThumbnail(display.Pending ? null : result, 62);
            portrait.HorizontalAlignment = HorizontalAlignment.Center;
            card.Children.Add(portrait);
            var name = WishItemLabel(result, display.Pending ? "等待出金" : null);
            name.Margin = new Thickness(0, 4, 0, 0);
            name.TextAlignment = TextAlignment.Center;
            card.Children.Add(name);
            Brush rankInk = display.Pending ? Muted : result.Rank == 5 ? wishGoldText : result.Rank == 4 ? wishPurpleText : Muted;
            var rank = Label(display.Pending ? display.Count + " 抽" : result.RankLabel + (result.Rank == 5
                ? "  ·  " + display.Count + " 抽" : ""), 12, rankInk, FontWeights.SemiBold);
            rank.TextAlignment = TextAlignment.Center;
            card.Children.Add(rank);
            bool offBanner = !display.Pending && result.Featured == false;
            string tags = display.Pending ? "" : result.NewLabel;
            if (offBanner) tags = tags.Length > 0 ? tags + " · 歪" : "歪";
            var fresh = Label(tags, 11, offBanner ? Error : palette.Accent, FontWeights.SemiBold);
            fresh.TextAlignment = TextAlignment.Center;
            card.Children.Add(fresh);
            return new Border { Child = card, Padding = new Thickness(6, 8, 6, 6),
                Margin = new Thickness(0, 0, 7, 7), CornerRadius = new CornerRadius(9),
                Background = glassPanel, BorderBrush = display.Pending ? Line : result.RankPaint ?? Line, BorderThickness = new Thickness(1),
                ToolTip = (display.Pending ? "等待出金 · " + display.Count + " 抽" :
                    result.Item + "  ·  " + result.RankLabel + (result.IsNew ? "  ·  new" : "")) +
                    "\n" + result.Pool + "  ·  " + result.Time.ToString("yyyy-MM-dd HH:mm:ss") };
        }

        private TextBlock WishItemLabel(WishResult result, string displayName = null)
        {
            var text = Label(displayName ?? result.Item, 14, Ink, FontWeights.Bold);
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            return text;
        }

        private FrameworkElement WishThumbnail(WishResult result, int size)
        {
            var icon = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(5),
                Background = result != null && result.Rank == 5 ? WishGoldTile :
                    result != null && result.Rank == 4 ? WishPurpleTile : palette.Selection,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            ImageSource picture = result != null && result.Rank >= 4 ? result.Picture : null;
            var question = Label("？", size * .48, Muted, FontWeights.Bold);
            question.HorizontalAlignment = HorizontalAlignment.Center;
            icon.Child = result == null ? (UIElement)question : picture == null ? (UIElement)Glyph("\uEB9F", size * .41, Muted)
                : new Image { Source = picture, Stretch = Stretch.Uniform, Width = size - 2, Height = size - 2 };
            AutomationProperties.SetName(icon, result == null ? "等待出金" : result.Item);
            return icon;
        }

        private FrameworkElement WishRecords(WishResult[] records, bool grouped)
        {
            var table = new DataGrid {
                AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, CanUserResizeRows = false,
                RowHeight = 36, HeadersVisibility = DataGridHeadersVisibility.Column, EnableRowVirtualization = true,
                Background = palette.Surface, Foreground = Ink, RowBackground = palette.Surface, AlternatingRowBackground = Canvas,
                BorderBrush = Line, RowHeaderWidth = 0, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HorizontalGridLinesBrush = Line, ItemsSource = records.Reverse().ToArray()
            };
            if (grouped)
            {
                var view = CollectionViewSource.GetDefaultView(table.ItemsSource);
                view.GroupDescriptions.Add(new PropertyGroupDescription("Pool"));
                var title = new FrameworkElementFactory(typeof(TextBlock));
                title.SetBinding(TextBlock.TextProperty, new Binding("Name"));
                title.SetResourceReference(TextBlock.ForegroundProperty, "ThemeInk");
                title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
                title.SetValue(FrameworkElement.MarginProperty, new Thickness(7, 9, 0, 5));
                table.GroupStyle.Add(new GroupStyle { HeaderTemplate = new DataTemplate { VisualTree = title } });
                VirtualizingPanel.SetIsVirtualizingWhenGrouping(table, true);
            }
            var header = new Style(typeof(DataGridColumnHeader));
            header.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("ThemeSelection")));
            header.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("ThemeInk")));
            header.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(7, 6, 7, 6)));
            table.ColumnHeaderStyle = header;
            var tile = new FrameworkElementFactory(typeof(Border));
            tile.SetValue(FrameworkElement.WidthProperty, 28.0);
            tile.SetValue(FrameworkElement.HeightProperty, 28.0);
            tile.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            tile.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            tile.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            var tileStyle = new Style(typeof(Border));
            var fiveTile = new DataTrigger { Binding = new Binding("Rank"), Value = 5 };
            fiveTile.Setters.Add(new Setter(Border.BackgroundProperty, WishGoldTile));
            var fourTile = new DataTrigger { Binding = new Binding("Rank"), Value = 4 };
            fourTile.Setters.Add(new Setter(Border.BackgroundProperty, WishPurpleTile));
            tileStyle.Triggers.Add(fiveTile);
            tileStyle.Triggers.Add(fourTile);
            tile.SetValue(FrameworkElement.StyleProperty, tileStyle);
            var image = new FrameworkElementFactory(typeof(Image));
            image.SetBinding(Image.SourceProperty, new Binding("Picture"));
            image.SetValue(FrameworkElement.MarginProperty, new Thickness(1));
            tile.AppendChild(image);
            table.Columns.Add(new DataGridTemplateColumn { Header = "图像", Width = 42,
                CellTemplate = new DataTemplate { VisualTree = tile }, CanUserSort = false });
            string[] names = { "物品", "星级", "首次", "卡池", "抽取时间", "补录" };
            string[] properties = { "Item", "RankLabel", "NewLabel", "Pool", "Time", "Source" };
            double[] widths = { 1.55, .55, .48, 1.15, 1.55, .84 };
            for (int i = 0; i < names.Length; i++)
            {
                var value = new FrameworkElementFactory(typeof(TextBlock));
                value.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                value.SetValue(FrameworkElement.MarginProperty, new Thickness(5, 0, 4, 0));
                value.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                var binding = new Binding(properties[i]);
                if (i == 4) binding.StringFormat = "yyyy-MM-dd HH:mm:ss";
                value.SetBinding(TextBlock.TextProperty, binding);
                if (i == 2) value.SetResourceReference(TextBlock.ForegroundProperty, "WallpaperAccent");
                if (i == 1)
                {
                    var style = new Style(typeof(TextBlock));
                    var five = new DataTrigger { Binding = new Binding("Rank"), Value = 5 };
                    five.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("WishGoldText")));
                    var four = new DataTrigger { Binding = new Binding("Rank"), Value = 4 };
                    four.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("WishPurpleText")));
                    style.Triggers.Add(five);
                    style.Triggers.Add(four);
                    value.SetValue(FrameworkElement.StyleProperty, style);
                }
                table.Columns.Add(new DataGridTemplateColumn { Header = names[i], SortMemberPath = i == 1 ? "Rank" : properties[i],
                    CellTemplate = new DataTemplate { VisualTree = value },
                    Width = new DataGridLength(widths[i], DataGridLengthUnitType.Star) });
            }
            return table;
        }
    }
}
