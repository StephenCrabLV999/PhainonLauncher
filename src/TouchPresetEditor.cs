using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private void OpenTouchPresets()
        {
            var draft = state.TouchPresets().Select(row => row.Copy()).ToList();
            var dialog = new Window { Owner = this, Title = "移动端分辨率预设", Width = 650, Height = 500,
                MinWidth = 560, MinHeight = 460, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = FontFamily,
                Foreground = Ink, Resources = Resources };
            var layout = new DockPanel { Margin = new Thickness(22, 12, 22, 22) };
            var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            heading.Children.Add(Label("分辨率预设", 22, Ink, FontWeights.SemiBold));
            var hint = Label("预设列表两款游戏共用，当前选择分别保存。修改后下次启动生效。", 12, Muted);
            hint.TextWrapping = TextWrapping.Wrap;
            heading.Children.Add(hint);
            DockPanel.SetDock(heading, Dock.Top);
            layout.Children.Add(heading);
            var footer = new StackPanel();
            var error = Label("", 12, Error);
            error.TextWrapping = TextWrapping.Wrap;
            footer.Children.Add(error);
            var commands = new StackPanel { Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var cancel = Action("取消", null, (s, e) => dialog.Close());
            var save = Action("保存预设", "\uE74E", (s, e) => { });
            save.Margin = new Thickness(8, 0, 0, 0);
            Emphasize(save);
            commands.Children.Add(cancel);
            commands.Children.Add(save);
            footer.Children.Add(commands);
            DockPanel.SetDock(footer, Dock.Bottom);
            layout.Children.Add(footer);
            var columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(245) });
            layout.Children.Add(columns);
            var list = new ListBox { Margin = new Thickness(0, 0, 18, 0), ItemsSource = draft };
            list.Style = (Style)Application.Current.FindResource("PluginEditorList");
            var itemTemplate = new DataTemplate();
            var itemLabel = new FrameworkElementFactory(typeof(TextBlock));
            itemLabel.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding());
            itemLabel.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            itemTemplate.VisualTree = itemLabel;
            list.ItemTemplate = itemTemplate;
            AutomationProperties.SetName(list, "已保存的分辨率预设");
            columns.Children.Add(list);
            var editor = new StackPanel();
            Grid.SetColumn(editor, 1);
            columns.Children.Add(editor);
            editor.Children.Add(Label("预设名称", 13, Muted));
            var name = new TextBox { MaxLength = 32, Height = 34, Margin = new Thickness(0, 6, 0, 14) };
            AutomationProperties.SetName(name, "预设名称");
            editor.Children.Add(name);
            editor.Children.Add(Label("宽度 × 高度（像素）", 13, Muted));
            var dimensions = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            dimensions.ColumnDefinitions.Add(new ColumnDefinition());
            dimensions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            dimensions.ColumnDefinitions.Add(new ColumnDefinition());
            var width = new TextBox { Height = 34, MaxLength = 4 };
            var height = new TextBox { Height = 34, MaxLength = 4 };
            AutomationProperties.SetName(width, "预设宽度");
            AutomationProperties.SetName(height, "预设高度");
            var times = Label("×", 14, Muted);
            times.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(times, 1);
            Grid.SetColumn(height, 2);
            dimensions.Children.Add(width); dimensions.Children.Add(times); dimensions.Children.Add(height);
            editor.Children.Add(dimensions);
            var ratio = Label("", 12, Muted);
            ratio.Margin = new Thickness(0, 8, 0, 14);
            editor.Children.Add(ratio);
            Action showRatio = () =>
            {
                int w, h;
                if (!int.TryParse(width.Text, out w) || !int.TryParse(height.Text, out h) || !LauncherState.ValidResolution(w, h))
                { ratio.Text = "宽度 1–7680，高度 1–4320"; return; }
                int a = w, b = h;
                while (b != 0) { int next = a % b; a = b; b = next; }
                ratio.Text = "屏幕比例 " + w / a + ":" + h / a;
            };
            width.TextChanged += (s, e) => showRatio();
            height.TextChanged += (s, e) => showRatio();
            Action refresh = () => { list.ItemsSource = null; list.ItemsSource = draft; };
            list.SelectionChanged += (s, e) =>
            {
                var row = list.SelectedItem as TouchResolutionPreset;
                if (row == null) return;
                name.Text = row.Name; width.Text = row.Width.ToString(); height.Text = row.Height.ToString();
                error.Text = "";
            };
            Func<TouchResolutionPreset> read = () =>
            {
                int w, h;
                if (string.IsNullOrWhiteSpace(name.Text) || !int.TryParse(width.Text, out w) ||
                    !int.TryParse(height.Text, out h) || !LauncherState.ValidResolution(w, h))
                { error.Text = "请填写预设名称及有效宽高。"; return null; }
                error.Text = "";
                return new TouchResolutionPreset { Id = Guid.NewGuid().ToString("N"), Name = name.Text.Trim(), Width = w, Height = h };
            };
            var buttons = new WrapPanel();
            var add = Action("新增", "\uE710", (s, e) =>
            {
                var row = read(); if (row == null) return;
                draft.Add(row); refresh(); list.SelectedItem = row;
            });
            var update = Action("更新选中", null, (s, e) =>
            {
                var current = list.SelectedItem as TouchResolutionPreset;
                if (current == null) { error.Text = "请先选择要更新的预设。"; return; }
                var row = read(); if (row == null) return;
                current.Name = row.Name; current.Width = row.Width; current.Height = row.Height;
                refresh(); list.SelectedItem = current;
            });
            update.Margin = new Thickness(6, 0, 0, 0);
            buttons.Children.Add(add); buttons.Children.Add(update); editor.Children.Add(buttons);
            var remove = Action("删除选中预设", "\uE74D", (s, e) =>
            {
                var row = list.SelectedItem as TouchResolutionPreset;
                if (row == null) return;
                int index = draft.IndexOf(row); draft.Remove(row); refresh();
                if (draft.Count > 0) list.SelectedIndex = Math.Min(index, draft.Count - 1);
                error.Text = "删除正在使用的预设后，对应游戏会沿用现有画面设置。";
            });
            remove.HorizontalAlignment = HorizontalAlignment.Left;
            remove.Margin = new Thickness(0, 12, 0, 0);
            editor.Children.Add(remove);
            save.Click += (s, e) =>
            {
                try
                {
                    var current = list.SelectedItem as TouchResolutionPreset;
                    if (current != null)
                    {
                        var edited = read(); if (edited == null) return;
                        current.Name = edited.Name; current.Width = edited.Width; current.Height = edited.Height;
                    }
                    state.SaveTouchPresets(draft); dialog.DialogResult = true; SetStatus("分辨率预设已保存。");
                }
                catch (Exception ex) { error.Text = ex.Message; }
            };
            if (draft.Count > 0) list.SelectedIndex = 0;
            dialog.Content = layout;
            ShowLauncherDialog(dialog);
        }
    }
}
