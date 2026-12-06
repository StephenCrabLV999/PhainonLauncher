using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;

namespace Phainon
{
    internal sealed partial class MainWindow : Window
    {
        internal readonly AppModel Model;
        internal LauncherState State => Model.State;
        internal readonly string DataDirectory;
        private readonly Grid root = new Grid();
        private readonly Image wallpaper = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
        private readonly Image brandIcon = new Image { Width = 23, Height = 23 };
        private string displayedWallpaper;
        private readonly Border wallpaperTint = new Border { IsHitTestVisible = false };
        private readonly ContentControl pageHost = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch };
        private readonly InfoBar notice = new InfoBar { IsOpen = false, IsClosable = true, MaxWidth = 680,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20, 58, 20, 0) };
        private readonly Border modalShade = new Border { Background = Ui.Brush("#000000"), Opacity = 0,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        private readonly Dictionary<int, Button> nav = new Dictionary<int, Button>();
        private readonly NativeWindow native;
        private readonly bool minimal;
        internal string EffectiveTheme24 => minimal ? "System" : State.ThemeMode;
        private int page = -1, requestedPage;
        private bool moving, closing, forceExit;
        private Game pluginGame, wishGame, playGame;
        private Action refreshPlay, refreshHome;
        private int noticeGeneration;
        private readonly HashSet<Game> automaticallyHidden = new();
        private string settingsTarget = "theme";
        private readonly System.Threading.SemaphoreSlim dialogGate = new System.Threading.SemaphoreSlim(1, 1);
        internal bool IsLight { get; private set; }
        internal string CanvasColor { get; private set; } = "202020";
        internal string AccentColor { get; private set; } = "8AB8F4";
        private readonly Dictionary<string, (DateTime Stamp, Windows.UI.Color Color)> paletteCache = new Dictionary<string, (DateTime, Windows.UI.Color)>();
        internal string ModuleColor
        {
            get
            {
                int transparency = State.ModuleTransparency(page == LibraryPageId ? -1 : page is CalendarPageId231 or SavingsPageId231 or CodesPageId241 ? 4 : Math.Max(0, page));
                if (transparency < 0) transparency = State.DefaultModuleTransparency;
                if (transparency < 0) transparency = 40;
                return ((byte)Math.Round(255 * (1 - transparency / 100d))).ToString("X2") + (IsLight ? "FFFFFF" : "2B2B2B");
            }
        }
        internal MainWindow(LauncherState state, string data)
        {
            App.Window = this;
            DataDirectory = data; minimal = state.MinimalMode;
            Model = new AppModel(state, DispatcherQueue);
            if (!state.IsGameVisible(Model.Game) && state.VisibleGames.FirstOrDefault() is Game first) Model.Select(first);
            Model.Notice += ShowNotice;
            Model.Tick += () => { refreshHome?.Invoke(); refreshPlay?.Invoke(); };
            Title = "PhainonLauncher";
            Content = root;
            native = new NativeWindow(this, () => _ = RequestClose());
            Model.Runtime.Started += (game, initiated) =>
            {
                if (closing || forceExit || !initiated || State.AfterGameLaunch == "None") return;
                Safe(() => { if (State.AfterGameLaunch == "Tray") native.HideToTray(); else native.Minimize(); automaticallyHidden.Add(game); });
            };
            Model.Runtime.Ended += game => { if (automaticallyHidden.Remove(game) && State.RestoreAfterGame && !closing && !forceExit) native.Restore(); };
            double dpi = NativeWindow.Dpi(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d;
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            AppWindow.Resize(new SizeInt32(Math.Min(area.Width, (int)(1190 * dpi)), Math.Min(area.Height, (int)(760 * dpi))));
            AppWindow.Move(new PointInt32(area.X + (area.Width - AppWindow.Size.Width) / 2, area.Y + (area.Height - AppWindow.Size.Height) / 2));
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "launcher.ico"));
            ExtendsContentIntoTitleBar = true;
            BuildShell();
            Grid.SetColumnSpan(modalShade, 2); root.Children.Add(modalShade);
            Grid.SetColumnSpan(notice, 2); root.Children.Add(notice);
            Canvas.SetZIndex(modalShade, 100); Canvas.SetZIndex(notice, 101);
            root.KeyDown += HandleShortcut;
            root.Loaded += async (s, e) =>
            {
                ApplyTheme();
                Safe(ApplyLauncherIcon);
                if (!string.IsNullOrWhiteSpace(State.LoadNotice)) ShowNotice(State.LoadNotice, true);
                root.Opacity = 0; await Ui.Fade(root, 0, 1, Math.Min(250, State.TransitionMilliseconds), 8);
                if (State.ShouldShowReleaseNotice(App.Version)) await ShowRelease(true);
                try { if (!minimal) await Task.Run(() => DataBackup.Automatic(State, DataDirectory)); } catch (Exception error) { ShowNotice("自动备份未完成：" + error.Message, true); }
                if (!minimal) { if (!IsValidation24) _ = InitializeUpdates222(); _ = InitializeDownloads24(!IsValidation24); }
            };
            SelectPage(0);
            Closed += (s, e) => { updateLifetime.Cancel(); downloads24?.Dispose(); Model.Dispose(); native.Dispose(); };
        }
        internal void Safe(Action action)
        { try { action(); } catch (Exception error) { ShowNotice(error.Message, true); } }
        internal async Task SafeAsync(Func<Task> action)
        { try { await action(); } catch (Exception error) { ShowNotice(error.Message, true); } }
        internal async void ShowNotice(string message, bool error = false)
        {
            int generation = ++noticeGeneration;
            notice.Message = L10n.T(message); notice.Severity = error ? InfoBarSeverity.Error : InfoBarSeverity.Success; notice.IsOpen = true;
            await Task.Delay(error ? 6500 : 2600); if (generation == noticeGeneration) notice.IsOpen = false;
        }
        private async void Navigate(int target)
        {
            requestedPage = target;
            if (moving) return;
            moving = true;
            try
            {
                do
                {
                    target = requestedPage;
                    if (page == target) break;
                    int duration = page < 0 ? 0 : State.TransitionMilliseconds;
                    await Ui.Fade(pageHost, 1, 0, (int)(duration * .4));
                    page = target; refreshHome = refreshPlay = null;
                    ApplyTheme();
                    pageHost.Content = BuildPage(target);
                    await Ui.Fade(pageHost, 0, 1, (int)(duration * .6), 12);
                } while (requestedPage != page);
            }
            catch (Exception error) { Program.Log("Navigation " + target + ": " + error); ShowNotice(error.Message, true); pageHost.Opacity = 1; page = -1; }
            finally { moving = false; }
        }
        private FrameworkElement BuildPage(int target)
        {
            if (minimal && target is not (0 or 1 or 5)) return HomePage();
            switch (target)
            {
                case 0: return HomePage(); case 1: return PluginPage(); case 2: return WishPage();
                case 3: return PlayPage(); case 4: return ToolboxPage(); case LibraryPageId: return GameLibraryPage();
                case CalendarPageId231: return CalendarPage23(); case SavingsPageId231: return SavingsPage231(); case CodesPageId241:return CodesPage241(); default: return SettingsPage();
            }
        }
        internal void RefreshPage() { if (minimal && page is not (0 or 1 or 5)) return; ApplyTheme(); refreshHome = refreshPlay = null; pageHost.Content = BuildPage(page); }
        internal void ApplyTheme()
        {
            string mode = EffectiveTheme24;
            var system = new Windows.UI.ViewManagement.UISettings();
            var background = system.GetColorValue(Windows.UI.ViewManagement.UIColorType.Background);
            IsLight = mode == "Light" || mode == "System" && background.R > 127;
            var accent = ((SolidColorBrush)Ui.Brush(State.ThemeColor)).Color;
            if (mode == "Wallpaper" && State.VisibleGames.Length > 0) accent = WallpaperAccent(Wallpaper(Model.Game));
            if (mode == "Custom") IsLight = (accent.R * .2126 + accent.G * .7152 + accent.B * .0722) > 112;
            string rgb = accent.R.ToString("X2") + accent.G.ToString("X2") + accent.B.ToString("X2");
            AccentColor = mode == "Wallpaper" ? ThemePalette.ButtonColor(accent, IsLight) : mode == "Custom" ? MixColor(IsLight ? "0067C0" : "60CDFF", accent, .60) : IsLight ? "0067C0" : "60CDFF";
            if (mode == "Wallpaper" || mode == "Custom")
            {
                int baseline = IsLight ? 243 : 32; double amount = .045;
                CanvasColor = ((int)(baseline * (1 - amount) + accent.R * amount)).ToString("X2") + ((int)(baseline * (1 - amount) + accent.G * amount)).ToString("X2") + ((int)(baseline * (1 - amount) + accent.B * amount)).ToString("X2");
            }
            else CanvasColor = IsLight ? "F3F3F3" : "202020";
            root.RequestedTheme = IsLight ? ElementTheme.Light : ElementTheme.Dark;
            root.Background = Ui.Brush(CanvasColor);
            root.Resources["ContentControlThemeFontFamily"] = new FontFamily(L10n.Font);
            bool follow = mode == "Wallpaper" && State.VisibleGames.Length > 0;
            if (follow)
            {
                string path = Wallpaper(Model.Game);
                if (path != displayedWallpaper) { wallpaper.Source = FrostedWallpaper(path); displayedWallpaper = path; }
            }
            else { wallpaper.Source = null; displayedWallpaper = null; }
            wallpaper.Visibility = follow ? Visibility.Visible : Visibility.Collapsed;
            wallpaper.Opacity = 1;
            double transparency = State.BackgroundTransparency;
            double visible = transparency <= 31 ? transparency * .007 : .217 + (transparency - 31) * .183 / 69;
            wallpaperTint.Background = Ui.Brush(((byte)Math.Round(255 * (1 - visible))).ToString("X2") + CanvasColor);
            wallpaperTint.Visibility = follow ? Visibility.Visible : Visibility.Collapsed;
            sidebar.Background = Ui.Brush((follow ? "D9" : "FF") + MixColor(IsLight ? "EEEEEE" : "1B1B1B", accent, follow ? .06 : 0));
            PaintNavigation();
            try { SystemBackdrop = mode == "System" ? new MicaBackdrop() : null; } catch { SystemBackdrop = null; }
            var titlebar = AppWindow.TitleBar;
            titlebar.ButtonBackgroundColor = Colors.Transparent; titlebar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titlebar.ButtonForegroundColor = IsLight ? Colors.Black : Colors.White;
            if (mode == "Custom" || mode == "Wallpaper")
            {
                root.Resources["SystemAccentColor"] = accent;
                root.Resources["AccentFillColorDefaultBrush"] = Ui.TransitionBrush(root.Resources.TryGetValue("AccentFillColorDefaultBrush", out var existingAccent) ? existingAccent as Brush : null, accent, root.IsLoaded ? Ui.ColorDuration : 0);
            }
            else { root.Resources.Remove("SystemAccentColor"); root.Resources.Remove("AccentFillColorDefaultBrush"); }
            void RefreshCards(DependencyObject element)
            {
                if (element is Border border && Equals(border.Tag, "PhainonCard")) border.Background = Ui.PanelBrush();
                if (element is Button button) Ui.PaintButton(button);
                if (element is FontIcon icon && Equals(icon.Tag, "PhainonThemeIcon")) icon.Foreground = Ui.TransitionBrush(icon.Foreground, AccentColor, icon.IsLoaded ? Ui.ColorDuration : 0);
                if (element is Border indicator && Equals(indicator.Tag, "PhainonAccentIndicator")) indicator.Background = Ui.TransitionBrush(indicator.Background, AccentColor, indicator.IsLoaded ? Ui.ColorDuration : 0);
                if (element is Border square && Equals(square.Tag, "PhainonLibraryIcon")) square.Background = Ui.TransitionBrush(square.Background, IsLight ? "6D727C" : "C5C9D1", square.IsLoaded ? Ui.ColorDuration : 0);
                if (element is Button session && Equals(session.Tag, "PhainonSessionCard")) session.Background = Ui.PanelBrush();
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) RefreshCards(VisualTreeHelper.GetChild(element, i));
            }
            RefreshCards(root);
        }
        private Windows.UI.Color WallpaperAccent(string path)
        {
            return ThemePalette.Extract(path);
        }
        internal string Wallpaper(Game game)
        { string path = State.WallpaperPath(game); return File.Exists(path) ? path : Path.Combine(AppContext.BaseDirectory, "Assets", game.BackgroundAsset); }
        internal FrameworkElement PageLayout(string title, string icon, UIElement content, Game selected = null, Action<Game> choose = null, UIElement toolbar = null, UIElement headerExtra = null, bool commonSelected = false, Func<Game, bool> gameFilter = null)
        {
            var grid = new Grid { Padding = new Thickness(24, 24, 24, 20), RowSpacing = 14 };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (toolbar != null) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            var header = new Grid(); header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(Ui.Heading(title, icon, 29));
            var games = Ui.Horizontal(5);
            if (selected != null)
            {
                foreach (var game in State.VisibleGames.Where(gameFilter ?? (_ => true)))
                {
                    var button = Ui.Button(game.Name, () => choose(game));
                    var tile = Ui.Horizontal(); tile.Children.Add(Ui.GameImage(game)); tile.Children.Add(Ui.Text(game.Name, 14, true));
                    button.Content = tile; button.MinHeight = 41; if (game == selected && !commonSelected) button.Background = Ui.Brush(IsLight ? "E6E6E6" : "383838");
                    games.Children.Add(button);
                }
            }
            if (headerExtra != null) games.Children.Add(headerExtra);
            if (headerExtra is TextBox headerSearch)
            {
                header.SizeChanged += (s, e) => headerSearch.Width = e.NewSize.Width < 700 ? 150 : 190;
            }
            Grid.SetColumn(games, 1); header.Children.Add(games);
            grid.Children.Add(header);
            if (toolbar != null) { Grid.SetRow((FrameworkElement)toolbar, 1); grid.Children.Add(toolbar); }
            Grid.SetRow((FrameworkElement)content, toolbar == null ? 1 : 2); grid.Children.Add(content);
            Ui.CenterInputs(grid);
            return grid;
        }
        internal async Task<ContentDialogResult> Dialog(string title, UIElement content, string primary = "保存", string secondary = null, Func<bool> validate = null, Action<ContentDialog> configure = null)
        {
            await dialogGate.WaitAsync();
            var dialog = new ContentDialog { XamlRoot = root.XamlRoot, Title = L10n.T(title), Content = content,
                PrimaryButtonText = L10n.T(primary), CloseButtonText = primary == "关闭" || primary == "知道了" ? "" : L10n.T("取消"), DefaultButton = ContentDialogButton.Primary,
                RequestedTheme = root.RequestedTheme };
            if (secondary != null) dialog.SecondaryButtonText = L10n.T(secondary);
            dialog.Resources["ContentDialogMaxWidth"] = 900d;
            dialog.Resources["SmokeFillColorDefaultBrush"] = Ui.Brush("00000000");
            dialog.PrimaryButtonClick += (s, e) => { if (validate != null) { try { e.Cancel = !validate(); } catch (Exception error) { ShowNotice(error.Message, true); e.Cancel = true; } } };
            dialog.Resources["ContentDialogBackground"] = new AcrylicBrush { TintColor = IsLight ? Colors.White : ColorHelper.FromArgb(255, 38, 38, 38), TintOpacity = .90, FallbackColor = IsLight ? Colors.White : ColorHelper.FromArgb(255, 38, 38, 38) };
            // Validate first, then allow asynchronous commit handlers to consume the validated values.
            configure?.Invoke(dialog);
            Ui.CenterInputs(dialog);
            if (content is FrameworkElement form) Ui.CenterInputs(form);
            modalShade.Visibility = Visibility.Visible;
            await Ui.Fade(modalShade, 0, .40, Math.Min(180, State.TransitionMilliseconds));
            try { return await dialog.ShowAsync(); }
            finally { await Ui.Fade(modalShade, .40, 0, Math.Min(180, State.TransitionMilliseconds)); modalShade.Visibility = Visibility.Collapsed; dialogGate.Release(); }
        }
        private async Task RequestClose()
        {
            if (closing) return; closing = true;
            try
            {
                string behavior = forceExit ? "Exit" : State.CloseBehavior;
                if (behavior == "Ask")
                {
                    var content = Ui.Stack(); content.Children.Add(Ui.Text("关闭窗口后，你希望启动器如何运行？"));
                    var remember = new CheckBox { Content = "不再提示，记住本次选择" }; content.Children.Add(remember);
                    var result = await Dialog("关闭 PhainonLauncher", content, "最小化到托盘", "直接退出");
                    if (result == ContentDialogResult.None) return;
                    behavior = result == ContentDialogResult.Primary ? "Tray" : "Exit";
                    if (remember.IsChecked == true) State.SetCloseBehavior(behavior);
                }
                if (behavior == "Tray") native.HideToTray();
                else
                {
                    if (!await BeforeDownloadsExit24()) { forceExit = false; App.RestartRequested = false; return; }
                    if (!await BeforeUpdateExit222()) { forceExit = false; App.RestartRequested = false; return; }
                    native.AllowClose = true; Close();
                }
            }
            finally { closing = false; }
        }
        internal void Quit() { forceExit = true; _ = RequestClose(); }
        internal async void Reveal(Action show) { root.Opacity = 0; show(); await Ui.Fade(root, 0, 1, Math.Min(220, State.TransitionMilliseconds), 5); }
        internal void Restart() { App.RestartRequested = true; Quit(); }
        private void HandleShortcut(object sender, KeyRoutedEventArgs e)
        {
            if (!State.HomeShortcutsEnabled || moving || closing || homeMenuOpen || dialogGate.CurrentCount == 0) return;
            var focused = FocusManager.GetFocusedElement(root.XamlRoot);
            if (focused is TextBox || focused is NumberBox || focused is ComboBox || focused is PasswordBox) return;
            int index = Array.IndexOf(State.HomeShortcuts(), e.Key);
            if (index < 0) return;
            if (index >= 3)
            {
                int[] pages = NavigationPages.ForMode(minimal).Select(item => item.Id).ToArray();
                int next = pages[(Array.IndexOf(pages, page) + (index == 3 ? -1 : 1) + pages.Length) % pages.Length];
                SelectPage(next); e.Handled = true;
            }
            else if (page == 0)
            {
                var games = State.VisibleGames;
                if (games.Length == 0) return;
                if (index == 2) _ = SafeAsync(async () => { if (pluginEdits.Count > 0) await SavePluginEditsAsync(); Model.Start(); });
                else { int current = Array.IndexOf(games, Model.Game); SelectHomeGame(games[(current + (index == 0 ? -1 : 1) + games.Length) % games.Length]); }
                e.Handled = true;
            }
        }
    }
}
