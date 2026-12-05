using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class PluginGroup
        {
            public string Tab, Key;
            public Game Touch;
            public List<Option> Options;
        }
        private sealed class SortEntry
        {
            public string Key { get; set; }
            public string Caption { get; set; }
        }

        private List<PluginGroup> DefaultPluginGroups(string tab)
        {
            var groups = options.Where(row => row.Tab == tab && !UidChannels.Contains(row.Key))
                .GroupBy(row => row.Group).Select(rows => new PluginGroup {
                    Tab = tab, Key = rows.Key, Options = rows.ToList()
                }).ToList();
            var target = Game.All.FirstOrDefault(row => row.ShortName == tab);
            if (target != null) groups.Insert(Math.Min(2, groups.Count),
                new PluginGroup { Tab = tab, Key = "@touch", Touch = target, Options = new List<Option>() });
            return groups;
        }

        private static List<T> OrderedPluginItems<T>(IEnumerable<T> items, string[] order, Func<T, string> key)
        {
            return items.OrderBy(item => { int index = Array.IndexOf(order, key(item));
                return index < 0 ? int.MaxValue : index; }).ToList();
        }

        private List<PluginGroup> OrderedPluginGroups(string tab)
        {
            var groups = OrderedPluginItems(DefaultPluginGroups(tab), state.PluginOrder(tab, "@groups"), group => group.Key);
            foreach (var group in groups)
                group.Options = OrderedPluginItems(group.Options, state.PluginOrder(tab, group.Key), option => option.Key);
            return groups;
        }

        private FrameworkElement SortList(ObservableCollection<SortEntry> items, string title, out ListBox list)
        {
            var layout = new DockPanel();
            var heading = Label(title, 14, Ink, FontWeights.SemiBold);
            heading.Margin = new Thickness(0, 0, 0, 10);
            DockPanel.SetDock(heading, Dock.Top); layout.Children.Add(heading);
            var target = new ListBox { ItemsSource = items, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            target.Style = (Style)Application.Current.FindResource("PluginEditorList");
            AutomationProperties.SetName(target, title);
            var template = new DataTemplate();
            var row = new FrameworkElementFactory(typeof(DockPanel));
            var handle = new FrameworkElementFactory(typeof(TextBlock));
            handle.SetValue(TextBlock.TextProperty, "\uE700");
            handle.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe MDL2 Assets"));
            handle.SetValue(FrameworkElement.WidthProperty, 27d);
            handle.SetValue(FrameworkElement.TagProperty, "SortHandle");
            handle.SetValue(FrameworkElement.CursorProperty, Cursors.SizeNS);
            handle.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(handle);
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Caption"));
            label.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            label.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(label); template.VisualTree = row; target.ItemTemplate = template;
            Action<int> move = delta =>
            {
                var selected = target.SelectedItem as SortEntry;
                int from = items.IndexOf(selected), to = from + delta;
                if (from < 0 || to < 0 || to >= items.Count) return;
                items.Move(from, to); target.SelectedItem = selected; target.ScrollIntoView(selected);
            };
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var up = Action("上移", "\uE70E", (s, e) => move(-1));
            var down = Action("下移", "\uE70D", (s, e) => move(1)); down.Margin = new Thickness(8, 0, 0, 0);
            tools.Children.Add(up); tools.Children.Add(down);
            DockPanel.SetDock(tools, Dock.Bottom); layout.Children.Add(tools); layout.Children.Add(target);
            SortEntry dragging = null;
            Point start = new Point();
            bool mouseCaptured = false;
            Func<object, bool> isHandle = source => source is FrameworkElement &&
                Equals(((FrameworkElement)source).Tag, "SortHandle");
            Action<Point> drag = point =>
            {
                if (dragging == null) return;
                int from = items.IndexOf(dragging), nearest = -1;
                double distance = double.MaxValue;
                for (int i = 0; i < items.Count; i++)
                {
                    var container = target.ItemContainerGenerator.ContainerFromIndex(i) as ListBoxItem;
                    if (container == null) continue;
                    double center = container.TranslatePoint(new Point(0, container.ActualHeight / 2), target).Y;
                    if (Math.Abs(point.Y - center) < distance) { distance = Math.Abs(point.Y - center); nearest = i; }
                }
                if (from >= 0 && nearest >= 0 && from != nearest)
                { items.Move(from, nearest); target.SelectedItem = dragging; target.ScrollIntoView(dragging); }
            };
            target.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (!isHandle(e.OriginalSource)) return;
                var container = ItemsControl.ContainerFromElement(target, (DependencyObject)e.OriginalSource) as ListBoxItem;
                if (container == null) return;
                dragging = container.DataContext as SortEntry; target.SelectedItem = dragging;
                start = e.GetPosition(target); mouseCaptured = target.CaptureMouse(); e.Handled = true;
            };
            target.PreviewMouseMove += (s, e) =>
            {
                if (dragging == null || e.LeftButton != MouseButtonState.Pressed) return;
                Point position = e.GetPosition(target);
                if (!mouseCaptured && Math.Abs(position.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                if (!mouseCaptured) mouseCaptured = target.CaptureMouse();
                drag(position); e.Handled = true;
            };
            target.PreviewMouseLeftButtonUp += (s, e) =>
            { if (dragging == null) return; dragging = null; if (mouseCaptured) target.ReleaseMouseCapture(); mouseCaptured = false; e.Handled = true; };
            target.LostMouseCapture += (s, e) => { mouseCaptured = false; dragging = null; };
            target.PreviewTouchDown += (s, e) =>
            {
                if (!isHandle(e.OriginalSource)) return;
                var container = ItemsControl.ContainerFromElement(target, (DependencyObject)e.OriginalSource) as ListBoxItem;
                if (container == null) return;
                dragging = container.DataContext as SortEntry; target.SelectedItem = dragging;
                e.TouchDevice.Capture(target); e.Handled = true;
            };
            target.PreviewTouchMove += (s, e) =>
            { if (dragging == null || e.TouchDevice.Captured != target) return; drag(e.GetTouchPoint(target).Position); e.Handled = true; };
            target.PreviewTouchUp += (s, e) =>
            { if (e.TouchDevice.Captured != target) return; dragging = null; e.TouchDevice.Capture(null); e.Handled = true; };
            target.LostTouchCapture += (s, e) => dragging = null;
            if (items.Count > 0) target.SelectedIndex = 0;
            list = target;
            return layout;
        }

        private void OpenPluginOrdering()
        {
            string tab = pluginTab;
            var defaults = DefaultPluginGroups(tab);
            var ordered = OrderedPluginGroups(tab);
            var groups = new ObservableCollection<SortEntry>(ordered.Select(group => new SortEntry {
                Key = group.Key, Caption = group.Touch == null ? group.Key : "移动端界面与分辨率" }));
            var rows = ordered.ToDictionary(group => group.Key, group => new ObservableCollection<SortEntry>(
                group.Options.Select(option => new SortEntry { Key = option.Key, Caption = option.Label })));
            var dialog = new Window { Owner = this, Title = "编辑插件排序", Width = 720, Height = 560,
                MinHeight = 460, MinWidth = 620, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = FontFamily,
                Foreground = Ink, Resources = Resources };
            var layout = new DockPanel { Margin = new Thickness(22, 12, 22, 22) };
            var intro = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            intro.Children.Add(Label("按习惯整理插件", 22, Ink, FontWeights.SemiBold));
            var hint = Label("拖动左侧手柄，或选中后点击上移、下移。点击保存后应用，插件参数不变。", 12, Muted);
            hint.TextWrapping = TextWrapping.Wrap; intro.Children.Add(hint);
            DockPanel.SetDock(intro, Dock.Top); layout.Children.Add(intro);
            var footer = new DockPanel { Margin = new Thickness(0, 18, 0, 0) };
            var itemSlot = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch, Margin = new Thickness(18, 0, 0, 0) };
            ListBox groupList;
            var groupPanel = SortList(groups, "分组顺序", out groupList);
            Action showItems = () =>
            {
                var selected = groupList.SelectedItem as SortEntry;
                if (selected == null) return;
                if (selected.Key == "@touch")
                    itemSlot.Content = WishEmpty("移动端界面", "开关与分辨率预设作为同一张卡片移动。");
                else { ListBox unused; itemSlot.Content = SortList(rows[selected.Key], "组内设置顺序", out unused); }
            };
            groupList.SelectionChanged += (s, e) => showItems();
            var reset = Action("恢复默认排序", null, (s, e) =>
            {
                groups.Clear();
                foreach (var group in defaults)
                {
                    groups.Add(new SortEntry { Key = group.Key, Caption = group.Touch == null ? group.Key : "移动端界面与分辨率" });
                    rows[group.Key].Clear();
                    foreach (var option in group.Options) rows[group.Key].Add(new SortEntry { Key = option.Key, Caption = option.Label });
                }
                groupList.SelectedIndex = 0; showItems();
            });
            footer.Children.Add(reset);
            var save = Action("保存排序", "\uE74E", (s, e) => Run(() =>
            {
                var order = rows.ToDictionary(pair => pair.Key, pair => pair.Value.Select(row => row.Key).ToArray());
                order.Add("@groups", groups.Select(row => row.Key).ToArray());
                state.SavePluginOrder(tab, order);
                dialog.DialogResult = true; PopulateOptions(); SetStatus("插件排序已保存。");
            }));
            Emphasize(save); DockPanel.SetDock(save, Dock.Right); footer.Children.Add(save);
            var cancel = Action("取消", null, (s, e) => dialog.Close());
            cancel.HorizontalAlignment = HorizontalAlignment.Right; cancel.Margin = new Thickness(8, 0, 8, 0);
            footer.Children.Add(cancel); DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
            var columns = new Grid(); columns.ColumnDefinitions.Add(new ColumnDefinition()); columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.Children.Add(groupPanel); Grid.SetColumn(itemSlot, 1); columns.Children.Add(itemSlot); layout.Children.Add(columns);
            showItems(); dialog.Content = layout; ShowLauncherDialog(dialog);
        }
    }
}
