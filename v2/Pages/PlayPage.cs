using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private int playRange;
        private FrameworkElement PlayPage()
        {
            playGame = State.VisibleGame(playGame ?? Model.Game);
            if (playGame == null) return PageLayout("游玩时长", "\uE823", HiddenGamesPlaceholder());
            var body = Ui.Stack(14);
            var settings = Ui.Horizontal(16);
            var day = new TimePicker { ClockIdentifier = "24HourClock", Time = TimeSpan.FromMinutes(State.PlayDayStart(playGame)), MinuteIncrement = 1 };
            settings.Children.Add(Ui.Text("每日统计起点", 13)); settings.Children.Add(day);
            settings.Children.Add(Ui.Button("0 点", () => day.Time = TimeSpan.Zero)); settings.Children.Add(Ui.Button("4 点", () => day.Time = TimeSpan.FromHours(4)));
            var home = new ToggleSwitch { IsOn = State.ShowHomePlayTime(playGame), OnContent = "", OffContent = "", MinWidth = 0, Width = 44 };
            home.Toggled += (s, e) => State.SetShowHomePlayTime(playGame, home.IsOn);
            var options = new Grid { ColumnSpacing = 12 }; options.ColumnDefinitions.Add(new ColumnDefinition()); options.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            options.Children.Add(settings); var visibility = Ui.Horizontal(9); visibility.Children.Add(Ui.Text("在主页显示时长", 13)); visibility.Children.Add(home); Grid.SetColumn(visibility, 1); options.Children.Add(visibility); body.Children.Add(options);
            var dashboard = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch }; body.Children.Add(dashboard);
            long renderedTicks = -1;
            void Display()
            {
                var sessions = Model.PlayTime.Sessions(playGame);
                var days = PlayTime.Days(sessions, State.PlayDayStart(playGame));
                long total = sessions.Sum(s => s.Ticks); renderedTicks = total;
                var longest = sessions.OrderByDescending(s => s.Ticks).FirstOrDefault(); var last = sessions.OrderByDescending(s => s.Started).FirstOrDefault();
                var longestDay = days.OrderByDescending(d => d.Value).FirstOrDefault();
                int best = 0, streak = 0; DateTime prior = DateTime.MinValue;
                foreach (DateTime date in days.Keys.OrderBy(d => d)) { streak = date == prior.AddDays(1) ? streak + 1 : 1; best = Math.Max(best, streak); prior = date; }
                var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
                for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(96) }); grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(96) });
                var metrics = new[] {
                    ("总游玩时长", AppModel.FormatDuration(total), (Model.PlayTime.IsPlaying(playGame) ? "正在计时 · " : "") + sessions.Length + " 次启动"),
                    ("日均时长", AppModel.FormatDuration(days.Count == 0 ? 0 : total / days.Count), days.Count + " 天游玩记录"),
                    ("最长连续游玩", best + " 天", "按自定义每日起点统计"),
                    ("最长单次时长", AppModel.FormatDuration(longest?.Ticks ?? 0), longest == null ? "暂无记录" : LocalDate(longest).ToString("yyyy-MM-dd")),
                    ("最长单日时长", AppModel.FormatDuration(longestDay.Value), longestDay.Value == 0 ? "暂无记录" : longestDay.Key.ToString("yyyy-MM-dd")),
                    ("最近一次会话", AppModel.FormatDuration(last?.Ticks ?? 0), last == null ? "暂无记录" : LocalDate(last).ToString("MM-dd HH:mm")) };
                for (int i = 0; i < metrics.Length; i++)
                {
                    var m = metrics[i]; var stack = Ui.MetricContent(m.Item1, m.Item2, m.Item3);
                    FrameworkElement card;
                    if (i == 5)
                    {
                        Game selected = playGame;
                        var button = Ui.Button("查看" + selected.Name + "最近会话", () => _ = SafeAsync(() => ShowRecentSessions(selected)));
                        button.Content = stack; button.Padding = new Thickness(12, 8, 12, 8); button.CornerRadius = new CornerRadius(12);
                        button.HorizontalAlignment = HorizontalAlignment.Stretch; button.VerticalAlignment = VerticalAlignment.Stretch;
                        button.HorizontalContentAlignment = HorizontalAlignment.Stretch; button.VerticalContentAlignment = VerticalAlignment.Center;
                        button.Background = Ui.PanelBrush(); button.Tag = "PhainonSessionCard";
                        ToolTipService.SetToolTip(button, "查看最近游玩会话"); card = button;
                    }
                    else card = Ui.MetricCard(stack);
                    Grid.SetColumn(card, i % 3); Grid.SetRow(card, i / 3); grid.Children.Add(card);
                }
                var content = Ui.Stack(16); content.Children.Add(grid);
                var trend = Ui.Stack(); var ranges = new ComboBox { ItemsSource = new[] { "最近 15 天", "最近 12 周", "最近 12 个月" }, SelectedIndex = playRange, Width = 180 };
                ranges.SelectionChanged += (s, e) => { playRange = ranges.SelectedIndex; Display(); }; trend.Children.Add(ranges);
                DateTime today = PlayTime.Day(DateTime.Now, State.PlayDayStart(playGame));
                int count = playRange == 0 ? 15 : 12; var labels = new List<string>(); var values = new List<double>();
                for (int i = count - 1; i >= 0; i--)
                {
                    DateTime from = playRange == 0 ? today.AddDays(-i) : playRange == 1 ? today.AddDays(-7 * i - 6) : new DateTime(today.Year, today.Month, 1).AddMonths(-i);
                    DateTime until = playRange == 0 ? from.AddDays(1) : playRange == 1 ? from.AddDays(7) : from.AddMonths(1);
                    labels.Add(from.ToString(playRange == 2 ? "yyyy-MM" : "MM-dd")); values.Add(TimeSpan.FromTicks(days.Where(d => d.Key >= from && d.Key < until).Sum(d => d.Value)).TotalHours);
                }
                trend.Children.Add(new NativeChart(labels.ToArray(), new[] { values.ToArray() }, new[] { "小时" }, false) { Height = 168 }); content.Children.Add(Ui.Card(trend, 13));
                var heat = Ui.Stack(); heat.Children.Add(Ui.Heading("每日游玩热力图", "\uE787", 17));
                var cells = new Grid { ColumnSpacing = 4, RowSpacing = 4, Height = 104, Margin = new Thickness(0, 8, 0, 0) };
                for (int c = 0; c < 16; c++) cells.ColumnDefinitions.Add(new ColumnDefinition());
                for (int r = 0; r < 7; r++) cells.RowDefinitions.Add(new RowDefinition());
                for (int i = 0; i < 112; i++)
                {
                    DateTime date = today.AddDays(i - 111); days.TryGetValue(date, out long ticks);
                    var cell = new Border { CornerRadius = new CornerRadius(3), Background = Ui.Brush(ticks == 0 ? IsLight ? "E3E3E3" : "444444" : "74B6F7"), Opacity = ticks == 0 ? .5 : Math.Min(1, .3 + TimeSpan.FromTicks(ticks).TotalHours / 8) };
                    ToolTipService.SetToolTip(cell, date.ToString("yyyy-MM-dd") + " · " + AppModel.FormatDuration(ticks)); Grid.SetColumn(cell, i / 7); Grid.SetRow(cell, i % 7); cells.Children.Add(cell);
                }
                heat.Children.Add(cells); content.Children.Add(Ui.Card(heat)); dashboard.Content = content;
            }
            day.TimeChanged += (s, e) => { State.SetPlayDayStart(playGame, (int)day.Time.TotalMinutes); Display(); };
            Display(); int refresh = 0;
            refreshPlay = () => { if (++refresh % 15 == 0 && Model.PlayTime.Sessions(playGame).Sum(s => s.Ticks) != renderedTicks) Display(); };
            return PageLayout("游玩时长", "\uE823", Ui.Scroll(body), playGame, game => _ = SwitchGame(() => playGame = game));
        }
        private static DateTime LocalDate(PlayTime.Session session) => new DateTime(session.Started, DateTimeKind.Utc).ToLocalTime();
        private bool sessionDialogOpen;
        private async Task ShowRecentSessions(Game game)
        {
            if (sessionDialogOpen) return; sessionDialogOpen = true;
            var sessions = Model.PlayTime.Sessions(game).OrderByDescending(s => s.Started).ToArray();
            var content = new Grid { Width = 620, MaxWidth = 620, RowSpacing = 14 };
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); content.RowDefinitions.Add(new RowDefinition());
            var heading = Ui.Horizontal(9); heading.Children.Add(Ui.GameImage(game)); heading.Children.Add(Ui.Text(game.Name, 15, true));
            heading.Children.Add(Ui.Text(sessions.Length + " 次会话 · 按开始时间倒序", 12, false, true)); content.Children.Add(heading);
            var list = new ListView { SelectionMode = ListViewSelectionMode.None, MaxHeight = 350, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var container = new Style(typeof(ListViewItem)); container.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            container.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0))); list.ItemContainerStyle = container;
            // Rows are created by a native virtualized list only while this dialog is open.
            list.ItemTemplate = (DataTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
              <Grid Padding="12,10" ColumnSpacing="16" BorderThickness="0,0,0,1" BorderBrush="#18888888">
                <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
                <StackPanel Spacing="4"><TextBlock Text="{Binding Start}" FontSize="14" FontWeight="SemiBold"/><TextBlock Text="{Binding End}" FontSize="12" Opacity=".7"/></StackPanel>
                <StackPanel Grid.Column="1" Spacing="4" VerticalAlignment="Center"><TextBlock Text="{Binding Duration}" FontSize="15" FontWeight="SemiBold" TextAlignment="Right"/><TextBlock Text="{Binding Status}" FontSize="11" TextAlignment="Right" Opacity=".7"/></StackPanel>
              </Grid>
            </DataTemplate>
            """);
            long displayedMinutes = -1; int displayedCount = -1; bool? displayedPlaying = null;
            void Update()
            {
                var current = Model.PlayTime.Sessions(game).OrderByDescending(s => s.Started).ToArray();
                bool playing = Model.PlayTime.IsPlaying(game); long minutes = current.Sum(s => s.Ticks) / TimeSpan.TicksPerMinute;
                if (minutes == displayedMinutes && current.Length == displayedCount && playing == displayedPlaying) return;
                displayedMinutes = minutes; displayedCount = current.Length; displayedPlaying = playing;
                list.ItemsSource = current.Select((session, index) => new PlaySessionItem(session, index == 0 && playing)).ToArray();
            }
            Action update = Update;
            try
            {
                if (sessions.Length == 0)
                {
                    var empty = Ui.Stack(10); empty.HorizontalAlignment = HorizontalAlignment.Center; empty.Margin = new Thickness(0, 36, 0, 36);
                    empty.Children.Add(Ui.Icon("\uE823", 32)); empty.Children.Add(Ui.Text("暂无游玩会话", 16, true)); empty.Children.Add(Ui.Text("启动游戏并开始计时后，记录会显示在这里。", 12, false, true));
                    Grid.SetRow(empty, 1); content.Children.Add(empty);
                }
                else { Update(); Grid.SetRow(list, 1); content.Children.Add(list); Model.Tick += update; }
                await Dialog("最近会话", content, "关闭");
            }
            finally { Model.Tick -= update; list.ItemsSource = null; sessionDialogOpen = false; }
        }
        private async System.Threading.Tasks.Task SwitchGame(Action select)
        {
            if (moving) return; moving = true;
            try { await Ui.Fade(pageHost, 1, 0, State.TransitionMilliseconds / 2); select(); RefreshPage(); await Ui.Fade(pageHost, 0, 1, State.TransitionMilliseconds / 2, 10); }
            finally { moving = false; if (requestedPage != page) Navigate(requestedPage); }
        }
    }

    internal sealed class PlaySessionItem
    {
        public string Start { get; }
        public string End { get; }
        public string Duration { get; }
        public string Status { get; }
        internal PlaySessionItem(PlayTime.Session session, bool active)
        {
            Start = L10n.T("开始 {0}").Replace("{0}", new DateTime(session.Started, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
            long ended = session.Spans.Select(s => s.End).DefaultIfEmpty(session.Started).Max();
            End = active ? L10n.T("结束 —") : L10n.T("结束 {0}").Replace("{0}", new DateTime(ended, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
            Duration = L10n.T(AppModel.FormatDuration(session.Ticks)); Status = L10n.T(active ? "计时中" : "已结束");
        }
    }

    internal sealed class NativeChart : Grid
    {
        private readonly Canvas canvas = new Canvas();
        private readonly string[] labels, names;
        private readonly double[][] series;
        private readonly bool dual;
        private int locked = -1, hovered = -1;
        private readonly Line previewLine = new Line { StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        private readonly string[] colors = { "6BB8FF", "ECAB55", "B29BE8" };
        internal event Action<int> Hover;
        internal NativeChart(string[] labels, double[][] values, string[] names, bool dual)
        {
            this.labels = labels; series = values; this.names = names; this.dual = dual;
            Background = Ui.Brush("00000000"); MinHeight = 180; Children.Add(canvas); canvas.IsHitTestVisible = false;
            SizeChanged += (s, e) => { Draw(); DispatcherQueue.TryEnqueue(() => { if (IsLoaded) Draw(); }); };
            PointerMoved += (s, e) => { if (locked < 0) Select(e.GetCurrentPoint(this).Position.X); };
            PointerPressed += (s, e) => { locked = -1; locked = Select(e.GetCurrentPoint(this).Position.X); };
            PointerExited += (s, e) => { if (locked < 0) { hovered = -1; UpdatePreview(); Hover?.Invoke(-1); } };
            DoubleTapped += (s, e) => { locked = -1; hovered = -1; UpdatePreview(); Hover?.Invoke(-1); };
        }
        private int Select(double x)
        { int index = labels.Length == 0 ? -1 : Math.Clamp((int)Math.Round((x - 44) / Math.Max(1, ActualWidth - 88) * Math.Max(1, labels.Length - 1)), 0, labels.Length - 1); hovered = index; UpdatePreview(); Hover?.Invoke(index); return index; }
        private void UpdatePreview()
        {
            previewLine.Visibility = hovered >= 0 && labels.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (hovered < 0) return;
            previewLine.X1 = previewLine.X2 = 44 + Math.Max(0, ActualWidth - 88) * hovered / Math.Max(1, labels.Length - 1);
            previewLine.Y1 = 12; previewLine.Y2 = Math.Max(12, ActualHeight - 36);
            previewLine.Stroke = Ui.Brush(App.Window.IsLight ? "80616A75" : "99DAE4F2");
        }
        private void Draw()
        {
            canvas.Children.Clear(); double w = ActualWidth - 88, h = ActualHeight - 48; if (w <= 0 || h <= 0) return;
            double leftMax = Math.Max(1, series.Length == 0 ? 1 : series[0].DefaultIfEmpty(0).Max());
            double rightMax = Math.Max(1, series.Skip(1).SelectMany(a => a).DefaultIfEmpty(0).Max());
            void Text(string text, double x, double y) { var block = Ui.Text(text, 11, false, true); Canvas.SetLeft(block, x); Canvas.SetTop(block, y); canvas.Children.Add(block); }
            for (int i = 0; i <= 4; i++)
            {
                double y = 12 + h * i / 4; var line = new Line { X1 = 44, X2 = w + 44, Y1 = y, Y2 = y, Stroke = Ui.Brush(App.Window.IsLight ? "18000000" : "18FFFFFF"), StrokeThickness = 1 }; canvas.Children.Add(line);
                Text((leftMax * (4 - i) / 4).ToString("0.#"), 0, y - 8); if (dual) Text((rightMax * (4 - i) / 4).ToString("0.#"), w + 52, y - 8);
            }
            for (int s = 0; s < series.Length; s++)
            {
                if (series[s].Length == 0) continue;
                var points = new PointCollection(); double max = dual && s > 0 ? rightMax : leftMax;
                for (int i = 0; i < labels.Length; i++) points.Add(new Windows.Foundation.Point(44 + w * i / Math.Max(1, labels.Length - 1), 12 + h * (1 - series[s][i] / max)));
                canvas.Children.Add(new Polyline { Points = points, Stroke = Ui.Brush(colors[s % colors.Length]), StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round });
                foreach (var point in points) { var dot = new Ellipse { Width = 5, Height = 5, Fill = Ui.Brush(colors[s % colors.Length]) }; Canvas.SetLeft(dot, point.X - 2.5); Canvas.SetTop(dot, point.Y - 2.5); canvas.Children.Add(dot); }
            }
            for (int i = 0; i < labels.Length; i++) if (i % Math.Max(1, (int)Math.Ceiling(labels.Length / Math.Max(1, w / 70))) == 0 || i == labels.Length - 1)
                Text(labels[i], 28 + w * i / Math.Max(1, labels.Length - 1), h + 22);
            canvas.Children.Add(previewLine); UpdatePreview();
        }
    }
}
