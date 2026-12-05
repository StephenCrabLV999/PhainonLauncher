using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private Button ColorButton(string label, Color color, Action edit)
        {
            var button = Action(label, null, (sender, args) => Run(edit));
            var swatch = new Border { Width = 20, Height = 17, CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1), BorderBrush = Line, Margin = new Thickness(0, 0, 8, 0) };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(swatch);
            content.Children.Add(Label(label, 13, Ink));
            button.Content = content;
            button.ToolTip = label;
            AutomationProperties.SetName(button, label);
            UpdateColorButton(button, color);
            return button;
        }

        private static void UpdateColorButton(Button button, Color color)
        {
            var swatch = (Border)((StackPanel)button.Content).Children[0];
            swatch.Background = new SolidColorBrush(color);
            ((TextBlock)((StackPanel)button.Content).Children[1]).Text = ColorHex(color, color.A < 255);
            AutomationProperties.SetItemStatus(button, ColorHex(color, color.A < 255));
        }

        private static string ColorHex(Color color, bool alpha)
        {
            return string.Format(CultureInfo.InvariantCulture, alpha ? "#{0:X2}{1:X2}{2:X2}{3:X2}" : "#{0:X2}{1:X2}{2:X2}",
                color.R, color.G, color.B, color.A);
        }

        private Color? PickColor(string title, Color initial, Color defaultColor, bool allowAlpha, Window owner = null)
        {
            var dialog = new Window {
                Title = title, Width = 420, SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, Owner = owner ?? this, Background = Canvas, Foreground = Ink, FontFamily = FontFamily,
                Resources = Resources
            };
            var layout = new StackPanel { Margin = new Thickness(20) };
            double saturation = 0, value = 0;
            Color selected = initial;
            var hue = new Slider { Minimum = 0, Maximum = 360, SmallChange = 1, LargeChange = 10,
                IsMoveToPointEnabled = true, Height = 28, Foreground = palette.Accent,
                Style = (Style)Application.Current.FindResource("PaletteSlider") };
            var alpha = new Slider { Minimum = 0, Maximum = 255, SmallChange = 1, LargeChange = 15,
                IsMoveToPointEnabled = true, Height = 28, Foreground = palette.Accent,
                Style = (Style)Application.Current.FindResource("FpsSlider") };
            AutomationProperties.SetName(hue, "色相");
            AutomationProperties.SetName(alpha, "透明度");
            var field = new Grid { Height = 182, ClipToBounds = true, Focusable = true, Cursor = Cursors.Cross };
            AutomationProperties.SetName(field, "饱和度和明度，可按方向键调整");
            var shade = new LinearGradientBrush(Colors.Transparent, Colors.Black, new Point(0, 0), new Point(0, 1));
            field.Children.Add(new Border { Background = shade });
            var marker = new Ellipse { Width = 14, Height = 14, StrokeThickness = 2, Fill = Transparent,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
            var markerPosition = new TranslateTransform();
            marker.RenderTransform = markerPosition;
            field.Children.Add(marker);
            layout.Children.Add(field);
            var spectrum = new GradientStopCollection();
            for (int index = 0; index <= 6; index++)
                spectrum.Add(new GradientStop(Hsv(index * 60, 1, 1, 255), index / 6d));
            hue.Background = new LinearGradientBrush(spectrum, 0);
            hue.Margin = new Thickness(0, 10, 0, 4);
            layout.Children.Add(hue);
            if (allowAlpha)
            {
                layout.Children.Add(Label("不透明度", 12, Muted));
                layout.Children.Add(alpha);
            }

            var previewFill = new SolidColorBrush(initial);
            var preview = new Border { Background = palette.Selection, Width = 48, Height = 48,
                CornerRadius = new CornerRadius(6), BorderBrush = Line, BorderThickness = new Thickness(1),
                Child = new Border { Background = previewFill, CornerRadius = new CornerRadius(5) },
                Margin = new Thickness(0, 0, 12, 0) };
            var hex = new TextBox { Width = allowAlpha ? 126 : 108, Height = 34,
                Padding = new Thickness(9, 4, 9, 4), MaxLength = allowAlpha ? 9 : 7 };
            AutomationProperties.SetName(hex, allowAlpha ? "十六进制颜色 RRGGBBAA" : "十六进制颜色 RRGGBB");
            var rgb = Label("", 12, Muted);
            rgb.Margin = new Thickness(0, 5, 0, 0);
            var code = new StackPanel();
            code.Children.Add(hex);
            code.Children.Add(rgb);
            var status = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            status.Children.Add(preview);
            status.Children.Add(code);
            layout.Children.Add(status);

            bool writingHex = false;
            Action refresh = () =>
            {
                selected = Hsv(hue.Value, saturation, value, (byte)Math.Round(alpha.Value));
                field.Background = new LinearGradientBrush(Colors.White, Hsv(hue.Value, 1, 1, 255), 0);
                markerPosition.X = saturation * field.ActualWidth - 7;
                markerPosition.Y = (1 - value) * field.ActualHeight - 7;
                marker.Stroke = value < .60 ? Brushes.White : Brushes.Black;
                previewFill.Color = selected;
                writingHex = true;
                hex.Text = ColorHex(selected, allowAlpha);
                writingHex = false;
                rgb.Text = "RGB  " + selected.R + ", " + selected.G + ", " + selected.B +
                    (allowAlpha ? "  ·  " + Math.Round(selected.A * 100 / 255d) + "%" : "");
            };
            Action<Color> load = color =>
            {
                double red = color.R / 255d, green = color.G / 255d, blue = color.B / 255d;
                value = Math.Max(red, Math.Max(green, blue));
                double delta = value - Math.Min(red, Math.Min(green, blue));
                saturation = value == 0 ? 0 : delta / value;
                double degrees = 0;
                if (delta > 0)
                    degrees = 60 * (value == red ? (green - blue) / delta : value == green ? 2 + (blue - red) / delta : 4 + (red - green) / delta);
                hue.Value = (degrees + 360) % 360;
                alpha.Value = allowAlpha ? color.A : 255;
                refresh();
            };
            Action<Point> select = point =>
            {
                if (field.ActualWidth <= 0 || field.ActualHeight <= 0) return;
                saturation = Unit(point.X / field.ActualWidth);
                value = Unit(1 - point.Y / field.ActualHeight);
                refresh();
            };
            Func<bool> readHex = () =>
            {
                string text = hex.Text.Trim().TrimStart('#');
                uint number;
                if (text.Length != (allowAlpha ? 8 : 6) ||
                    !uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number)) return false;
                Color color = allowAlpha ? Color.FromArgb((byte)number, (byte)(number >> 24),
                    (byte)(number >> 16), (byte)(number >> 8)) :
                    Color.FromRgb((byte)(number >> 16), (byte)(number >> 8), (byte)number);
                int caret = hex.CaretIndex;
                load(color);
                hex.CaretIndex = Math.Min(caret, hex.Text.Length);
                return true;
            };
            hex.TextChanged += (sender, args) => { if (!writingHex) readHex(); };
            hex.LostKeyboardFocus += (sender, args) => { if (!readHex()) refresh(); };
            var presetsTitle = Label("常用颜色", 12, Muted);
            presetsTitle.Margin = new Thickness(0, 15, 0, 8);
            layout.Children.Add(presetsTitle);
            var presets = new System.Windows.Controls.Primitives.UniformGrid { Columns = 8 };
            string[] colors = { "#0078D4", "#00B7C3", "#16A085", "#498205", "#FFB900", "#F7630C", "#E74856", "#C239B3",
                "#8E8CD8", "#6B69D6", "#8764B8", "#69797E", "#7A7574", "#484644", "#202020", "#FFFFFF" };
            foreach (string color in colors)
            {
                Color presetColor = ParseColor(color);
                var preset = Action(color, null, (sender, args) => load(presetColor));
                preset.Content = new Border { Height = 23, CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(presetColor), BorderBrush = Line, BorderThickness = new Thickness(1) };
                preset.Padding = new Thickness(2);
                preset.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                preset.Margin = new Thickness(0, 0, 5, 5);
                preset.Background = Transparent;
                preset.BorderThickness = new Thickness(0);
                preset.ToolTip = color;
                presets.Children.Add(preset);
            }
            layout.Children.Add(presets);
            field.MouseLeftButtonDown += (sender, args) =>
            {
                field.Focus();
                field.CaptureMouse();
                select(args.GetPosition(field));
                args.Handled = true;
            };
            field.MouseMove += (sender, args) => { if (field.IsMouseCaptured) select(args.GetPosition(field)); };
            field.MouseLeftButtonUp += (sender, args) => field.ReleaseMouseCapture();
            field.PreviewKeyDown += (sender, args) =>
            {
                double step = Keyboard.Modifiers == ModifierKeys.Shift ? .05 : .01;
                switch (args.Key)
                {
                    case Key.Left: saturation = Unit(saturation - step); break;
                    case Key.Right: saturation = Unit(saturation + step); break;
                    case Key.Up: value = Unit(value + step); break;
                    case Key.Down: value = Unit(value - step); break;
                    default: return;
                }
                refresh();
                args.Handled = true;
            };
            hue.ValueChanged += (sender, args) => refresh();
            alpha.ValueChanged += (sender, args) => refresh();
            field.SizeChanged += (sender, args) =>
            {
                field.Clip = new RectangleGeometry(new Rect(field.RenderSize), 8, 8);
                refresh();
            };
            load(initial);

            var commands = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            var reset = Action("恢复默认", null, (sender, args) => load(defaultColor));
            commands.Children.Add(reset);
            var apply = Action("应用", null, (sender, args) =>
            {
                if (readHex()) dialog.DialogResult = true;
                else { hex.Focus(); hex.SelectAll(); }
            });
            apply.IsDefault = true;
            apply.Margin = new Thickness(7, 0, 0, 0);
            Emphasize(apply);
            DockPanel.SetDock(apply, Dock.Right);
            commands.Children.Add(apply);
            var cancel = Action("取消", null, (sender, args) => dialog.DialogResult = false);
            cancel.IsCancel = true;
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            commands.Children.Add(cancel);
            layout.Children.Add(commands);
            dialog.Content = layout;
            return ShowLauncherDialog(dialog) == true ? (Color?)selected : null;
        }

        private static double Unit(double value)
        {
            return Math.Max(0, Math.Min(1, value));
        }

        private static Color Hsv(double hue, double saturation, double value, byte alpha)
        {
            double angle = (hue % 360) / 60;
            double chroma = value * saturation;
            double middle = chroma * (1 - Math.Abs(angle % 2 - 1));
            double floor = value - chroma;
            double red, green, blue;
            switch ((int)angle)
            {
                case 0: red = chroma; green = middle; blue = 0; break;
                case 1: red = middle; green = chroma; blue = 0; break;
                case 2: red = 0; green = chroma; blue = middle; break;
                case 3: red = 0; green = middle; blue = chroma; break;
                case 4: red = middle; green = 0; blue = chroma; break;
                default: red = chroma; green = 0; blue = middle; break;
            }
            return Color.FromArgb(alpha, ToChannel(red + floor), ToChannel(green + floor), ToChannel(blue + floor));
        }

        private static byte ToChannel(double value)
        {
            return (byte)Math.Round(Unit(value) * 255);
        }
    }
}
