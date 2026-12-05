using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private PlayTime playTime;
        private DispatcherTimer playTimer;
        private TextBlock homePlayTime;
        private Game playTimeGame;
        private Action updatePlayPage;
        private int playTimeRange;

        private void PreparePlayTime()
        {
            playTime = new PlayTime(state.PlayTimePath);
            Run(playTime.Load);
            playTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            bool wasPlaying = false;
            int refreshTick = 0;
            playTimer.Tick += (s, e) => Run(() =>
            {
                bool ended = playTime.Poll(state);
                if (page == HomePage) UpdateHomePlayTime();
                bool playing = page == PlayTimePage && playTime.IsPlaying(playTimeGame);
                if (page == PlayTimePage && (ended || playing != wasPlaying || (playing && ++refreshTick % 3 == 0)) &&
                    updatePlayPage != null) updatePlayPage();
                wasPlaying = playing;
            });
            Run(() => playTime.Poll(state));
            playTimer.Start();
            Closed += (s, e) =>
            {
                playTimer.Stop();
                Run(() => { playTime.Poll(state); playTime.Save(); });
            };
        }

        private void OpenPlayTime(Game target)
        {
            playTimeGame = target;
            ShowPage(PlayTimePage);
        }

        private void UpdateHomePlayTime()
        {
            if (homePlayTime == null || playTime == null) return;
            string value = PlayDuration(playTime.Sessions(game).Sum(session => session.Ticks));
            if (homePlayTime.Text != value) homePlayTime.Text = value;
        }

        private Button CreateHomePlayTime(Game target)
        {
            var button = Action("查看" + target.ShortName + "游玩时长", null, (s, e) => OpenPlayTime(target));
            button.IsEnabled = !minimalMode;
            button.Height = 37;
            button.Padding = new Thickness(11, 4, 11, 4);
            button.VerticalAlignment = VerticalAlignment.Bottom;
            int transparency = ModuleTransparency(HomePage, state.DefaultModuleTransparency);
            if (transparency < 0) transparency = LauncherState.ThemeModuleTransparency;
            button.Background = new SolidColorBrush(Color.FromArgb(
                (byte)Math.Round(255 * (1 - transparency / 100.0)), 32, 40, 54));
            button.BorderBrush = ColorOf("#557E87A1");
            button.Foreground = Brushes.White;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = ClockIcon(14, ColorOf("#D7E1F7"));
            icon.Margin = new Thickness(0, 0, 7, 0);
            row.Children.Add(icon);
            homePlayTime = Label("", 12, Brushes.White, FontWeights.SemiBold);
            row.Children.Add(homePlayTime);
            button.Content = row;
            if (!minimalMode) button.ToolTip = "查看" + target.ShortName + "游玩时长";
            UpdateHomePlayTime();
            return button;
        }

        private void RenderPlayTime()
        {
            if (playTimeGame == null) playTimeGame = game;
            var panel = new DockPanel { Margin = InteriorPageMargin };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(tabs, Dock.Right);
            header.Children.Add(tabs);
            header.Children.Add(SectionTitle("游玩时长", null, 29, FontWeights.Bold));
            DockPanel.SetDock(header, Dock.Top);
            panel.Children.Add(header);
            var options = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            options.Children.Add(Label("每日统计起点", 12, Muted));
            var time = Action("选择每日统计起点", "\uE823", (s, e) => { });
            time.Margin = new Thickness(9, 0, 0, 0);
            time.MinWidth = 103;
            options.Children.Add(time);
            var tabsRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var visibility = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0) };
            var displayHome = Switch(true, "在首页显示游玩时长", palette.Accent);
            var displayText = Label("在首页显示游玩时长", 12, Ink);
            displayText.Margin = new Thickness(0, 0, 8, 0);
            visibility.Children.Add(displayText);
            visibility.Children.Add(displayHome);
            DockPanel.SetDock(visibility, Dock.Right);
            tabsRow.Children.Add(visibility);
            tabsRow.Children.Add(options);
            var tabButtons = new Button[Game.All.Length];
            var body = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            Action show = () =>
            {
                int start = state.PlayDayStart(playTimeGame);
                time.Content = (start / 60).ToString("00", CultureInfo.InvariantCulture) + " : " +
                    (start % 60).ToString("00", CultureInfo.InvariantCulture);
                AutomationProperties.SetName(time, "每日统计起点 " + time.Content);
                displayHome.IsChecked = state.ShowHomePlayTime(playTimeGame);
                PaintWishTabs(tabButtons, Array.IndexOf(Game.All, playTimeGame));
                body.Content = CreatePlayDashboard(playTimeGame);
            };
            Action<int> apply = value =>
            {
                Run(() =>
                {
                    state.SetPlayDayStart(playTimeGame, value);
                    show();
                    SetStatus("每日统计起点已保存。");
                });
            };
            var selectGame = AnimateTabs(() => Array.IndexOf(Game.All, playTimeGame), index =>
            {
                playTimeGame = Game.All[index];
                show();
            }, body, options, visibility);
            time.Click += (s, e) =>
            {
                int? result = PickPlayDayStart(state.PlayDayStart(playTimeGame));
                if (result.HasValue) apply(result.Value);
            };
            foreach (var preset in new[] { Action("0 点", null, (s, e) => apply(0)),
                Action("4 点", null, (s, e) => apply(240)) })
            {
                preset.Padding = new Thickness(8, 4, 8, 4);
                preset.MinHeight = 30;
                preset.Margin = new Thickness(6, 0, 0, 0);
                options.Children.Add(preset);
            }
            for (int index = 0; index < Game.All.Length; index++)
            {
                int selected = index;
                Game target = Game.All[index];
                var tab = GameTab(target, target.Name, (s, e) => selectGame(selected));
                tabButtons[index] = tab;
                tabs.Children.Add(tab);
            }
            displayHome.Click += (s, e) =>
            {
                Run(() => state.SetShowHomePlayTime(playTimeGame, displayHome.IsChecked == true));
                displayHome.IsChecked = state.ShowHomePlayTime(playTimeGame);
            };
            DockPanel.SetDock(tabsRow, Dock.Top);
            panel.Children.Add(tabsRow);
            panel.Children.Add(WishScroll(body));
            updatePlayPage = () => body.Content = CreatePlayDashboard(playTimeGame);
            show();
            pageSlot.Content = panel;
        }

        private FrameworkElement CreatePlayDashboard(Game target)
        {
            var sessions = playTime.Sessions(target);
            int start = state.PlayDayStart(target);
            var days = PlayTime.Days(sessions, start);
            long total = sessions.Sum(session => session.Ticks);
            var longest = sessions.OrderByDescending(session => session.Ticks).FirstOrDefault();
            var last = sessions.LastOrDefault();
            var longestDay = days.OrderByDescending(day => day.Value).ThenByDescending(day => day.Key).FirstOrDefault();
            DateTime streakEnd = default(DateTime);
            int best = 0, streak = 0;
            DateTime prior = default(DateTime);
            foreach (DateTime day in days.Keys.OrderBy(day => day))
            {
                streak = day == prior.AddDays(1) ? streak + 1 : 1;
                if (streak >= best) { best = streak; streakEnd = day; }
                prior = day;
            }
            var content = new StackPanel { Margin = new Thickness(0, 0, 7, 5) };
            var metrics = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 4) };
            string activity = playTime.IsPlaying(target) ? "计时中 · " : "";
            metrics.Children.Add(PlayMetric("总游玩时长", PlayDuration(total), activity + "已启动 " + sessions.Length + " 次"));
            metrics.Children.Add(PlayMetric("日均时长", PlayDuration(days.Count == 0 ? 0 : total / days.Count), "已游玩 " + days.Count + " 天"));
            metrics.Children.Add(PlayMetric("最长连续游玩", best + " 天", best == 0 ? "" :
                streakEnd.AddDays(1 - best).ToString("yyyy-MM-dd") + " 至 " + streakEnd.ToString("MM-dd")));
            metrics.Children.Add(PlayMetric("最长单次时长", PlayDuration(longest == null ? 0 : longest.Ticks),
                longest == null ? "" : LocalSessionDate(longest).ToString("yyyy-MM-dd")));
            metrics.Children.Add(PlayMetric("最长单日时长", PlayDuration(longestDay.Value),
                longestDay.Value == 0 ? "" : longestDay.Key.ToString("yyyy-MM-dd")));
            metrics.Children.Add(PlayMetric("最近一次会话", PlayDuration(last == null ? 0 : last.Ticks),
                last == null ? "暂无记录" : LocalSessionDate(last).ToString("yyyy-MM-dd HH:mm")));
            content.Children.Add(metrics);
            DateTime today = PlayTime.Day(DateTime.Now, start);
            content.Children.Add(CreatePlayTrend(days, today));
            var heat = new StackPanel();
            heat.Children.Add(SectionTitle("每日游玩热力图", "\uE787", 15, FontWeights.SemiBold));
            heat.Children.Add(new PlayTimeChart(HeatmapDays(days, today), Ink, Muted, Line, palette.Accent, FontFamily, true) {
                Height = 118, Margin = new Thickness(0, 7, 0, 0)
            });
            var heatCard = PanelBox(heat, 13);
            heatCard.Margin = new Thickness(0, 10, 0, 0);
            content.Children.Add(heatCard);
            return content;
        }

        private FrameworkElement CreatePlayTrend(Dictionary<DateTime, long> days, DateTime today)
        {
            var content = new DockPanel();
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            var total = Label("", 12, Muted);
            DockPanel.SetDock(total, Dock.Right);
            header.Children.Add(total);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(tabs);
            DockPanel.SetDock(header, Dock.Top);
            content.Children.Add(header);
            var graph = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var names = new[] { "最近 15 天", "最近 12 周", "最近 12 个月" };
            var buttons = new Button[names.Length];
            Action display = () =>
            {
                var values = TrendDays(days, today, playTimeRange);
                total.Text = "合计 " + PlayDuration(values.Sum(item => item.Ticks));
                PaintWishTabs(buttons, playTimeRange);
                graph.Content = new PlayTimeChart(values, Ink, Muted, Line, palette.Accent, FontFamily, false) { Height = 168 };
            };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var button = Action(names[i], null, (s, e) => { playTimeRange = index; display(); });
                button.Margin = new Thickness(0, 0, 7, 0);
                button.Padding = new Thickness(9, 4, 9, 4);
                buttons[i] = button;
                tabs.Children.Add(button);
            }
            content.Children.Add(graph);
            display();
            return PanelBox(content, 13);
        }

        private FrameworkElement PlayMetric(string name, string value, string detail)
        {
            var text = new StackPanel();
            text.Children.Add(Label(name, 12, Muted));
            text.Children.Add(Label(value, 19, Ink, FontWeights.Bold));
            text.Children.Add(Label(detail, 11, Muted));
            var card = PanelBox(text, 11);
            card.Margin = new Thickness(0, 0, 7, 7);
            return card;
        }

        private static DateTime LocalSessionDate(PlayTime.Session session)
        {
            return new DateTime(session.Started, DateTimeKind.Utc).ToLocalTime();
        }

        internal static string PlayDuration(long ticks)
        {
            long minutes = ticks / TimeSpan.TicksPerMinute;
            if (minutes == 0 && ticks > 0) return "不足 1 分钟";
            return minutes >= 60 ? minutes / 60 + " 小时 " + minutes % 60 + " 分" : minutes + " 分钟";
        }

        private static PlayTimeChart.Bucket[] TrendDays(Dictionary<DateTime, long> days, DateTime today, int range)
        {
            int count = range == 0 ? 15 : 12;
            DateTime first = range == 0 ? today.AddDays(1 - count) :
                range == 1 ? today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 7 * (count - 1)) :
                new DateTime(today.Year, today.Month, 1).AddMonths(1 - count);
            var values = new PlayTimeChart.Bucket[count];
            for (int i = 0; i < count; i++)
            {
                DateTime from = range == 2 ? first.AddMonths(i) : first.AddDays(i * (range == 1 ? 7 : 1));
                DateTime to = range == 2 ? from.AddMonths(1) : from.AddDays(range == 1 ? 7 : 1);
                DateTime last = (to <= today ? to : today.AddDays(1)).AddDays(-1);
                values[i] = new PlayTimeChart.Bucket { Date = from, Label = from.ToString(range == 2 ? "yy-MM" : "MM-dd"),
                    Detail = from == last ? from.ToString("yyyy-MM-dd") : from.ToString("yyyy-MM-dd") + " 至 " + last.ToString("MM-dd"),
                    Ticks = days.Where(day => day.Key >= from && day.Key < to).Sum(day => day.Value) };
            }
            return values;
        }

        private static PlayTimeChart.Bucket[] HeatmapDays(Dictionary<DateTime, long> days, DateTime today)
        {
            DateTime first = today.AddYears(-1).AddDays(1);
            first = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
            return Enumerable.Range(0, (today - first).Days + 1).Select(index =>
            {
                DateTime day = first.AddDays(index);
                long ticks;
                days.TryGetValue(day, out ticks);
                return new PlayTimeChart.Bucket { Date = day, Detail = day.ToString("yyyy-MM-dd"), Ticks = ticks };
            }).ToArray();
        }
    }
}
