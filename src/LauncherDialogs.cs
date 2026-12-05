using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly Dictionary<Window, Border> modalShades = new Dictionary<Window, Border>();
        private int modalDepth;

        private Grid WithModalShade(UIElement content, Window owner)
        {
            var root = new Grid();
            root.Children.Add(content);
            var shade = new Border { Background = Brushes.Black, Opacity = 0, Visibility = Visibility.Collapsed };
            root.Children.Add(shade);
            modalShades.Add(owner, shade);
            return root;
        }

        private int DialogMotion
        {
            get { return SystemParameters.ClientAreaAnimation ? state.TransitionMilliseconds : 0; }
        }

        private void SetModalShade(Window owner, bool show, int milliseconds)
        {
            Border shade;
            if (!modalShades.TryGetValue(owner, out shade)) return;
            double current = shade.Opacity;
            shade.BeginAnimation(OpacityProperty, null);
            shade.Opacity = show ? .49 : 0;
            shade.Visibility = show || milliseconds > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (milliseconds == 0) return;
            var fade = new DoubleAnimation(current, shade.Opacity, TimeSpan.FromMilliseconds(milliseconds)) {
                FillBehavior = FillBehavior.Stop, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            if (!show) fade.Completed += (s, e) =>
            {
                if (shade.Opacity == 0) shade.Visibility = Visibility.Collapsed;
            };
            shade.BeginAnimation(OpacityProperty, fade);
        }

        private bool? ShowFileDialog(FileDialog picker)
        {
            SetModalShade(this, true, DialogMotion);
            modalDepth++;
            try { return picker.ShowDialog(this); }
            finally
            {
                modalDepth--;
                SetModalShade(this, modalDepth > 0, DialogMotion);
            }
        }

        private bool? ShowLauncherDialog(Window dialog, bool hasCloseButton = false)
        {
            Window owner = dialog.Owner ?? this;
            var content = (UIElement)dialog.Content;
            dialog.Content = null;
            dialog.WindowStyle = WindowStyle.None;
            dialog.AllowsTransparency = true;
            dialog.Background = Brushes.Transparent;
            if (dialog.ResizeMode == ResizeMode.CanResize) dialog.ResizeMode = ResizeMode.CanResizeWithGrip;
            dialog.UseLayoutRounding = true;
            dialog.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(dialog, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(dialog, TextRenderingMode.Grayscale);
            var workArea = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(owner).Handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(owner);
            dialog.MaxHeight = workArea.Height / dpi.DpiScaleY - 24;
            dialog.MaxWidth = workArea.Width / dpi.DpiScaleX - 24;
            dialog.MinWidth = Math.Min(dialog.MinWidth, dialog.MaxWidth);
            dialog.MinHeight = Math.Min(dialog.MinHeight, dialog.MaxHeight);
            bool light = Luminance(Canvas.Color) >= .44;
            var backdrop = new Grid { ClipToBounds = true,
                Background = new LinearGradientBrush(
                    light ? Color.FromArgb(248, 250, 250, 250) : Color.FromArgb(248, 44, 44, 44),
                    light ? Color.FromArgb(241, 243, 243, 243) : Color.FromArgb(241, 38, 38, 38), 90) };
            var framed = new DockPanel();
            backdrop.Children.Add(framed);
            if (!hasCloseButton)
            {
                var caption = new DockPanel { Margin = new Thickness(17, 7, 7, 0), LastChildFill = false };
                var close = Action("关闭弹窗", null, (s, e) => dialog.Close());
                close.Content = Glyph("\uE8BB", 11, Muted);
                close.Background = close.BorderBrush = Transparent;
                close.Padding = new Thickness(10, 3, 10, 3);
                close.MinHeight = 26;
                DockPanel.SetDock(close, Dock.Right);
                caption.Children.Add(close);
                var title = Label(dialog.Title, 11, Muted);
                title.TextTrimming = TextTrimming.CharacterEllipsis;
                caption.Children.Add(title);
                caption.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource != close && e.ButtonState == MouseButtonState.Pressed) dialog.DragMove(); };
                DockPanel.SetDock(caption, Dock.Top);
                framed.Children.Add(caption);
            }
            framed.Children.Add(dialog.SizeToContent == SizeToContent.Height ? WishScroll((FrameworkElement)content) : content);
            var surface = WithModalShade(backdrop, dialog);
            surface.Margin = new Thickness(1);
            surface.SizeChanged += (s, e) => surface.Clip = new RectangleGeometry(new Rect(surface.RenderSize), 11, 11);
            var frame = new Grid();
            frame.Children.Add(surface);
            frame.Children.Add(new Border { BorderBrush = palette.Outline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), IsHitTestVisible = false });
            var motion = new TranslateTransform();
            frame.RenderTransform = motion;
            dialog.Content = frame;
            int milliseconds = DialogMotion;
            bool closing = false, closeNow = false;
            bool? result = null;
            if (milliseconds > 0)
            {
                frame.Opacity = 0;
                motion.Y = 10;
                dialog.Loaded += (s, e) =>
                {
                    if (closing) return;
                    var duration = TimeSpan.FromMilliseconds(milliseconds);
                    var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                    frame.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
                    motion.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, duration) { EasingFunction = ease });
                };
                dialog.Closing += (s, e) =>
                {
                    if (closeNow) return;
                    e.Cancel = true;
                    if (closing) return;
                    closing = true;
                    result = dialog.DialogResult;
                    frame.IsHitTestVisible = false;
                    bool nested = owner != this;
                    SetModalShade(owner, !nested && modalDepth > 1, milliseconds);
                    var duration = TimeSpan.FromMilliseconds(milliseconds);
                    var fade = new DoubleAnimation(frame.Opacity, 0, duration);
                    fade.Completed += (sender, args) =>
                    {
                        closeNow = true;
                        if (result.HasValue && dialog.DialogResult != result) dialog.DialogResult = result;
                        else dialog.Close();
                    };
                    frame.BeginAnimation(OpacityProperty, fade);
                };
            }
            dialog.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Escape || e.Handled) return;
                e.Handled = true;
                dialog.Close();
            };
            modalDepth++;
            SetModalShade(this, true, modalDepth == 1 ? milliseconds : 0);
            if (owner != this) SetModalShade(owner, true, milliseconds);
            try
            {
                bool? accepted = dialog.ShowDialog();
                return closing && result.HasValue ? result : accepted;
            }
            finally
            {
                modalDepth--;
                modalShades.Remove(dialog);
                SetModalShade(owner, owner == this && modalDepth > 0, 0);
                if (owner != this) SetModalShade(this, modalDepth > 0, 0);
            }
        }

        private bool ConfirmLauncherDialog(Window owner, string title, string message, string acceptLabel, string cancelLabel = "取消")
        {
            var dialog = new Window { Owner = owner, Title = title, Width = 430,
                SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, FontFamily = FontFamily, Foreground = Ink, Resources = Resources };
            var content = new StackPanel { Margin = new Thickness(21, 9, 21, 20) };
            content.Children.Add(Label(title, 20, Ink, FontWeights.SemiBold));
            var text = Label(message, 13, Ink);
            text.TextWrapping = TextWrapping.Wrap;
            text.Margin = new Thickness(0, 8, 0, 16);
            content.Children.Add(text);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = Action(cancelLabel, null, (s, e) => dialog.Close());
            cancel.IsDefault = true;
            actions.Children.Add(cancel);
            var accept = Action(acceptLabel, null, (s, e) => dialog.DialogResult = true);
            accept.Margin = new Thickness(8, 0, 0, 0);
            Emphasize(accept);
            actions.Children.Add(accept);
            content.Children.Add(actions);
            dialog.Content = content;
            return ShowLauncherDialog(dialog) == true;
        }
    }
}
