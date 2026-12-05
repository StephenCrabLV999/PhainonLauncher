using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class Palette
        {
            public BitmapSource Wallpaper;
            public bool FollowWallpaper;
            public readonly SolidColorBrush Surface = new SolidColorBrush();
            public readonly SolidColorBrush Selection = new SolidColorBrush();
            public readonly SolidColorBrush Outline = new SolidColorBrush();
            public readonly SolidColorBrush Accent = new SolidColorBrush();
            public readonly SolidColorBrush OnAccent = new SolidColorBrush();
        }

        private readonly Palette palette = new Palette();
        private readonly Grid interiorBackdrop = new Grid { ClipToBounds = true, IsHitTestVisible = false };
        private readonly SolidColorBrush glassPanel = new SolidColorBrush();
        private readonly Grid homeArtwork = new Grid { ClipToBounds = true, IsHitTestVisible = false, Opacity = 0 };
        private readonly Border interiorArt = new Border { IsHitTestVisible = false };
        private readonly SolidColorBrush interiorShade = new SolidColorBrush();
        private BitmapSource displayedHero, displayedBackdrop;
        private Thickness heroMargin;
        private bool heroOnRight;
        private BitmapSource themedWallpaper;
        private BitmapSource frostedWallpaper;
        private Color wallpaperHue;

        private BitmapSource LoadWallpaper(Game entry, int width = 0)
        {
            string path = state.WallpaperPath(entry);
            if (File.Exists(path))
            {
                try { using (var file = File.OpenRead(path)) return DecodeImage(file, width); }
                catch (IOException) { }
                catch (FormatException) { }
                catch (NotSupportedException) { }
            }
            using (var stream = Resource(entry.IsRail ? "Phainon.RailBackground" : "Phainon.GenshinBackground"))
                return DecodeImage(stream, width);
        }

        private void RefreshPalette()
        {
            BitmapSource image = themedWallpaper ?? LoadWallpaper(game, WallpaperDecodeWidth());
            if (themedWallpaper != image)
            {
                themedWallpaper = image;
                wallpaperHue = SampleWallpaper(image);
                frostedWallpaper = null;
            }
            string mode = state.ThemeMode;
            bool follow = mode == "Wallpaper";
            if (follow && frostedWallpaper == null) frostedWallpaper = BlurWallpaper(image);
            if (!follow) frostedWallpaper = null;
            Color custom = ReadThemeColor();
            bool light = mode == "Light" || (mode == "System" && IsSystemLight())
                || (mode == "Custom" && Luminance(custom) >= .44);
            Color hue = follow ? wallpaperHue : mode == "Custom" ? custom : ParseColor("#0078D4");
            double tint = follow || mode == "Custom" ? 1 : 0;
            Canvas.Color = Mix(light ? "#F3F3F3" : "#202020", hue, .045 * tint);
            Ink.Color = ParseColor(light ? "#1B1B1B" : "#F5F5F5");
            Muted.Color = ParseColor(light ? "#616161" : "#B8B8B8");
            Line.Color = ParseColor(light ? "#16000000" : "#14FFFFFF");
            Error.Color = ParseColor(light ? "#A52234" : "#FFB3B0");
            palette.Wallpaper = image;
            palette.FollowWallpaper = follow;
            palette.Surface.Color = Mix(light ? "#FFFFFF" : "#2B2B2B", hue, .065 * tint);
            palette.Selection.Color = Mix(light ? "#E6E6E6" : "#383838", hue, .10 * tint);
            palette.Outline.Color = ParseColor(light ? "#33000000" : "#38FFFFFF");
            palette.Accent.Color = Mix(light ? "#0067C0" : "#60CDFF", hue, .60 * tint);
            palette.OnAccent.Color = ParseColor(Luminance(palette.Accent.Color) > .40 ? "#111111" : "#FFFFFF");
            wishGoldText.Color = ParseColor(light ? "#8B4C0B" : "#FFC46D");
            wishPurpleText.Color = ParseColor(light ? "#663CA6" : "#C7A7FB");
            Resources["WallpaperPanel"] = palette.Surface.GetAsFrozen();
            Resources["WallpaperAccent"] = palette.Accent.GetAsFrozen();
            Resources["ThemeOnAccent"] = palette.OnAccent.GetAsFrozen();
            Resources["ThemeInk"] = Ink.GetAsFrozen();
            Resources["ThemeMuted"] = Muted.GetAsFrozen();
            Resources["ThemeLine"] = Line.GetAsFrozen();
            Resources["ThemeSelection"] = palette.Selection.GetAsFrozen();
            Resources["ThemeOutline"] = palette.Outline.GetAsFrozen();
            Resources["WishGoldText"] = wishGoldText.GetAsFrozen();
            Resources["WishPurpleText"] = wishPurpleText.GetAsFrozen();
            Resources["ThemeInput"] = new SolidColorBrush(Mix(light ? "#FAFAFA" : "#343434", hue, .03 * tint));
            Resources["ThemeHover"] = ColorOf(light ? "#09000000" : "#0CFFFFFF");
            Resources["ThemePressed"] = ColorOf(light ? "#14000000" : "#18000000");
            Resources["ThemeFlyout"] = ColorOf(light ? "#F7FAFAFA" : "#F72C2C2C");
            Resources["ThemeSwitchTrack"] = ColorOf(light ? "#1A000000" : "#12FFFFFF");
            Color sidebarColor = Mix(light ? "#EEEEEE" : "#1B1B1B", hue, .06 * tint);
            sidebarSurface.Background = Canvas;
            sidebarWallpaper.Source = frostedWallpaper;
            sidebarWallpaper.Visibility = follow ? Visibility.Visible : Visibility.Collapsed;
            sidebarTint.Background = new SolidColorBrush(Color.FromArgb(follow ? (byte)217 : (byte)255,
                sidebarColor.R, sidebarColor.G, sidebarColor.B));
            if (interiorBackdrop.Children.Count == 0)
            {
                interiorBackdrop.Children.Add(interiorArt);
                interiorBackdrop.Children.Add(new Border { Background = interiorShade });
            }
            if (displayedBackdrop != frostedWallpaper)
            {
                displayedBackdrop = frostedWallpaper;
                interiorArt.Background = follow ? new ImageBrush(frostedWallpaper) { Stretch = Stretch.UniformToFill } : null;
            }
            interiorBackdrop.Visibility = follow ? Visibility.Visible : Visibility.Collapsed;
            homeArtwork.Visibility = follow ? Visibility.Visible : Visibility.Collapsed;
            double heroOpacity = page == HomePage ? 1 : 0;
            if ((double)homeArtwork.GetAnimationBaseValue(OpacityProperty) != heroOpacity)
            {
                double current = homeArtwork.Opacity;
                homeArtwork.BeginAnimation(OpacityProperty, null);
                homeArtwork.Opacity = heroOpacity;
                if (follow && transitioning && SystemParameters.ClientAreaAnimation)
                    homeArtwork.BeginAnimation(OpacityProperty, new DoubleAnimation(current, heroOpacity,
                        TimeSpan.FromMilliseconds(state.TransitionMilliseconds * .60)) { FillBehavior = FillBehavior.Stop });
            }
            ApplyTransparency(state.BackgroundTransparency, ModuleTransparency(page, state.DefaultModuleTransparency));
            PaintNavigation();
        }

        private int WallpaperDecodeWidth()
        {
            double physicalWidth = SystemParameters.PrimaryScreenWidth * VisualTreeHelper.GetDpi(this).DpiScaleX;
            return Math.Min(2560, (int)Math.Max(1280, physicalWidth));
        }

        private int ModuleTransparency(int module, int global)
        {
            int own = state.ModuleTransparency(module);
            return own >= 0 ? own : global;
        }

        private Action CaptureHomeArtwork()
        {
            var workspace = homeArtwork.Parent as Grid;
            if (!transitioning || !palette.FollowWallpaper || workspace == null) return () => { };
            var oldHero = new Grid { ClipToBounds = true, IsHitTestVisible = false, Margin = homeArtwork.Margin };
            AddHeroWallpaper(oldHero, state.LaunchAreaOnRight);
            oldHero.Children[0].Opacity = Math.Min(1, state.BackgroundTransparency / 31.0);
            var oldBackdrop = new Grid { IsHitTestVisible = false };
            oldBackdrop.Children.Add(new Border { Background = interiorArt.Background });
            oldBackdrop.Children.Add(new Border { Background = interiorShade.CloneCurrentValue() });
            var oldSidebar = new Grid { IsHitTestVisible = false };
            oldSidebar.Children.Add(new Image { Source = sidebarWallpaper.Source, Stretch = sidebarWallpaper.Stretch });
            oldSidebar.Children.Add(new Border { Background = sidebarTint.Background });
            return () =>
            {
                Grid.SetRow(oldHero, 1);
                workspace.Children.Insert(workspace.Children.IndexOf(homeArtwork) + 1, oldHero);
                interiorBackdrop.Children.Add(oldBackdrop);
                sidebarBackdrop.Children.Add(oldSidebar);
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(state.TransitionMilliseconds * .6)) {
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                }.CreateClock();
                fade.Completed += (s, e) =>
                {
                    workspace.Children.Remove(oldHero);
                    interiorBackdrop.Children.Remove(oldBackdrop);
                    sidebarBackdrop.Children.Remove(oldSidebar);
                };
                foreach (var layer in new[] { oldHero, oldBackdrop, oldSidebar }) layer.ApplyAnimationClock(OpacityProperty, fade);
            };
        }

        private Color ModuleColor(int transparency)
        {
            if (transparency < 0) transparency = LauncherState.ThemeModuleTransparency;
            byte opacity = (byte)Math.Round(255 * (1 - transparency / 100.0));
            Color surface = palette.Surface.Color;
            return Color.FromArgb(opacity, surface.R, surface.G, surface.B);
        }

        private void ApplyTransparency(int background, int modules)
        {
            // Limit wallpaper brightness behind text even at maximum transparency.
            Color canvas = Canvas.Color;
            double visible = background <= 31 ? background * .007 : .217 + (background - 31) * .183 / 69;
            interiorShade.Color = Color.FromArgb((byte)Math.Round(255 * (1 - visible)), canvas.R, canvas.G, canvas.B);
            if (homeArtwork.Children.Count > 0) homeArtwork.Children[0].Opacity = Math.Min(1, background / 31.0);
            glassPanel.Color = ModuleColor(modules);
        }

        private Color ReadThemeColor()
        {
            try { return ParseColor(state.ThemeColor); }
            catch (FormatException) { return ParseColor("#798CDC"); }
        }

        private static bool IsSystemLight()
        {
            object value = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return !(value is int) || (int)value != 0;
        }

        private void WatchSystemTheme()
        {
            UserPreferenceChangedEventHandler changed = (sender, args) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (state.ThemeMode != "System" || !IsLoaded) return;
                RefreshPalette();
                if (page == HomePage) RenderHome();
            }));
            SystemEvents.UserPreferenceChanged += changed;
            Closed += (sender, args) => SystemEvents.UserPreferenceChanged -= changed;
        }

        private static Color SampleWallpaper(BitmapSource image)
        {
            var small = new TransformedBitmap(image, new ScaleTransform(32d / image.PixelWidth, 18d / image.PixelHeight));
            var pixels = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
            int stride = pixels.PixelWidth * 4;
            var bytes = new byte[stride * pixels.PixelHeight];
            pixels.CopyPixels(bytes, stride, 0);
            double sumR = 0, sumG = 0, sumB = 0, total = 0;
            for (int i = 0; i < bytes.Length; i += 4)
            {
                int r = bytes[i + 2], g = bytes[i + 1], b = bytes[i];
                int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                double weight = max >= 35 && max <= 248 ? max - min : 0;
                sumR += r * weight;
                sumG += g * weight;
                sumB += b * weight;
                total += weight;
            }
            var hue = total > 0 ? Color.FromRgb((byte)(sumR / total), (byte)(sumG / total), (byte)(sumB / total))
                : ParseColor("#7489D9");
            int peak = Math.Max(hue.R, Math.Max(hue.G, hue.B));
            if (peak > 0) hue = Color.FromRgb((byte)(255 * hue.R / peak), (byte)(255 * hue.G / peak), (byte)(255 * hue.B / peak));
            return hue;
        }

        private static BitmapSource BlurWallpaper(BitmapSource image)
        {
            double scale = 192d / Math.Max(image.PixelWidth, image.PixelHeight);
            var small = new TransformedBitmap(image, new ScaleTransform(scale, scale));
            var source = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
            int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
            var pixels = new byte[stride * height];
            var temporary = new byte[pixels.Length];
            source.CopyPixels(pixels, stride, 0);
            for (int pass = 0; pass < 2; pass++)
            {
                BlurLines(pixels, temporary, height, width, stride, 4);
                BlurLines(temporary, pixels, width, height, 4, stride);
            }
            var blurred = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            blurred.Freeze();
            return blurred;
        }

        private static void BlurLines(byte[] input, byte[] output, int lines, int length, int nextLine, int nextPixel)
        {
            const int radius = 3, count = 2 * radius + 1;
            for (int line = 0; line < lines; line++)
            {
                for (int channel = 0; channel < 4; channel++)
                {
                    int start = line * nextLine + channel;
                    int sum = input[start] * (radius + 1);
                    for (int i = 1; i <= radius; i++) sum += input[start + Math.Min(i, length - 1) * nextPixel];
                    for (int i = 0; i < length; i++)
                    {
                        output[start + i * nextPixel] = (byte)(sum / count);
                        sum -= input[start + Math.Max(0, i - radius) * nextPixel];
                        sum += input[start + Math.Min(length - 1, i + radius + 1) * nextPixel];
                    }
                }
            }
        }

        private static Color ParseColor(string text)
        {
            return (Color)ColorConverter.ConvertFromString(text);
        }

        private static Color Mix(string source, Color target, double opacity)
        {
            var basis = ParseColor(source);
            return Color.FromRgb(
                (byte)(basis.R + (target.R - basis.R) * opacity),
                (byte)(basis.G + (target.G - basis.G) * opacity),
                (byte)(basis.B + (target.B - basis.B) * opacity));
        }

        private static double Luminance(Color color)
        {
            return .2126 * color.ScR + .7152 * color.ScG + .0722 * color.ScB;
        }

        private void AddHeroWallpaper(Grid hero, bool onRight)
        {
            var picture = new Grid {
                Background = new ImageBrush(palette.Wallpaper) { Stretch = Stretch.UniformToFill },
                IsHitTestVisible = false
            };
            picture.Children.Add(new Border { Background = new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(Color.FromArgb(238, 8, 12, 20), 0),
                new GradientStop(Color.FromArgb(205, 8, 12, 20), .25),
                new GradientStop(Color.FromArgb(54, 8, 12, 20), .56),
                new GradientStop(Colors.Transparent, .82)
            }, new Point(onRight ? 1 : 0, 1), new Point(onRight ? .11 : .89, .10)) });
            if (palette.FollowWallpaper)
            {
                picture.OpacityMask = EdgeFade(true, .115, .92);
                var faded = new Border { Child = picture, OpacityMask = EdgeFade(false, .05, .95), IsHitTestVisible = false };
                hero.Children.Add(faded);
            }
            else
            {
                hero.Children.Add(picture);
                hero.SizeChanged += (s, e) => hero.Clip = new RectangleGeometry(new Rect(hero.RenderSize), 15, 15);
                hero.Children.Add(new Border { BorderBrush = palette.Outline, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(15), IsHitTestVisible = false });
            }
        }

        private static Brush EdgeFade(bool vertical, double fadeIn, double fadeOut)
        {
            return new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, fadeIn),
                new GradientStop(Colors.Black, fadeOut), new GradientStop(Colors.Transparent, 1)
            }, new Point(0, 0), vertical ? new Point(0, 1) : new Point(1, 0));
        }

        private FrameworkElement CreateThemeSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("主题", "\uE790", 16));
            var choices = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var modes = new[] { "Dark", "Light", "System", "Custom", "Wallpaper" };
            var titles = new[] { "深色", "浅色", "跟随系统", "自定义颜色", "跟随主题" };
            var buttons = new RadioButton[modes.Length];
            Button custom = null;
            Action paint = () =>
            {
                for (int index = 0; index < buttons.Length; index++)
                {
                    bool selected = state.ThemeMode == modes[index];
                    buttons[index].IsChecked = selected;
                    System.Windows.Automation.AutomationProperties.SetItemStatus(buttons[index], selected ? "当前主题" : "");
                }
                UpdateColorButton(custom, ReadThemeColor());
            };
            for (int index = 0; index < modes.Length; index++)
            {
                string mode = modes[index];
                var button = new RadioButton { Content = titles[index], GroupName = "LauncherTheme" };
                button.Click += (s, e) => Run(() =>
                {
                    if (mode == "Custom" && state.ThemeMode != "Custom")
                    {
                        EditThemeColor(paint);
                        paint();
                        return;
                    }
                    state.SetTheme(mode, state.ThemeColor);
                    RefreshPalette();
                    paint();
                });
                button.Margin = new Thickness(0, 0, 18, 10);
                buttons[index] = button;
                choices.Children.Add(button);
            }
            content.Children.Add(choices);
            custom = ColorButton("打开主题调色盘", ReadThemeColor(), () => EditThemeColor(paint));
            custom.HorizontalAlignment = HorizontalAlignment.Left;
            custom.Margin = new Thickness(0, 4, 0, 0);
            content.Children.Add(custom);
            paint();
            var panel = PanelBox(content, 20);
            panel.Margin = new Thickness(0, 0, 0, 14);
            return panel;
        }

        private void EditThemeColor(Action paint)
        {
            string previousMode = state.ThemeMode;
            Color? result = PickColor("主题调色盘", ReadThemeColor(), ParseColor("#798CDC"), false);
            if (result == null) return;
            state.SetTheme("Custom", ColorHex(result.Value, false));
            RefreshPalette();
            paint();
            SetStatus(previousMode == "Custom" ? "主题颜色已更新。" : "已切换到自定义颜色。");
        }

        private void PaintNavigation()
        {
            for (int i = 0; i < nav.Count; i++)
            {
                bool selected = i == navigationTarget;
                nav[i].Background = selected ? palette.Selection : Transparent;
                nav[i].Foreground = selected ? palette.Accent : Muted;
            }
        }

        private FrameworkElement CreateWallpaperSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("游戏背景", "\uE91B", 16));
            foreach (Game entry in Game.All)
            {
                var preview = new Border { Width = 160, Height = 90,
                    CornerRadius = new CornerRadius(8), Background = palette.Surface,
                    BorderBrush = Line, BorderThickness = new Thickness(1) };
                preview.Loaded += (s, e) => LoadWallpaperPreview(entry, preview);
                var details = new StackPanel();
                var name = new StackPanel { Orientation = Orientation.Horizontal };
                name.Children.Add(new Image { Source = GameIcon(entry), Width = 22, Height = 22,
                    Margin = new Thickness(0, 0, 8, 0) });
                name.Children.Add(Label(entry.Name, 14, Ink, FontWeights.SemiBold));
                details.Children.Add(name);
                var tools = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
                var reset = Action("恢复默认", null, (s, e) => Run(() =>
                {
                    state.SetWallpaper(entry, null);
                    ApplyWallpaper(entry, preview);
                }));
                reset.Margin = new Thickness(8, 0, 0, 0);
                reset.VerticalAlignment = VerticalAlignment.Center;
                var choose = Action("选择图片", "\uE8B7", (s, e) => Run(() =>
                {
                    var picker = new OpenFileDialog { Title = "选择" + entry.Name + "背景", Filter = "图片|*.jpg;*.jpeg;*.png;*.bmp",
                        CheckFileExists = true };
                    if (ShowFileDialog(picker) != true) return;
                    using (var image = System.Drawing.Image.FromFile(picker.FileName))
                        state.SetWallpaper(entry, IconAssets.Wallpaper(image));
                    ApplyWallpaper(entry, preview);
                }));
                choose.VerticalAlignment = VerticalAlignment.Center;
                tools.Children.Add(choose);
                tools.Children.Add(reset);
                details.Children.Add(tools);
                var row = SettingsRow(details, preview, 100);
                content.Children.Add(row);
            }
            var box = PanelBox(content, 20);
            box.Margin = new Thickness(0, 0, 0, 12);
            return box;
        }

        private void ApplyWallpaper(Game entry, Border preview)
        {
            LoadWallpaperPreview(entry, preview);
            if (entry == game)
            {
                themedWallpaper = null;
                RefreshPalette();
            }
            SetStatus(entry.Name + "的背景已更新。");
        }

        private async void LoadWallpaperPreview(Game entry, Border preview)
        {
            object request = new object();
            preview.Tag = request;
            try
            {
                var image = await Task.Run(() => LoadWallpaper(entry, 192));
                if (preview.Tag == request && preview.IsLoaded)
                    preview.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception error)
            {
                if (preview.Tag == request && preview.IsLoaded) SetStatus("无法加载背景预览：" + error.Message, true);
            }
        }
    }
}
