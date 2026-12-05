using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace Phainon
{
    internal sealed partial class MainWindow : Window
    {
        private readonly SolidColorBrush Canvas = new SolidColorBrush();
        private readonly SolidColorBrush Ink = new SolidColorBrush();
        private readonly SolidColorBrush Muted = new SolidColorBrush();
        private readonly SolidColorBrush Line = new SolidColorBrush();
        private readonly SolidColorBrush Error = new SolidColorBrush();
        private static readonly Brush Transparent = Brushes.Transparent;
        private readonly LauncherState state;
        private readonly bool minimalMode;
        private bool restartRequested;
        private readonly ContentControl pageSlot = new ContentControl();
        private readonly ContentControl compactChooser = new ContentControl {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 14), Visibility = Visibility.Collapsed
        };
        private TranslateTransform gameIndicatorMotion;
        private Game indicatedGame;
        private readonly List<Button> nav = new List<Button>();
        private readonly Border navIndicator = new Border {
            Width = 3, Height = 16, Margin = new Thickness(14, 0, 0, 0),
            CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Hidden, IsHitTestVisible = false
        };
        private readonly TranslateTransform navIndicatorMotion = new TranslateTransform();
        private readonly Button maximize;
        private readonly Button screenshotButton;
        private readonly ColumnDefinition sidebarColumn;
        private readonly DockPanel sidebar;
        private readonly Border sidebarSurface;
        private readonly Image sidebarWallpaper;
        private readonly Border sidebarTint;
        private readonly Grid sidebarBackdrop;
        private readonly StackPanel brand;
        private readonly StackPanel brandText;
        private readonly Image brandImage;
        private readonly Button sidebarToggle;
        private readonly List<TextBlock> navLabels = new List<TextBlock>();
        private int page = -1;
        private bool sidebarCollapsed;
        private Game game;
        private Game requestedHomeGame;

        [STAThread]
        private static void Main(string[] arguments)
        {
            if (arguments.Length == 2 && arguments[0] == "--plugin-session")
            {
                Environment.ExitCode = LauncherState.RunPluginSession(arguments[1]);
                return;
            }
            string dataDir = Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR");
            if (string.IsNullOrWhiteSpace(dataDir))
                dataDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher");
            string mutexName = "Local\\PhainonLauncher." + dataDir.ToUpperInvariant().GetHashCode().ToString("X");
            bool isFirst;
            try
            {
                bool restart;
                using (var mutex = new Mutex(true, mutexName, out isFirst))
                {
                    if (!isFirst)
                    {
                        MessageBox.Show("PhainonLauncher 已打开。", "PhainonLauncher");
                        return;
                    }
                    var app = new Application();
                    using (Stream stream = Resource("Phainon.Theme"))
                        app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
                    var window = new MainWindow(new LauncherState(dataDir, AppDomain.CurrentDomain.BaseDirectory));
                    app.Run(window);
                    restart = window.restartRequested;
                }
                if (restart)
                {
                    string executable = Assembly.GetExecutingAssembly().Location;
                    using (Process.Start(new ProcessStartInfo(executable) {
                        UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(executable)
                    })) { }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "PhainonLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private MainWindow(LauncherState state)
        {
            this.state = state;
            minimalMode = state.MinimalMode;
            game = state.SelectedGame;
            Title = "PhainonLauncher";
            Width = 1190;
            Height = 760;
            MinWidth = 910;
            MinHeight = 630;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            WindowChrome.SetWindowChrome(this, new WindowChrome {
                CaptionHeight = 46, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false
            });
            Background = Canvas;
            Foreground = Ink;
            ApplyTextClarity();
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            var shell = new Grid { ClipToBounds = true, Background = Canvas };
            sidebarColumn = new ColumnDefinition { Width = new GridLength(214) };
            shell.ColumnDefinitions.Add(sidebarColumn);
            shell.ColumnDefinitions.Add(new ColumnDefinition());
            sidebar = new DockPanel { LastChildFill = true, Margin = new Thickness(17, 0, 17, 20) };
            var sidebarLayers = new Grid { ClipToBounds = true };
            sidebarBackdrop = new Grid { IsHitTestVisible = false, ClipToBounds = true };
            sidebarWallpaper = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
            sidebarTint = new Border { IsHitTestVisible = false };
            sidebarBackdrop.Children.Add(sidebarWallpaper);
            sidebarBackdrop.Children.Add(sidebarTint);
            sidebarLayers.Children.Add(sidebarBackdrop);
            sidebarLayers.Children.Add(sidebar);
            navIndicator.Background = palette.Accent;
            navIndicator.RenderTransform = navIndicatorMotion;
            sidebarLayers.Children.Add(navIndicator);
            sidebarLayers.LayoutUpdated += (s, e) => PositionNavigationIndicator();
            sidebarSurface = new Border { BorderBrush = Line,
                BorderThickness = new Thickness(0, 0, 1, 0), Child = sidebarLayers, ClipToBounds = true };
            shell.Children.Add(sidebarSurface);

            brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 20, 0, 28) };
            var mark = new Border { Width = 41, Height = 41, CornerRadius = new CornerRadius(10),
                Background = palette.Selection, BorderBrush = Line, BorderThickness = new Thickness(1) };
            brandImage = new Image { Width = 37, Height = 37, Stretch = Stretch.Uniform };
            mark.Child = brandImage;
            brand.Children.Add(mark);
            brandText = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(Label("Phainon", 17, Ink, FontWeights.Bold));
            brandText.Children.Add(Label("LAUNCHER", 9, Muted, FontWeights.SemiBold));
            brand.Children.Add(brandText);
            sidebarToggle = Action("折叠侧边栏", null, (s, e) => Run(() =>
            {
                state.SetSidebarCollapsed(!sidebarCollapsed);
                SetSidebar(!sidebarCollapsed, true);
            }));
            sidebarToggle.Background = Transparent;
            sidebarToggle.BorderBrush = Transparent;
            sidebarToggle.Height = 33;
            sidebarToggle.Width = 38;
            sidebarToggle.Padding = new Thickness(0);
            sidebarToggle.Margin = new Thickness(3, 8, 0, 0);
            sidebarToggle.HorizontalAlignment = HorizontalAlignment.Left;
            sidebarToggle.TabIndex = 0;
            sidebarToggle.Content = new System.Windows.Shapes.Path {
                Data = Geometry.Parse("M 4,1 H 14 Q 17,1 17,4 V 12 Q 17,15 14,15 H 4 Q 1,15 1,12 V 4 Q 1,1 4,1 Z M 7,2 V 14"),
                Stroke = Muted, StrokeThickness = 1.3, Width = 19, Height = 17,
                Stretch = Stretch.Uniform
            };
            WindowChrome.SetIsHitTestVisibleInChrome(sidebarToggle, true);
            DockPanel.SetDock(sidebarToggle, Dock.Top);
            sidebar.Children.Add(sidebarToggle);
            brand.Margin = new Thickness(3, 11, 0, 20);
            DockPanel.SetDock(brand, Dock.Top);
            sidebar.Children.Add(brand);

            var navigation = new StackPanel();
            AddNav(navigation, "启动器", "\uE80F", HomePage);
            AddNav(navigation, "插件", "\uEA86", PluginPage);
            AddNav(navigation, "抽卡分析", "\uE9D9", WishPage);
            AddNav(navigation, "游玩时长", null, PlayTimePage);
            AddNav(navigation, "工具箱", "\uEC7A", ToolboxPage);
            AddNav(sidebar, "设置", "\uE713", SettingsPage);
            DockPanel.SetDock(nav[SettingsPage], Dock.Bottom);
            sidebar.Children.Add(navigation);

            var workspace = new Grid();
            workspace.RowDefinitions.Add(new RowDefinition { Height = new GridLength(47) });
            workspace.RowDefinitions.Add(new RowDefinition());
            Grid.SetColumn(workspace, 1);
            shell.Children.Add(workspace);
            Grid.SetRowSpan(interiorBackdrop, 2);
            workspace.Children.Add(interiorBackdrop);
            Grid.SetRow(homeArtwork, 1);
            workspace.Children.Add(homeArtwork);

            var chrome = new Grid();
            var chromeButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            screenshotButton = Caption("打开当前游戏截图相册", "\uEB9F", (s, e) => Run(() => OpenScreenshotAlbum(game)));
            chromeButtons.Children.Add(screenshotButton);
            chromeButtons.Children.Add(Caption("最小化", "\uE921", (s, e) => WindowState = WindowState.Minimized));
            maximize = Caption("最大化", "\uE922", (s, e) =>
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            chromeButtons.Children.Add(maximize);
            chromeButtons.Children.Add(Caption("关闭", "\uE8BB", (s, e) => Close()));
            chrome.Children.Add(chromeButtons);
            workspace.Children.Add(chrome);
            Panel.SetZIndex(chrome, 3);
            StateChanged += (s, e) =>
            {
                string action = WindowState == WindowState.Maximized ? "还原" : "最大化";
                maximize.Content = Glyph(WindowState == WindowState.Maximized ? "\uE923" : "\uE922", 11, Muted);
                maximize.ToolTip = action;
                AutomationProperties.SetName(maximize, action);
            };
            Grid.SetRow(pageSlot, 1);
            workspace.Children.Add(pageSlot);
            Grid.SetRow(compactChooser, 1);
            workspace.Children.Add(compactChooser);
            workspace.Children.Add(CreateNotice());
            Content = WithModalShade(shell, this);
            PreviewKeyDown += HandleHomeShortcut;
            RefreshPalette();
            WatchSystemTheme();
            PrepareWindowEntrance();
            PrepareTray();
            WatchGameVersions();
            UpdateBrandIcon();
            SetSidebar(state.SidebarCollapsed, false);
            ApplyMinimalNavigation();
            PreparePlayTime();
            Closing += OnLauncherClosing;
            ShowPage(HomePage);
            if (state.LoadNotice != null) SetStatus(state.LoadNotice, true);
        }

        private void AddNav(Panel panel, string title, string glyph, int index)
        {
            var button = Action(title, glyph, (s, e) => ShowPage(index));
            if (index == PlayTimePage)
            {
                var clock = ClockIcon(16, null);
                clock.Margin = new Thickness(2, 0, 12, 0);
                clock.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
                button.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = {
                    clock, new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center }
                }};
            }
            var line = (StackPanel)button.Content;
            var mark = line.Children[0] as TextBlock;
            if (mark != null)
            {
                mark.Width = 20;
                mark.FontSize = 16;
                mark.TextAlignment = TextAlignment.Center;
            }
            navLabels.Add((TextBlock)line.Children[1]);
            line.Margin = new Thickness(13, 0, 0, 0);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.TabIndex = index + 1;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new Thickness(0);
            button.BorderThickness = new Thickness(0);
            button.Height = 47;
            button.Margin = new Thickness(0, 0, 0, 6);
            nav.Add(button);
            panel.Children.Add(button);
        }

        private Button Caption(string title, string glyph, RoutedEventHandler click)
        {
            var button = Action(title, null, click);
            button.Content = Glyph(glyph, 11, Muted);
            button.Width = 43;
            button.Height = 37;
            button.Margin = new Thickness(0, 3, 3, 0);
            button.Background = Transparent;
            button.BorderBrush = Transparent;
            button.ToolTip = title;
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }

        private void SetSidebar(bool collapsed, bool animate)
        {
            sidebarCollapsed = collapsed;
            sidebar.Margin = new Thickness(11, 0, 11, 13);
            string action = collapsed ? "展开侧边栏" : "折叠侧边栏";
            AutomationProperties.SetName(sidebarToggle, action);
            double before = sidebarColumn.ActualWidth;
            double after = collapsed ? 68 : 214;
            if (sidebarMotion != null) sidebarMotion.Stop();
            if (!animate || !SystemParameters.ClientAreaAnimation || before <= 0)
            {
                sidebarColumn.Width = new GridLength(after);
                DisplaySidebarText(collapsed ? 0 : 1, !collapsed);
                return;
            }
            double opacity = brandText.Opacity;
            DisplaySidebarText(opacity, true);
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
            sidebarMotion = timer;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            timer.Tick += (s, e) =>
            {
                double progress = Math.Min(1, watch.Elapsed.TotalMilliseconds / 300);
                double eased = (1 - Math.Cos(Math.PI * progress)) / 2;
                sidebarColumn.Width = new GridLength(before + (after - before) * eased);
                double textProgress = collapsed ? Math.Min(1, progress * 2) : Math.Max(0, (progress - .30) / .70);
                double textOpacity = opacity + ((collapsed ? 0 : 1) - opacity) * textProgress;
                DisplaySidebarText(textOpacity, progress < 1 || !collapsed);
                if (progress >= 1) timer.Stop();
            };
            timer.Start();
        }

        private void DisplaySidebarText(double opacity, bool visible)
        {
            var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            brandText.Opacity = opacity;
            brandText.Visibility = visibility;
            foreach (TextBlock label in navLabels)
            {
                label.Opacity = opacity;
                label.Visibility = visibility;
            }
        }

        private System.Windows.Threading.DispatcherTimer sidebarMotion;

        private void RenderHome()
        {
            Game current = game;
            bool ready = File.Exists(state.GamePath(current));
            bool usePlugin = state.UsePlugin(current);
            bool active = launches.ContainsKey(current);
            Brush accent = palette.Accent;
            bool onRight = state.LaunchAreaOnRight;
            var home = new DockPanel {
                Margin = new Thickness(18, 1, 18, 14 + state.GameIconSize + 22),
                LastChildFill = true
            };
            if (compactChooser.Content == null) compactChooser.Content = CreateCompactChooser();
            compactChooser.Visibility = Visibility.Visible;
            MoveGameIndicator(current, false);

            var hero = new Grid { ClipToBounds = true };
            if (palette.FollowWallpaper)
            {
                if (homeArtwork.Children.Count == 0 || displayedHero != palette.Wallpaper || heroMargin != home.Margin || heroOnRight != onRight)
                {
                    homeArtwork.Children.Clear();
                    homeArtwork.Margin = heroMargin = home.Margin;
                    displayedHero = palette.Wallpaper;
                    heroOnRight = onRight;
                    AddHeroWallpaper(homeArtwork, onRight);
                    homeArtwork.Children[0].Opacity = Math.Min(1, state.BackgroundTransparency / 31.0);
                }
            }
            else AddHeroWallpaper(hero, onRight);

            var alignment = onRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            var summary = new StackPanel {
                HorizontalAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(32, 0, 32, 28) };
            var version = GameVersionBadge(current, ColorOf("#FFFFFF"));
            if (version != null)
            {
                version.HorizontalAlignment = alignment;
                summary.Children.Add(version);
            }
            var english = Label(current.English, 12.5, ColorOf("#CDD5E5"));
            english.HorizontalAlignment = alignment;
            english.Margin = new Thickness(onRight ? 0 : 2, 0, onRight ? 2 : 0, 3);
            summary.Children.Add(english);
            var title = Label(current.IsRail ? "崩坏·星穹铁道" : current.Name, 39, ColorOf("#FFFFFF"), FontWeights.Normal);
            title.FontFamily = OriginalTypeface;
            TextOptions.SetTextFormattingMode(title, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(title, TextRenderingMode.Grayscale);
            title.HorizontalAlignment = alignment;
            summary.Children.Add(title);
            var availability = new StackPanel {
                Orientation = Orientation.Horizontal, HorizontalAlignment = alignment,
                Margin = new Thickness(onRight ? 0 : 2, 7, onRight ? 2 : 0, 18)
            };
            var dot = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4),
                Background = ready ? ColorOf("#E5E9FC") : ColorOf("#FFD17D"), VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(onRight ? 8 : 0, 0, onRight ? 0 : 8, 0) };
            var launchState = Label(active ? launches[current].Phase :
                ready ? (usePlugin ? "插件启动已启用" : "可启动") : "尚未配置游戏路径", 13, ColorOf("#D0DBEF"));
            availability.Children.Add(launchState);
            availability.Children.Insert(onRight ? 1 : 0, dot);
            summary.Children.Add(availability);

            var launch = Action(active ? launches[current].Phase : ready ? "开始游戏" : "配置游戏路径",
                ready ? "\uE768" : "\uE713", (s, e) => StartSelectedGame());
            launch.IsEnabled = !active;
            launch.Background = accent;
            launch.BorderBrush = accent;
            launch.Foreground = palette.OnAccent;
            launch.FontWeight = FontWeights.SemiBold;
            launch.FontSize = 15;
            launch.Width = 168;
            launch.Height = 48;
            launch.HorizontalAlignment = alignment;
            if (onRight)
            {
                var content = (StackPanel)launch.Content;
                var icon = (FrameworkElement)content.Children[0];
                content.Children.RemoveAt(0);
                icon.Margin = new Thickness(10, 0, 0, 0);
                content.Children.Add(icon);
            }
            var launchRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = alignment };
            homePlayTime = null;
            launchRow.Children.Add(launch);
            if (state.ShowHomePlayTime(current))
            {
                var time = CreateHomePlayTime(current);
                time.Margin = onRight ? new Thickness(0, 0, 9, 0) : new Thickness(9, 0, 0, 0);
                launchRow.Children.Insert(onRight ? 0 : 1, time);
            }
            summary.Children.Add(launchRow);
            hero.Children.Add(summary);
            home.Children.Add(hero);
            pageSlot.Content = home;
        }

        private void StartSelectedGame()
        {
            if (page != HomePage || navigationTarget != HomePage || transitioning || launches.ContainsKey(game)) return;
            if (!File.Exists(state.GamePath(game))) { ShowPage(SettingsPage); return; }
            Run(() => LaunchGame(game, state.UsePlugin(game)));
        }

        private void SelectGame(Game entry)
        {
            if (page != HomePage || navigationTarget != HomePage || entry == (requestedHomeGame ?? game)) return;
            bool waiting = requestedHomeGame != null;
            requestedHomeGame = entry;
            if (waiting) return;
            TransitionPage(() =>
            {
                Game selected = requestedHomeGame;
                requestedHomeGame = null;
                if (page != HomePage || navigationTarget != HomePage || selected == null || selected == game) return;
                state.Select(selected);
                var finishArtwork = CaptureHomeArtwork();
                game = selected;
                themedWallpaper = null;
                RefreshPalette();
                MoveGameIndicator(game, true);
                RenderHome();
                finishArtwork();
            }, true);
        }

        private FrameworkElement CreateCompactChooser()
        {
            var icons = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < Game.All.Length; i++)
            {
                var icon = CreateGameSelectorIcon(Game.All[i]);
                icon.Margin = new Thickness(i == 0 ? 0 : state.GameIconSpacing, 0, 0, 0);
                icons.Children.Add(icon);
            }
            gameIndicatorMotion = new TranslateTransform();
            indicatedGame = null;
            var track = new Grid { Height = 10, IsHitTestVisible = false };
            track.Children.Add(new Border {
                Width = 18, Height = 3, HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(1.5),
                Background = palette.Accent, RenderTransform = gameIndicatorMotion
            });
            var chooser = new StackPanel();
            chooser.Children.Add(icons);
            chooser.Children.Add(track);
            return chooser;
        }

        private void MoveGameIndicator(Game entry, bool animate)
        {
            if (gameIndicatorMotion == null || indicatedGame == entry) return;
            double destination = (state.GameIconSize - 18) / 2.0 +
                Array.IndexOf(Game.All, entry) * (state.GameIconSize + state.GameIconSpacing);
            double origin = gameIndicatorMotion.X;
            gameIndicatorMotion.BeginAnimation(TranslateTransform.XProperty, null);
            if (animate && indicatedGame != null && transitioning && SystemParameters.ClientAreaAnimation)
            {
                gameIndicatorMotion.X = destination;
                gameIndicatorMotion.BeginAnimation(TranslateTransform.XProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(origin, destination,
                        TimeSpan.FromMilliseconds(state.TransitionMilliseconds * .6)) {
                            FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop
                    });
            }
            else gameIndicatorMotion.X = destination;
            indicatedGame = entry;
        }

        private Button GameTab(Game target, string title, RoutedEventHandler click)
        {
            title = target.IsRail ? "崩坏·星穹铁道" : "原神";
            var button = Action(title, null, click);
            var tile = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tile.Children.Add(new Image { Source = GameIcon(target), Width = 23, Height = 23, Margin = new Thickness(0, 0, 8, 0) });
            var label = Label(title, 14, Ink, FontWeights.SemiBold);
            label.ClearValue(TextBlock.ForegroundProperty);
            tile.Children.Add(label);
            button.Content = tile;
            button.MinHeight = 41;
            button.Margin = new Thickness(0, 0, 8, 0);
            return button;
        }

        private Button CreateGameSelectorIcon(Game entry)
        {
            bool selected = entry == game;
            Brush accent = selected ? palette.Accent : Muted;
            var button = Action(entry.Name, null, (s, e) => SelectGame(entry));
            button.MouseDoubleClick += (s, e) =>
            {
                if (e.ChangedButton != MouseButton.Left || navigationTarget != HomePage) return;
                e.Handled = true;
                pluginTab = entry.ShortName;
                pluginQuery = "";
                ShowPage(PluginPage);
            };
            button.Height = state.GameIconSize;
            button.Background = selected ? palette.Selection : palette.Surface;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ImageSource icon = GameIcon(entry);
            button.Width = button.Height;
            button.Padding = new Thickness(0);
            button.BorderThickness = new Thickness(0);
            button.VerticalContentAlignment = VerticalAlignment.Stretch;
            var tile = new Border { CornerRadius = new CornerRadius(8),
                Background = icon == null ? button.Background : new ImageBrush(icon) { Stretch = Stretch.Uniform } };
            if (icon == null) tile.Child = Glyph(entry.IsRail ? "\uE7C0" : "\uE707", 20, accent);
            button.Content = tile;
            var tooltip = new ToolTip { Content = entry.Name, PlacementTarget = button, Placement = PlacementMode.Custom,
                Background = palette.Surface, Foreground = Ink, BorderBrush = Line, Padding = new Thickness(9, 5, 9, 5) };
            tooltip.CustomPopupPlacementCallback = (popup, target, offset) => new[] {
                new CustomPopupPlacement(new Point((target.Width - popup.Width) / 2, -popup.Height - 7), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(new Point((target.Width - popup.Width) / 2, target.Height + 7), PopupPrimaryAxis.Horizontal)
            };
            button.ToolTip = tooltip;
            ToolTipService.SetInitialShowDelay(button, 350);
            return button;
        }

        private FrameworkElement CreateGamePathSettings()
        {
            var gamePaths = new StackPanel();
            gamePaths.Children.Add(SectionTitle("路径设置", "\uE8B7", 17));
            var inputs = new Dictionary<Game, TextBox>();
            foreach (Game entry in Game.All)
            {
                var field = new StackPanel { Margin = new Thickness(0, 15, 0, 0) };
                var name = new StackPanel { Orientation = Orientation.Horizontal };
                name.Children.Add(new Image { Source = GameIcon(entry), Width = 22, Height = 22,
                    Margin = new Thickness(0, 0, 8, 0) });
                name.Children.Add(Label(entry.Name, 14, Ink, FontWeights.SemiBold));
                field.Children.Add(name);
                var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
                var input = new TextBox { Text = state.GamePath(entry), MinHeight = 38 };
                AutomationProperties.SetName(input, entry.Name + "路径");
                inputs.Add(entry, input);
                var browse = Action("浏览", "\uE8B7", (s, e) =>
                {
                    var picker = new OpenFileDialog { Title = "选择" + entry.Name + "的程序",
                        Filter = entry.Name + "|" + entry.ExeFilter, CheckFileExists = true };
                    if (File.Exists(input.Text)) picker.InitialDirectory = System.IO.Path.GetDirectoryName(input.Text);
                    if (ShowFileDialog(picker) == true) input.Text = picker.FileName;
                });
                browse.Margin = new Thickness(9, 0, 0, 0);
                DockPanel.SetDock(browse, Dock.Right);
                row.Children.Add(browse);
                row.Children.Add(input);
                field.Children.Add(row);
                var names = Label(entry.ExeFilter.Replace(";", "  /  "), 11, Muted);
                names.Margin = new Thickness(0, 8, 0, 0);
                field.Children.Add(names);
                gamePaths.Children.Add(field);
            }
            var save = Action("保存游戏路径", "\uE74E", (s, e) => Run(() =>
            {
                state.SetPaths(inputs[Game.Genshin].Text, inputs[Game.Rail].Text);
                foreach (Game entry in Game.All) inputs[entry].Text = state.GamePath(entry);
                RefreshGameVersions();
                SetStatus("游戏路径已保存。");
            }));
            Emphasize(save);
            save.HorizontalAlignment = HorizontalAlignment.Left;
            save.Margin = new Thickness(0, 14, 0, 0);
            gamePaths.Children.Add(save);
            return PanelBox(gamePaths, 17);
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) { SetStatus(ex.Message, true); }
        }

        private static Brush ColorOf(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private static TextBlock Label(string text, double size, Brush color, FontWeight? weight = null)
        {
            return new TextBlock { Text = text, FontSize = size >= 11 && size <= 12.5 ? 13 : size, Foreground = color,
                FontWeight = weight ?? FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        }

        private FrameworkElement SectionTitle(string title, string glyph, double size, FontWeight? weight = null)
        {
            if (size >= 24) { size = 28; weight = FontWeights.SemiBold; }
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = glyph == null ? (FrameworkElement)ClockIcon(22, palette.Accent) :
                Glyph(glyph, size < 20 ? 17 : 22, size < 20 ? Muted : Ink);
            icon.Margin = new Thickness(0, 0, size < 20 ? 8 : 11, 0);
            row.Children.Add(icon);
            row.Children.Add(Label(title, size, Ink, weight ?? FontWeights.SemiBold));
            return row;
        }

        private static System.Windows.Shapes.Path ClockIcon(double size, Brush brush)
        {
            return new System.Windows.Shapes.Path { Width = size, Height = size, Stretch = Stretch.Uniform,
                Stroke = brush, StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse("M 9,1 A 8,8 0 1 1 8.99,1 Z M 9,4.5 L 9,9 12,11") };
        }

        private static TextBlock Glyph(string glyph, double size, Brush color = null)
        {
            return new TextBlock { Text = glyph, FontSize = size, Foreground = color,
                FontFamily = new FontFamily("Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center };
        }

        private static Button Action(string text, string glyph, RoutedEventHandler click)
        {
            var button = new Button { MinHeight = 34 };
            AutomationProperties.SetName(button, text);
            if (glyph == null) button.Content = text;
            else button.Content = NavigationContent(text, glyph);
            button.Click += click;
            return button;
        }

        private static StackPanel NavigationContent(string text, string glyph)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Glyph(glyph, 14);
            icon.ClearValue(TextBlock.ForegroundProperty);
            icon.Margin = new Thickness(0, 0, 10, 0);
            row.Children.Add(icon);
            row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return row;
        }

        private static CheckBox Switch(bool active, string label, Brush color)
        {
            var toggle = new CheckBox { Style = (Style)Application.Current.FindResource("Switch"),
                IsChecked = active, Foreground = color, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(toggle, label);
            return toggle;
        }

        private void Emphasize(Button button)
        {
            button.SetResourceReference(Control.BackgroundProperty, "WallpaperAccent");
            button.SetResourceReference(Control.ForegroundProperty, "ThemeOnAccent");
            button.SetResourceReference(Control.BorderBrushProperty, "WallpaperAccent");
            button.FontWeight = FontWeights.SemiBold;
        }

        private Border PanelBox(UIElement child, double padding)
        {
            var border = new Border { BorderBrush = Line,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(padding == 17 ? 20 : padding), Child = child };
            border.Background = glassPanel;
            return border;
        }

        private static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }
    }
}
