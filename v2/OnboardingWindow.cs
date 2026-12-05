using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;
using Windows.System;

namespace Phainon
{
    internal sealed class OnboardingWindow : Window
    {
        private readonly LauncherState state;
        private readonly OnboardingDraft draft;
        private readonly Action completed;
        private readonly Grid root = new();
        private readonly ContentControl page = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        private readonly InfoBar error = new() { IsClosable = true };
        private readonly TextBlock heading = Ui.Text("", 28, true), subtitle = Ui.Text("", 13, false, true);
        private readonly Button next, back, skip;
        private readonly List<Button> steps = new();
        private readonly string[] stepNames = { "运行条件", "游戏与路径", "基础偏好", "外观与布局", "快捷键练习" };
        private readonly string[] titles = { "检查运行条件", "选择你的游戏", "按你的习惯运行", "让界面属于你", "试试快捷键" };
        private readonly string[] descriptions = { "确认运行环境，并选择界面语言。", "已有路径会自动填入，也可以先跳过，稍后在设置中调整。", "这些偏好都可以在设置中再次更改。", "选择主题、背景和布局，下方预览会同步更新。", "在演示区域练习即可，不会启动真实游戏。" };
        private int step, lesson, demoGame, demoPage;
        private bool navigating, finishing;
        private readonly HashSet<int> practiced = new();
        private readonly HashSet<int> practicedActions = new();
        private Button advanceLesson;
        private ContentControl demonstration;
        internal OnboardingWindow(LauncherState state, Action completed)
        {
            this.state = state; draft = new OnboardingDraft(state); this.completed = completed;
            FlowUi.Configure(this, root, "PhainonLauncher · 首次配置", 1080, 790);
            var layout = new Grid(); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); layout.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetRow(layout, 1); root.Children.Add(layout);
            var rail = new Grid { Background = Ui.Brush("17191F"), Padding = new Thickness(20, 26, 20, 24) }; rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); rail.RowDefinitions.Add(new RowDefinition()); rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var nav = Ui.Stack(13); nav.Children.Add(Ui.Text("首次配置向导", 21, true)); nav.Children.Add(Ui.Text("五步，准备开始。", 12, false, true));
            string[] names = { "运行条件", "游戏与路径", "基础偏好", "外观与布局", "快捷键练习" };
            for (int i = 0; i < names.Length; i++) { int target = i; var button = FlowUi.Button((i + 1) + "   " + L10n.T(names[i]), () => _ = Move(target)); button.HorizontalAlignment = HorizontalAlignment.Stretch; button.HorizontalContentAlignment = HorizontalAlignment.Left; button.MinHeight = 48; steps.Add(button); nav.Children.Add(button); } rail.Children.Add(nav);
            var brand = Ui.Stack(12); brand.Children.Add(new Image { Source = Ui.Image(Path.Combine(AppContext.BaseDirectory, "Assets", "icon-1.png"), 300), Height = 150, Stretch = Stretch.Uniform }); brand.Children.Add(Ui.Text("PhainonLauncher " + App.DisplayVersion, 13, true)); Grid.SetRow(brand, 2); rail.Children.Add(brand); layout.Children.Add(rail);
            var main = new Grid { Padding = new Thickness(30, 24, 30, 22), RowSpacing = 16 }; Grid.SetColumn(main, 1); layout.Children.Add(main);
            layout.SizeChanged += (s, e) => { layout.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 920 ? 180 : 220); main.Padding = new Thickness(e.NewSize.Width < 920 ? 22 : 30, 24, 22, 22); };
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition()); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var intro = Ui.Stack(6); intro.Children.Add(heading); intro.Children.Add(subtitle); main.Children.Add(intro); Grid.SetRow(error, 1); main.Children.Add(error); Grid.SetRow(page, 2); main.Children.Add(page);
            var footer = new Grid { ColumnSpacing = 10 }; footer.ColumnDefinitions.Add(new ColumnDefinition()); footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            skip = FlowUi.Button("跳过引导", () => _ = Finish(step == 4)); skip.HorizontalAlignment = HorizontalAlignment.Left; footer.Children.Add(skip);
            back = FlowUi.Button("上一步", () => _ = Move(step - 1)); Grid.SetColumn(back, 1); footer.Children.Add(back);
            next = FlowUi.Button("下一步", () => _ = (step == 4 ? Finish(true) : Move(step + 1)), true); Grid.SetColumn(next, 2); footer.Children.Add(next); Grid.SetRow(footer, 3); main.Children.Add(footer);
            // Intercept tutorial keys before a focused footer button consumes Enter.
            root.PreviewKeyDown += TeachKey; Render();
        }
        private void Render()
        {
            Title = L10n.T("PhainonLauncher · 首次配置");
            heading.Text = titles[step]; subtitle.Text = descriptions[step]; back.IsEnabled = step > 0;
            next.Content = Ui.Label(step == 4 ? "完成并进入主页" : "下一步", 14, true); skip.Content = Ui.Label(step == 4 ? "跳过教学" : "跳过引导", 14);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(next, L10n.T(step == 4 ? "完成并进入主页" : "下一步"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(skip, L10n.T(step == 4 ? "跳过教学" : "跳过引导"));
            for (int i = 0; i < steps.Count; i++) { steps[i].Content = Ui.Label((i + 1) + "   " + L10n.T(stepNames[i]), 13, true); steps[i].IsEnabled = i <= step; steps[i].Background = Ui.Brush(i == step ? "354B63" : "00000000"); }
            page.Content = step switch { 0 => EnvironmentPage(), 1 => Games(), 2 => Basics(), 3 => Appearance(), _ => Tutorial() };
            if (step == 4) DispatcherQueue.TryEnqueue(() => demonstration?.Focus(FocusState.Programmatic));
        }
        private FrameworkElement EnvironmentPage()
        {
            var body = Ui.Stack(12);
            var language = new ComboBox { ItemsSource = L10n.Names, SelectedIndex = Array.IndexOf(L10n.Codes, draft.Language), Width = 220 };
            language.SelectionChanged += (s, e) =>
            {
                if (language.SelectedIndex < 0) return; draft.Language = L10n.Codes[language.SelectedIndex]; L10n.Initialize(draft.Language);
                heading.Text = titles[step]; subtitle.Text = descriptions[step]; Render(); LocalizedUi.Apply(root);
            };
            body.Children.Add(Ui.Row("界面语言", language)); body.Children.Add(RuntimeRequirements.View()); return Ui.Scroll(body);
        }
        private async Task Move(int target)
        {
            if (target < 0 || target > 4 || navigating || finishing) return;
            try
            {
                if (step == 1 && target > step) foreach (var game in Game.All) LauncherState.NormalizePath(draft.Paths[game], game);
                error.IsOpen = false; navigating = true; await Ui.Fade(page, 1, 0, 120); step = target; Render(); await Ui.Fade(page, 0, 1, 180, 7);
            }
            catch (Exception exception) { ShowError(exception); }
            finally { navigating = false; }
        }
        private FrameworkElement Games()
        {
            var content = Ui.Stack(12);
            foreach (var game in Game.All)
            {
                var card = Ui.Stack(12); var title = new Grid(); title.ColumnDefinitions.Add(new ColumnDefinition()); title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var name = Ui.Horizontal(10); name.Children.Add(Ui.GameImage(game, 32)); name.Children.Add(Ui.Label(game.Name, 17, true)); title.Children.Add(name);
                var enabled = FlowUi.Toggle(draft.Visible[game], "展示" + game.Name); enabled.Toggled += (s, e) => draft.Visible[game] = enabled.IsOn; Grid.SetColumn(enabled, 1); title.Children.Add(enabled); card.Children.Add(title);
                var row = new Grid { ColumnSpacing = 8 }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var path = new TextBox { Text = draft.Paths[game], PlaceholderText = game.ExeFilter, MinHeight = 36 }; path.TextChanged += (s, e) => draft.Paths[game] = path.Text; row.Children.Add(path);
                var browse = FlowUi.Button("选择路径", () => _ = SelectGame(game, path), icon: "\uE8B7"); Grid.SetColumn(browse, 1); row.Children.Add(browse); card.Children.Add(row); content.Children.Add(FlowUi.Card(card));
            }
            return Ui.Scroll(content);
        }
        private async Task SelectGame(Game game, TextBox field)
        {
            try { var picker = new FileOpenPicker(); picker.FileTypeFilter.Add(".exe"); WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this)); var file = await picker.PickSingleFileAsync(); if (file != null) field.Text = LauncherState.NormalizePath(file.Path, game); }
            catch (Exception exception) { ShowError(exception); }
        }
        private FrameworkElement Basics()
        {
            var content = Ui.Stack(14);
            void Add(string title, string detail, bool initial, Action<bool> changed)
            { var toggle = FlowUi.Toggle(initial, title); toggle.Toggled += (s, e) => changed(toggle.IsOn); content.Children.Add(FlowUi.Card(Ui.Row(title, toggle, detail))); }
            Add("开机自启动", "登录 Windows 后打开启动器。", draft.Startup, value => { draft.Startup = value; draft.StartupChanged = true; });
            Add("启用游玩计时", "分别记录各款游戏的游玩时长；关闭后保留历史记录。", draft.Timing, value => draft.Timing = value);
            Add("极简模式", "只加载主页、插件与必要设置，计时仍可独立开启。", draft.Minimal, value => draft.Minimal = value);
            var modes = new[] { "None", "Minimize", "Tray" }; var after = new ComboBox { ItemsSource = new[] { "保持窗口", "最小化到任务栏", "隐藏窗口并收进托盘" }, Width = 225, SelectedIndex = Array.IndexOf(modes, draft.AfterLaunch) };
            after.SelectionChanged += (s, e) => { if (after.SelectedIndex >= 0) draft.AfterLaunch = modes[after.SelectedIndex]; };
            content.Children.Add(FlowUi.Card(Ui.Row("游戏启动后", after, "确认游戏进程启动后应用，不会退出启动器或中断计时。")));
            Add("游戏结束后恢复窗口", "仅恢复由上述选项自动最小化或隐藏的窗口。", draft.RestoreWindow, value => draft.RestoreWindow = value);
            return Ui.Scroll(content);
        }
        private FrameworkElement Appearance()
        {
            var controls = Ui.Stack(10); var preview = new Grid { Height = 215, CornerRadius = new CornerRadius(12) };
            string[] modes = { "Dark", "Light", "System", "Custom", "Wallpaper" };
            var themes = new ComboBox { ItemsSource = new[] { "深色", "浅色", "跟随系统", "自定义颜色", "跟随主题" }, SelectedIndex = Math.Max(0, Array.IndexOf(modes, draft.Theme)), Width = 170 };
            var games = new ComboBox { ItemsSource = Game.All.Select(game => game.Name).ToArray(), SelectedIndex = Math.Max(0, Array.IndexOf(Game.All, state.SelectedGame)), Width = 170 };
            var side = new ComboBox { ItemsSource = new[] { "右侧启动区", "左侧启动区" }, SelectedIndex = draft.OnRight ? 0 : 1, Width = 170 };
            var size = new Slider { Minimum = 32, Maximum = 96, StepFrequency = 1, Value = draft.IconSize, Width = 170 };
            var gap = new Slider { Minimum = 0, Maximum = 64, StepFrequency = 1, Value = draft.Gap, Width = 170 };
            string Wallpaper(Game game) => draft.Wallpapers.TryGetValue(game, out var file) ? file.Length > 0 ? file : Path.Combine(AppContext.BaseDirectory, "Assets", game.BackgroundAsset) : File.Exists(state.WallpaperPath(game)) ? state.WallpaperPath(game) : Path.Combine(AppContext.BaseDirectory, "Assets", game.BackgroundAsset);
            void Draw()
            {
                preview.MinHeight = draft.IconSize + 135;
                preview.Children.Clear(); var game = Game.All[Math.Max(0, games.SelectedIndex)]; string file = Wallpaper(game);
                bool follow = draft.Theme == "Wallpaper"; preview.Background = Ui.Brush(draft.Theme == "Light" ? "E5E8EE" : "161C27");
                preview.Children.Add(new Image { Source = Ui.Image(file, 900), Stretch = Stretch.UniformToFill, Opacity = .65 });
                preview.Children.Add(new Border { Background = Ui.Brush("44000000") });
                var launch = Ui.Stack(6); launch.HorizontalAlignment = draft.OnRight ? HorizontalAlignment.Right : HorizontalAlignment.Left; launch.VerticalAlignment = VerticalAlignment.Bottom; launch.Margin = new Thickness(20, 0, 20, draft.IconSize + 38);
                launch.Children.Add(Ui.Label(game.Name, 22, true)); var button = FlowUi.Button("开始游戏", () => { }, true, "\uE768"); button.Background = Ui.Brush(follow ? ThemePalette.ButtonColor(ThemePalette.Extract(file), false) : draft.Theme == "Custom" ? draft.Color : "97C2F3"); button.Foreground = Ui.Brush(ThemePalette.DarkText(((SolidColorBrush)button.Background).Color) ? "101010" : "FFFFFF"); launch.Children.Add(button); preview.Children.Add(launch);
                var dock = new GameChooserView(Game.All.Where(value => draft.Visible[value]).ToArray(), game, draft.IconSize, draft.Gap,
                    follow ? ThemePalette.ButtonColor(ThemePalette.Extract(file), false) : draft.Theme == "Custom" ? draft.Color : "97C2F3", draft.Theme == "Light",
                    selected => games.SelectedIndex = Array.IndexOf(Game.All, selected), null, null)
                { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 8) };
                preview.Children.Add(dock);
            }
            themes.SelectionChanged += (s, e) => { draft.Theme = modes[themes.SelectedIndex]; Draw(); }; games.SelectionChanged += (s, e) => Draw(); side.SelectionChanged += (s, e) => { draft.OnRight = side.SelectedIndex == 0; Draw(); };
            size.ValueChanged += (s, e) => { draft.IconSize = (int)size.Value; Draw(); }; gap.ValueChanged += (s, e) => { draft.Gap = (int)gap.Value; Draw(); };
            controls.Children.Add(Ui.Row("应用主题", themes));
            var palette = new ColorPicker { IsAlphaEnabled = false, IsHexInputVisible = true, IsColorSliderVisible = true, IsColorChannelTextInputVisible = true, Color = ((SolidColorBrush)Ui.Brush(draft.Color)).Color, MaxHeight = 245, HorizontalAlignment = HorizontalAlignment.Stretch };
            palette.ColorChanged += (s, e) => { draft.Color = "#" + e.NewColor.R.ToString("X2") + e.NewColor.G.ToString("X2") + e.NewColor.B.ToString("X2"); if (draft.Theme == "Custom") Draw(); };
            var paletteGroup = new Expander { Header = "自定义颜色调色盘", Content = palette, HorizontalAlignment = HorizontalAlignment.Stretch }; controls.Children.Add(paletteGroup);
            controls.Children.Add(Ui.Row("预览 / 壁纸对应游戏", games));
            var images = Ui.Horizontal(8); images.Children.Add(FlowUi.Button("选择壁纸", () => _ = ChooseWallpaper(), icon: "\uEB9F")); images.Children.Add(FlowUi.Button("恢复默认", () => { draft.Wallpapers[Game.All[games.SelectedIndex]] = ""; Draw(); })); controls.Children.Add(images);
            async Task ChooseWallpaper()
            {
                try { var picker = new FileOpenPicker(); foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".bmp" }) picker.FileTypeFilter.Add(extension); WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this)); var file = await picker.PickSingleFileAsync(); if (file != null) { draft.Wallpapers[Game.All[games.SelectedIndex]] = file.Path; Draw(); } }
                catch (Exception exception) { ShowError(exception); }
            }
            controls.Children.Add(Ui.Row("界面布局", side)); controls.Children.Add(Ui.Row("游戏图标大小", size)); controls.Children.Add(Ui.Row("图标间距", gap));
            preview.Height = 190; var bottom = Ui.Stack(8); bottom.Children.Add(Ui.Label("实时预览", 14, true)); bottom.Children.Add(preview);
            var layout = new Grid { RowSpacing = 12 }; layout.RowDefinitions.Add(new RowDefinition()); layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.SizeChanged += (s, e) => preview.Height = Math.Max(draft.IconSize + 135, e.NewSize.Height < 440 ? 180 : 215);
            layout.Children.Add(Ui.Scroll(FlowUi.Card(controls))); Grid.SetRow(bottom, 1); layout.Children.Add(bottom); Draw(); return layout;
        }
        private FrameworkElement Tutorial()
        {
            var content = Ui.Stack(16); var keys = state.HomeShortcuts();
            string[] lessonTitles = { "切换上一个、下一个游戏", "启动当前游戏", "切换上一个、下一个板块" };
            var tabs = Ui.Horizontal(8); string[] tabNames = { "1 游戏切换", "2 启动演示", "3 板块切换" };
            for (int i = 0; i < 3; i++) { int selected = i; var tab = FlowUi.Button((practiced.Contains(i) ? "✓ " : "") + tabNames[i], () => { lesson = selected; page.Content = Tutorial(); }); if (i == lesson) tab.Background = Ui.Brush("354B63"); tabs.Children.Add(tab); } content.Children.Add(tabs);
            var explanation = Ui.Stack(10); explanation.Children.Add(Ui.Text(lessonTitles[lesson], 21, true)); explanation.Children.Add(Ui.Text(state.HomeShortcutsEnabled ? "点击下方演示区域后按下对应按键，或点击键帽练习。" : "你已关闭快捷键。这里仍可练习，启用可在设置中调整。", 13, false, true));
            int[] actions = lesson == 0 ? new[] { 0, 1 } : lesson == 1 ? new[] { 2 } : new[] { 3, 4 };
            string[] actionNames = { "上一个游戏", "下一个游戏", "演示启动", "上一个板块", "下一个板块" };
            var keycaps = Ui.Horizontal(12); foreach (int index in actions) { int action = index; var key = FlowUi.Button(keys[index] + "   " + actionNames[index], () => Practice(action)); key.MinWidth = 150; key.Height = 54; keycaps.Children.Add(key); } explanation.Children.Add(keycaps); content.Children.Add(FlowUi.Card(explanation));
            demonstration = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, Height = 210, IsTabStop = true }; content.Children.Add(demonstration); DrawDemo();
            var lower = Ui.Horizontal(10); advanceLesson = FlowUi.Button(practiced.Contains(lesson) ? lesson == 2 ? "完成教学" : "下一组练习" : "跳过此练习", () => { if (lesson == 2) _ = Finish(true); else { lesson++; page.Content = Tutorial(); } });
            lower.Children.Add(advanceLesson); lower.Children.Add(Ui.Text("快捷键只在启动器获得焦点时生效。", 12, false, true)); content.Children.Add(lower); return Ui.Scroll(content);
        }
        private void TeachKey(object sender, KeyRoutedEventArgs e)
        {
            if (step != 4 || finishing) return; int action = Array.IndexOf(state.HomeShortcuts(), e.Key);
            if (action < 0 || lesson == 0 && action > 1 || lesson == 1 && action != 2 || lesson == 2 && action < 3) return;
            e.Handled = true; Practice(action);
        }
        private void Practice(int action)
        {
            if (action < 2) demoGame = (demoGame + (action == 0 ? -1 : 1) + Game.All.Length) % Game.All.Length;
            var pages = NavigationPages.ForMode(draft.Minimal);
            if (action > 2) demoPage = (demoPage + (action == 3 ? -1 : 1) + pages.Length) % pages.Length;
            practicedActions.Add(action);
            if (lesson == 0 && practicedActions.Contains(0) && practicedActions.Contains(1) || lesson == 1 && practicedActions.Contains(2) || lesson == 2 && practicedActions.Contains(3) && practicedActions.Contains(4)) practiced.Add(lesson);
            if (practiced.Contains(lesson) && advanceLesson != null) advanceLesson.Content = Ui.Label(lesson == 2 ? "完成教学" : "下一组练习", 14, true);
            DrawDemo(action == 2);
        }
        private async void DrawDemo(bool launched = false)
        {
            if (demonstration == null) return;
            var view = Ui.Stack(14); view.HorizontalAlignment = HorizontalAlignment.Center; view.VerticalAlignment = VerticalAlignment.Center;
            var pages = NavigationPages.ForMode(draft.Minimal); var current = pages[demoPage % pages.Length];
            var name = Ui.Horizontal(12);
            if (lesson == 2) { name.Children.Add(Ui.Icon(current.Glyph, 36)); name.Children.Add(Ui.Label(current.Name, 23, true)); }
            else { name.Children.Add(Ui.GameImage(Game.All[demoGame], 58)); name.Children.Add(Ui.Label(Game.All[demoGame].Name, 23, true)); }
            view.Children.Add(name);
            view.Children.Add(Ui.Text(launched ? "✓ 启动操作完成（演示）" : lesson == 2 ? "板块切换演示 · " + Game.All[demoGame].Name : "当前板块：" + current.Name, 16, true));
            view.Children.Add(Ui.Text(practiced.Contains(lesson) ? "✓ 已完成这一组练习，可继续下一组或完成引导。" : "等待你的操作…", 13, false, true));
            demonstration.Content = FlowUi.Card(view); await Ui.Fade(demonstration, .35, 1, 180, 4);
        }
        private async Task Finish(bool save)
        {
            if (finishing) return; finishing = true; next.IsEnabled = back.IsEnabled = skip.IsEnabled = false;
            try
            {
                if (save) { state.ApplyOnboarding(draft); if (draft.StartupChanged) StartupRegistration.SetEnabled(LaunchEntry.Executable, draft.Startup); }
                else { state.SetLanguage(draft.Language); state.CompleteOnboarding(); }
                await Ui.Fade(page, 1, 0, 120); completed(); Close();
            }
            catch (Exception exception) { ShowError(exception); finishing = false; next.IsEnabled = skip.IsEnabled = true; back.IsEnabled = step > 0; }
        }
        private void ShowError(Exception exception) { error.Message = exception.Message; error.Severity = InfoBarSeverity.Error; error.IsOpen = true; }
    }
}
