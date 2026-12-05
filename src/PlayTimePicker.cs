using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private int? PickPlayDayStart(int initial)
        {
            var dialog = new Window {
                Owner = this, Title = "每日统计起点", Width = 286, SizeToContent = SizeToContent.Height,
                ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, Foreground = Ink, Resources = Resources
            };
            var content = new StackPanel { Margin = new Thickness(4, 0, 4, 8) };
            var columns = new Grid { Margin = new Thickness(3, 0, 3, 0) };
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            var hour = new PlayTimeWheel(24, initial / 60, "小时", Ink, palette.Selection);
            var minute = new PlayTimeWheel(60, initial % 60, "分钟", Ink, palette.Selection);
            Grid.SetColumn(minute, 2);
            columns.Children.Add(hour);
            var divider = new Border { Background = Line, Width = 1 };
            Grid.SetColumn(divider, 1);
            columns.Children.Add(divider);
            columns.Children.Add(minute);
            content.Children.Add(columns);
            var actions = new Grid { Margin = new Thickness(3, 5, 3, 0) };
            actions.ColumnDefinitions.Add(new ColumnDefinition());
            actions.ColumnDefinitions.Add(new ColumnDefinition());
            var accept = Action("确认时间", "\uE73E", (s, e) => dialog.DialogResult = true);
            accept.Content = Glyph("\uE73E", 17, Ink);
            accept.IsDefault = true;
            accept.Background = Transparent;
            accept.BorderThickness = new Thickness(0);
            var cancel = Action("取消", "\uE711", (s, e) => dialog.Close());
            cancel.Content = Glyph("\uE711", 15, Ink);
            cancel.Background = Transparent;
            cancel.BorderThickness = new Thickness(0);
            cancel.IsCancel = true;
            Grid.SetColumn(cancel, 1);
            actions.Children.Add(accept);
            actions.Children.Add(cancel);
            content.Children.Add(actions);
            dialog.Content = content;
            return ShowLauncherDialog(dialog) == true ? (int?)(hour.Value * 60 + minute.Value) : null;
        }
    }

    internal sealed class PlayTimeWheel : Grid
    {
        private const int RowHeight = 38, CenterPadding = RowHeight * 3;
        private readonly int count;
        private readonly ScrollViewer scroll;
        private readonly TextBlock[] labels;
        private readonly DispatcherTimer snap;
        private bool centering;

        internal int Value
        {
            get
            {
                int row = (int)Math.Round(scroll.VerticalOffset / RowHeight);
                return ((row % count) + count) % count;
            }
        }

        internal PlayTimeWheel(int count, int value, string name, Brush foreground, Brush highlight)
        {
            this.count = count;
            Height = RowHeight * 7;
            ClipToBounds = true;
            Focusable = true;
            AutomationProperties.SetName(this, name + "滚轮");
            Children.Add(new Border { Height = RowHeight, CornerRadius = new CornerRadius(5),
                Background = highlight, Margin = new Thickness(2, 0, 2, 0), IsHitTestVisible = false });
            var items = new StackPanel { Margin = new Thickness(0, CenterPadding, 0, CenterPadding) };
            labels = new TextBlock[count * 5];
            for (int index = 0; index < labels.Length; index++)
            {
                int row = index;
                var text = new TextBlock { Text = (index % count).ToString("00", CultureInfo.InvariantCulture),
                    Foreground = foreground, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center };
                labels[index] = text;
                var item = new Border { Height = RowHeight, Background = Brushes.Transparent, Child = text };
                item.MouseLeftButtonUp += (s, e) =>
                {
                    Focus();
                    scroll.ScrollToVerticalOffset(row * RowHeight);
                    e.Handled = true;
                };
                items.Children.Add(item);
            }
            scroll = new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, CanContentScroll = false,
                PanningMode = PanningMode.VerticalOnly };
            Children.Add(scroll);
            snap = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
            snap.Tick += (s, e) =>
            {
                snap.Stop();
                centering = true;
                scroll.ScrollToVerticalOffset((count * 2 + Value) * RowHeight);
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => centering = false));
            };
            scroll.ScrollChanged += (s, e) =>
            {
                double row = scroll.VerticalOffset / RowHeight;
                for (int index = 0; index < labels.Length; index++)
                {
                    double distance = Math.Abs(index - row);
                    labels[index].Opacity = Math.Max(.22, 1 - distance * .18);
                    labels[index].FontWeight = distance < .5 ? FontWeights.SemiBold : FontWeights.Normal;
                }
                if (!centering && e.VerticalChange != 0) { snap.Stop(); snap.Start(); }
            };
            PreviewMouseWheel += (s, e) =>
            {
                Focus();
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset - Math.Sign(e.Delta) * RowHeight);
                e.Handled = true;
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Up && e.Key != Key.Down) return;
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset + (e.Key == Key.Up ? -RowHeight : RowHeight));
                e.Handled = true;
            };
            Loaded += (s, e) => scroll.ScrollToVerticalOffset((count * 2 + value) * RowHeight);
            Unloaded += (s, e) => snap.Stop();
        }
    }
}
