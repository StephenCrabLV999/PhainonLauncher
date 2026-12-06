using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private Grid homeHero;
        private FrameworkElement gameIndicator;
        private HomeScene homeScene;
        private Game requestedHomeGame;
        private bool homeMenuOpen;
        private sealed class HomeScene
        {
            internal Grid View;
            internal FrameworkElement Summary;
            internal Task Ready;
            internal Action Update;
        }
        private FrameworkElement HomePage()
        {
            var home = new Grid { Padding = new Thickness(10, 0, 10, 8) };
            home.RowDefinitions.Add(new RowDefinition()); home.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var visible = State.VisibleGames;
            homeHero = new Grid(); home.Children.Add(homeHero);
            if (visible.Length > 0)
            {
                homeScene = HomeHero(Model.Game); homeHero.Children.Add(homeScene.View); refreshHome = homeScene.Update;
            }
            else { homeScene = null; refreshHome = null; homeHero.Children.Add(HiddenGamesPlaceholder()); }
            requestedHomeGame = Model.Game;
            var dock = new GameChooserView(visible, Model.Game, State.GameIconSize, State.GameIconSpacing, AccentColor, IsLight,
                SelectHomeGame, game => { if (game.SupportsPlugins) { pluginGame = game; pluginTab = game.ShortName; SelectPage(1); } else _ = SafeAsync(() => OpenGameSettings(game)); },
                () => _ = SafeAsync(OpenAllGames)) { Margin = new Thickness(0, 10, 0, 0) };
            gameIndicator = dock.Indicator;
            Grid.SetRow(dock, 1); home.Children.Add(dock); return home;
        }
        private float GameIndicatorX(Game game) => (float)(Math.Max(0, Array.IndexOf(State.VisibleGames, game)) * (State.GameIconSize + State.GameIconSpacing) + (State.GameIconSize - 20) / 2d);
        private HomeScene HomeHero(Game game)
        {
            var hero = new Grid { CornerRadius = new CornerRadius(EffectiveTheme24 == "Wallpaper" ? 0 : 15), MinHeight = 280 };
            bool right = State.LaunchAreaOnRight;
            Task ready = AddHeroArt(hero, right, game);
            if (EffectiveTheme24 != "Wallpaper") hero.Children.Add(new Border { BorderThickness = new Thickness(1), BorderBrush = Ui.Brush(IsLight ? "33000000" : "38FFFFFF"), CornerRadius = new CornerRadius(15), IsHitTestVisible = false });
            var align = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            var summary = Ui.Stack(0); summary.RequestedTheme = ElementTheme.Dark; summary.MinWidth = 364;
            summary.HorizontalAlignment = align; summary.VerticalAlignment = VerticalAlignment.Bottom; summary.Margin = new Thickness(32, 0, 32, 30);
            summary.Resources["TextFillColorPrimaryBrush"] = Ui.Brush("FFFFFF");
            string version = GameVersion(game);
            if (version.Length > 0) summary.Children.Add(new Border { Child = Ui.Label("v" + version, 12.5, true), HorizontalAlignment = align,
                Padding = new Thickness(8, 4, 8, 4), Background = Ui.Brush("80343E53"), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 9) });
            var english = Ui.Label(game.English, 12.5, false, true); english.CharacterSpacing = 100; english.HorizontalAlignment = HorizontalAlignment.Stretch;
            english.TextAlignment = right ? TextAlignment.Right : TextAlignment.Left; english.Margin = new Thickness(0, 0, 0, 8); summary.Children.Add(english);
            var title = Ui.Label(game.Name, 38); title.HorizontalAlignment = HorizontalAlignment.Stretch;
            title.TextLineBounds = TextLineBounds.Tight;
            title.TextAlignment = right ? TextAlignment.Right : TextAlignment.Left;
            title.FontFamily = new FontFamily(L10n.Font); summary.Children.Add(title);
            var status = Ui.Label(File.Exists(State.GamePath(game)) ? (State.UsePlugin(game) ? "插件启动已启用" : "可启动") : "尚未配置游戏路径", 13, false, true);
            // Fixed-height slots make the two gaps equal without font line-box padding changing the result.
            var statusRow = Ui.Horizontal(7); statusRow.Height = 22; statusRow.HorizontalAlignment = align; statusRow.Margin = new Thickness(0, 14, 0, 14);
            statusRow.Children.Add(new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Ui.Brush(File.Exists(State.GamePath(game)) ? "74CEAB" : "E7C36D") });
            statusRow.Children.Add(status); summary.Children.Add(statusRow);
            var actions = Ui.Horizontal(10); actions.HorizontalAlignment = align;
            var launch = Ui.Button(File.Exists(State.GamePath(game)) ? "开始游戏" : "配置游戏路径", () =>
            {
                if (moving) return;
                if (!minimal && (Active24(downloads24?.Get(game)) || !File.Exists(State.GamePath(game)))) { _ = SafeAsync(() => OpenDownload24(game)); return; }
                if (!File.Exists(State.GamePath(game))) { settingsTarget = "paths"; SelectPage(5); }
                else _ = SafeAsync(async () => { if (pluginEdits.Count > 0) await SavePluginEditsAsync(); Model.Start(); });
            }, "\uE768", true); launch.Width = 168; launch.Height = 48;
            launch.Padding = new Thickness(8, 0, 8, 0); launch.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            launch.CornerRadius = new CornerRadius(8);
            launch.Content = Ui.CenteredButtonContent(File.Exists(State.GamePath(game)) ? "开始游戏" : "配置游戏路径", "\uE768", 15, right);
            var duration = Ui.Button(Model.Duration(game), () => { playGame = game; SelectPage(3); }, "\uE823");
            var timeContent = Ui.Horizontal(6); timeContent.HorizontalAlignment = HorizontalAlignment.Center;
            var counting = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Ui.Brush("74CEAB"), Visibility = Visibility.Collapsed };
            timeContent.Children.Add(counting);
            timeContent.Children.Add(Ui.Icon("\uE823", 14)); var timeLabel = Ui.Label(Model.Duration(game), 13, true); timeContent.Children.Add(timeLabel);
            duration.Content = timeContent;
            duration.HorizontalContentAlignment = HorizontalAlignment.Center; duration.Padding = new Thickness(7, 0, 7, 0);
            duration.IsEnabled = !minimal; duration.VerticalAlignment = VerticalAlignment.Bottom; duration.Height = 42; duration.MinWidth = 108; duration.CornerRadius = new CornerRadius(8);
            ToolTipService.SetToolTip(duration, Model.Duration(game));
            var more = Ui.Button("游戏功能菜单", () => { }); more.Content = Ui.Icon("\uE700", 18);
            more.Width = 44; more.Height = 48; more.Padding = new Thickness(0); more.CornerRadius = new CornerRadius(8);
            var menu = new MenuFlyout { Placement = FlyoutPlacementMode.TopEdgeAlignedRight };
            menu.Opened += (s, e) => homeMenuOpen = true; menu.Closed += (s, e) => homeMenuOpen = false;
            var menuStyle = new Style(typeof(MenuFlyoutPresenter)); menuStyle.Setters.Add(new Setter(FrameworkElement.RequestedThemeProperty, ElementTheme.Dark));
            menuStyle.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(12)));
            menuStyle.Setters.Add(new Setter(Control.BackgroundProperty, new AcrylicBrush { TintColor = Microsoft.UI.ColorHelper.FromArgb(255, 35, 40, 50), TintOpacity = .85, FallbackColor = Microsoft.UI.ColorHelper.FromArgb(255, 35, 40, 50) }));
            menu.MenuFlyoutPresenterStyle = menuStyle;
            void AddCommand(string text, string glyph, Action command, bool enabled = true)
            {
                var item = new MenuFlyoutItem { Text = L10n.T(text), Icon = Ui.Icon(glyph, 16), IsEnabled = enabled };
                item.Click += (s, e) => Safe(command); if (text == "游戏预下载") Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item, "predownload24"); menu.Items.Add(item);
            }
            AddCommand("游戏设置", "\uE713", () => _ = SafeAsync(() => OpenGameSettings(game)));
            AddCommand("添加桌面快捷方式", "\uE8A7", () => AddGameDesktopShortcut(game));
            AddCommand("查看游戏截图", "\uEB9F", () => _ = SafeAsync(() => OpenAlbum(game)), !minimal);
            if (!minimal)
            {
                AddCommand("下载／更新游戏", "\uE896", () => _ = SafeAsync(() => OpenDownload24(game)));
                if (game != Game.Petit) AddCommand("游戏预下载", "\uE896", () => _ = SafeAsync(() => OpenDownload24(game, true)));
                AddCommand("下载管理", "\uE9D9", () => _ = SafeAsync(() => ShowDownloadTask24(game)));
                AddCommand("检查游戏资源", "\uE895", () => _ = SafeAsync(async () => { bool success = await CheckGameResources24(game); ShowNotice(success ? "游戏资源检查已完成，可打开下载入口查看详情。" : "资源检查失败，请稍后重试或打开下载入口查看原因。", !success); }));
            }
            more.Flyout = menu;
            menu.Opened += (s, e) =>
            {
                if (minimal || downloads24 == null) return;
                var job = downloads24.Get(game);
                if (downloads24.Info.TryGetValue(game.Id, out var info))
                {
                    var pre = menu.Items.OfType<MenuFlyoutItem>().FirstOrDefault(i => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(i) == "predownload24");
                    if (pre != null) pre.Text = Active24(job) && job.Request.Operation == "Predownload" ? DownloadLabel24(job) : !info.PreAvailable ? L10n.T("暂无预下载资源") : job?.PreCompleted == info.PreVersion ? L10n.T("预下载完成") : L10n.T("游戏预下载") + " · " + info.PreVersion;
                }
            };
            var launchGroup = Ui.Horizontal(6); launchGroup.Children.Add(launch); launchGroup.Children.Add(more);
            if (right) { if (!minimal && State.ShowHomePlayTime(game)) actions.Children.Add(duration); actions.Children.Add(launchGroup); }
            else { actions.Children.Add(launchGroup); if (!minimal && State.ShowHomePlayTime(game)) actions.Children.Add(duration); }
            summary.Children.Add(actions); hero.Children.Add(summary);
            string previousPhase = null;
            void Update()
            {
                bool running = Model.Runtime.IsRunning(game), starting = Model.Runtime.IsStarting(game);
                var job = downloads24?.Get(game); bool downloading = !minimal && Active24(job);
                Dot24(more, !minimal && downloads24?.NeedsAttention(game) == true);
                bool progressButton = downloading && job.Request.Operation != "Predownload";
                string phase = progressButton ? DownloadLabel24(job) : running ? "运行中" : starting ? "启动中…" : File.Exists(State.GamePath(game)) ? "开始游戏" : minimal ? "配置游戏路径" : "下载游戏";
                if (previousPhase != phase)
                {
                    previousPhase = phase; launch.IsEnabled = !running && !starting;
                    var buttonContent = Ui.CenteredButtonContent(phase, progressButton ? null : running ? "\uE9D9" : starting ? "\uE895" : "\uE768", progressButton ? 12.5 : 15, right);
                    if (progressButton)
                    {
                        var progressContent = new Grid(); progressContent.Children.Add(buttonContent);
                        progressContent.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100, Value = Math.Clamp(job.Status.Percent, 0, 100), Height = 3, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false });
                        launch.Content = progressContent;
                    }
                    else launch.Content = buttonContent;
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(launch, L10n.T(phase));
                    status.Text = L10n.T(running ? "游戏正在运行" : starting ? "正在等待游戏启动" : File.Exists(State.GamePath(game)) ? (State.UsePlugin(game) ? "插件启动已启用" : "可启动") : "尚未配置游戏路径");
                }
                if (downloading)
                {
                    status.Text = (job.Request.Operation == "Predownload" ? L10n.T("预下载中") + " · " : "") + DownloadLabel24(job);
                    ToolTipService.SetToolTip(launch, Size24(job.Status.Finished) + " / " + Size24(job.Status.Total));
                }
                string text = Model.Duration(game);
                if (timeLabel.Text != L10n.T(text)) { timeLabel.Text = L10n.T(text); ToolTipService.SetToolTip(duration, L10n.T(text)); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(duration, L10n.T(text)); }
                counting.Visibility = State.PlayTimeEnabled && Model.PlayTime.IsPlaying(game) ? Visibility.Visible : Visibility.Collapsed;
            }
            Update(); return new HomeScene { View = hero, Summary = summary, Ready = ready, Update = Update };
        }
        private async void SelectHomeGame(Game game)
        {
            requestedHomeGame = game;
            if (!State.IsGameVisible(game) || moving || Model.Game == game || page != 0) return;
            moving = true;
            try
            {
                while (requestedPage == 0 && requestedHomeGame != Model.Game)
                {
                    game = requestedHomeGame;
                    if (!State.IsGameVisible(game)) break;
                    await PrepareWallpaper(game);
                    if (requestedPage != 0 || requestedHomeGame != game) continue;
                    var next = HomeHero(game); var old = homeScene;
                    next.View.Opacity = 0; homeHero.Children.Add(next.View);
                    try { await next.Ready; }
                    catch { homeHero.Children.Remove(next.View); throw; }
                    if (requestedPage != 0 || requestedHomeGame != game) { homeHero.Children.Remove(next.View); continue; }
                    var previousBackdrop = new Grid { IsHitTestVisible = false };
                    if (wallpaper.Visibility == Visibility.Visible)
                    {
                        previousBackdrop.Children.Add(new Image { Source = wallpaper.Source, Stretch = Stretch.UniformToFill });
                        previousBackdrop.Children.Add(new Border { Background = wallpaperTint.Background });
                        backdrop.Children.Add(previousBackdrop);
                    }
                    var oldSidebar = (sidebar.Background as SolidColorBrush)?.Color;
                    Model.Select(game); ApplyTheme(); homeScene = next; refreshHome = next.Update;
                    int duration = Motion.Duration(State.TransitionMilliseconds);
                    var nextVisual = ElementCompositionPreview.GetElementVisual(next.View);
                    var oldVisual = ElementCompositionPreview.GetElementVisual(old.View);
                    var summary = Motion.Visual(next.Summary);
                    var backdropVisual = ElementCompositionPreview.GetElementVisual(previousBackdrop);
                    var indicator = Motion.Visual(gameIndicator);
                    next.View.Opacity = 1; nextVisual.Opacity = 0; Motion.Place(summary, new Vector3(0, 6, 0));
                    float indicatorX = GameIndicatorX(game);
                    try
                    {
                        await Motion.Run(homeHero, duration, compositor =>
                        {
                            nextVisual.StartAnimation("Opacity", Motion.Scalar(compositor, 1, duration, 0));
                            oldVisual.StartAnimation("Opacity", Motion.Scalar(compositor, 0, duration, 1));
                            backdropVisual.StartAnimation("Opacity", Motion.Scalar(compositor, 0, duration, 1));
                            summary.StartAnimation("Translation", Motion.Vector(compositor, Vector3.Zero, duration, new Vector3(0, 6, 0)));
                            indicator.StartAnimation("Translation", Motion.Vector(compositor, new Vector3(indicatorX, 0, 0), duration));
                            if (oldSidebar.HasValue && sidebar.Background is SolidColorBrush tint) Ui.AnimateColor(tint, oldSidebar.Value, tint.Color, duration);
                        }, () =>
                        {
                            nextVisual.StopAnimation("Opacity"); nextVisual.Opacity = 1; summary.StopAnimation("Translation"); Motion.Place(summary, Vector3.Zero);
                            indicator.StopAnimation("Translation"); Motion.Place(indicator, new Vector3(indicatorX, 0, 0));
                        });
                    }
                    finally { homeHero.Children.Remove(old.View); backdrop.Children.Remove(previousBackdrop); }
                }
            }
            catch (Exception error) { ShowNotice(error.Message, true); }
            finally { moving = false; if (requestedPage != page) Navigate(requestedPage); }
        }
        internal static string GameVersion(Game game)
        {
            return GameInstallation.Version(App.Window.State.GamePath(game));
        }
        private FrameworkElement ToolboxPage() => ToolboxLanding231();
    }
}
