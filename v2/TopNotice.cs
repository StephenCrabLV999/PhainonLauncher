using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media;
using System.Numerics;

namespace Phainon
{
    internal sealed class TopNotice : Grid
    {
        private readonly Queue<(string Message, bool Error)> pending = new();
        private readonly Border surface = new();
        private readonly TextBlock message = Ui.Text("", 14);
        private readonly FontIcon icon = Ui.Icon("\uE73E", 18);
        private readonly Grid details = new() { ColumnSpacing = 10, Opacity = 0 };
        private CancellationTokenSource dismiss;
        private bool showing;
        private string current;
        internal TopNotice()
        {
            HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Top;
            Margin = new Thickness(20, 58, 20, 0); Visibility = Visibility.Collapsed;
            surface.CornerRadius = new CornerRadius(12); surface.Padding = new Thickness(12); surface.MinHeight = 44;
            surface.HorizontalAlignment = HorizontalAlignment.Center;
            var content = new Grid { ColumnSpacing = 10 }; content.ColumnDefinitions.Add(new() { Width = new GridLength(20) }); content.ColumnDefinitions.Add(new());
            content.Children.Add(icon); Grid.SetColumn(details, 1); content.Children.Add(details);
            details.ColumnDefinitions.Add(new());
            details.Children.Add(message);
            surface.DoubleTapped += (s, e) => { Dismiss(); e.Handled = true; };
            ToolTipService.SetToolTip(surface, L10n.T("双击隐藏通知"));
            surface.Child = content; Children.Add(surface);
            surface.SizeChanged += (s, e) => surface.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
            Unloaded += (s, e) => { pending.Clear(); dismiss?.Cancel(); };
        }
        internal void Show(string text, bool error)
        {
            text = L10n.T(text);
            if (text == current || pending.Contains((text, error))) return;
            pending.Enqueue((text, error)); if (!showing) _ = Drain();
        }
        internal void Dismiss() => dismiss?.Cancel();
        private async Task Drain()
        {
            showing = true;
            try
            {
                while (pending.Count > 0)
                {
                    var next = pending.Dequeue(); current = next.Message;
                    using var cancellation = new CancellationTokenSource(); dismiss = cancellation;
                    bool light = App.Window?.IsLight == true;
                    surface.Background = Ui.Brush(next.Error ? light ? "FFFCE6E6" : "FF462626" : light ? "F2F5F5F5" : "F22C3038");
                    surface.BorderBrush = Ui.Brush(light ? "18000000" : "24FFFFFF"); surface.BorderThickness = new Thickness(1);
                    message.Foreground = Ui.Brush(light ? "202020" : "FFFFFF");
                    icon.Glyph = next.Error ? "\uEA39" : "\uE73E"; icon.Foreground = Ui.Brush(next.Error ? "FF939C" : "74CEAB");
                    message.Text = current;
                    message.Width = double.NaN;
                    double maximum = Math.Max(200, Math.Min(680, (App.Window?.Content as FrameworkElement)?.ActualWidth - 60 ?? 680));
                    message.Measure(new Windows.Foundation.Size(maximum - 66, double.PositiveInfinity));
                    double width = Math.Clamp(message.DesiredSize.Width + 66, 160, maximum);
                    message.Width = width - 66; details.Opacity = 0; surface.Width = 46; Opacity = 1; Visibility = Visibility.Visible;
                    int entrance = Motion.Duration(App.Window?.State.TransitionMilliseconds == 0 ? 0 : 1000);
                    await Ui.Fade(this, 0, 1, entrance == 0 ? 0 : 180, -6);
                    var expansion = Expand(width, entrance == 0 ? 0 : 820);
                    if (entrance > 0) await Task.Delay(400);
                    await Task.WhenAll(expansion, Ui.Fade(details, 0, 1, entrance == 0 ? 0 : 420));
                    try { await Task.Delay(5000, cancellation.Token); } catch (OperationCanceledException) { }
                    var visual = Motion.Visual(this); int exit = Motion.Duration(entrance == 0 ? 0 : 300);
                    await Motion.Run(this, exit, compositor =>
                    { visual.StartAnimation("Opacity", Motion.Scalar(compositor, 0, exit, 1)); visual.StartAnimation("Translation", Motion.Vector(compositor, new Vector3(0, -10, 0), exit, Vector3.Zero)); },
                    () => { visual.StopAnimation("Opacity"); visual.Opacity = 1; visual.StopAnimation("Translation"); Motion.Place(visual, Vector3.Zero); Opacity = 0; });
                    Visibility = Visibility.Collapsed; current = null; dismiss = null;
                }
            }
            catch (Exception error) { Program.Log("Notification: " + error); Visibility = Visibility.Collapsed; }
            finally { showing = false; current = null; dismiss = null; }
        }
        private Task Expand(double width, int duration)
        {
            if (duration == 0) { surface.Width = width; return Task.CompletedTask; }
            var done = new TaskCompletionSource(); var storyboard = new Storyboard();
            var animation = new DoubleAnimation { From = 46, To = width, Duration = TimeSpan.FromMilliseconds(duration), EnableDependentAnimation = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTarget(animation, surface); Storyboard.SetTargetProperty(animation, "Width"); storyboard.Children.Add(animation);
            storyboard.Completed += (s, e) => { storyboard.Stop(); surface.Width = width; done.TrySetResult(); }; storyboard.Begin(); return done.Task;
        }
    }
}
