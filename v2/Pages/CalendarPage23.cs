using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private Game calendarGame;
        private string calendarVersion;
        private int calendarPhase;
        private bool calendarExpanded231;
        private FrameworkElement CalendarPage23()
        {
            calendarGame = State.VisibleSupportedGame(calendarGame ?? Model.Game, g => VersionCalendar23.Games.Any(r => r.Game == g));
            if (calendarGame == null) return PageLayout("工具箱", "\uEC7A", HiddenGamesPlaceholder());
            Game game = calendarGame; var now = VersionCalendar23.Now;
            var periods = VersionCalendar23.Generate(game, now, State.CalendarCorrections);
            var body = Ui.Stack(14);
            body.Children.Add(Ui.Heading("版本与周年时间计算器", "\uE787", 20));
            body.Children.Add(Ui.Text("北京时间 UTC+8 · 以给定基准每 42 天推算，未来日期并非官方公告。", 12, false, true));
            var versions = new ComboBox { ItemsSource = periods.Select(p => p.Version).ToArray(), Width = 130 };
            int preferred = Array.FindIndex(periods, p => p.Version == calendarVersion);
            versions.SelectedIndex = periods.Length == 0 ? -1 : preferred >= 0 ? preferred : Math.Max(0, Array.FindIndex(periods, p => p.Lower > now));
            var phase = new ComboBox { ItemsSource = new[] { "上半卡池", "下半卡池" }, SelectedIndex = calendarPhase, Width = 170 };
            var selectors = new Grid { ColumnSpacing = 10, RowSpacing = 8 };
            selectors.ColumnDefinitions.Add(new ColumnDefinition()); selectors.ColumnDefinitions.Add(new ColumnDefinition());
            var first = Ui.Stack(5); first.Children.Add(Ui.Text("选择版本", 12, false, true)); first.Children.Add(versions); selectors.Children.Add(first);
            var second = Ui.Stack(5); second.Children.Add(Ui.Text("选择卡池", 12, false, true)); second.Children.Add(phase); Grid.SetColumn(second, 1); selectors.Children.Add(second);
            body.Children.Add(Ui.Card(selectors));
            var title = Ui.Text("", 19, true); var date = Ui.Text("", 14); var countdown = Ui.Text("", L10n.Chinese ? 29 : 23, true);
            var status = Ui.Text("", 12, false, true); var target = Ui.Stack(9); target.Children.Add(title); target.Children.Add(date); target.Children.Add(countdown); target.Children.Add(status);
            var commands = Ui.Horizontal(8);
            var correct = Ui.Button("校正日期与时间", () => _ = SafeAsync(() => CorrectCalendar23(game, periods[versions.SelectedIndex])), "\uE70F");
            correct.IsEnabled = periods.Length > 0; commands.Children.Add(correct);
            commands.Children.Add(Ui.Button("恢复该游戏推算", () => _ = SafeAsync(async () => {
                if (await Dialog("恢复推算", Ui.Text("清除该游戏的日期校正，重新使用默认基准和 42 天周期。"), "恢复默认") != ContentDialogResult.Primary) return;
                State.SaveCalendarCorrections(State.CalendarCorrections.Where(c => c.Game != game.Id)); RefreshPage(); ShowNotice("已恢复默认推算。");
            })));
            target.Children.Add(commands); body.Children.Add(Ui.Card(target));
            var anniversary = Ui.Stack(8); anniversary.Children.Add(Ui.Heading("周年纪念", "\uE734", 18));
            var birthday = Ui.Text("", 19, true); var birthdayDate = Ui.Text("", 13, false, true); var birthdayRemaining = Ui.Text("", 20, true);
            anniversary.Children.Add(birthday); anniversary.Children.Add(birthdayDate); anniversary.Children.Add(birthdayRemaining); body.Children.Add(Ui.Card(anniversary));
            var timeline = Ui.Stack(8); timeline.Children.Add(Ui.Heading("版本时间轴", "\uE823", 18));
            var timelineItems=Ui.Stack(8); timeline.Children.Add(timelineItems);
            Button expand=null;
            void DrawTimeline()
            {
            timelineItems.Children.Clear();
            var displayed=calendarExpanded231?periods:periods.Where(p=>p.Upper>VersionCalendar23.Now).Take(3);
            foreach (var period in displayed)
            {
                var entry = Ui.Stack(3); entry.Children.Add(Ui.Text("v" + period.Version, 15, true));
                entry.Children.Add(Ui.Text(L10n.T("上半卡池") + " · " + period.Upper.ToString("yyyy-MM-dd HH:mm") + "\n" + L10n.T("下半卡池") + " · " + period.Lower.ToString("yyyy-MM-dd HH:mm"), 12, false, true));
                var button = Ui.Button("v" + period.Version, () => { versions.SelectedItem = period.Version; phase.SelectedIndex = period.Lower > VersionCalendar23.Now && period.Upper <= VersionCalendar23.Now ? 1 : 0; });
                button.Content = entry; button.HorizontalAlignment = HorizontalAlignment.Stretch; button.HorizontalContentAlignment = HorizontalAlignment.Left; button.Padding = new Thickness(12, 9, 12, 9);
                timelineItems.Children.Add(button);
            }
            if(timelineItems.Children.Count==0)timelineItems.Children.Add(Ui.Text("暂无已知的未来版本，可展开查看已有版本。",12,false,true));
            if(expand!=null)expand.Content=Ui.Text(calendarExpanded231?"收起时间轴":"展开全部版本",13);
            }
            expand=Ui.Button("展开全部版本",()=>{calendarExpanded231=!calendarExpanded231;DrawTimeline();});timeline.Children.Add(expand);DrawTimeline();
            body.Children.Add(Ui.Card(timeline));
            body.Children.Add(Ui.Text(game == Game.Zenless ? "绝区零只推算到 3.7，后续版本暂不展示。" : "版本查询覆盖当前版本及未来两年。", 12, false, true));
            void Update()
            {
                var current = VersionCalendar23.Now;
                if (versions.SelectedIndex >= 0)
                {
                var selected = periods[versions.SelectedIndex];
                calendarVersion = selected.Version; calendarPhase = phase.SelectedIndex;
                title.Text = L10n.T(game.Name) + " · v" + selected.Version + " · " + L10n.T(calendarPhase == 0 ? "上半卡池" : "下半卡池");
                date.Text = selected.At(calendarPhase).ToString("yyyy-MM-dd dddd HH:mm") + "  UTC+8";
                countdown.Text = current >= selected.End ? L10n.T("本期已结束") : VersionCalendar23.Remaining(selected.At(calendarPhase), current);
                status.Text = L10n.T(selected.Corrected ? "已手动校正 · 日期调整会顺延后续版本。" : selected.Shifted ? "按校正基准推算 · 上半默认 11:00，可修改。" : "推算时间 · 上半默认 11:00，可修改。") ;
                }
                else { title.Text = L10n.T("版本查询覆盖当前版本及未来两年。"); countdown.Text = "—"; }
                var ann = VersionCalendar23.Anniversary(game, current);
                birthday.Text = string.Format(L10n.T("{0} · {1} 周年"), L10n.T(game.Name), ann.Number);
                birthdayDate.Text = ann.Date.ToString("yyyy-MM-dd") + " · " + L10n.T("周年日按北京时间 00:00 计算。");
                birthdayRemaining.Text = ann.Today ? L10n.T("今日周年庆") : VersionCalendar23.Remaining(ann.Date, current);
            }
            versions.SelectionChanged += (s, e) => Update(); phase.SelectionChanged += (s, e) => Update(); Update();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; long displayedMinute = -1;
            timer.Tick += (s, e) => { long minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60; if (minute != displayedMinute) { displayedMinute = minute; Update(); } };
            body.Loaded += (s, e) => timer.Start(); body.Unloaded += (s, e) => timer.Stop();
            return PageLayout("日期计算器", "\uE787", Ui.Scroll(body), game, selected => _ = SwitchGame(() => { calendarGame = selected; calendarVersion = null; }), headerExtra:ToolboxBack231(), gameFilter: g => VersionCalendar23.Games.Any(r => r.Game == g));
        }
        private async Task CorrectCalendar23(Game game, VersionCalendar23.Period period)
        {
            var upperDate = new CalendarDatePicker { Date = period.Upper, MinWidth = 160 };
            var lowerDate = new CalendarDatePicker { Date = period.Lower, MinWidth = 160 };
            var upperTime = new TimePicker { ClockIdentifier = "24HourClock", Time = period.Upper.TimeOfDay };
            var lowerTime = new TimePicker { ClockIdentifier = "24HourClock", Time = period.Lower.TimeOfDay };
            var content = Ui.Stack(12); content.Children.Add(Ui.Text(L10n.T(game.Name) + " · v" + period.Version, 18, true));
            content.Children.Add(Ui.Text("北京时间 UTC+8。修改上半日期后，后续版本按 42 天顺延；其他手动校正仍保留。", 12, false, true));
            var upper = Ui.Horizontal(10); upper.Children.Add(upperDate); upper.Children.Add(upperTime); content.Children.Add(Ui.Text("上半开启时间", 13, true)); content.Children.Add(upper);
            var lower = Ui.Horizontal(10); lower.Children.Add(lowerDate); lower.Children.Add(lowerTime); content.Children.Add(Ui.Text("下半开启时间", 13, true)); content.Children.Add(lower);
            VersionCalendar23.Correction[] proposed = null;
            bool Validate()
            {
                if (upperDate.Date == null || lowerDate.Date == null) { ShowNotice("请选择日期。", true); return false; }
                DateTimeOffset Time(CalendarDatePicker d, TimePicker t) => VersionCalendar23.Time(d.Date.Value.Date, t.Time.Hours, t.Time.Minutes);
                proposed = State.CalendarCorrections.Where(c => c.Game != game.Id || c.Version != period.Version).Append(new VersionCalendar23.Correction { Game = game.Id, Version = period.Version, Upper = VersionCalendar23.Stored(Time(upperDate, upperTime)), Lower = VersionCalendar23.Stored(Time(lowerDate, lowerTime)) }).ToArray();
                VersionCalendar23.Generate(game, VersionCalendar23.Now, proposed); return true;
            }
            if (await Dialog("校正日期与时间", content, "保存", validate: Validate) != ContentDialogResult.Primary) return;
            State.SaveCalendarCorrections(proposed); RefreshPage(); ShowNotice("日期与时间已保存。");
        }
    }
}
