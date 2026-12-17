using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;
using Windows.System;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private async Task<string> PickFile(string[] extensions)
        {
            var picker = new FileOpenPicker(); foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSingleFileAsync(); return file?.Path;
        }
        private async Task<string> SaveFile(string title)
        {
            var picker = new FileSavePicker { SuggestedFileName = title };
            picker.FileTypeChoices.Add("JSON", new[] { ".json" });
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSaveFileAsync(); return file?.Path;
        }
        private FrameworkElement SettingsPage()
        {
            var sections = new StackPanel { Spacing = 24, Padding = new Thickness(0, 0, 8, 0) };
            var scroll = Ui.Scroll(sections);
            var links = Ui.Stack(10);
            links.ChildrenTransitions = new Microsoft.UI.Xaml.Media.Animation.TransitionCollection { new Microsoft.UI.Xaml.Media.Animation.RepositionThemeTransition() };
            var cards = new Dictionary<string, FrameworkElement>(); var names = new Dictionary<string, string>();
            var groupBodies = new Dictionary<string, StackPanel>(); var groupLinks = new Dictionary<string, StackPanel>();
            var expanders = new Dictionary<string, Expander>(); var navButtons = new Dictionary<string, Button>();
            bool ready = false, jumping = false;
            foreach (var group in SettingsGroups222.All)
            {
                var body = Ui.Stack(14); body.Children.Add(Ui.Heading(group.Title, group.Icon, 20)); groupBodies[group.Key] = body;
                var children = Ui.Stack(3);
                children.ChildrenTransitions = new Microsoft.UI.Xaml.Media.Animation.TransitionCollection { new Microsoft.UI.Xaml.Media.Animation.RepositionThemeTransition() }; groupLinks[group.Key] = children;
                var caption = Ui.Horizontal(10); caption.VerticalAlignment = VerticalAlignment.Center;
                var captionIcon = Ui.Icon(group.Icon, 17); captionIcon.VerticalAlignment = VerticalAlignment.Center;
                var captionText = Ui.Label(group.Title, 14, true); captionText.VerticalAlignment = VerticalAlignment.Center; caption.Children.Add(captionIcon); caption.Children.Add(captionText);
                var expander = new Expander { Header = caption, Content = children, HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch, IsExpanded = settingsExpanded222.Contains(group.Key), Margin = new Thickness(0, 2, 0, 2) };
                expander.Expanding += (s, e) => { settingsExpanded222.Add(group.Key); if (ready && !jumping) { string first = group.Items.FirstOrDefault(cards.ContainsKey); if (first != null) Jump(first); } };
                expander.Collapsed += (s, e) => settingsExpanded222.Remove(group.Key);
                expanders[group.Key] = expander;
            }
            void Select(string key)
            {
                settingsTarget = key;
                foreach (var item in navButtons) item.Value.Background = Ui.Brush(item.Key == key ? IsLight ? "1F000000" : "24FFFFFF" : "00000000");
            }
            void Add(string key, string title, string glyph, Func<FrameworkElement> factory)
            {
                var group = SettingsGroups222.For(key);
                var stack = Ui.Stack(10); stack.Children.Add(Ui.Heading(title, glyph, 16)); stack.Children.Add(factory());
                var card = Ui.Card(stack); cards[key] = card; names[key] = title; groupBodies[group.Key].Children.Add(card);
                var button = Ui.Button(title, () => Jump(key), glyph); button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment = HorizontalAlignment.Left; button.VerticalContentAlignment = VerticalAlignment.Center; button.Padding = new Thickness(12, 0, 8, 0); button.MinHeight = 40;
                var shortcut = new Grid { ColumnSpacing = 10, VerticalAlignment = VerticalAlignment.Center };
                shortcut.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) }); shortcut.ColumnDefinitions.Add(new ColumnDefinition());
                var shortcutIcon = Ui.Icon(glyph, 15); shortcutIcon.HorizontalAlignment = HorizontalAlignment.Center; shortcutIcon.VerticalAlignment = VerticalAlignment.Center;
                shortcut.Children.Add(shortcutIcon); var shortcutText = Ui.Label(title, 14); shortcutText.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(shortcutText, 1); shortcut.Children.Add(shortcutText); button.Content = shortcut;
                button.Margin = new Thickness(0, 2, 0, 2); navButtons[key] = button; groupLinks[group.Key].Children.Add(button);
            }
            void Jump(string key)
            {
                if (!cards.TryGetValue(key, out var card)) return;
                jumping = true; expanders[SettingsGroups222.For(key).Key].IsExpanded = true;
                var point = card.TransformToVisual(sections).TransformPoint(new Windows.Foundation.Point());
                scroll.ChangeView(null, point.Y, null, State.TransitionMilliseconds == 0); Select(key); jumping = false;
            }
            if (!minimal)
            {
                Add("theme", "主题与透明度", "\uE790", ThemeSettings);
                Add("text", "文字显示", "\uE8D2", () =>
                {
                    var font = new ComboBox { Width = 190, ItemsSource = new[] { "原版字体（默认）", "系统界面字体" }, SelectedIndex = State.ClearTextEnabled ? 1 : 0 };
                    font.SelectionChanged += (s, e) => { State.SetClearTextEnabled(font.SelectedIndex == 1); RefreshPage(); ShowNotice("字体设置已保存。"); };
                    return Ui.Row("界面字体", font, "默认使用内置原版字体，可即时切换系统界面字体。");
                });
                Add("home", "首页布局", "\uE80F", HomeSettings);
                Add("wallpaper", "游戏背景", "\uEB9F", WallpaperSettings);
                Add("icon", "启动器图标", "\uE91B", IconSettings);
                Add("motion", "页面过渡", "\uE8A7", () =>
                {
                    var slider = new Slider { Minimum = 0, Maximum = 2000, StepFrequency = 50, Value = State.TransitionMilliseconds, Width = 200 };
                    var text = Ui.Text((slider.Value / 1000).ToString("F2") + " 秒");
                    slider.ValueChanged += (s, e) => { text.Text = (slider.Value / 1000).ToString("F2") + " 秒"; State.SetTransitionMilliseconds((int)slider.Value); };
                    var controls = Ui.Horizontal(); controls.Children.Add(slider); controls.Children.Add(text); return Ui.Row("动画时长", controls);
                });
            }
            Add("language", "语言与运行环境", "\uE774", LanguageSettings);
            if (!minimal) Add("storage", "数据与存储", "\uE8F1", StorageSettings);
            Add("updates", "软件更新", "\uE895", UpdateSettings);
            Add("paths", "路径设置", "\uE838", PathSettings);
            Add("launch", "启动与托盘", "\uE7E8", LaunchSettings);
            if (!minimal) Add("keys", "快捷键", "\uE765", ShortcutSettings);
            Add("performance", "性能", "\uE9D9", () =>
            {
                var toggle = new ToggleSwitch { IsOn = State.MinimalMode, OnContent = "", OffContent = "" };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, "极简模式");
                bool restoring = false, prompting = false;
                string ModeStatus() => State.MinimalMode == minimal ? "当前使用" + (minimal ? "极简模式。" : "完整模式。") : "已安排下次启动使用" + (State.MinimalMode ? "极简模式。" : "完整模式。");
                var status = Ui.Text(ModeStatus(), 12, false, true);
                toggle.Toggled += async (s, e) =>
                {
                    if (restoring || prompting) return;
                    bool requested = toggle.IsOn; prompting = true; toggle.IsEnabled = false;
                    try
                    {
                        string description = requested ? "开启极简模式后，只加载主页、插件和必要设置，游玩计时仍可独立运行。" : "关闭极简模式后，将恢复抽卡分析、游玩时长等功能页面。";
                        var result = await Dialog("重启以应用模式", Ui.Text(description + "\n\n立即重启会保存并应用；稍后重启会在下次打开时应用；取消将撤销这次切换。"), "立即重启", "稍后重启");
                        if (result != ContentDialogResult.None)
                        {
                            State.SetMinimalMode(requested); status.Text = ModeStatus();
                            if (result == ContentDialogResult.Primary) Restart();
                        }
                    }
                    catch (Exception error) { ShowNotice(error.Message, true); }
                    finally { restoring = true; toggle.IsOn = State.MinimalMode; restoring = false; toggle.IsEnabled = true; prompting = false; }
                };
                var content = Ui.Stack(4); content.Children.Add(Ui.Row("极简模式", toggle, "重新启动后生效。")); content.Children.Add(status); return content;
            });
            Add("version", "版本与帮助", "\uE946", () =>
            {
                var content = Ui.Stack(); content.Children.Add(Ui.Text("PhainonLauncher " + App.DisplayVersion + " · WinUI 3", 18, true));
                content.Children.Add(Ui.Button("更新公告", () => _ = ShowRelease(false), "\uE946"));
                content.Children.Add(Ui.Button("使用文档", () => _ = ShowGuide(), "\uE82D"));
                content.Children.Add(Ui.Button("重新打开配置引导", () => { if (App.Guide != null) { App.Guide.Activate(); return; } App.Guide = new OnboardingWindow(State, Restart); App.Guide.Closed += (s, e) => App.Guide = null; App.Guide.Activate(); }, "\uE946"));
                var uninstall = Ui.Button("卸载启动器", () => Safe(InstallerBackend.OpenUninstaller), "\uE74D");
                uninstall.IsEnabled = InstallerBackend.MatchesInstalledCopy(AppContext.BaseDirectory); content.Children.Add(uninstall);
                if (!uninstall.IsEnabled) content.Children.Add(Ui.Text("当前副本未安装。安装后可在此管理卸载及数据保留。", 12, false, true)); return content;
            });
            foreach (var group in SettingsGroups222.All)
            {
                if (groupBodies[group.Key].Children.Count <= 1) continue;
                sections.Children.Add(groupBodies[group.Key]); links.Children.Add(expanders[group.Key]);
            }
            double railWidth = L10n.Chinese ? 226 : 252;
            var layout = new Grid { ColumnSpacing = 17 }; layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(railWidth) }); layout.ColumnDefinitions.Add(new ColumnDefinition());
            layout.Children.Add(new Border { Child = Ui.Scroll(links), Padding = new Thickness(0, 1, 10, 0), BorderThickness = new Thickness(0, 0, 1, 0), BorderBrush = Ui.Brush(IsLight ? "16000000" : "14FFFFFF") }); Grid.SetColumn(scroll, 1); layout.Children.Add(scroll);
            var search = new AutoSuggestBox { PlaceholderText = "搜索设置", Width = 245, HorizontalAlignment = HorizontalAlignment.Right };
            search.TextChanged += (s, e) => search.ItemsSource = names.Where(pair => L10n.T(pair.Value).Contains(search.Text, StringComparison.CurrentCultureIgnoreCase) || pair.Value.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase) || pair.Key.Contains(search.Text, StringComparison.OrdinalIgnoreCase) || L10n.T(SettingsGroups222.For(pair.Key).Title).Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).Select(pair => L10n.T(pair.Value)).ToArray();
            search.SuggestionChosen += (s, e) => { var pair = names.FirstOrDefault(row => L10n.T(row.Value) == (string)e.SelectedItem); if (pair.Key != null) Jump(pair.Key); };
            scroll.ViewChanged += (s, e) =>
            {
                if (jumping || e.IsIntermediate) return;
                var current = cards.Where(pair => pair.Value.TransformToVisual(sections).TransformPoint(new Windows.Foundation.Point()).Y <= scroll.VerticalOffset + 25).OrderBy(pair => pair.Value.TransformToVisual(sections).TransformPoint(new Windows.Foundation.Point()).Y).LastOrDefault();
                if (current.Key != null) Select(current.Key);
            };
            layout.Loaded += (s, e) => DispatcherQueue.TryEnqueue(() => { ready = true; Jump(cards.ContainsKey(settingsTarget) ? settingsTarget : cards.Keys.First()); });
            layout.SizeChanged += (s, e) => layout.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 700 ? L10n.Chinese ? 190 : 214 : railWidth);
            var view = (Grid)PageLayout("设置", "\uE713", layout, headerExtra: search); view.RowSpacing = 22; return view;
        }
        private readonly HashSet<string> settingsExpanded222 = new() { "appearance" };
        private FrameworkElement ThemeSettings()
        {
            var content = Ui.Stack();
            var modes = new[] { "Dark", "Light", "System", "Custom", "Wallpaper" };
            var choice = new ComboBox { Width = 190, ItemsSource = new[] { "深色", "浅色", "跟随系统", "自定义颜色", "跟随主题" }, SelectedIndex = Array.IndexOf(modes, State.ThemeMode) };
            choice.SelectionChanged += (s, e) => { State.SetTheme(modes[choice.SelectedIndex], State.ThemeColor); ApplyTheme(); };
            content.Children.Add(Ui.Row("应用主题", choice));
            content.Children.Add(Ui.Button("主题调色盘", () => _ = SafeAsync(async () =>
            {
                var picker = new ColorPicker { IsAlphaEnabled = false, IsHexInputVisible = true, Color = ((SolidColorBrush)Ui.Brush(State.ThemeColor)).Color };
                if (await Dialog("主题颜色", picker) == ContentDialogResult.Primary)
                { State.SetTheme("Custom", "#" + picker.Color.R.ToString("X2") + picker.Color.G.ToString("X2") + picker.Color.B.ToString("X2")); RefreshPage(); }
            }), "\uE790"));
            var background = new Slider { Minimum = 0, Maximum = 100, Value = State.BackgroundTransparency, Width = 195 };
            var modules = new Slider { Minimum = 0, Maximum = 100, Value = State.DefaultModuleTransparency < 0 ? 40 : State.DefaultModuleTransparency, Width = 195 };
            void Save() { State.SetTransparency((int)background.Value, (int)modules.Value, -1, -1); ApplyTheme(); }
            background.ValueChanged += (s, e) => Save(); modules.ValueChanged += (s, e) => Save();
            content.Children.Add(Ui.Row("背景透明度", background)); content.Children.Add(Ui.Row("模块全局透明度", modules));
            var moduleChoice = new ComboBox { Width = 160, ItemsSource = new[] { "首页", "插件", "抽卡分析", "游玩时长", "工具箱", "设置" }, SelectedIndex = 5 };
            var own = new Slider { Width = 195, Minimum = 0, Maximum = 100, Value = State.ModuleTransparency(5) < 0 ? modules.Value : State.ModuleTransparency(5) };
            var inherit = new ToggleSwitch { IsOn = State.ModuleTransparency(5) < 0, OnContent = "", OffContent = "" }; own.IsEnabled = !inherit.IsOn;
            bool selectingModule = false;
            moduleChoice.SelectionChanged += (s, e) => { selectingModule = true; int value = State.ModuleTransparency(moduleChoice.SelectedIndex); inherit.IsOn = value < 0; own.IsEnabled = !inherit.IsOn; own.Value = value < 0 ? modules.Value : value; selectingModule = false; };
            own.ValueChanged += (s, e) => { if (!selectingModule && own.IsEnabled) { State.SetTransparency((int)background.Value, (int)modules.Value, moduleChoice.SelectedIndex, (int)own.Value); ApplyTheme(); } };
            inherit.Toggled += (s, e) => { own.IsEnabled = !inherit.IsOn; if (!selectingModule) { State.SetTransparency((int)background.Value, (int)modules.Value, moduleChoice.SelectedIndex, inherit.IsOn ? -1 : (int)own.Value); ApplyTheme(); } };
            content.Children.Add(Ui.Row("单独调整模块", moduleChoice)); content.Children.Add(Ui.Row("使用全局设置", inherit)); content.Children.Add(Ui.Row("所选模块透明度", own));
            content.Children.Add(Ui.Button("恢复默认透明度", () => { State.ResetTransparency(); RefreshPage(); })); return content;
        }
        private FrameworkElement HomeSettings()
        {
            var content = Ui.Stack();
            var side = new ComboBox { Width = 160, ItemsSource = new[] { "右下角", "左下角" }, SelectedIndex = State.LaunchAreaOnRight ? 0 : 1 };
            var size = new Slider { Minimum = 32, Maximum = 96, StepFrequency = 1, Value = State.GameIconSize, Width = 180 };
            var spacing = new Slider { Minimum = 0, Maximum = 64, StepFrequency = 1, Value = State.GameIconSpacing, Width = 180 };
            content.Children.Add(Ui.Row("启动区位置", side)); content.Children.Add(Ui.Row("图标大小", size)); content.Children.Add(Ui.Row("图标间距", spacing));
            var preview = new Grid { Height = 130, Background = Ui.Brush(IsLight ? "EDEDED" : "202020"), CornerRadius = new CornerRadius(8) };
            var sampleLaunch = Ui.Text("0 分钟   开始游戏", 12); sampleLaunch.VerticalAlignment = VerticalAlignment.Top; sampleLaunch.Margin = new Thickness(12, 12, 12, 0); preview.Children.Add(sampleLaunch);
            var selector = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 8) }; preview.Children.Add(selector);
            void DrawSelector()
            {
                selector.Content = new GameChooserView(State.VisibleGames, Model.Game, size.Value, spacing.Value, AccentColor, IsLight, null, null, null);
                preview.Height = Math.Max(130, size.Value + 70);
            }
            size.ValueChanged += (s, e) => DrawSelector(); spacing.ValueChanged += (s, e) => DrawSelector(); DrawSelector();
            side.SelectionChanged += (s, e) => sampleLaunch.HorizontalAlignment = side.SelectedIndex == 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            sampleLaunch.HorizontalAlignment = State.LaunchAreaOnRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            var commands = Ui.Horizontal(8);
            commands.Children.Add(Ui.Button("保存布局", () => { State.SetGameIconLayout(side.SelectedIndex == 0, (int)size.Value, (int)spacing.Value); ShowNotice("首页布局已保存。"); }));
            commands.Children.Add(Ui.Button("恢复默认", () =>
            {
                State.ResetHomeLayout(); side.SelectedIndex = 0; size.Value = LauncherState.DefaultGameIconSize; spacing.Value = LauncherState.DefaultGameIconSpacing;
                ShowNotice("已恢复默认布局：右下角，图标大小 40、间距 10。");
            }, "\uE777"));
            content.Children.Add(commands);
            var layout = new Grid { ColumnSpacing = 20, RowSpacing = 12 }; layout.ColumnDefinitions.Add(new ColumnDefinition()); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(235) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            preview.VerticalAlignment = VerticalAlignment.Top; layout.Children.Add(content); Grid.SetColumn(preview, 1); layout.Children.Add(preview);
            void ArrangePreview()
            {
                double dockWidth = State.VisibleGames.Length * size.Value + Math.Max(0, State.VisibleGames.Length - 1) * spacing.Value + 60;
                bool below = layout.ActualWidth < 320 + dockWidth;
                Grid.SetRow(preview, below ? 1 : 0); Grid.SetColumn(preview, below ? 0 : 1); Grid.SetColumnSpan(preview, below ? 2 : 1);
                layout.ColumnDefinitions[1].Width = new GridLength(below ? 0 : Math.Max(235, dockWidth));
                Grid.SetColumnSpan(content, below ? 2 : 1);
            }
            layout.SizeChanged += (s, e) => ArrangePreview(); size.ValueChanged += (s, e) => ArrangePreview(); spacing.ValueChanged += (s, e) => ArrangePreview();
            return layout;
        }
        private FrameworkElement PathSettings()
        {
            var content = Ui.Stack(); var fields = new Dictionary<Game, TextBox>();
            foreach (var game in State.VisibleGames)
            {
                var label = Ui.Horizontal(); label.Children.Add(Ui.GameImage(game)); label.Children.Add(Ui.Text(game.Name, 14, true)); content.Children.Add(label);
                var row = new Grid { ColumnSpacing = 8 }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var path = new TextBox { Text = State.GamePath(game), PlaceholderText = game.ExeFilter }; fields[game] = path; row.Children.Add(path);
                var browse = Ui.Button("浏览", () => _ = SafeAsync(async () => { string file = await PickFile(new[] { ".exe" }); if (file != null) path.Text = file; }), "\uE8B7"); Grid.SetColumn(browse, 1); row.Children.Add(browse); content.Children.Add(row);
            }
            if (fields.Count == 0) content.Children.Add(HiddenGamesPlaceholder());
            else content.Children.Add(Ui.Button("保存游戏路径", () => { State.SetVisibleGamePaths(fields.ToDictionary(pair => pair.Key, pair => pair.Value.Text)); ShowNotice("路径已保存。"); }, "\uE74E", true)); return content;
        }
        private FrameworkElement LaunchSettings()
        {
            var content = Ui.Stack(); var start = new ToggleSwitch { IsOn = StartupRegistration.IsEnabled(LaunchEntry.Executable), OnContent = "", OffContent = "" };
            start.Toggled += (s, e) => Safe(() => StartupRegistration.SetEnabled(LaunchEntry.Executable, start.IsOn)); content.Children.Add(Ui.Row("开机自启动", start));
            var timing = new ToggleSwitch { IsOn = State.PlayTimeEnabled, OnContent = "", OffContent = "" };
            timing.Toggled += (s, e) => { State.SetPlayTimeEnabled(timing.IsOn); Model.ApplyTimingPreference(); ShowNotice(timing.IsOn ? "游玩计时已开启。" : "游玩计时已暂停，历史记录保留。"); };
            content.Children.Add(Ui.Row("启用游玩计时", timing, "关闭后不新增时长，已记录的数据继续保留。"));
            var modes = new[] { "Ask", "Tray", "Exit" }; var close = new ComboBox { Width = 175, ItemsSource = new[] { "每次询问", "最小化到托盘", "直接退出" }, SelectedIndex = Array.IndexOf(modes, State.CloseBehavior) };
            close.SelectionChanged += (s, e) => State.SetCloseBehavior(modes[close.SelectedIndex]); content.Children.Add(Ui.Row("关闭窗口时", close, "最小化按钮始终缩至任务栏。"));
            var afterModes = new[] { "None", "Minimize", "Tray" }; var after = new ComboBox { Width = 220, ItemsSource = new[] { "保持窗口", "最小化到任务栏", "隐藏窗口并收进托盘" }, SelectedIndex = Array.IndexOf(afterModes, State.AfterGameLaunch) };
            var restore = new ToggleSwitch { IsOn = State.RestoreAfterGame, OnContent = "", OffContent = "" };
            after.SelectionChanged += (s, e) => State.SetGameWindowBehavior(afterModes[after.SelectedIndex], restore.IsOn);
            restore.Toggled += (s, e) => State.SetGameWindowBehavior(afterModes[after.SelectedIndex], restore.IsOn);
            content.Children.Add(Ui.Row("游戏启动后", after, "确认游戏进程启动后应用，不会退出启动器或中断计时。"));
            content.Children.Add(Ui.Row("游戏结束后恢复窗口", restore, "仅恢复由上述选项自动最小化或隐藏的窗口。")); return content;
        }
        private FrameworkElement ShortcutSettings()
        {
            var content = Ui.Stack(); var enabled = new ToggleSwitch { IsOn = State.HomeShortcutsEnabled, OnContent = "", OffContent = "" };
            enabled.Toggled += (s, e) => State.SetHomeShortcutsEnabled(enabled.IsOn); content.Children.Add(Ui.Row("启用窗口快捷键", enabled));
            string[] titles = { "上一个游戏", "下一个游戏", "启动当前游戏", "上一个板块", "下一个板块" };
            for (int i = 0; i < titles.Length; i++)
            {
                int index = i; var button = Ui.Button(State.HomeShortcuts()[i].ToString(), () => { }); bool listening = false; button.Width = 125;
                button.Click += (s, e) => { listening = true; button.Content = "请按键…"; };
                button.KeyDown += (s, e) =>
                {
                    if (!listening) return; e.Handled = true; if (e.Key == VirtualKey.Escape) { listening = false; button.Content = State.HomeShortcuts()[index].ToString(); return; }
                    if (!LauncherState.IsHomeShortcutKey(e.Key)) return;
                    var keys = State.HomeShortcuts(); if (keys.Contains(e.Key) && keys[index] != e.Key) { ShowNotice("该键已被其他功能使用。", true); return; }
                    keys[index] = e.Key; State.SetHomeShortcuts(keys); listening = false; button.Content = e.Key.ToString();
                };
                content.Children.Add(Ui.Row(titles[i], button));
            }
            content.Children.Add(Ui.Button("恢复默认快捷键", () => { State.SetHomeShortcuts(null); RefreshPage(); })); return content;
        }
        private FrameworkElement WallpaperSettings()
        {
            var content = Ui.Stack();
            foreach (var game in State.VisibleGames)
            {
                var preview = new Image { Width = 180, Height = 100, Source = Ui.Image(Wallpaper(game), 360), Stretch = Stretch.UniformToFill };
                var controls = Ui.Stack(8); var name = Ui.Horizontal(9); name.Children.Add(Ui.GameImage(game, 24)); name.Children.Add(Ui.Text(game.Name, 14, true)); controls.Children.Add(name);
                var commands = Ui.Horizontal(); commands.Children.Add(Ui.Button("选择图片", () => _ = SafeAsync(async () =>
                { string path = await PickFile(new[] { ".jpg", ".jpeg", ".png", ".bmp" }); if (path == null) return;
                    using var bitmap = System.Drawing.Image.FromFile(path); State.SetWallpaper(game, IconAssets.Wallpaper(bitmap)); RefreshPage(); })));
                commands.Children.Add(Ui.Button("恢复默认", () => { State.SetWallpaper(game, null); RefreshPage(); })); controls.Children.Add(commands);
                var row = new Grid { ColumnSpacing = 14 }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.Children.Add(controls); Grid.SetColumn(preview, 1); row.Children.Add(preview); content.Children.Add(row);
            }
            return content;
        }
        private FrameworkElement IconSettings()
        {
            var content = Ui.Stack(); var presets = Ui.Horizontal();
            for (int i = 1; i <= 5; i++)
            {
                int preset = i; var button = Ui.Button("图标 " + i, () => { State.SetIcon(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "icon-" + preset + ".png")), preset); ApplyLauncherIcon(); ShowNotice("启动器图标已保存。"); });
                button.Content = new Image { Width = 36, Height = 36, Source = Ui.Image(Path.Combine(AppContext.BaseDirectory, "Assets", "icon-" + i + ".png")) }; presets.Children.Add(button);
            }
            content.Children.Add(presets); content.Children.Add(Ui.Button("导入并裁切自定义图片", () => _ = ImportIcon(), "\uE8B7")); return content;
        }
        private async Task ShowGuide()
        {
            string localized = Path.Combine(AppContext.BaseDirectory, "Assets", "Locales", "UsageGuide-" + L10n.FileKey + ".txt");
            using var reader = File.Exists(localized) ? File.OpenText(localized) : new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("Phainon.Guide"));
            var sections = reader.ReadToEnd().Split("# ", StringSplitOptions.RemoveEmptyEntries); var layout = new Grid { Width = Math.Clamp(root.ActualWidth - 100, 480, 760), Height = Math.Clamp(root.ActualHeight - 200, 240, 490), ColumnSpacing = 18 };
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(L10n.Chinese ? 180 : 210) }); layout.ColumnDefinitions.Add(new ColumnDefinition());
            var body = Ui.Stack(22); var scroll = Ui.Scroll(body); var links = new ListView { HorizontalContentAlignment = HorizontalAlignment.Stretch }; layout.Children.Add(links); Grid.SetColumn(scroll, 1); layout.Children.Add(scroll);
            foreach (var section in sections)
            { var lines = section.Split('\n'); var text = Ui.Text(string.Join("\n", lines.Skip(1)).Trim(), 13); var card = Ui.Stack(8); card.Children.Add(Ui.Text(lines[0].Trim(), 18, true)); card.Children.Add(text); body.Children.Add(card);
                var item = new ListViewItem { Content = Ui.Text(lines[0].Trim(), 12), Tag = card, Padding = new Thickness(8, 7, 8, 7), HorizontalContentAlignment = HorizontalAlignment.Stretch }; links.Items.Add(item); }
            links.SelectionChanged += (s, e) => { if (links.SelectedItem is ListViewItem item && item.Tag is FrameworkElement target) scroll.ChangeView(null, target.TransformToVisual(body).TransformPoint(new Windows.Foundation.Point()).Y, null); };
            await Dialog("使用文档", layout, "关闭");
        }
        private async Task ShowRelease(bool startup)
        {
            string localized = Path.Combine(AppContext.BaseDirectory, "Assets", "Locales", "ReleaseHistory-" + L10n.FileKey + ".txt");
            using var reader = File.Exists(localized) ? File.OpenText(localized) : new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("Phainon.History")); var text = reader.ReadToEnd();
            string latest = text;
            // Entries are headed by a version and date; only show this release on first launch.
            if (startup) { var next = System.Text.RegularExpressions.Regex.Match(text, @"\r?\n\d+\.\d[^\r\n]*\|\d{4}-\d{2}-\d{2}", System.Text.RegularExpressions.RegexOptions.None); latest = next.Success ? text.Substring(0, next.Index) : text; }
            var content = Ui.Stack(); var scroll = Ui.Scroll(Ui.Text(startup ? latest : text)); scroll.Height = 360; scroll.MaxWidth = 660; content.Children.Add(scroll);
            var suppress = new CheckBox { Content = "不再提示后续版本" }; content.Children.Add(suppress);
            await Dialog("PhainonLauncher " + App.DisplayVersion + " 更新公告", content, "知道了"); if (startup) State.RecordReleaseNotice(App.Version, suppress.IsChecked == true);
        }
    }
}
