using System;
using System.IO;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Phainon
{
    internal static class FlowUi
    {
        internal static Button Button(string text, Action action, bool primary = false, string icon = null)
        {
            var button = new Button { MinHeight = 40, Padding = new Thickness(16, 0, 16, 0), CornerRadius = new CornerRadius(8), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            var content = Ui.Horizontal(8); if (icon != null) content.Children.Add(Ui.Icon(icon, 15)); content.Children.Add(Ui.Label(text, 14, true)); button.Content = content;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, text);
            if (primary) { button.Style = (Style)Application.Current.Resources["AccentButtonStyle"]; button.Background = Ui.Brush("97C2F3"); button.Foreground = Ui.Brush("112035"); }
            button.Click += (s, e) => action(); return button;
        }
        internal static Border Card(UIElement child, double padding = 18) => new Border { Child = child, Padding = new Thickness(padding), CornerRadius = new CornerRadius(12), Background = Ui.Brush("AD2D3038"), BorderBrush = Ui.Brush("16FFFFFF"), BorderThickness = new Thickness(1) };
        internal static ToggleSwitch Toggle(bool value, string name)
        {
            var toggle = new ToggleSwitch { IsOn = value, OnContent = "", OffContent = "", Width = 44, MinWidth = 0 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, name); return toggle;
        }
        internal static void Configure(Window window, Grid root, string title, int width = 1060, int height = 760)
        {
            root.RequestedTheme = ElementTheme.Dark; root.Background = Ui.Brush("202126");
            root.Resources["ContentControlThemeFontFamily"] = new FontFamily(L10n.Font);
            root.Loaded += (s, e) => LocalizedUi.Apply(root);
            root.Resources["SystemAccentColor"] = ColorHelper.FromArgb(255, 151, 194, 243);
            root.Resources["AccentFillColorDefaultBrush"] = Ui.Brush("97C2F3");
            root.Resources["ToggleSwitchFillOn"] = Ui.Brush("97C2F3");
            root.Resources["ToggleSwitchFillOnPointerOver"] = Ui.Brush("AFD0F7");
            root.Resources["ToggleSwitchFillOnPressed"] = Ui.Brush("80ACE0");
            window.Title = title; window.Content = root; window.ExtendsContentIntoTitleBar = true;
            window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "launcher.ico"));
            double scale = NativeWindow.Dpi(WinRT.Interop.WindowNative.GetWindowHandle(window)) / 96d;
            var area = DisplayArea.GetFromWindowId(window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            window.AppWindow.Resize(new SizeInt32(Math.Min(area.Width, (int)(width * scale)), Math.Min(area.Height, (int)(height * scale))));
            window.AppWindow.Move(new PointInt32(area.X + (area.Width - window.AppWindow.Size.Width) / 2, area.Y + (area.Height - window.AppWindow.Size.Height) / 2));
            window.AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent; window.AppWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent; window.AppWindow.TitleBar.ButtonForegroundColor = Colors.White;
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) }); root.RowDefinitions.Add(new RowDefinition());
            var caption = new Grid { Padding = new Thickness(18, 0, 148, 0), Background = Ui.Brush("00000000") }; caption.Children.Add(Ui.Label(title, 12, false, true)); root.Children.Add(caption); window.SetTitleBar(caption);
        }
    }
}
