using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class PluginOption
        {
            public string Tab, Group, Key, Title, Kind;
            public string[] Limits;
            public PluginOption(string line)
            { var fields = line.Split('|'); Tab = fields[0]; Group = fields[1]; Key = fields[2]; Title = fields[3];
                var format = fields[4].Split(':'); Kind = format[0]; Limits = format.Skip(1).ToArray(); }
            public object Parse(string input)
            {
                if (Kind == "bool") return input == "True";
                if (Kind == "text") return input.Length == 0 && Key == "SRCustomParam" ? null : input;
                if (Kind == "list") return input.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(row => row.Trim()).ToArray();
                if (Kind == "game") return input == "1";
                if (Kind == "choice") { int choice = int.Parse(input); if (choice < 0 || choice >= Limits.Length) throw new ArgumentException("请选择" + Title); return choice; }
                if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value)) throw new ArgumentException(Title + "请输入有效数字。");
                if ((Kind == "fps" || Kind == "int" || Kind == "hotkey") && value != Math.Truncate(value)) throw new ArgumentException(Title + "请输入整数。");
                if (Kind != "hotkey" && ((Limits.Length > 0 && value < double.Parse(Limits[0], CultureInfo.InvariantCulture)) ||
                    (Limits.Length > 1 && value > double.Parse(Limits[1], CultureInfo.InvariantCulture)))) throw new ArgumentException(Title + "超出范围。");
                return Kind == "int" || Kind == "fps" || Kind == "hotkey" ? (object)(int)value : value;
            }
        }
        private List<PluginOption> pluginOptions;
        private readonly Dictionary<string, string> pluginEdits = new Dictionary<string, string>();
        private string pluginTab, pluginQuery = "";
        private StackPanel pluginRows;
        private ScrollViewer pluginScroll;
        private List<PluginOption> Options
        {
            get
            {
                if (pluginOptions == null)
                { using var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("Phainon.Options"));
                    pluginOptions = reader.ReadToEnd().Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => new PluginOption(line.Trim())).ToList(); }
                return pluginOptions;
            }
        }
        private FrameworkElement PluginPage()
        {
            pluginGame = State.VisibleSupportedGame(pluginGame ?? Model.Game, game => game.SupportsPlugins);
            if (pluginGame == null && pluginTab != "通用")
            {
                var empty = Ui.Stack(12); empty.Children.Add(HiddenGamesPlaceholder("当前展示的游戏没有可用插件，可在全部游戏中启用原神或崩坏·星穹铁道。"));
                empty.Children.Add(Ui.Button("通用设置", () => { pluginTab = "通用"; RefreshPage(); }));
                return PageLayout("插件设置", "\uEA86", empty);
            }
            if (pluginTab != "通用") pluginTab = pluginGame.ShortName;
            var tools = new Grid { ColumnSpacing = 12 }; tools.ColumnDefinitions.Add(new ColumnDefinition()); tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var edit = Ui.Button("编辑排序", () => _ = EditPluginOrder(), "\uE8CB"); tools.Children.Add(edit);
            var search = new AutoSuggestBox { PlaceholderText = "搜索插件设置", Text = pluginQuery, Width = 245 };
            Grid.SetColumn(search, 1); tools.Children.Add(search);
            var common = Ui.Button("通用设置", () => _ = SwitchGame(() => pluginTab = "通用")); common.MinHeight = 41;
            if (pluginTab == "通用") common.Background = Ui.Brush(IsLight ? "E6E6E6" : "383838");
            edit.HorizontalAlignment = HorizontalAlignment.Left;
            var content = new Grid { RowSpacing = 12 }; content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); content.RowDefinitions.Add(new RowDefinition()); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var master = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            if (pluginTab != "通用")
            {
                var toggle = new ToggleSwitch { IsOn = State.UsePlugin(pluginGame), OnContent = "", OffContent = "", MinWidth = 0, Width = 44 };
                toggle.Toggled += (s, e) => Safe(() => State.SetUsePlugin(pluginGame, toggle.IsOn));
                var row = new Grid { ColumnSpacing = 12, MinHeight = 36 }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var title = Ui.Label("启用" + (pluginGame.IsRail ? "崩坏·星穹铁道" : "原神") + "插件", 14);
                title.HorizontalAlignment = HorizontalAlignment.Left; row.Children.Add(title);
                Grid.SetColumn(toggle, 1); row.Children.Add(toggle); var masterCard = Ui.Card(row, 20);
                masterCard.Padding = new Thickness(20, 10, 20, 10); master.Content = masterCard;
            }
            else master.Visibility = Visibility.Collapsed;
            content.Children.Add(master);
            pluginRows = Ui.Stack(12); pluginScroll = Ui.Scroll(pluginRows); Grid.SetRow(pluginScroll, 1); content.Children.Add(pluginScroll);
            var footer = new Grid(); footer.ColumnDefinitions.Add(new ColumnDefinition()); footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.Children.Add(Ui.Text("标有即时应用的设置支持运行中更新，其他设置下次启动生效。", 12, false, true));
            var save = Ui.Button("保存插件设置", SavePluginEdits, "\uE74E", true); Grid.SetColumn(save, 1); footer.Children.Add(save); Grid.SetRow(footer, 2); content.Children.Add(footer);
            search.TextChanged += (s, e) => { pluginQuery = search.Text; PopulatePlugin(); };
            PopulatePlugin();
            return PageLayout("插件设置", "\uEA86", content, pluginGame, game => _ = SafeAsync(async () =>
            {
                if (pluginGame == game && pluginTab != "通用") return;
                await Ui.Fade(pageHost, 1, 0, State.TransitionMilliseconds / 2); pluginGame = game; pluginTab = game.ShortName; RefreshPage();
                await Ui.Fade(pageHost, 0, 1, State.TransitionMilliseconds / 2, 10);
            }), tools, common, pluginTab == "通用", game => game.SupportsPlugins);
        }
        private string Draft(PluginOption option)
        {
            if (pluginEdits.TryGetValue(option.Key, out string text)) return text;
            object value = LauncherState.Get(State.Profile, option.Key);
            if (!PluginOptionRules.IsEnabled(option.Key, PluginFlag)) value = State.PluginDefault(option.Key);
            return value is object[] list ? string.Join(Environment.NewLine, list) : Convert.ToString(value, CultureInfo.InvariantCulture);
        }
        private bool PluginFlag(string key) { return pluginEdits.TryGetValue(key, out var value) ? value == "True" : true.Equals(LauncherState.Get(State.Profile, key)); }
        private void EditPlugin(PluginOption option, string value)
        {
            pluginEdits[option.Key] = value;
            if (!PluginOptionRules.IsController(option.Key)) return;
            foreach (string key in PluginOptionRules.ControlledKeys)
                if (!PluginOptionRules.IsEnabled(key, PluginFlag)) pluginEdits[key] = Convert.ToString(State.PluginDefault(key), CultureInfo.InvariantCulture);
            double offset = pluginScroll.VerticalOffset; PopulatePlugin(); pluginScroll.ChangeView(null, offset, null, true);
        }
        private IEnumerable<string> PluginGroups(string tab)
        {
            var groups = Options.Where(row => row.Tab == tab).Select(row => row.Group).Distinct().ToList();
            if (tab != "通用") groups.Insert(Math.Min(2, groups.Count), "@touch");
            string[] saved = State.PluginOrder(tab, "@groups");
            return groups.OrderBy(key => { int i = Array.IndexOf(saved, key); return i < 0 ? int.MaxValue : i; });
        }
        private void PopulatePlugin()
        {
            pluginRows.Children.Clear(); string query = pluginQuery.Trim();
            foreach (string group in PluginGroups(pluginTab))
            {
                if (group == "@touch")
                { if (query.Length == 0 || "移动端 触屏 分辨率 预设".Contains(query) || L10n.T("移动端界面").Contains(query, StringComparison.CurrentCultureIgnoreCase) || L10n.T("分辨率预设").Contains(query, StringComparison.CurrentCultureIgnoreCase)) pluginRows.Children.Add(TouchCard(pluginGame)); continue; }
                string[] order = State.PluginOrder(pluginTab, group);
                var options = Options.Where(row => row.Tab == pluginTab && row.Group == group && !new[] { "SRUIDColorR", "SRUIDColorG", "SRUIDColorB", "SRUIDColorA" }.Contains(row.Key) &&
                    (query.Length == 0 || row.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) || L10n.T(row.Title).Contains(query, StringComparison.CurrentCultureIgnoreCase) || L10n.T(row.Group).Contains(query, StringComparison.CurrentCultureIgnoreCase) || row.Key.Contains(query, StringComparison.OrdinalIgnoreCase)))
                    .OrderBy(row => { int i = Array.IndexOf(order, row.Key); return i < 0 ? int.MaxValue : i; }).ToArray();
                if (options.Length == 0) continue;
                var stack = Ui.Stack(0); var heading = Ui.Heading(group, "\uE9D9", 16); heading.Margin = new Thickness(0, 0, 0, 12); stack.Children.Add(heading);
                foreach (var option in options)
                {
                    stack.Children.Add(new Border { Height = 1, Background = Ui.Brush(IsLight ? "10000000" : "10FFFFFF") });
                    stack.Children.Add(OptionControl(option));
                }
                pluginRows.Children.Add(Ui.Card(stack));
            }
        }
        private FrameworkElement OptionControl(PluginOption option)
        {
            string value = Draft(option); FrameworkElement input;
            if (option.Kind == "bool")
            {
                var toggle = new ToggleSwitch { IsOn = value == "True", OnContent = "", OffContent = "" };
                toggle.Toggled += (s, e) => EditPlugin(option, toggle.IsOn.ToString()); input = toggle;
            }
            else if (option.Kind == "choice" || option.Kind == "game")
            {
                var visible = State.VisibleGames.Where(game => game.SupportsPlugins).ToArray();
                var choices = new ComboBox { ItemsSource = option.Kind == "game" ? visible.Select(GameNavigation.Name).ToArray() : option.Limits, Width = 160 };
                choices.SelectedIndex = option.Kind == "game" ? Array.IndexOf(visible, value == "True" || value == "1" ? Game.Rail : Game.Genshin) : int.TryParse(value, out int i) ? i : 0;
                choices.SelectionChanged += (s, e) => { if (choices.SelectedIndex >= 0) EditPlugin(option, option.Kind == "game" ? (visible[choices.SelectedIndex].IsRail ? "1" : "0") : choices.SelectedIndex.ToString()); }; input = choices;
            }
            else if (option.Kind == "fps")
            {
                var controls = Ui.Horizontal(); var slider = new Slider { Minimum = 1, Maximum = 720, StepFrequency = 1, Width = 165, Value = double.TryParse(value, out double v) ? v : 120 };
                var number = new NumberBox { Minimum = 1, Maximum = 720, Value = slider.Value, Width = 78, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
                bool syncing = false;
                slider.ValueChanged += (s, e) => { if (syncing) return; syncing = true; number.Value = slider.Value; syncing = false; EditPlugin(option, ((int)slider.Value).ToString()); };
                number.ValueChanged += (s, e) => { if (syncing || double.IsNaN(number.Value)) return; syncing = true; slider.Value = number.Value; syncing = false; EditPlugin(option, ((int)number.Value).ToString()); };
                controls.Children.Add(slider); controls.Children.Add(number); input = controls;
            }
            else if (option.Kind == "hotkey")
            {
                int code = int.TryParse(value, out int parsed) ? parsed : 0;
                var button = Ui.Button(code == 0 ? "未设置" : ((VirtualKey)code).ToString(), () => { }); button.Width = 138;
                bool recording = false;
                button.Click += (s, e) => { recording = true; button.Content = "请按键…"; };
                button.KeyDown += (s, e) => { if (!recording) return; e.Handled = true; recording = false; code = (int)e.Key; button.Content = e.Key.ToString(); EditPlugin(option, code.ToString()); };
                button.LostFocus += (s, e) => { recording = false; button.Content = ((VirtualKey)code).ToString(); }; input = button;
            }
            else if (option.Kind == "color") input = Ui.Button("UID 调色盘", () => _ = EditUidColor());
            else
            {
                var text = new TextBox { Text = value, Width = option.Kind == "text" || option.Kind == "list" ? 230 : 90,
                    AcceptsReturn = option.Kind == "list", MinHeight = option.Kind == "list" ? 75 : 34 };
                text.TextChanged += (s, e) => EditPlugin(option, text.Text); input = text;
                if (option.Kind == "list")
                {
                    var tools = Ui.Stack(6); tools.Children.Add(text);
                    tools.Children.Add(Ui.Button("添加 DLL", () => _ = SafeAsync(async () =>
                    { string file = await PickFile(new[] { ".dll" }); if (file != null) text.Text += (text.Text.Length > 0 ? Environment.NewLine : "") + file; }), "\uE710")); input = tools;
                }
            }
            input = new ContentControl { Content = input, IsEnabled = PluginOptionRules.IsEnabled(option.Key, PluginFlag), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(input, option.Title);
            bool live = Game.PluginGames.Any(game => LauncherState.LivePluginKeys(game).Contains(option.Key));
            return Ui.Row(option.Title, input, option.Kind == "hotkey" ? "点击后按下一个键，下次启动生效。" : live ? "保存后可即时应用。" : null);
        }
        private async void SavePluginEdits() { await SafeAsync(SavePluginEditsAsync); }
        private async Task SavePluginEditsAsync()
        {
                var profile = State.NewProfile(); var changes = new List<string>();
                foreach (var option in Options)
                    if (pluginEdits.TryGetValue(option.Key, out string input) && PluginOptionRules.IsEnabled(option.Key, PluginFlag))
                    { LauncherState.Set(profile, option.Key, option.Parse(input)); changes.Add(option.Key); }
                State.ApplyPluginOptionRules(profile); State.SaveProfile(profile); pluginEdits.Clear();
                await ApplyLivePluginSettingsAsync(changes);
        }
        private async Task ApplyLivePluginSettingsAsync(IEnumerable<string> changes)
        {
                string request = State.QueueLivePluginSettings(changes, out int applied);
                if (request == null) { ShowNotice("插件设置已保存，下次启动生效。"); return; }
                for (int i = 0; i < 25; i++) { await Task.Delay(150); if (State.LivePluginSettingsApplied(request)) { ShowNotice(applied + " 项已应用，其余设置下次启动生效。"); return; } }
                ShowNotice("设置已保存，当前会话尚未确认更新。", true);
        }
        private FrameworkElement TouchCard(Game game)
        {
            var content = Ui.Stack(4); var toggle = new ToggleSwitch { IsOn = State.UseTouchUi(game), OnContent = "", OffContent = "", IsEnabled = State.TouchUiSupported && State.TouchUiAvailable };
            var resolution = Ui.Stack();
            toggle.Toggled += async (s, e) =>
            {
                if (toggle.IsOn && State.TouchUiFailure(game).Length > 0 &&
                    await Dialog("重新启用移动端界面", Ui.Text(State.TouchUiFailure(game) + "\n下次启动将再次尝试触屏。"), "重新启用") != ContentDialogResult.Primary)
                { toggle.IsOn = false; return; }
                Safe(() => State.SetTouchUi(game, toggle.IsOn)); resolution.IsHitTestVisible = toggle.IsOn; resolution.Opacity = toggle.IsOn ? 1 : .45;
            };
            content.Children.Add(Ui.Row("移动端界面", toggle, "开启后从主页启动，关闭时组件不运行。下次游戏启动生效。"));
            var presets = new List<TouchResolutionPreset> { new TouchResolutionPreset { Id = "", Name = "沿用现有画面设置" } }; presets.AddRange(State.TouchPresets());
            var choice = new ComboBox { ItemsSource = presets, Width = 240, SelectedItem = presets.FirstOrDefault(row => row.Id == State.TouchPresetId(game)) ?? presets[0] };
            choice.SelectionChanged += (s, e) => { if (choice.SelectedItem is TouchResolutionPreset selected) Safe(() => State.SetTouchPreset(game, selected.Id)); };
            resolution.Children.Add(Ui.Row("启动分辨率", choice));
            resolution.Children.Add(Ui.Button("管理分辨率预设", () => _ = ManagePresets(), "\uE713")); resolution.IsHitTestVisible = toggle.IsOn; resolution.Opacity = toggle.IsOn ? 1 : .45;
            content.Children.Add(resolution); return Ui.Card(content);
        }
        private async Task EditUidColor()
        {
            string[] keys = { "SRUIDColorR", "SRUIDColorG", "SRUIDColorB", "SRUIDColorA" };
            byte[] saved = keys.Select(key => (byte)Math.Clamp((int)Math.Round(Convert.ToDouble(pluginEdits.TryGetValue(key, out var value) ? value : Convert.ToString(LauncherState.Get(State.Profile, key), CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) * 255), 0, 255)).ToArray();
            var picker = new ColorPicker { IsAlphaEnabled = true, IsHexInputVisible = true, Color = Windows.UI.Color.FromArgb(saved[3], saved[0], saved[1], saved[2]) };
            if (await Dialog("UID 颜色", picker) != ContentDialogResult.Primary) return;
            byte[] channels = { picker.Color.R, picker.Color.G, picker.Color.B, picker.Color.A };
            for (int i = 0; i < keys.Length; i++) pluginEdits[keys[i]] = (channels[i] / 255d).ToString(CultureInfo.InvariantCulture);
            ShowNotice("颜色已选择，点击保存插件设置后生效。");
        }
    }
}
