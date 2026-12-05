using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private string settingsSection = "theme";

        private sealed class SettingsSection
        {
            public string Key;
            public string Title;
            public Button Link;
            public Border Indicator;
            public ContentControl Slot;
            public Func<FrameworkElement> Build;
            public double Top;
        }

        private static bool IsMinimalPage(int index)
        {
            return index == HomePage || index == PluginPage || index == SettingsPage;
        }

        private void ApplyMinimalNavigation()
        {
            for (int i = 0; i < nav.Count; i++)
                nav[i].Visibility = !minimalMode || IsMinimalPage(i) ? Visibility.Visible : Visibility.Collapsed;
            screenshotButton.Visibility = minimalMode ? Visibility.Collapsed : Visibility.Visible;
        }

        private void RenderSettings()
        {
            var layout = new DockPanel { Margin = InteriorPageMargin };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 22) };
            var search = new TextBox();
            AutomationProperties.SetName(search, "搜索设置");
            var searchField = SearchField(search, "搜索设置");
            searchField.Width = 248;
            DockPanel.SetDock(searchField, Dock.Right);
            header.Children.Add(searchField);
            header.Children.Add(SectionTitle("设置", "\uE713", 29, FontWeights.Bold));
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);
            var columns = new Grid();
            var navWidth = new ColumnDefinition { Width = new GridLength(197) };
            columns.ColumnDefinitions.Add(navWidth);
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.SizeChanged += (s, e) =>
            {
                navWidth.Width = new GridLength(e.NewSize.Width < 700 ? 162 : 197);
                searchField.Width = e.NewSize.Width < 700 ? 216 : 248;
            };
            layout.Children.Add(columns);

            var links = new StackPanel { Margin = new Thickness(0, 0, 9, 10) };
            var list = WishScroll(links);
            var rail = new Border { Child = list, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(0, 1, 9, 0) };
            columns.Children.Add(rail);
            var sections = new StackPanel { Margin = new Thickness(0, 0, 9, 0) };
            var tail = new Border();
            var scroll = WishScroll(sections);
            scroll.Margin = new Thickness(17, 0, 0, 0);
            Grid.SetColumn(scroll, 1);
            columns.Children.Add(scroll);
            var entries = new List<SettingsSection>();
            var clock = new Stopwatch();
            SettingsSection active = null, destination = null, anchorAfterLayout = null;
            double origin = 0;
            int duration = 0;
            double anchorPosition = 0;
            bool pending = false;
            int jumpGeneration = 0;
            bool rendering = false, idlePending = false, touching = false, manipulating = false, positionsDirty = true, layoutReady = false;
            TimeSpan lastFrame = TimeSpan.MinValue;

            Func<SettingsSection, double> top = entry => entry.Top;
            Action positions = () =>
            {
                if (!positionsDirty) return;
                positionsDirty = false;
                foreach (var entry in entries) entry.Top = entry.Slot.TranslatePoint(new Point(), sections).Y;
            };
            Action<SettingsSection> paint = entry =>
            {
                if (entry == active) return;
                active = entry;
                settingsSection = entry.Key;
                foreach (var item in entries)
                {
                    bool selected = item == entry;
                    item.Link.Background = selected ? palette.Selection : Transparent;
                    item.Link.Foreground = selected ? Ink : Muted;
                    item.Indicator.Visibility = selected ? Visibility.Visible : Visibility.Hidden;
                    AutomationProperties.SetItemStatus(item.Link, selected ? "当前分区" : "");
                }
                double linkTop = entry.Link.TranslatePoint(new Point(), links).Y;
                if (linkTop < list.VerticalOffset) list.ScrollToVerticalOffset(linkTop);
                else if (linkTop + entry.Link.ActualHeight > list.VerticalOffset + list.ViewportHeight)
                    list.ScrollToVerticalOffset(linkTop + entry.Link.ActualHeight - list.ViewportHeight);
            };
            Func<SettingsSection> current = () =>
            {
                var entry = entries[0];
                foreach (var candidate in entries)
                {
                    if (top(candidate) > scroll.VerticalOffset + 22) break;
                    entry = candidate;
                }
                return entry;
            };
            Action sizeTail = () =>
            {
                double height = Math.Max(0, scroll.ViewportHeight - entries[entries.Count - 1].Slot.ActualHeight);
                if (!double.IsInfinity(height) && Math.Abs(tail.Height - height) > 1) tail.Height = height;
            };
            Action<SettingsSection> hydrate = entry =>
            {
                var factory = entry.Build;
                if (factory == null) return;
                entry.Build = null;
                try
                {
                    var card = factory();
                    card.Margin = new Thickness(0);
                    entry.Slot.Content = card;
                }
                catch (Exception error) { entry.Slot.Content = WishEmpty("无法打开设置", error.Message); }
                entry.Slot.MinHeight = 0;
            };
            Action queueVisible = null, queueIdle = null;
            EventHandler renderFrame = null;
            queueVisible = () =>
            {
                if (pending || anchorAfterLayout != null || destination != null || touching || !layout.IsLoaded) return;
                pending = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    pending = false;
                    if (destination != null || touching || !layout.IsLoaded || pageSlot.Content != layout) return;
                    double offset = scroll.VerticalOffset;
                    double end = offset + scroll.ViewportHeight + 45;
                    var anchor = current();
                    foreach (var entry in entries)
                    {
                        double start = top(entry);
                        if (start > end) break;
                        if (entry.Build == null || start + entry.Slot.ActualHeight <= offset) continue;
                        anchorAfterLayout = anchor;
                        anchorPosition = offset - top(anchor);
                        hydrate(entry);
                        return;
                    }
                    queueIdle();
                }));
            };
            queueIdle = () =>
            {
                if (idlePending || touching || destination != null || anchorAfterLayout != null) return;
                idlePending = true;
                Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
                {
                    idlePending = false;
                    if (touching || destination != null || anchorAfterLayout != null || !layout.IsLoaded || pageSlot.Content != layout) return;
                    foreach (var entry in entries)
                    {
                        if (entry.Build == null) continue;
                        var anchor = current();
                        anchorAfterLayout = anchor;
                        anchorPosition = scroll.VerticalOffset - top(anchor);
                        hydrate(entry);
                        return;
                    }
                }));
            };
            Action stop = () =>
            {
                if (rendering) CompositionTarget.Rendering -= renderFrame;
                rendering = false;
                destination = null;
                anchorAfterLayout = null;
                jumpGeneration++;
            };
            Action finishJump = () =>
            {
                if (rendering) CompositionTarget.Rendering -= renderFrame;
                rendering = false;
                var entry = destination;
                int generation = jumpGeneration;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (!layout.IsLoaded || generation != jumpGeneration) return;
                    scroll.ScrollToVerticalOffset(top(entry));
                    stop();
                    queueVisible();
                }));
            };
            renderFrame = (s, e) =>
            {
                var frame = (RenderingEventArgs)e;
                if (frame.RenderingTime == lastFrame || destination == null) return;
                lastFrame = frame.RenderingTime;
                double progress = Math.Min(1, clock.Elapsed.TotalMilliseconds / duration);
                double eased = 1 - Math.Pow(1 - progress, 3);
                scroll.ScrollToVerticalOffset(origin + (top(destination) - origin) * eased);
                if (progress < 1) return;
                finishJump();
            };
            Action<SettingsSection, bool> jump = (entry, animate) =>
            {
                stop();
                paint(entry);
                destination = entry;
                int generation = jumpGeneration;
                // Build at the destination before scrolling, then wait for the normal layout pass.
                hydrate(entry);
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    if (!layout.IsLoaded || generation != jumpGeneration) return;
                    positions();
                    sizeTail();
                    origin = scroll.VerticalOffset;
                    duration = animate && SystemParameters.ClientAreaAnimation ? Math.Min(360, state.TransitionMilliseconds) : 0;
                    if (duration > 0 && Math.Abs(top(entry) - origin) > 1)
                    {
                        clock.Restart();
                        lastFrame = TimeSpan.MinValue;
                        rendering = true;
                        CompositionTarget.Rendering += renderFrame;
                    }
                    else finishJump();
                }));
            };
            sections.LayoutUpdated += (s, e) =>
            {
                positions();
                if (anchorAfterLayout == null) return;
                var anchor = anchorAfterLayout;
                anchorAfterLayout = null;
                scroll.ScrollToVerticalOffset(top(anchor) + anchorPosition);
                queueVisible();
            };
            scroll.ScrollChanged += (s, e) =>
            {
                if (!layoutReady) return;
                sizeTail();
                if (destination != null || anchorAfterLayout != null) return;
                paint(current());
                queueVisible();
            };
            scroll.PreviewMouseWheel += (s, e) => stop();
            scroll.PreviewMouseDown += (s, e) => stop();
            scroll.PreviewTouchDown += (s, e) => { touching = true; stop(); };
            scroll.PreviewTouchUp += (s, e) => { touching = manipulating; if (!touching) queueVisible(); };
            scroll.ManipulationStarting += (s, e) => { manipulating = true; touching = true; stop(); };
            scroll.ManipulationCompleted += (s, e) => { manipulating = false; touching = false; queueVisible(); };
            sections.SizeChanged += (s, e) => positionsDirty = true;
            scroll.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.PageDown || e.Key == Key.PageUp || e.Key == Key.Home ||
                    e.Key == Key.End || e.Key == Key.Up || e.Key == Key.Down) stop();
            };
            layout.Unloaded += (s, e) => stop();

            Action<string> group = title =>
            {
                var label = Label(title, 12, Muted, FontWeights.SemiBold);
                label.Margin = new Thickness(13, links.Children.Count == 0 ? 4 : 17, 0, 7);
                links.Children.Add(label);
            };
            Action<string, string, string, double, Func<FrameworkElement>> add = (key, title, icon, height, factory) =>
            {
                var entry = new SettingsSection { Key = key, Title = title, Build = factory };
                var button = Action(title, null, (s, e) => jump(entry, true));
                button.MinHeight = 47;
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.Padding = new Thickness(0);
                button.BorderThickness = new Thickness(0);
                button.Margin = new Thickness(0, 0, 0, 6);
                button.Background = Transparent;
                button.Foreground = Muted;
                var label = NavigationContent(title, icon);
                label.Margin = new Thickness(15, 0, 7, 0);
                var indicator = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5),
                    Background = palette.Accent, HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0),
                    IsHitTestVisible = false, Visibility = Visibility.Hidden };
                var tile = new Grid();
                tile.Children.Add(label);
                tile.Children.Add(indicator);
                button.Content = tile;
                entry.Link = button;
                entry.Indicator = indicator;
                entry.Slot = new ContentControl { MinHeight = height, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(0, 0, 0, 13),
                    Content = PanelBox(SectionTitle(title, icon, 16), 17) };
                entry.Slot.SizeChanged += (s, e) => positionsDirty = true;
                entries.Add(entry);
                links.Children.Add(button);
                sections.Children.Add(entry.Slot);
            };
            if (!minimalMode)
            {
                group("外观");
                add("theme", "主题与透明度", "\uE790", 468, () => SettingsCards(CreateThemeSettings(), CreateTransparencySettings()));
                add("text", "文字显示", "\uE8D2", 240, CreateTextClaritySettings);
                add("home", "首页布局", "\uE80F", 225, CreateHomeLayoutSettings);
                add("wallpaper", "游戏背景", "\uEB9F", 176, CreateWallpaperSettings);
                add("icon", "启动器图标", "\uE91B", 145, CreateAppearanceSettings);
                add("motion", "页面过渡", "\uE8A7", 146, CreateMotionSettings);
            }
            group("游戏");
            add("paths", "路径设置", "\uE838", 267, CreateGamePathSettings);
            group("启动器");
            if (minimalMode) add("text", "文字显示", "\uE8D2", 240, CreateTextClaritySettings);
            add("launch", "启动与托盘", "\uE7E8", 138, CreateLaunchSettings);
            if (!minimalMode) add("keys", "快捷键", "\uE765", 410, CreateShortcutSettings);
            add("performance", "性能", "\uE9D9", 135, CreatePerformanceSettings);
            if (!minimalMode) add("version", "版本与帮助", "\uE946", 340, CreateReleaseSettings);

            var results = new StackPanel();
            var flyout = new Border { Width = searchField.Width, Padding = new Thickness(5),
                BorderBrush = Line,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Child = new ScrollViewer { Content = results, MaxHeight = 340,
                    PanningMode = PanningMode.VerticalOnly, FocusVisualStyle = null,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } };
            flyout.SetResourceReference(Border.BackgroundProperty, "ThemeFlyout");
            var popup = new Popup { PlacementTarget = searchField, Placement = PlacementMode.Bottom,
                VerticalOffset = 6, AllowsTransparency = true, StaysOpen = false,
                PopupAnimation = PopupAnimation.Fade, Child = flyout };
            var matches = new List<SettingsSection>();
            var keywords = new Dictionary<string, string> {
                { "theme", "深色 浅色 系统 自定义 颜色 透明度 背景 板块 磨砂" },
                { "text", "字体 文字 清晰 正文 抗锯齿 毛刺 显示" },
                { "home", "选择器 布局 图标 大小 间距 启动区 左右" },
                { "wallpaper", "原神 星铁 崩坏 背景 壁纸 图片" },
                { "icon", "启动器 图标 裁切" }, { "motion", "动画 过渡 时长 速度" },
                { "paths", "原神 星铁 崩坏 游戏 路径 目录 exe" },
                { "launch", "开机 自启动 关闭 最小化 托盘 提示" },
                { "keys", "键盘 快捷键 按键 游戏 页面 切换" },
                { "performance", "内存 极简 模式 性能 重启" },
                { "version", "版本 更新 公告 帮助 使用 文档" }
            };
            Action<SettingsSection> openResult = entry =>
            {
                popup.IsOpen = false;
                search.Clear();
                jump(entry, true);
                entry.Link.Focus();
            };
            Action searchSettings = () =>
            {
                results.Children.Clear();
                matches.Clear();
                string query = search.Text.Trim();
                if (query.Length == 0) { popup.IsOpen = false; return; }
                foreach (var entry in entries)
                {
                    string terms;
                    keywords.TryGetValue(entry.Key, out terms);
                    if ((entry.Title + " " + terms).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                    matches.Add(entry);
                    var result = Action(entry.Title, null, (s, e) => openResult(entry));
                    result.HorizontalContentAlignment = HorizontalAlignment.Left;
                    result.MinHeight = 38;
                    result.Background = Transparent;
                    result.BorderThickness = new Thickness(0);
                    result.Margin = new Thickness(0, 1, 0, 1);
                    results.Children.Add(result);
                }
                if (matches.Count == 0)
                {
                    var empty = Label("没有找到匹配的设置", 13, Muted);
                    empty.Margin = new Thickness(12);
                    results.Children.Add(empty);
                }
                flyout.Width = searchField.ActualWidth > 0 ? searchField.ActualWidth : searchField.Width;
                popup.IsOpen = layout.IsLoaded;
            };
            search.TextChanged += (s, e) => searchSettings();
            search.GotKeyboardFocus += (s, e) => searchSettings();
            search.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
                else if (e.Key == Key.Enter && matches.Count > 0)
                { openResult(matches[0]); e.Handled = true; }
                else if (e.Key == Key.Down && matches.Count > 0)
                { ((Button)results.Children[0]).Focus(); e.Handled = true; }
            };
            search.LostKeyboardFocus += (s, e) => Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!search.IsKeyboardFocusWithin && !flyout.IsKeyboardFocusWithin) popup.IsOpen = false;
            }));
            layout.Unloaded += (s, e) => popup.IsOpen = false;
            tail.Height = 0;
            sections.Children.Add(tail);
            var initial = entries.Find(entry => entry.Key == settingsSection) ?? entries[0];
            layout.Loaded += (s, e) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (layout.IsLoaded && pageSlot.Content == layout)
                {
                    positions();
                    layoutReady = true;
                    jump(initial, false);
                }
            }));
            pageSlot.Content = layout;
        }

        private static FrameworkElement SettingsCards(params FrameworkElement[] cards)
        {
            var stack = new StackPanel();
            foreach (var card in cards) stack.Children.Add(card);
            return stack;
        }

        private FrameworkElement CreatePerformanceSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("性能", "\uE9D9", 16));
            var toggle = Switch(state.MinimalMode, "极简模式", palette.Accent);
            AutomationProperties.SetHelpText(toggle, "仅加载启动器、插件和必要设置，后台游玩计时继续运行。");
            content.Children.Add(HomeSettingsRow("极简模式", toggle));
            var description = Label("极简模式仅加载启动器、插件和必要设置，原神和星铁继续在后台独立计时。", 12, Muted);
            description.TextWrapping = TextWrapping.Wrap;
            description.Margin = new Thickness(0, 8, 0, 0);
            content.Children.Add(description);

            var pending = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
            var restart = Action("立即重启", null, (s, e) => RestartLauncher());
            DockPanel.SetDock(restart, Dock.Right);
            pending.Children.Add(restart);
            pending.Children.Add(Label("重启后生效", 13, Ink, FontWeights.SemiBold));
            content.Children.Add(pending);
            Action refresh = () =>
            {
                toggle.IsChecked = state.MinimalMode;
                pending.Visibility = state.MinimalMode == minimalMode ? Visibility.Collapsed : Visibility.Visible;
            };
            refresh();
            toggle.Click += (s, e) =>
            {
                Run(() => state.SetMinimalMode(toggle.IsChecked == true));
                refresh();
                if (state.MinimalMode == minimalMode) return;
                string message = state.MinimalMode ? "重新启动启动器后生效，并继续记录两款游戏的游玩时长。" :
                    "重新启动启动器后恢复全部功能。";
                if (ConfirmLauncherDialog(this, state.MinimalMode ? "开启极简模式" : "关闭极简模式",
                    message, "立即重启", "稍后重启")) RestartLauncher();
            };
            return PanelBox(content, 17);
        }

        private void RestartLauncher()
        {
            restartRequested = true;
            exitRequested = true;
            Close();
        }
    }
}
