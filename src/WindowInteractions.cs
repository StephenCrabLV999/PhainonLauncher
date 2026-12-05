using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private const int HomePage = 0, PluginPage = 1, WishPage = 2, PlayTimePage = 3, ToolboxPage = 4, SettingsPage = 5;
        private static readonly Thickness InteriorPageMargin = new Thickness(24, 24, 24, 20);
        private bool transitioning;
        private bool toolboxDetailOpen;
        private bool closingAnimation;
        private bool canClose;
        private int navigationTarget = -1;
        private double navIndicatorTarget = double.NaN;
        private Action pendingPage;
        private bool pendingSync;
        private Border notice;
        private TextBlock noticeText;
        private DispatcherTimer noticeTimer;

        private void PrepareWindowEntrance()
        {
            SourceInitialized += (sender, args) =>
            {
                InitializeNativeWindow();
                if (SystemParameters.ClientAreaAnimation) BeginNativeFade(0);
            };
            EventHandler ready = null;
            ready = (sender, args) =>
            {
                ContentRendered -= ready;
                if (nativeFadeActive && !closingAnimation) AnimateNativeWindow(false, () =>
                {
                    EndNativeFade();
                    QueueStartupNotices();
                });
                else QueueStartupNotices();
            };
            ContentRendered += ready;
        }

        private void OnLauncherClosing(object sender, CancelEventArgs args)
        {
            if (canClose) return;
            if (closingAnimation || confirmingClose)
            {
                args.Cancel = true;
                return;
            }
            if (!exitRequested)
            {
                bool remember = false;
                string choice = state.CloseBehavior;
                if (choice == "Ask") choice = AskCloseBehavior(out remember);
                if (choice == null) { args.Cancel = true; return; }
                if (remember) Run(() => state.SetCloseBehavior(choice));
                if (choice == "Tray")
                {
                    args.Cancel = true;
                    MinimizeToTray();
                    return;
                }
            }
            exitRequested = false;
            if (pluginEdits.Count > 0 && !ConfirmLauncherDialog(this, "退出启动器", "插件设置有未保存的修改，退出后将丢弃这些修改。", "仍然退出"))
            {
                restartRequested = false;
                args.Cancel = true;
                return;
            }
            if (restartRequested)
            {
                try
                {
                    playTime.Poll(state);
                    playTime.Save();
                }
                catch (Exception error)
                {
                    restartRequested = false;
                    args.Cancel = true;
                    SetStatus("无法保存游玩时长，已暂停重启。 " + error.Message, true);
                    return;
                }
            }
            if (!IsLoaded || WindowState == WindowState.Minimized || !SystemParameters.ClientAreaAnimation) return;

            args.Cancel = true;
            closingAnimation = true;
            IsHitTestVisible = false;
            if (!nativeFadeActive && !BeginNativeFade(255))
            {
                canClose = true;
                args.Cancel = false;
                return;
            }
            AnimateNativeWindow(true, () => { canClose = true; Close(); });
        }

        private void ShowPage(int index)
        {
            if (minimalMode && !IsMinimalPage(index)) return;
            if (!transitioning && page == index && !toolboxDetailOpen) return;
            if (index != HomePage) requestedHomeGame = null;
            bool fadeIndicator = navigationTarget == SettingsPage || index == SettingsPage;
            navigationTarget = index;
            PaintNavigation();
            PositionNavigationIndicator(true, fadeIndicator);
            TransitionPage(() =>
            {
                if (page == index && !toolboxDetailOpen) return;
                if (index != HomePage)
                {
                    compactChooser.Visibility = Visibility.Collapsed;
                    compactChooser.Content = null;
                    gameIndicatorMotion = null;
                    homePlayTime = null;
                }
                if (index != PlayTimePage) updatePlayPage = null;
                page = index;
                RefreshPalette();
                if (index == HomePage) RenderHome();
                else if (index == PluginPage) RenderPlugin();
                else if (index == WishPage) RenderWishAnalysis();
                else if (index == PlayTimePage) RenderPlayTime();
                else if (index == ToolboxPage) RenderToolbox();
                else RenderSettings();
                toolboxDetailOpen = false;
            });
        }

        private void PositionNavigationIndicator(bool animate = false, bool fade = false)
        {
            if (navigationTarget < 0 || !IsLoaded || nav[navigationTarget].Visibility != Visibility.Visible ||
                nav[navigationTarget].ActualHeight <= 0) return;
            var item = nav[navigationTarget];
            double destination = item.TranslatePoint(new Point(0, (item.ActualHeight - navIndicator.Height) / 2),
                (UIElement)navIndicator.Parent).Y;
            if (Math.Abs(destination - navIndicatorTarget) < .1) return;
            double origin = navIndicatorMotion.Y;
            double opacity = navIndicator.Opacity;
            int milliseconds = state.TransitionMilliseconds;
            bool move = animate && navIndicator.IsVisible && SystemParameters.ClientAreaAnimation && milliseconds > 0;
            navIndicatorTarget = destination;
            navIndicator.Visibility = Visibility.Visible;
            navIndicatorMotion.BeginAnimation(TranslateTransform.YProperty, null);
            navIndicator.BeginAnimation(OpacityProperty, null);
            if (!move)
            {
                navIndicatorMotion.Y = destination;
                navIndicator.Opacity = 1;
                return;
            }
            navIndicatorMotion.Y = origin;
            navIndicator.Opacity = opacity;
            var duration = TimeSpan.FromMilliseconds(milliseconds);
            if (fade)
            {
                var midpoint = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds * .45));
                var position = new DoubleAnimationUsingKeyFrames { Duration = duration };
                position.KeyFrames.Add(new DiscreteDoubleKeyFrame(destination, midpoint));
                var fadeThrough = new DoubleAnimationUsingKeyFrames { Duration = duration };
                fadeThrough.KeyFrames.Add(new LinearDoubleKeyFrame(0, midpoint));
                fadeThrough.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(duration)));
                navIndicatorMotion.BeginAnimation(TranslateTransform.YProperty, position);
                navIndicator.BeginAnimation(OpacityProperty, fadeThrough);
            }
            else
            {
                navIndicatorMotion.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(origin, destination, duration));
                if (opacity < 1) navIndicator.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, 1, duration));
            }
        }

        private void TransitionPage(Action render, bool keepGameChooser = false)
        {
            if (transitioning)
            {
                pendingPage = render;
                pendingSync = keepGameChooser;
                return;
            }
            int milliseconds = state.TransitionMilliseconds;
            if (!IsLoaded || page < 0 || milliseconds == 0 || !SystemParameters.ClientAreaAnimation)
            {
                Run(render);
                return;
            }

            transitioning = true;
            pageSlot.IsHitTestVisible = false;
            if (!keepGameChooser) compactChooser.IsHitTestVisible = false;
            var layers = keepGameChooser ? new UIElement[] { pageSlot }
                : new UIElement[] { pageSlot, compactChooser };
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(milliseconds * .40)) {
                EasingFunction = ease
            };
            AnimationClock outgoing = fadeOut.CreateClock();
            outgoing.Completed += (s, e) =>
            {
                if (closingAnimation) return;
                foreach (var layer in layers)
                {
                    layer.Opacity = 0;
                    layer.ApplyAnimationClock(OpacityProperty, null);
                }
                Run(render);
                var movement = new TranslateTransform(0, 12);
                pageSlot.RenderTransform = movement;
                var duration = TimeSpan.FromMilliseconds(milliseconds * .60);
                var fadeIn = new DoubleAnimation(0, 1, duration) { EasingFunction = ease };
                AnimationClock incoming = fadeIn.CreateClock();
                incoming.Completed += (sender, args) =>
                {
                    foreach (var layer in layers)
                    {
                        layer.Opacity = 1;
                        layer.ApplyAnimationClock(OpacityProperty, null);
                    }
                    pageSlot.RenderTransform = Transform.Identity;
                    pageSlot.IsHitTestVisible = true;
                    compactChooser.IsHitTestVisible = true;
                    transitioning = false;
                    if (pendingPage == null || closingAnimation) return;
                    Action pending = pendingPage;
                    bool keepChooser = pendingSync;
                    pendingPage = null;
                    TransitionPage(pending, keepChooser);
                };
                movement.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, duration) {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
                foreach (var layer in layers) layer.ApplyAnimationClock(OpacityProperty, incoming);
            };
            foreach (var layer in layers) layer.ApplyAnimationClock(OpacityProperty, outgoing);
        }

        private Action<int> AnimateTabs(Func<int> current, Action<int> select, params FrameworkElement[] regions)
        {
            int requested = current();
            bool moving = false;
            Action<int> request = null;
            request = index =>
            {
                requested = index;
                if (moving || current() == requested) return;
                int ms = state.TransitionMilliseconds;
                if (!regions[0].IsLoaded || ms == 0 || !SystemParameters.ClientAreaAnimation)
                {
                    select(requested);
                    return;
                }

                moving = true;
                var outgoing = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(ms * .4)) {
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                }.CreateClock();
                outgoing.Completed += (s, e) =>
                {
                    if (current() != requested && regions[0].IsLoaded) Run(() => select(requested));
                    var duration = TimeSpan.FromMilliseconds(ms * .6);
                    var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                    var incoming = new DoubleAnimation(0, 1, duration) { EasingFunction = ease }.CreateClock();
                    incoming.Completed += (sender, args) =>
                    {
                        foreach (var region in regions)
                        {
                            region.ApplyAnimationClock(OpacityProperty, null);
                            region.RenderTransform = Transform.Identity;
                            region.IsHitTestVisible = true;
                        }
                        moving = false;
                        if (regions[0].IsLoaded && current() != requested) request(requested);
                    };
                    foreach (var region in regions)
                    {
                        var movement = new TranslateTransform(0, 9);
                        region.RenderTransform = movement;
                        movement.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(9, 0, duration) { EasingFunction = ease });
                        region.ApplyAnimationClock(OpacityProperty, incoming);
                    }
                };
                foreach (var region in regions)
                {
                    region.IsHitTestVisible = false;
                    region.ApplyAnimationClock(OpacityProperty, outgoing);
                }
            };
            return request;
        }

        private FrameworkElement CreateNotice()
        {
            noticeText = Label("", 13, Ink, FontWeights.SemiBold);
            noticeText.TextWrapping = TextWrapping.Wrap;
            var card = new Border {
                Child = noticeText, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
                Padding = new Thickness(15, 9, 15, 9), Margin = new Thickness(18, 10, 18, 0),
                VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center,
                MaxWidth = 640, Visibility = Visibility.Collapsed, IsHitTestVisible = false
            };
            card.SetResourceReference(Border.BackgroundProperty, "WallpaperPanel");
            notice = card;
            Grid.SetRow(card, 1);
            Panel.SetZIndex(card, 5);
            AutomationProperties.SetLiveSetting(noticeText, AutomationLiveSetting.Polite);
            noticeTimer = new DispatcherTimer();
            noticeTimer.Tick += (s, e) =>
            {
                noticeTimer.Stop();
                notice.Visibility = Visibility.Collapsed;
            };
            return card;
        }

        private void SetStatus(string text, bool error = false)
        {
            noticeTimer.Stop();
            noticeText.Text = text;
            noticeText.Foreground = error ? Error : Ink;
            notice.BorderBrush = error ? Error : palette.Outline;
            notice.Visibility = Visibility.Visible;
            noticeTimer.Interval = TimeSpan.FromSeconds(error ? 4 : 2.4);
            noticeTimer.Start();
        }

        private FrameworkElement CreateMotionSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("页面过渡", "\uE8A7", 16));
            var row = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
            var value = Label("", 13, Ink);
            value.Width = 78;
            value.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(value);
            var slider = new Slider {
                Minimum = 0, Maximum = 2000, TickFrequency = 25, IsSnapToTickEnabled = true,
                SmallChange = 25, LargeChange = 100, Value = state.TransitionMilliseconds,
                IsMoveToPointEnabled = true, Height = 30, Foreground = palette.Accent,
                Style = (Style)Application.Current.FindResource("FpsSlider")
            };
            slider.SetResourceReference(Control.ForegroundProperty, "WallpaperAccent");
            AutomationProperties.SetName(slider, "页面过渡时长");
            Action updateLabel = () =>
                value.Text = slider.Value == 0 ? "关闭动画" : (slider.Value / 1000).ToString("0.###", CultureInfo.InvariantCulture) + " 秒";
            slider.ValueChanged += (s, e) => updateLabel();
            updateLabel();
            row.Children.Add(slider);
            content.Children.Add(row);
            var save = Action("保存动画时长", null, (s, e) => Run(() =>
            {
                state.SetTransitionMilliseconds((int)slider.Value);
                SetStatus("动画时长已保存。");
            }));
            save.HorizontalAlignment = HorizontalAlignment.Left;
            save.Margin = new Thickness(0, 6, 0, 0);
            content.Children.Add(save);
            var card = PanelBox(content, 17);
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }
    }
}
