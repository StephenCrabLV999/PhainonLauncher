using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class Option
        {
            public readonly string Tab, Group, Key, Label, Kind;
            public readonly string[] Parameters;

            public Option(string line)
            {
                var columns = line.Split('|');
                Tab = columns[0];
                Group = columns[1];
                Key = columns[2];
                Label = columns[3];
                var format = columns[4].Split(':');
                Kind = format[0];
                Parameters = format.Skip(1).ToArray();
            }

            public object Parse(string input)
            {
                if (Kind == "bool") return input == "True";
                if (Kind == "game") return input == "1";
                if (Kind == "text") return input.Length == 0 && Key == "SRCustomParam" ? null : input;
                if (Kind == "list")
                    return input.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
                int integer;
                double number;
                if (Kind == "choice")
                {
                    if (int.TryParse(input, out integer) && integer >= 0 && integer < Parameters.Length) return integer;
                    throw new ArgumentException("请为「" + Label + "」选择一个值。");
                }
                if (Kind == "int" || Kind == "fps")
                {
                    if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out integer) && InRange(integer))
                        return integer;
                }
                else if (double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
                    !double.IsInfinity(number) && !double.IsNaN(number) && InRange(number))
                    return number;
                string range = Parameters.Length == 2 ? "（" + Parameters[0] + "–" + Parameters[1] + "）"
                    : Parameters.Length == 1 ? "（至少 " + Parameters[0] + "）" : "";
                throw new ArgumentException("「" + Label + "」请输入有效的" + (Kind == "int" || Kind == "fps" ? "整数" : "数字") + range + "。");
            }

            private bool InRange(double value)
            {
                return (Parameters.Length < 1 || value >= double.Parse(Parameters[0], CultureInfo.InvariantCulture))
                    && (Parameters.Length < 2 || value <= double.Parse(Parameters[1], CultureInfo.InvariantCulture));
            }
        }

        private readonly Dictionary<string, string> pluginEdits = new Dictionary<string, string>();
        private readonly List<Option> options = ReadOptions();
        private string pluginTab;
        private string pluginQuery = "";
        private StackPanel optionRows;
        private ContentControl pluginMaster;
        private ScrollViewer optionScroll;
        private TextBlock editNotice;
        private DispatcherTimer liveSettingsTimer;
        private static readonly string[] UidChannels = { "SRUIDColorR", "SRUIDColorG", "SRUIDColorB", "SRUIDColorA" };

        private static List<Option> ReadOptions()
        {
            var result = new List<Option>();
            using (var reader = new StreamReader(Resource("Phainon.Options")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                    if (!string.IsNullOrWhiteSpace(line))
                        result.Add(new Option(line));
            }
            return result;
        }

        private void RenderPlugin()
        {
            if (pluginTab == null) pluginTab = game.ShortName;
            var layout = new DockPanel { LastChildFill = true, Margin = InteriorPageMargin };
            var titleBar = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            var header = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add(SectionTitle("插件设置", "\uEA86", 29, FontWeights.Bold));
            header.Children.Add(Label(state.PluginAvailable ? "Unlocker YSR" : "Unlocker YSR 组件缺失", 13,
                state.PluginAvailable ? Muted : Error));
            DockPanel.SetDock(titleBar, Dock.Top);
            layout.Children.Add(titleBar);

            var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 14), LastChildFill = false };
            var search = new TextBox { Text = pluginQuery };
            AutomationProperties.SetName(search, "搜索插件设置");
            search.ToolTip = "输入设置名称或配置键";
            search.TextChanged += (s, e) =>
            {
                pluginQuery = search.Text;
                PopulateOptions();
            };
            var searchBox = SearchField(search, "搜索插件设置");
            searchBox.Width = 248;
            DockPanel.SetDock(searchBox, Dock.Right);
            toolbar.Children.Add(searchBox);
            var ordering = Action("编辑排序", "\uE8CB", (s, e) => OpenPluginOrdering());
            ordering.Height = 34;
            ordering.Margin = new Thickness(0, 0, 12, 0);
            toolbar.Children.Add(ordering);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal };
            var tabButtons = new Dictionary<string, Button>();
            string[] names = { Game.Genshin.ShortName, Game.Rail.ShortName, "通用" };
            Action<int> selectTab = null;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                string tab = names[i];
                RoutedEventHandler click = (s, e) => selectTab(index);
                var button = i < Game.All.Length ? GameTab(Game.All[i], tab, click) : Action(tab, null, click);
                button.MinHeight = 41;
                button.MinWidth = 77;
                tabButtons.Add(tab, button);
                tabs.Children.Add(button);
            }
            PaintTabs(tabButtons);
            tabs.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(tabs, Dock.Right);
            titleBar.Children.Add(tabs);
            titleBar.Children.Add(header);
            DockPanel.SetDock(toolbar, Dock.Top);
            layout.Children.Add(toolbar);
            pluginMaster = new ContentControl { Margin = new Thickness(0, 0, 0, 12) };
            DockPanel.SetDock(pluginMaster, Dock.Top);
            layout.Children.Add(pluginMaster);
            UpdatePluginMaster();

            var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var save = Action("保存插件设置", "\uE74E", (s, e) => Run(SavePlugin));
            Emphasize(save);
            DockPanel.SetDock(save, Dock.Right);
            footer.Children.Add(save);
            editNotice = Label("", 12, Muted);
            editNotice.TextWrapping = TextWrapping.Wrap;
            RefreshEditNotice();
            footer.Children.Add(editNotice);
            DockPanel.SetDock(footer, Dock.Bottom);
            layout.Children.Add(footer);

            optionRows = new StackPanel { Margin = new Thickness(0, 0, 7, 0) };
            optionScroll = WishScroll(optionRows);
            layout.Children.Add(optionScroll);
            selectTab = AnimateTabs(() => Array.IndexOf(names, pluginTab), index =>
            {
                pluginTab = names[index];
                PaintTabs(tabButtons);
                UpdatePluginMaster();
                PopulateOptions();
            }, optionScroll, pluginMaster);
            PopulateOptions();
            pageSlot.Content = layout;
        }

        private void UpdatePluginMaster()
        {
            var target = Game.All.FirstOrDefault(entry => entry.ShortName == pluginTab);
            pluginMaster.Visibility = target == null ? Visibility.Collapsed : Visibility.Visible;
            pluginMaster.Content = null;
            if (target == null) return;

            var toggle = Switch(state.UsePlugin(target), "启用" + target.ShortName + "插件", palette.Accent);
            toggle.Click += (s, e) =>
            {
                Run(() =>
                {
                    bool enabled = toggle.IsChecked == true;
                    state.SetUsePlugin(target, enabled);
                    SetStatus(target.ShortName + (enabled ? "将在下次启动时启用插件。" : "将在下次启动时使用普通模式。"));
                });
                toggle.IsChecked = state.UsePlugin(target);
            };
            var text = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            text.Children.Add(SectionTitle("启用" + target.ShortName + "插件", "\uE95E", 14));
            var hint = Label("控制该游戏的插件启动，保存的各项设置可继续编辑。", 12, Muted);
            hint.Margin = new Thickness(0, 4, 0, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(hint);
            pluginMaster.Content = PanelBox(SettingsRow(text, toggle, 52), 18);
        }

        private void PaintTabs(Dictionary<string, Button> buttons)
        {
            foreach (var pair in buttons)
            {
                pair.Value.Background = pair.Key == pluginTab ? palette.Selection : palette.Surface;
                pair.Value.BorderBrush = Line;
                pair.Value.Foreground = pair.Key == pluginTab ? Ink : Muted;
            }
        }

        private void PopulateOptions()
        {
            optionRows.Children.Clear();
            string query = pluginQuery.Trim();
            var groups = query.Length == 0 ? OrderedPluginGroups(pluginTab) :
                new[] { Game.Genshin.ShortName, Game.Rail.ShortName, "通用" }.SelectMany(OrderedPluginGroups).ToList();
            foreach (var group in groups)
            {
                if (group.Touch != null)
                {
                    if (query.Length == 0 || (group.Tab + " 移动端界面 触屏 分辨率 预设").IndexOf(query,
                        StringComparison.CurrentCultureIgnoreCase) >= 0)
                        optionRows.Children.Add(CreateTouchUiSettings(group.Touch));
                    continue;
                }
                var visible = group.Options.Where(option => query.Length == 0 ||
                    option.Label.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    option.Key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                if (visible.Count == 0) continue;
                var section = new StackPanel();
                var caption = SectionTitle(query.Length == 0 ? group.Key : group.Tab + " / " + group.Key,
                    group.Key.Contains("工具") ? "\uE90F" : "\uE9D9", 15);
                caption.Margin = new Thickness(20, 17, 20, 13);
                section.Children.Add(caption);
                foreach (Option option in visible)
                    section.Children.Add(CreateOptionRow(option));
                section.Margin = new Thickness(0, 0, 0, 5);
                var card = PanelBox(section, 0);
                card.Margin = new Thickness(0, 0, 0, 11);
                optionRows.Children.Add(card);
            }
            if (optionRows.Children.Count == 0)
                optionRows.Children.Add(Label("没有找到匹配的设置。", 14, Muted));
            optionScroll.ScrollToTop();
        }

        private UIElement CreateOptionRow(Option option)
        {
            string value;
            if (!pluginEdits.TryGetValue(option.Key, out value))
            {
                object saved = LauncherState.Get(state.Profile, option.Key);
                var entries = saved as object[];
                value = option.Kind == "game" ? (true.Equals(saved) ? "1" : "0")
                    : entries != null ? string.Join(Environment.NewLine, entries.Select(item => Convert.ToString(item)))
                    : Convert.ToString(saved, CultureInfo.InvariantCulture);
            }
            bool enabled = PluginOptionRules.IsEnabled(option.Key, PluginFlag);
            if (!enabled) value = Convert.ToString(state.PluginDefault(option.Key), CultureInfo.InvariantCulture);
            FrameworkElement input;
            if (option.Kind == "fps")
            {
                input = CreateFpsInput(option, value);
            }
            else if (option.Kind == "color")
            {
                input = CreateUidPaletteButton();
            }
            else if (option.Kind == "hotkey")
            {
                input = CreateHotkeyInput(option, value);
            }
            else if (option.Kind == "bool")
            {
                var toggle = Switch(value == "True", option.Label, palette.Accent);
                toggle.Click += (s, e) => MarkEdit(option, (toggle.IsChecked == true).ToString());
                input = toggle;
            }
            else if (option.Kind == "choice" || option.Kind == "game")
            {
                var choices = option.Kind == "game" ? new[] { "原神", "星穹铁道" } : option.Parameters;
                var select = new ComboBox { ItemsSource = choices, Width = 146, Height = 34 };
                int selected;
                if (int.TryParse(value, out selected)) select.SelectedIndex = selected;
                select.SelectionChanged += (s, e) => MarkEdit(option, select.SelectedIndex.ToString(CultureInfo.InvariantCulture));
                input = select;
            }
            else
            {
                var box = new TextBox { Text = value, Height = 34, Width = option.Kind == "text" ? 214 : 82,
                    Padding = new Thickness(8, 3, 8, 3) };
                box.TextChanged += (s, e) => MarkEdit(option, box.Text);
                input = box;
                if (option.Kind == "list")
                {
                    box.AcceptsReturn = true;
                    box.Height = double.NaN;
                    box.Width = 214;
                    box.MinHeight = 61;
                    box.MaxHeight = 105;
                    box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                    box.ToolTip = "每行一个 DLL 文件路径";
                    var add = Action("添加 DLL", "\uE710", (s, e) =>
                    {
                        var picker = new OpenFileDialog { Title = "选择 DLL 文件",
                            Filter = "DLL 文件|*.dll", Multiselect = true };
                        if (ShowFileDialog(picker) == true)
                        {
                            var paths = box.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                            box.Text = string.Join(Environment.NewLine, paths.Concat(picker.FileNames)
                                .Distinct(StringComparer.OrdinalIgnoreCase));
                        }
                    });
                    add.Margin = new Thickness(7, 0, 0, 0);
                    add.Height = 34;
                    add.VerticalAlignment = VerticalAlignment.Center;
                    var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
                    tools.Children.Add(box);
                    tools.Children.Add(add);
                    AutomationProperties.SetName(box, option.Label);
                    input = tools;
                }
            }
            AutomationProperties.SetName(input, option.Label);
            input.IsEnabled = enabled;
            if (input.ToolTip == null) input.ToolTip = option.Key;
            input.VerticalAlignment = VerticalAlignment.Center;
            FrameworkElement copyText;
            var title = Label(option.Label, 14, Ink);
            title.ToolTip = option.Key;
            title.Margin = new Thickness(0, 0, 10, 0);
            title.TextWrapping = TextWrapping.Wrap;
            bool live = Game.All.Any(game => LauncherState.LivePluginKeys(game).Contains(option.Key));
            if (option.Kind == "hotkey" || live || option.Key == "LaunchOptions.DllList")
            {
                var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 7, 0, 7) };
                copy.Children.Add(title);
                string detail = option.Kind == "hotkey" ? "点击输入框后按下一个键即可保存。点击别处可取消。下次插件启动生效。"
                    : live ? "通过插件启动游戏后可即时应用。" : "下次插件启动生效。";
                var hint = Label(detail, 12, Muted);
                hint.Margin = new Thickness(0, 3, 10, 0);
                hint.TextWrapping = TextWrapping.Wrap;
                copy.Children.Add(hint);
                copyText = copy;
            }
            else copyText = title;
            var row = SettingsRow(copyText, input, 56);
            row.Margin = new Thickness(20, 0, 20, 0);
            return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
        }

        private Button CreateUidPaletteButton()
        {
            byte[] current = new byte[UidChannels.Length];
            var defaults = Color.FromArgb(255, 0, 255, 191);
            for (int index = 0; index < current.Length; index++)
            {
                object saved = LauncherState.Get(state.Profile, UidChannels[index]);
                string draft;
                if (pluginEdits.TryGetValue(UidChannels[index], out draft)) saved = draft;
                double channel;
                current[index] = double.TryParse(Convert.ToString(saved, CultureInfo.InvariantCulture),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out channel) && !double.IsNaN(channel) ? ToChannel(channel) : (byte)0;
            }
            Color color = Color.FromArgb(current[3], current[0], current[1], current[2]);
            Button button = null;
            button = ColorButton("打开 UID 调色盘", color, () =>
            {
                Color? result = PickColor("星穹铁道 UID 调色盘", color, defaults, true);
                if (!result.HasValue) return;
                color = result.Value;
                var channels = new[] { color.R, color.G, color.B, color.A };
                for (int index = 0; index < channels.Length; index++)
                    pluginEdits[UidChannels[index]] = (channels[index] / 255d).ToString("R", CultureInfo.InvariantCulture);
                RefreshEditNotice();
                UpdateColorButton(button, color);
            });
            return button;
        }

        private FrameworkElement CreateHotkeyInput(Option option, string value)
        {
            int currentCode;
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out currentCode);
            var input = new TextBox {
                Text = HotkeyDisplay(currentCode), IsReadOnly = true, IsUndoEnabled = false, Width = 128, Height = 34,
                Padding = new Thickness(8, 3, 8, 3), TextAlignment = TextAlignment.Center, Cursor = Cursors.Hand,
                ToolTip = "点击后按键，或聚焦后按 Enter 开始录入"
            };
            InputMethod.SetIsInputMethodEnabled(input, false);
            bool recording = false;
            Action start = () =>
            {
                recording = true;
                input.Text = "请按键…";
            };
            Action stop = () =>
            {
                recording = false;
                input.Text = HotkeyDisplay(currentCode);
            };
            input.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (input.Focus()) start();
            };
            input.LostKeyboardFocus += (s, e) => stop();
            input.PreviewKeyDown += (s, e) =>
            {
                Key key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (!recording)
                {
                    if (key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None) return;
                    e.Handled = true;
                    if (!e.IsRepeat) start();
                    return;
                }

                e.Handled = true;
                if (e.IsRepeat) return;
                int code = KeyInterop.VirtualKeyFromKey(key);
                if (code <= 0 || code > 254)
                {
                    SetStatus("这个按键无法录入，请换一个键。", true);
                    return;
                }

                stop();
                Run(() =>
                {
                    var profile = state.NewProfile();
                    LauncherState.Set(profile, option.Key, code);
                    state.SaveProfile(profile);
                    currentCode = code;
                    input.Text = HotkeyDisplay(currentCode);
                    SetStatus("快速合成键已保存为 " + input.Text + "，下次插件启动生效。");
                });
            };
            return input;
        }

        private static string HotkeyDisplay(int code)
        {
            if (code <= 0 || code > 254) return "未设置";
            Key key = KeyInterop.KeyFromVirtualKey(code);
            if (key >= Key.D0 && key <= Key.D9)
                return ((int)key - (int)Key.D0).ToString(CultureInfo.InvariantCulture);
            if (key >= Key.NumPad0 && key <= Key.NumPad9)
                return "小键盘 " + ((int)key - (int)Key.NumPad0).ToString(CultureInfo.InvariantCulture);
            if (key == Key.None) return "键 " + code.ToString(CultureInfo.InvariantCulture);
            if (key == Key.Return) return "Enter";
            if (key == Key.Escape) return "Esc";
            return key.ToString();
        }

        private FrameworkElement CreateFpsInput(Option option, string value)
        {
            int parsed;
            int initial = int.TryParse(value, out parsed) ? Math.Max(1, Math.Min(720, parsed)) : 120;
            var slider = new Slider {
                Minimum = 1, Maximum = 720, SmallChange = 1, LargeChange = 30,
                IsSnapToTickEnabled = true, TickFrequency = 1, IsMoveToPointEnabled = true,
                Value = initial, Width = 163, Height = 26, VerticalAlignment = VerticalAlignment.Center,
                Style = (Style)Application.Current.FindResource("FpsSlider"),
                Foreground = palette.Accent,
                ToolTip = "1–720 FPS"
            };
            var field = new TextBox { Text = value, Width = 50, Height = 34, MaxLength = 3,
                Padding = new Thickness(5, 3, 5, 3), TextAlignment = TextAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0) };
            AutomationProperties.SetName(slider, option.Label + "滑条");
            AutomationProperties.SetName(field, option.Label + "数值");
            bool syncing = false;
            slider.ValueChanged += (s, e) =>
            {
                if (syncing) return;
                field.Text = ((int)slider.Value).ToString(CultureInfo.InvariantCulture);
            };
            field.TextChanged += (s, e) =>
            {
                MarkEdit(option, field.Text);
                int entered;
                if (!int.TryParse(field.Text, NumberStyles.None, CultureInfo.InvariantCulture, out entered)
                    || entered < 1 || entered > 720) return;
                syncing = true;
                slider.Value = entered;
                syncing = false;
            };
            field.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                Run(SavePlugin);
            };
            var controls = new StackPanel { Orientation = Orientation.Horizontal };
            controls.Children.Add(slider);
            controls.Children.Add(field);
            return controls;
        }

        private void MarkEdit(Option option, string text)
        {
            pluginEdits[option.Key] = text;
            if (PluginOptionRules.IsController(option.Key))
            {
                foreach (string key in PluginOptionRules.ControlledKeys)
                {
                    if (PluginOptionRules.IsEnabled(key, PluginFlag)) continue;
                    object initial = state.PluginDefault(key);
                    if (pluginEdits.ContainsKey(key) || !Equals(initial, LauncherState.Get(state.Profile, key)))
                        pluginEdits[key] = Convert.ToString(initial, CultureInfo.InvariantCulture);
                }
                RefreshControlledOptions();
            }
            RefreshEditNotice();
        }

        private bool PluginFlag(string key)
        {
            string draft;
            return pluginEdits.TryGetValue(key, out draft) ? draft == "True" : true.Equals(LauncherState.Get(state.Profile, key));
        }

        private void RefreshControlledOptions()
        {
            double offset = optionScroll.VerticalOffset;
            PopulateOptions();
            optionScroll.ScrollToVerticalOffset(offset);
        }

        private void RefreshEditNotice()
        {
            editNotice.Text = pluginEdits.Count == 0
                ? "标有即时应用的设置可在运行中更新。其余设置在下次插件启动时生效。"
                : "有未保存的修改";
        }

        private void SavePlugin()
        {
            var profile = state.NewProfile();
            var changes = new List<string>();
            foreach (var option in options)
            {
                string input;
                if (pluginEdits.TryGetValue(option.Key, out input))
                {
                    if (!PluginOptionRules.IsEnabled(option.Key, PluginFlag)) continue;
                    object value = option.Parse(input);
                    if (Equals(value, LauncherState.Get(profile, option.Key))) continue;
                    LauncherState.Set(profile, option.Key, value);
                    changes.Add(option.Key);
                }
            }
            state.ApplyPluginOptionRules(profile);
            state.SaveProfile(profile);
            pluginEdits.Clear();
            RefreshEditNotice();
            if (changes.Count == 0) { SetStatus("插件设置已保存。"); return; }
            ApplySavedPluginSettings(changes);
        }

        private void ApplySavedPluginSettings(List<string> changes)
        {
            string request;
            int applied;
            try { request = state.QueueLivePluginSettings(changes, out applied); }
            catch (IOException) { SetStatus("设置已保存，即时更新暂不可用。下次插件启动生效。", true); return; }
            catch (UnauthorizedAccessException) { SetStatus("设置已保存，即时更新暂不可用。下次插件启动生效。", true); return; }
            if (request == null) { SetStatus("插件设置已保存，下次插件启动生效。"); return; }

            if (liveSettingsTimer != null) liveSettingsTimer.Stop();
            SetStatus("插件设置已保存，正在更新当前游戏会话。");
            var waited = System.Diagnostics.Stopwatch.StartNew();
            liveSettingsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            liveSettingsTimer.Tick += (s, e) =>
            {
                if (state.LivePluginSettingsApplied(request))
                {
                    liveSettingsTimer.Stop();
                    int restart = changes.Count - applied;
                    SetStatus(applied + " 项已应用到当前游戏会话。" +
                        (restart > 0 ? "另有 " + restart + " 项在下次插件启动时生效。" : ""));
                }
                else if (waited.Elapsed.TotalSeconds >= 4)
                {
                    liveSettingsTimer.Stop();
                    SetStatus("设置已保存，当前会话未确认更新。下次插件启动生效。", true);
                }
            };
            liveSettingsTimer.Start();
        }
    }
}
