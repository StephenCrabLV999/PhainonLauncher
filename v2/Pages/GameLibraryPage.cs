using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private const int LibraryPageId = 6;
        private readonly Dictionary<string, (DateTime Stamp, GameInstallation.Size Size)> librarySizes = new(StringComparer.OrdinalIgnoreCase);
        private Task OpenAllGames()
        {
            if (closing) return Task.CompletedTask;
            selectedNav = 0; PaintNavigation(); PositionIndicator(true); Navigate(LibraryPageId); return Task.CompletedTask;
        }
        private FrameworkElement GameLibraryPage()
        {
            var content = new GameLibraryView(this, librarySizes);
            var commands = Ui.Horizontal(8);
            commands.Children.Add(Ui.Button("返回主页", () => SelectPage(0), "\uE72B"));
            commands.Children.Add(Ui.Button("刷新信息", () => _ = content.Read(true), "\uE72C"));
            return PageLayout("全部游戏", "\uE80A", content, headerExtra: commands);
        }
        private int visibilityGeneration;
        internal async Task ApplyGameVisibility()
        {
            int generation = ++visibilityGeneration; bool ownsTransition = false;
            try
            {
                while (moving) { await Task.Delay(16); if (generation != visibilityGeneration || closing) return; }
                if (closing) return;
                if (page == LibraryPageId) { UpdateVisibleSelections(); ApplyTheme(); return; }
                moving = true; ownsTransition = true;
                int duration = Motion.Duration(State.TransitionMilliseconds / 2);
                await Ui.Fade(pageHost, 1, 0, duration);
                UpdateVisibleSelections();
                requestedHomeGame = Model.Game; RefreshPage(); await Ui.Fade(pageHost, 0, 1, duration, 8);
            }
            catch (Exception error) { ShowNotice(error.Message, true); pageHost.Opacity = 1; }
            finally { if (ownsTransition) { moving = false; if (requestedPage != page) Navigate(requestedPage); } }
        }
        private void UpdateVisibleSelections()
        {
            if (!State.IsGameVisible(Model.Game) && State.VisibleGames.FirstOrDefault() is Game first) Model.Select(first);
            pluginGame = State.VisibleSupportedGame(pluginGame, game => game.SupportsPlugins);
            wishGame = State.VisibleSupportedGame(wishGame, game => game.SupportsWishes); playGame = State.VisibleGame(playGame);
            if (pluginTab != "通用") pluginTab = pluginGame?.ShortName;
        }
        private FrameworkElement HiddenGamesPlaceholder(string message = "在全部游戏中打开「在主页展示」，即可在各模块查看该游戏。")
        {
            var content = Ui.Stack(12); content.HorizontalAlignment = HorizontalAlignment.Center; content.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(Ui.Text(State.VisibleGames.Length == 0 ? "尚未选择展示的游戏" : "当前页面暂无可用游戏", 20, true));
            content.Children.Add(Ui.Text(message, 13, false, true));
            var browse = page == 0 ? Ui.Button("打开全部游戏", () => _ = OpenAllGames(), "\uE80A")
                : Ui.Button("返回主页", () => SelectPage(0), "\uE72B");
            browse.HorizontalAlignment = HorizontalAlignment.Center; content.Children.Add(browse); return content;
        }
        private async Task OpenGameSettings(Game game)
        {
            if (game == Game.Petit) { await OpenPetitGameSettings(); return; }
            if (!game.SupportsPlugins) { await OpenBasicGameSettings(game); return; }
            var body = new Grid { Width = Math.Min(550, Math.Max(350, root.ActualWidth - 160)), Height = 188, RowSpacing = 8, Opacity = 0 };
            var quick = Ui.Stack(8); body.Children.Add(quick);
            FrameworkElement QuickRow(string name, FrameworkElement control)
            {
                var row = new Grid { Height = 40, ColumnSpacing = 12 }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(Ui.Label(name, 13)); control.HorizontalAlignment = HorizontalAlignment.Right; control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 1); row.Children.Add(control); return row;
            }
            string fpsKey = game.IsRail ? "FpsTargetSR" : "FpsTarget", unlimitedKey = game.IsRail ? "UmlimitedFpsStarRail" : "UmlimitedFpsGenshin";
            var fpsOption = Options.First(option => option.Key == fpsKey);
            double savedFps = double.TryParse(Draft(fpsOption), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? Math.Clamp(value, 1, 720) : 120;
            var slider = new Slider { Minimum = 1, Maximum = 720, StepFrequency = 1, Width = 140, Value = savedFps };
            var number = new NumberBox { Minimum = 1, Maximum = 720, Value = savedFps, Width = 64, Height = 30, Tag = "PhainonCompactInput", SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(number, "快捷启动帧率");
            var unlimited = new ToggleSwitch { IsOn = PluginFlag(unlimitedKey), OnContent = "", OffContent = "", Width = 44, MinWidth = 0 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(unlimited, "无限帧率");
            bool syncing = false;
            slider.ValueChanged += (s, e) => { if (syncing) return; syncing = true; number.Value = slider.Value; syncing = false; };
            number.ValueChanged += (s, e) => { if (syncing || double.IsNaN(number.Value)) return; syncing = true; slider.Value = number.Value; syncing = false; };
            var fps = Ui.Horizontal(8); fps.Children.Add(slider); fps.Children.Add(number); fps.Children.Add(Ui.Label("无限", 12)); fps.Children.Add(unlimited);
            ToolTipService.SetToolTip(fps, "与插件设置同步，范围 1–720 或无限帧率；帧率调整需启用对应游戏插件。"); quick.Children.Add(QuickRow("启动帧率", fps));
            var mobile = new ToggleSwitch { IsOn = State.UseTouchUi(game) && State.TouchUiSupported && State.TouchUiAvailable, OnContent = "", OffContent = "", Width = 44, MinWidth = 0, IsEnabled = State.TouchUiSupported && State.TouchUiAvailable };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(mobile, "快捷移动端界面");
            var presets = State.TouchPresets(); var mobilePresets = new List<TouchResolutionPreset> { new() { Id = "", Name = "沿用现有画面设置" } }; mobilePresets.AddRange(presets);
            var desktopPresets = new List<TouchResolutionPreset> { new() { Id = "", Name = "沿用现有画面设置" } }; desktopPresets.AddRange(presets);
            string widthKey = game.IsRail ? "SRCustomResolutionWidth" : "LaunchOptions.CustomResolutionX", heightKey = game.IsRail ? "SRCustomResolutionHeight" : "LaunchOptions.CustomResolutionY";
            bool custom = true.Equals(LauncherState.Get(State.Profile, game.IsRail ? "EnableSRCustomResolutionSet" : "LaunchOptions.UseCustomResolution")) && (!game.IsRail || true.Equals(LauncherState.Get(State.Profile, "EnableSRGraphicOptionSet")));
            int width = Convert.ToInt32(LauncherState.Get(State.Profile, widthKey)), height = Convert.ToInt32(LauncherState.Get(State.Profile, heightKey));
            var desktopSelection = custom ? desktopPresets.FirstOrDefault(item => item.Width == width && item.Height == height) : desktopPresets[0];
            if (desktopSelection == null) { desktopSelection = new TouchResolutionPreset { Id = "@current", Name = "当前配置", Width = width, Height = height }; desktopPresets.Add(desktopSelection); }
            string mobileSelection = State.TouchPresetId(game); bool desktopChanged = false, switchingResolution = false;
            var resolution = new ComboBox { Width = 300, Height = 32, Tag = "PhainonCompactInput" };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(resolution, "快捷启动分辨率");
            void SetResolutionMode()
            {
                switchingResolution = true; resolution.ItemsSource = mobile.IsOn ? mobilePresets : desktopPresets;
                resolution.SelectedItem = mobile.IsOn ? mobilePresets.FirstOrDefault(item => item.Id == mobileSelection) ?? mobilePresets[0] : desktopSelection;
                ToolTipService.SetToolTip(resolution, mobile.IsOn ? "移动端启动分辨率预设，下次启动生效。" : "桌面启动分辨率；选择预设会同步开启插件的自定义画面分辨率，下次启动生效。"); switchingResolution = false;
            }
            resolution.SelectionChanged += (s, e) => { if (switchingResolution || resolution.SelectedItem is not TouchResolutionPreset selected) return; if (mobile.IsOn) mobileSelection = selected.Id; else { desktopSelection = selected; desktopChanged = true; } };
            mobile.Toggled += (s, e) => { SetResolutionMode(); if (mobile.IsOn && State.TouchUiFailure(game).Length > 0) ShowNotice("上次移动端启动失败：" + State.TouchUiFailure(game) + "。保存后将在下次启动时重试。", true); };
            SetResolutionMode(); quick.Children.Add(QuickRow("启动分辨率", resolution));
            ContentDialog dialog = null; bool plugins = false;
            var plugin = Ui.Button("打开插件设置", () => { plugins = true; dialog?.Hide(); }, "\uEA86"); plugin.Height = plugin.MinHeight = 32;
            var touch = Ui.Horizontal(12); touch.Children.Add(Ui.Label(mobile.IsEnabled ? "下次启动生效" : "组件缺失或系统不支持", 12, false, true)); touch.Children.Add(mobile); quick.Children.Add(QuickRow("移动端界面", touch));
            var paths = new Grid { ColumnSpacing = 8 }; paths.ColumnDefinitions.Add(new ColumnDefinition()); paths.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var path = new TextBox { Text = State.GamePath(game), PlaceholderText = game.ExeFilter, Height = 32, Tag = "PhainonCompactInput" }; paths.Children.Add(path);
            ToolTipService.SetToolTip(path, "选择游戏程序，或填写游戏目录。");
            var browse = Ui.Button("浏览", () => _ = SafeAsync(async () => { string selected = await PickFile(new[] { ".exe" }); if (selected != null) path.Text = selected; }), "\uE8B7"); browse.Height = browse.MinHeight = 32; Grid.SetColumn(browse, 1); paths.Children.Add(browse);
            var pathRow = QuickRow("游戏路径", paths); paths.HorizontalAlignment = HorizontalAlignment.Stretch; quick.Children.Insert(0, pathRow);
            body.Loaded += async (s, e) => await Ui.Fade(body, 0, 1, Motion.Duration(Math.Min(320, State.TransitionMilliseconds)), 6);
            int selectedFps = (int)savedFps;
            var result = await Dialog("游戏设置", body, "保存", validate: () => { selectedFps = (int)fpsOption.Parse(number.Value.ToString(CultureInfo.InvariantCulture)); LauncherState.NormalizePath(path.Text, game); return true; }, configure: value =>
            {
                dialog = value;
                var header = new Grid { Width = body.Width, ColumnSpacing = 12 };
                header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var title = Ui.Horizontal(8); title.Children.Add(Ui.GameImage(game, 24)); title.Children.Add(Ui.Label(GameNavigation.Name(game) + " · 游戏设置", 18, true)); header.Children.Add(title);
                plugin.FontSize = 12; plugin.Padding = new Thickness(10, 0, 10, 0); Grid.SetColumn(plugin, 1); header.Children.Add(plugin); dialog.Title = header;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(dialog, GameNavigation.Name(game) + "游戏设置");
                dialog.PrimaryButtonClick += async (s, e) =>
                {
                    if (e.Cancel) return; var deferral = e.GetDeferral();
                    try
                    {
                        var changes = State.SaveQuickGameSettings(game, path.Text, selectedFps, unlimited.IsOn, mobile.IsOn, mobileSelection, desktopSelection, desktopChanged);
                        foreach (string key in changes) pluginEdits.Remove(key); await ApplyLivePluginSettingsAsync(changes);
                    }
                    catch (Exception error) { e.Cancel = true; ShowNotice(error.Message, true); }
                    finally { deferral.Complete(); }
                };
                dialog.Closing += async (s, e) => { var deferral = e.GetDeferral(); try { await Ui.Fade(body, body.Opacity, 0, Motion.Duration(Math.Min(160, State.TransitionMilliseconds))); } finally { deferral.Complete(); } };
            });
            if (plugins) { pluginGame = State.VisibleGame(game); pluginTab = pluginGame?.ShortName; SelectPage(1); }
            else if (result == ContentDialogResult.Primary) { RefreshPage(); ShowNotice("游戏设置已保存；移动端与分辨率设置下次启动生效。"); }
        }
        private async Task OpenBasicGameSettings(Game game)
        {
            var body = Ui.Stack(16); body.Width = Math.Min(550, Math.Max(350, root.ActualWidth - 160)); body.Opacity = 0;
            var row = new Grid { ColumnSpacing = 12 }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(Ui.Label("游戏路径", 13));
            var path = new TextBox { Text = State.GamePath(game), PlaceholderText = game.ExeFilter, Height = 32, Tag = "PhainonCompactInput" };
            Grid.SetColumn(path, 1); row.Children.Add(path);
            var browse = Ui.Button("浏览", () => _ = SafeAsync(async () => { string selected = await PickFile(new[] { ".exe" }); if (selected != null) path.Text = selected; }), "\uE8B7"); browse.Height = browse.MinHeight = 32; Grid.SetColumn(browse, 2); row.Children.Add(browse); body.Children.Add(row);
            body.Children.Add(Ui.Text("选择游戏程序或其所在文件夹，保存后可从主页直接启动。", 12, false, true));
            body.Loaded += async (s, e) => await Ui.Fade(body, 0, 1, Motion.Duration(Math.Min(320, State.TransitionMilliseconds)), 6);
            var result = await Dialog(game.Name + " · 游戏设置", body, validate: () => { LauncherState.NormalizePath(path.Text, game); return true; }, configure: dialog =>
            {
                var title = Ui.Horizontal(8); title.Children.Add(Ui.GameImage(game, 24)); title.Children.Add(Ui.Label(game.Name + " · 游戏设置", 18, true)); dialog.Title = title;
                dialog.PrimaryButtonClick += (s, e) => { if (!e.Cancel) try { State.SetGamePath(game, path.Text); } catch (Exception error) { e.Cancel = true; ShowNotice(error.Message, true); } };
                dialog.Closing += async (s, e) => { var deferral = e.GetDeferral(); try { await Ui.Fade(body, body.Opacity, 0, Motion.Duration(Math.Min(160, State.TransitionMilliseconds))); } finally { deferral.Complete(); } };
            });
            if (result == ContentDialogResult.Primary) { RefreshPage(); ShowNotice("游戏路径已保存。"); }
        }
        internal void OpenGameHome(Game game)
        {
            if (closing) return;
            if (!State.IsGameVisible(game)) { SelectPage(0); ShowNotice("该游戏已隐藏，请在主页的「全部游戏」中开启展示。"); return; }
            if (page == 0) SelectHomeGame(game); else { Model.Select(game); SelectPage(0); }
        }
        private void AddGameDesktopShortcut(Game game)
        {
            GameDesktopShortcut.Create(game, LaunchEntry.Executable, AppContext.BaseDirectory,
                Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR"), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            ShowNotice("已创建" + GameNavigation.Name(game) + "桌面快捷方式，打开后前往对应启动页。");
        }
    }
}
