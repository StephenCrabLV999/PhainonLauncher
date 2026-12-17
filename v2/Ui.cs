using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace Phainon
{
    internal static class Ui
    {
        private sealed class ColorTransition { internal Storyboard Animation; internal Color Target; }
        private static readonly ConditionalWeakTable<SolidColorBrush, ColorTransition> colors = new();
        private static readonly ConditionalWeakTable<Button, object> themedButtons = new();
        internal static int ColorDuration => Motion.Duration(Math.Min(300, App.Window?.State.TransitionMilliseconds ?? 300));
        public static Brush Brush(string color)
        {
            color = color.TrimStart('#'); uint number = uint.Parse(color, NumberStyles.HexNumber);
            return new SolidColorBrush(Color.FromArgb(color.Length == 8 ? (byte)(number >> 24) : (byte)255,
                (byte)(number >> 16), (byte)(number >> 8), (byte)number));
        }
        public static TextBlock Text(string value, double size = 14, bool bold = false, bool muted = false)
        {
            var text = new TextBlock { Text = value ?? "", FontSize = size, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, FontFamily = new FontFamily(L10n.Font),
                LineHeight = Math.Ceiling(size * 1.5), TextLineBounds = TextLineBounds.Full,
                FontWeight = bold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal };
            if (muted) text.Opacity = .70;
            LocalizedUi.Bind(text, TextBlock.TextProperty);
            return text;
        }
        public static FontIcon Icon(string glyph, double size = 18)
        { return new FontIcon { Glyph = glyph, FontSize = size, FontFamily = new FontFamily("Segoe MDL2 Assets") }; }
        public static StackPanel Stack(double spacing = 12)
        {
            var panel = new StackPanel { Spacing = spacing };
            panel.Loaded += (s, e) => panel.ChildrenTransitions = Motion.Duration(App.Window?.State.TransitionMilliseconds ?? 200) == 0 ? null :
                new TransitionCollection { new RepositionThemeTransition { IsStaggeringEnabled = false } };
            return panel;
        }
        public static StackPanel Horizontal(double spacing = 8)
        { return new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing, VerticalAlignment = VerticalAlignment.Center }; }
        public static TextBlock Label(string value, double size = 14, bool bold = false, bool muted = false)
        {
            var label = Text(value, size, bold, muted); label.LineHeight = 0; label.TextLineBounds = TextLineBounds.Full;
            label.TextWrapping = TextWrapping.NoWrap; return label;
        }
        private static TextBlock ControlLabel(string value, double size = 14, bool bold = false)
        {
            var text = Label(value, size, bold);
            // Preserve the full glyph box while balancing the typeface's extra space below the baseline.
            text.Margin = new Thickness(0, 2, 0, 0); return text;
        }
        public static Button Button(string title, Action click, string glyph = null, bool accent = false)
        {
            var button = new Button { MinHeight = 36, Padding = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            if (glyph == null) button.Content = ControlLabel(title);
            else { var content = Horizontal(); content.Children.Add(Icon(glyph, 15)); content.Children.Add(ControlLabel(title)); button.Content = content; }
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, L10n.T(title));
            themedButtons.Add(button, new object());
            if (accent) { button.Style = (Style)Application.Current.Resources["AccentButtonStyle"]; button.Tag = "PhainonAccent"; PaintAccent(button); }
            else PaintButton(button);
            button.Loaded += (s, e) => PaintButton(button);
            button.Click += (s, e) => App.Window.Safe(click);
            return button;
        }
        public static FrameworkElement CenteredButtonContent(string title, string glyph, double size, bool iconOnRight = true)
        {
            // The label spans the full content area; the icon never changes its center.
            var content = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            var text = ControlLabel(title, size, true); text.TextAlignment = TextAlignment.Center;
            text.HorizontalAlignment = HorizontalAlignment.Stretch; content.Children.Add(text);
            if (glyph != null) { var icon = Icon(glyph, 14); icon.HorizontalAlignment = iconOnRight ? HorizontalAlignment.Right : HorizontalAlignment.Left; icon.Margin = new Thickness(4, 0, 4, 0); content.Children.Add(icon); }
            return content;
        }
        public static void CenterInputs(FrameworkElement view)
        {
            void Align(object sender, RoutedEventArgs args)
            {
                LocalizedUi.Apply(view);
                AlignInputTree(view);
                // Some native input parts are materialized after the owner's Loaded event.
                view.DispatcherQueue.TryEnqueue(() => { if (view.IsLoaded) AlignInputTree(view); });
            }
            view.Loaded += Align;
            if (view.IsLoaded) AlignInputTree(view);
        }
        private static void AlignInputTree(DependencyObject element, bool compact = false)
        {
            compact = compact || element is FrameworkElement tagged && Equals(tagged.Tag, "PhainonCompactInput");
            void SizeInput(Control input)
            {
                double height = double.IsNaN(input.Height) ? compact ? 30 : 36 : Math.Max(compact ? 28 : 34, input.Height);
                input.MinHeight = height;
                if (!double.IsNaN(input.Height)) input.Height = height;
                input.Padding = new Thickness(10, 2, 10, 0);
            }
            if (element is TextBox text)
            {
                if (!text.AcceptsReturn) SizeInput(text);
                text.VerticalContentAlignment = text.AcceptsReturn ? VerticalAlignment.Top : VerticalAlignment.Center;
                text.TextAlignment = text.AcceptsReturn ? TextAlignment.Left : TextAlignment.Center;
                void AlignTextParts(DependencyObject child)
                {
                    if (compact && text.Name == "InputBox" && child is Button clear && clear.Name == "DeleteButton")
                    { clear.Width = clear.MinWidth = clear.MaxWidth = 0; clear.IsTabStop = false; }
                    if (child is ScrollViewer scroll && scroll.Name == "ContentElement") scroll.VerticalAlignment = text.AcceptsReturn ? VerticalAlignment.Stretch : VerticalAlignment.Center;
                    if (child is TextBlock placeholder && placeholder.Name == "PlaceholderTextContentPresenter") { placeholder.TextAlignment = text.TextAlignment; placeholder.VerticalAlignment = text.AcceptsReturn ? VerticalAlignment.Stretch : VerticalAlignment.Center; if (!text.AcceptsReturn) { placeholder.LineHeight = 0; placeholder.TextLineBounds = TextLineBounds.Full; } }
                    if (child is ContentControl presenter && presenter.Name == "PlaceholderTextContentPresenter") { presenter.HorizontalContentAlignment = text.AcceptsReturn ? HorizontalAlignment.Left : HorizontalAlignment.Center; presenter.VerticalContentAlignment = text.VerticalContentAlignment; }
                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(child); i++) AlignTextParts(VisualTreeHelper.GetChild(child, i));
                }
                AlignTextParts(text);
            }
            else if (element is NumberBox number) { SizeInput(number); number.VerticalContentAlignment = VerticalAlignment.Center; }
            else if (element is ComboBox combo) { SizeInput(combo); combo.VerticalContentAlignment = VerticalAlignment.Center; combo.HorizontalContentAlignment = HorizontalAlignment.Center; }
            else if (element is AutoSuggestBox suggest) { SizeInput(suggest); suggest.VerticalContentAlignment = VerticalAlignment.Center; suggest.HorizontalContentAlignment = HorizontalAlignment.Center; }
            else if (element is CalendarDatePicker date) { SizeInput(date); date.VerticalContentAlignment = VerticalAlignment.Center; date.HorizontalContentAlignment = HorizontalAlignment.Center; }
            else if (element is TimePicker time) { SizeInput(time); time.VerticalContentAlignment = VerticalAlignment.Center; }
            if (element is CalendarDatePicker calendar)
            {
                void AlignDate(DependencyObject child)
                {
                    if (child is TextBlock label && label.Name == "DateText") { label.TextAlignment = TextAlignment.Center; label.VerticalAlignment = VerticalAlignment.Center; label.HorizontalAlignment = HorizontalAlignment.Stretch; label.Padding = new Thickness(3, 2, 3, 0); label.LineHeight = 0; label.TextLineBounds = TextLineBounds.Full; }
                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(child); i++) AlignDate(VisualTreeHelper.GetChild(child, i));
                }
                AlignDate(calendar);
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) AlignInputTree(VisualTreeHelper.GetChild(element, i), compact);
        }
        public static void PaintAccent(Button button)
        {
            var color = ((SolidColorBrush)Brush(App.Window.AccentColor)).Color;
            var brush = TransitionBrush(button.Background, color, button.IsLoaded ? ColorDuration : 0);
            var foreground = TransitionBrush(button.Foreground, ((SolidColorBrush)Brush(ThemePalette.DarkText(color) ? "101010" : "FFFFFF")).Color, button.IsLoaded ? ColorDuration : 0);
            button.Background = brush; button.Foreground = foreground;
            foreach (string key in new[] { "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush" }) button.Resources[key] = brush;
            button.Resources["TextOnAccentFillColorPrimaryBrush"] = foreground;
        }
        public static void PaintAccent(SplitButton button)
        {
            var color = ((SolidColorBrush)Brush(App.Window.AccentColor)).Color;
            var background = TransitionBrush(button.Background, color, button.IsLoaded ? ColorDuration : 0);
            var foreground = TransitionBrush(button.Foreground, ((SolidColorBrush)Brush(ThemePalette.DarkText(color) ? "101010" : "FFFFFF")).Color, button.IsLoaded ? ColorDuration : 0);
            button.Background = background; button.Foreground = foreground;
            foreach (string suffix in new[] { "", "PointerOver", "Pressed", "Checked", "CheckedPointerOver", "CheckedPressed" })
            {
                button.Resources["SplitButtonBackground" + suffix] = background;
                button.Resources["SplitButtonForeground" + suffix] = foreground;
            }
        }
        internal static void PaintButton(Button button)
        {
            if (!themedButtons.TryGetValue(button, out _)) return;
            if (Equals(button.Tag, "PhainonAccent")) { PaintAccent(button); return; }
            bool light = App.Window?.IsLight == true;
            for (DependencyObject parent = button; parent != null; parent = VisualTreeHelper.GetParent(parent))
                if (parent is FrameworkElement element && element.RequestedTheme != ElementTheme.Default)
                { light = element.RequestedTheme == ElementTheme.Light; break; }
            var target = ((SolidColorBrush)Brush(light ? "1B1B1B" : "F2F2F2")).Color;
            button.Foreground = TransitionBrush(button.Foreground, target, button.IsLoaded ? ColorDuration : 0);
            button.Resources["ButtonForegroundPointerOver"] = button.Foreground;
            button.Resources["ButtonForegroundPressed"] = button.Foreground;
        }
        internal static SolidColorBrush TransitionBrush(Brush existing, Color target, int milliseconds)
        {
            if (existing is not SolidColorBrush brush) return new SolidColorBrush(target);
            // Framework theme resources can be shared by unrelated controls. Only animate owned brushes.
            if (!colors.TryGetValue(brush, out _))
            {
                brush = new SolidColorBrush(brush.Color); colors.Add(brush, new ColorTransition { Target = brush.Color });
            }
            AnimateColor(brush, brush.Color, target, milliseconds); return brush;
        }
        internal static Brush TransitionBrush(Brush existing, string target, int milliseconds) =>
            TransitionBrush(existing, ((SolidColorBrush)Brush(target)).Color, milliseconds);
        internal static void AnimateColor(SolidColorBrush brush, Color from, Color to, int milliseconds)
        {
            var transition = colors.GetValue(brush, _ => new ColorTransition());
            if (transition.Animation != null && transition.Target == to && milliseconds > 0) return;
            if (transition.Animation != null) { from = brush.Color; transition.Animation.Stop(); transition.Animation = null; }
            brush.Color = from; transition.Target = to;
            if (milliseconds <= 0 || from == to) { brush.Color = to; return; }
            var storyboard = new Storyboard(); var animation = new ColorAnimation { From = from, To = to,
                Duration = TimeSpan.FromMilliseconds(Math.Max(1, milliseconds)), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTarget(animation, brush); Storyboard.SetTargetProperty(animation, "Color"); storyboard.Children.Add(animation);
            transition.Animation = storyboard;
            storyboard.Completed += (s, e) => { if (transition.Animation != storyboard) return; transition.Animation = null; storyboard.Stop(); brush.Color = to; }; storyboard.Begin();
        }
        public static Border Card(UIElement child, double padding = 16)
        {
            return new Border { Child = child, Padding = new Thickness(padding), CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1), BorderBrush = Brush(App.Window.IsLight ? "16000000" : "18FFFFFF"),
                Background = PanelBrush(), Tag = "PhainonCard", HorizontalAlignment = HorizontalAlignment.Stretch };
        }
        public static Brush PanelBrush()
        {
            var color = ((SolidColorBrush)Brush(App.Window.ModuleColor)).Color;
            if (App.Window.State.ThemeMode != "Wallpaper") return new SolidColorBrush(color);
            return new AcrylicBrush { TintColor = Color.FromArgb(255, color.R, color.G, color.B), TintOpacity = color.A / 255d, FallbackColor = color };
        }
        public static FrameworkElement Row(string title, FrameworkElement control, string detail = null)
        {
            // Empty on/off labels should not reserve the native switch's label column.
            var toggle = control as ToggleSwitch ?? (control as ContentControl)?.Content as ToggleSwitch;
            if (toggle != null) { toggle.MinWidth = 0; toggle.Width = 44; }
            var grid = new Grid { MinHeight = detail == null ? 48 : 60, Padding = new Thickness(0, 4, 0, 4), ColumnSpacing = 16 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = Stack(5); label.VerticalAlignment = VerticalAlignment.Center; label.Children.Add(Text(title));
            if (!string.IsNullOrWhiteSpace(detail)) label.Children.Add(Text(detail, 12, false, true));
            grid.Children.Add(label); Grid.SetColumn(control, 1); grid.Children.Add(control);
            control.VerticalAlignment = VerticalAlignment.Center; control.HorizontalAlignment = HorizontalAlignment.Right;
            CenterInputs(control);
            grid.SizeChanged += (s, e) =>
            {
                bool narrow = e.NewSize.Width < Math.Max(300, control.DesiredSize.Width + 160);
                Grid.SetRow(control, narrow ? 1 : 0); Grid.SetColumn(control, narrow ? 0 : 1);
                Grid.SetColumnSpan(control, narrow ? 2 : 1); Grid.SetColumnSpan(label, narrow ? 2 : 1);
                control.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            };
            return grid;
        }
        internal static Grid MetricContent(string title, string value, string note)
        {
            var content = new Grid { RowSpacing = 2, VerticalAlignment = VerticalAlignment.Center };
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var name = Label(title, 12, false, true); name.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTipService.SetToolTip(name, title); content.Children.Add(name);
            var number = Label(value, 20, true); Grid.SetRow(number, 1); content.Children.Add(number);
            var detail = Text(note, 11, false, true); detail.LineHeight = 13; detail.MaxLines = 2; detail.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTipService.SetToolTip(detail, note); Grid.SetRow(detail, 2); content.Children.Add(detail); return content;
        }
        internal static Border MetricCard(UIElement content)
        { var card = Card(content, 12); card.Padding = new Thickness(12, 8, 12, 8); return card; }
        public static ScrollViewer Scroll(UIElement child)
        { return new ScrollViewer { Content = child, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Disabled,
            VerticalScrollMode = ScrollMode.Enabled, ZoomMode = ZoomMode.Disabled }; }
        public static BitmapImage Image(string path, int decode = 128)
        {
            if (string.IsNullOrEmpty(path)) return null;
            return new BitmapImage(new Uri(Path.GetFullPath(path))) { DecodePixelWidth = decode };
        }
        public static Image GameImage(Game game, double size = 24)
        { return new Image { Source = Image(Path.Combine(AppContext.BaseDirectory, "Assets", game.AssetName + ".png"), 256), Width = size, Height = size }; }
        public static FrameworkElement Heading(string title, string glyph, double size = 28)
        { var row = Horizontal(11); var icon = Icon(glyph, size < 20 ? 18 : 23); icon.Tag = "PhainonThemeIcon";
            if (App.Window != null) icon.Foreground = Brush(App.Window.AccentColor);
            row.Children.Add(icon); row.Children.Add(Text(title, size, true)); return row; }
        public static async Task Fade(FrameworkElement element, double from, double to, int milliseconds, double offset = 0)
        {
            if (milliseconds <= 0) { element.Opacity = to; return; }
            var completion = new TaskCompletionSource();
            var storyboard = new Storyboard();
            var fade = new DoubleAnimation { From = from, To = to, Duration = TimeSpan.FromMilliseconds(milliseconds),
                EnableDependentAnimation = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            Storyboard.SetTarget(fade, element); Storyboard.SetTargetProperty(fade, "Opacity"); storyboard.Children.Add(fade);
            if (offset != 0)
            {
                element.RenderTransform = new TranslateTransform { Y = offset };
                var move = new DoubleAnimation { From = offset, To = 0, Duration = fade.Duration,
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                Storyboard.SetTarget(move, element.RenderTransform); Storyboard.SetTargetProperty(move, "Y"); storyboard.Children.Add(move);
            }
            storyboard.Completed += (s, e) => { storyboard.Stop(); element.Opacity = to; element.RenderTransform = null; completion.TrySetResult(); };
            storyboard.Begin(); await completion.Task;
        }
    }
}
