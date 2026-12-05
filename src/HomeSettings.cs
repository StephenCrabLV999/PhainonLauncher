using System;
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
        private static readonly string[] ShortcutLabels = { "上一个游戏", "下一个游戏", "启动当前游戏", "上一个侧栏板块", "下一个侧栏板块" };

        private void HandleHomeShortcut(object sender, KeyEventArgs args)
        {
            var button = Keyboard.FocusedElement as Button;
            if (!IsActive || !state.HomeShortcutsEnabled ||
                confirmingClose || closingAnimation || Keyboard.Modifiers != ModifierKeys.None ||
                Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is ComboBox ||
                (button != null && Equals(button.Content, "请按键"))) return;

            int action = Array.IndexOf(state.HomeShortcuts(), args.Key);
            if (action < 0 || (action < 3 && (page != HomePage || navigationTarget != HomePage))) return;
            args.Handled = true;
            if (args.IsRepeat) return;
            if (action >= 3)
            {
                int current = navigationTarget;
                int count = nav.Count;
                do { current = (current + (action == 3 ? -1 : 1) + count) % count; }
                while (nav[current].Visibility != Visibility.Visible);
                ShowPage(current);
                return;
            }
            if (transitioning) return;
            if (action == 2) StartSelectedGame();
            else
            {
                int current = Array.IndexOf(Game.All, game);
                int step = action == 0 ? -1 : 1;
                SelectGame(Game.All[(current + step + Game.All.Length) % Game.All.Length]);
            }
        }

        private FrameworkElement CreateHomeLayoutSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("首页布局", "\uE80F", 16));
            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition());
            var previewColumn = new ColumnDefinition { Width = new GridLength(244) };
            split.ColumnDefinitions.Add(previewColumn);
            split.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            split.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.Children.Add(split);
            var controls = new StackPanel { Margin = new Thickness(0, 0, 18, 0) };
            split.Children.Add(controls);
            var side = new ComboBox { Width = 145, ItemsSource = new[] { "右下角", "左下角" },
                SelectedIndex = state.LaunchAreaOnRight ? 0 : 1 };
            controls.Children.Add(HomeSettingsRow("启动区位置", side));

            var size = CreateGameIconSlider(LauncherState.MinGameIconSize, LauncherState.MaxGameIconSize, state.GameIconSize);
            var spacing = CreateGameIconSlider(0, LauncherState.MaxGameIconSpacing, state.GameIconSpacing);
            controls.Children.Add(GameIconSliderRow("游戏图标大小", size));
            controls.Children.Add(GameIconSliderRow("游戏图标间距", spacing));
            var save = Action("保存图标布局", null, (s, e) => Run(() =>
            {
                state.SetGameIconLayout(side.SelectedIndex == 0, (int)size.Value, (int)spacing.Value);
                SetStatus("游戏图标布局已保存。");
            }));
            save.Margin = new Thickness(0, 8, 0, 0);
            save.HorizontalAlignment = HorizontalAlignment.Left;
            controls.Children.Add(save);

            var diagram = new DockPanel { LastChildFill = true };
            var games = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var gameMarkers = new Border[Game.All.Length];
            for (int i = 0; i < Game.All.Length; i++)
            {
                gameMarkers[i] = new Border { CornerRadius = new CornerRadius(4),
                    Background = new ImageBrush(GameIcon(Game.All[i])) { Stretch = Stretch.Uniform },
                    VerticalAlignment = VerticalAlignment.Top };
                games.Children.Add(gameMarkers[i]);
            }
            DockPanel.SetDock(games, Dock.Bottom);
            diagram.Children.Add(games);
            var launch = new Border { VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(4),
                Background = palette.Selection, Padding = new Thickness(8, 4, 8, 4), Child = Label("开始游戏", 11, Ink) };
            var time = new Border { VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(6),
                Background = palette.Surface, Padding = new Thickness(7, 3, 7, 3), Child = Label("0 分钟", 10, Ink) };
            var launchRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
            diagram.Children.Add(launchRow);
            var preview = new Border { Height = 122, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
                Background = Canvas, BorderBrush = Line,
                BorderThickness = new Thickness(1), Padding = new Thickness(8), CornerRadius = new CornerRadius(7), Child = diagram };
            AutomationProperties.SetName(preview, "首页布局预览");
            Grid.SetColumn(preview, 1);
            split.Children.Add(preview);
            split.SizeChanged += (s, e) =>
            {
                bool narrow = e.NewSize.Width < 555;
                previewColumn.Width = new GridLength(narrow ? 0 : 244);
                controls.Margin = new Thickness(0, 0, narrow ? 0 : 18, 0);
                Grid.SetColumn(preview, narrow ? 0 : 1);
                Grid.SetRow(preview, narrow ? 1 : 0);
                preview.Margin = new Thickness(0, narrow ? 13 : 6, 0, 0);
            };

            Action updatePreview = () =>
            {
                for (int i = 0; i < gameMarkers.Length; i++)
                {
                    gameMarkers[i].Width = size.Value * .40;
                    gameMarkers[i].Height = size.Value * .40;
                    gameMarkers[i].Margin = new Thickness(i == 0 ? 0 : spacing.Value * .40, 8, 0, 0);
                }
                bool right = side.SelectedIndex == 0;
                launchRow.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                time.Margin = right ? new Thickness(0, 0, 5, 0) : new Thickness(5, 0, 0, 0);
                launchRow.Children.Clear();
                launchRow.Children.Add(right ? time : launch);
                launchRow.Children.Add(right ? launch : time);
            };
            side.SelectionChanged += (s, e) => updatePreview();
            size.ValueChanged += (s, e) => updatePreview();
            spacing.ValueChanged += (s, e) => updatePreview();
            updatePreview();
            return HomeSettingsCard(content);
        }

        private Slider CreateGameIconSlider(int min, int max, int value)
        {
            var slider = new Slider {
                Minimum = min, Maximum = max, Value = value, TickFrequency = 1, SmallChange = 1, LargeChange = 8,
                IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Height = 30,
                Foreground = palette.Accent, Style = (Style)Application.Current.FindResource("FpsSlider")
            };
            return slider;
        }

        private FrameworkElement GameIconSliderRow(string title, Slider slider)
        {
            var input = new DockPanel { Width = 194 };
            var value = Label(((int)slider.Value).ToString(), 13, Ink);
            value.Width = 30;
            value.TextAlignment = TextAlignment.Right;
            slider.ValueChanged += (s, e) => value.Text = ((int)slider.Value).ToString();
            AutomationProperties.SetName(slider, title);
            DockPanel.SetDock(value, Dock.Right);
            input.Children.Add(value);
            input.Children.Add(slider);
            return HomeSettingsRow(title, input);
        }

        private FrameworkElement CreateShortcutSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("快捷键", "\uE765", 16));
            var enabled = Switch(state.HomeShortcutsEnabled, "启用快捷键", palette.Accent);
            enabled.Click += (s, e) =>
            {
                Run(() => state.SetHomeShortcutsEnabled(enabled.IsChecked == true));
                enabled.IsChecked = state.HomeShortcutsEnabled;
            };
            content.Children.Add(HomeSettingsRow("启用快捷键", enabled));
            var inputs = new Button[ShortcutLabels.Length];
            Action refresh = () =>
            {
                var keys = state.HomeShortcuts();
                for (int i = 0; i < inputs.Length; i++) inputs[i].Content = ShortcutKeyName(keys[i]);
            };
            for (int i = 0; i < inputs.Length; i++)
            {
                int action = i;
                var input = Action(ShortcutLabels[i], null, (s, e) => ((Button)s).Content = "请按键");
                input.Width = 116;
                input.LostKeyboardFocus += (s, e) => refresh();
                input.PreviewKeyDown += (s, e) =>
                {
                    if (!Equals(input.Content, "请按键")) return;
                    e.Handled = true;
                    if (e.Key == Key.Escape) { refresh(); return; }
                    if (!LauncherState.IsHomeShortcutKey(e.Key) || Keyboard.Modifiers != ModifierKeys.None || e.IsRepeat) return;
                    var keys = state.HomeShortcuts();
                    int used = Array.IndexOf(keys, e.Key);
                    if (used >= 0 && used != action)
                    {
                        SetStatus("此按键已用于「" + ShortcutLabels[used] + "」。", true);
                        return;
                    }
                    keys[action] = e.Key;
                    Run(() => state.SetHomeShortcuts(keys));
                    refresh();
                };
                inputs[i] = input;
                content.Children.Add(HomeSettingsRow(ShortcutLabels[i], input));
            }
            refresh();
            var hint = Label("W、S 默认切换侧栏板块。A、D 和 Enter 默认用于首页。点击按键后重新绑定，按 Esc 取消。", 12, Muted);
            hint.Margin = new Thickness(0, 10, 0, 8);
            hint.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(hint);
            var reset = Action("恢复默认按键", null, (s, e) =>
            {
                Run(() => state.SetHomeShortcuts(null));
                refresh();
            });
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            content.Children.Add(reset);
            return HomeSettingsCard(content);
        }

        private FrameworkElement HomeSettingsRow(string title, FrameworkElement input)
        {
            AutomationProperties.SetName(input, title);
            var label = Label(title, 14, Ink);
            label.TextWrapping = TextWrapping.Wrap;
            return SettingsRow(label, input, 60);
        }

        private FrameworkElement HomeSettingsCard(FrameworkElement content)
        {
            var card = PanelBox(content, 20);
            card.Margin = new Thickness(0, 0, 0, 12);
            return card;
        }

        private static string ShortcutKeyName(Key key)
        {
            if (key == Key.Enter) return "Enter";
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            return key.ToString();
        }
    }
}
