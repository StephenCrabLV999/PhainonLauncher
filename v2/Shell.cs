using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly Grid sidebar = new Grid();
        private readonly List<FrameworkElement> sidebarLabels = new List<FrameworkElement>();
        private readonly Dictionary<int, FontIcon> navIcons = new();
        private readonly Border navIndicator = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(11, 0, 0, 0), IsHitTestVisible = false };
        private readonly Grid backdrop = new Grid { IsHitTestVisible = false };
        private Grid workspace;
        private InsetClip sidebarClip;
        private double sidebarVisibleWidth;
        private double indicatorY;
        private int selectedNav = -1;
        private bool resizingSidebar;
        private readonly Dictionary<string, (DateTime Stamp, ImageSource Source)> frostedCache = new();

        private void BuildShell()
        {
            sidebarVisibleWidth = State.SidebarCollapsed ? 68 : 214;
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(sidebarVisibleWidth) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            backdrop.Children.Add(wallpaper); backdrop.Children.Add(wallpaperTint);
            Grid.SetColumnSpan(backdrop, 2); root.Children.Add(backdrop);
            sidebar.Width = 214; sidebar.HorizontalAlignment = HorizontalAlignment.Left;
            sidebarClip = ElementCompositionPreview.GetElementVisual(sidebar).Compositor.CreateInsetClip();
            sidebarClip.RightInset = (float)(214 - sidebarVisibleWidth);
            ElementCompositionPreview.GetElementVisual(sidebar).Clip = sidebarClip;
            Canvas.SetZIndex(sidebar, 2);
            sidebar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sidebar.RowDefinitions.Add(new RowDefinition());
            sidebar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = Ui.Stack(0); top.Margin = new Thickness(14, 8, 14, 0);
            var collapse = Ui.Button("折叠或展开侧边栏", () => _ = ToggleSidebar());
            collapse.Content = Ui.Icon("\uE700", 17); collapse.Width = 38; collapse.Height = 33;
            collapse.HorizontalAlignment = HorizontalAlignment.Left; collapse.BorderThickness = new Thickness(0);
            collapse.Background = Ui.Brush("00000000"); top.Children.Add(collapse);
            var brand = new Grid { Height = 48, Margin = new Thickness(0, 11, 0, 20), ColumnSpacing = 11 };
            brand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(41) }); brand.ColumnDefinitions.Add(new ColumnDefinition());
            brandIcon.Source = Ui.Image(Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png")); brandIcon.Width = brandIcon.Height = 37;
            brand.Children.Add(new Border { Width = 41, Height = 41, Child = brandIcon });
            var name = Ui.Stack(5); name.Width = 120; name.HorizontalAlignment = HorizontalAlignment.Left; name.VerticalAlignment = VerticalAlignment.Center;
            name.Children.Add(Ui.Label("Phainon", 17, true)); var subtitle = Ui.Label("LAUNCHER", 9, true, true); subtitle.CharacterSpacing = 180; name.Children.Add(subtitle);
            Grid.SetColumn(name, 1); brand.Children.Add(name); sidebarLabels.Add(name); top.Children.Add(brand); sidebar.Children.Add(top);
            var links = Ui.Stack(5); links.Margin = new Thickness(11, 0, 11, 0);
            foreach (var entry in NavigationPages.ForMode(minimal))
            {
                int i = entry.Id, target = entry.Id;
                var button = Ui.Button(entry.Name, () => SelectPage(target));
                button.Height = 43; button.Padding = new Thickness(0); button.BorderThickness = new Thickness(0);
                button.Width = sidebarVisibleWidth - 22; button.HorizontalAlignment = HorizontalAlignment.Left;
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.CornerRadius = new CornerRadius(7); button.VerticalContentAlignment = VerticalAlignment.Center;
                var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                var icon = Ui.Icon(entry.Glyph, 18); icon.Foreground = Ui.Brush(IsLight ? "1B1B1B" : "F2F2F2"); navIcons[i] = icon;
                icon.HorizontalAlignment = HorizontalAlignment.Center; icon.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(icon); var label = Ui.Label(entry.Name, 14); label.Width = 140; label.HorizontalAlignment = HorizontalAlignment.Left;
                label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(label, 1); row.Children.Add(label); sidebarLabels.Add(label); button.Content = row;
                nav[i] = button;
                if (i == 5) { button.Margin = new Thickness(11, 0, 11, 13); Grid.SetRow(button, 2); sidebar.Children.Add(button); }
                else links.Children.Add(button);
            }
            var linkScroll = Ui.Scroll(links); Grid.SetRow(linkScroll, 1); sidebar.Children.Add(linkScroll);
            Grid.SetRowSpan(navIndicator, 3); sidebar.Children.Add(navIndicator);
            foreach (var label in sidebarLabels) label.Opacity = State.SidebarCollapsed ? 0 : 1;
            sidebar.SizeChanged += (s, e) => PositionIndicator(false);
            root.Children.Add(sidebar);
            sidebar.Loaded += (s, e) => DispatcherQueue.TryEnqueue(() => PositionIndicator(false));
            workspace = new Grid(); workspace.RowDefinitions.Add(new RowDefinition { Height = new GridLength(47) }); workspace.RowDefinitions.Add(new RowDefinition());
            Grid.SetColumn(workspace, 1); root.Children.Add(workspace);
            var caption = new Grid { Padding = new Thickness(0, 0, 138, 0) };
            caption.ColumnDefinitions.Add(new ColumnDefinition()); caption.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var drag = new Grid { Background = Ui.Brush("00000000") }; caption.Children.Add(drag); SetTitleBar(drag);
            workspace.Children.Add(caption);
            void CaptionInsets()
            {
                double scale = root.XamlRoot?.RasterizationScale ?? NativeWindow.Dpi(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d;
                caption.Padding = new Thickness(0, 0, Math.Max(0, AppWindow.TitleBar.RightInset / scale), 0);
            }
            root.SizeChanged += (s, e) => CaptionInsets();
            caption.Loaded += (s, e) => { CaptionInsets(); root.XamlRoot.Changed += (sender, args) => CaptionInsets(); };
            Grid.SetRow(pageHost, 1); workspace.Children.Add(pageHost);
        }
        private void SelectPage(int target)
        {
            // The library is entered only from home; sidebar actions first return to home.
            if (page == LibraryPageId || requestedPage == LibraryPageId) target = 0;
            if (!nav.ContainsKey(target)) return;
            int old = selectedNav; selectedNav = target; PaintNavigation();
            PositionIndicator(old >= 0 && old != target, old == 5 || target == 5);
            Navigate(target);
        }
        private void PaintNavigation()
        {
            int duration = root.IsLoaded ? Ui.ColorDuration : 0;
            navIndicator.Background = Ui.TransitionBrush(navIndicator.Background, AccentColor, duration);
            foreach (var pair in nav)
            {
                pair.Value.Background = Ui.TransitionBrush(pair.Value.Background, pair.Key == selectedNav ? IsLight ? "E6E6E6" : "383838" : "00000000", duration);
                var icon = navIcons[pair.Key]; icon.Foreground = Ui.TransitionBrush(icon.Foreground, pair.Key == selectedNav ? AccentColor : IsLight ? "1B1B1B" : "F2F2F2", duration);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(pair.Value, pair.Key == selectedNav ? "当前页面" : "");
            }
        }
        private int indicatorGeneration;
        private async void PositionIndicator(bool animate, bool fade = false)
        {
            if (!nav.TryGetValue(selectedNav, out var item) || !item.IsLoaded) return;
            int generation = ++indicatorGeneration;
            double target = item.TransformToVisual(sidebar).TransformPoint(new Windows.Foundation.Point()).Y + (item.ActualHeight - 16) / 2;
            var visual = Motion.Visual(navIndicator); visual.CenterPoint = new Vector3(1.5f, 8, 0);
            int duration = animate ? Motion.Duration(Math.Min(320, State.TransitionMilliseconds)) : 0;
            float stretch = (float)Math.Clamp(1 + Math.Abs(target - indicatorY) / 150, 1, 1.7); indicatorY = target;
            await Motion.Run(navIndicator, duration, compositor =>
            {
                if (fade)
                {
                    var opacity = compositor.CreateScalarKeyFrameAnimation(); opacity.InsertExpressionKeyFrame(0, "this.StartingValue");
                    opacity.InsertKeyFrame(.45f, 0, Motion.Ease(compositor)); opacity.InsertKeyFrame(1, 1, Motion.Ease(compositor)); opacity.Duration = TimeSpan.FromMilliseconds(duration);
                    visual.StartAnimation("Opacity", opacity);
                    var position = compositor.CreateVector3KeyFrameAnimation(); position.InsertExpressionKeyFrame(0, "this.StartingValue");
                    position.InsertExpressionKeyFrame(.45f, "this.StartingValue"); position.InsertKeyFrame(.5f, new Vector3(0, (float)target, 0), compositor.CreateStepEasingFunction(1));
                    position.InsertKeyFrame(1, new Vector3(0, (float)target, 0)); position.Duration = opacity.Duration; visual.StartAnimation("Translation", position);
                }
                else
                {
                    visual.StartAnimation("Opacity", Motion.Scalar(compositor, 1, duration));
                    visual.StartAnimation("Translation", Motion.Vector(compositor, new Vector3(0, (float)target, 0), duration));
                    var scale = compositor.CreateVector3KeyFrameAnimation(); scale.InsertExpressionKeyFrame(0, "this.StartingValue");
                    scale.InsertKeyFrame(.28f, new Vector3(1, stretch, 1), Motion.Ease(compositor)); scale.InsertKeyFrame(1, Vector3.One, Motion.Ease(compositor));
                    scale.Duration = TimeSpan.FromMilliseconds(duration); visual.StartAnimation("Scale", scale);
                }
            }, () =>
            {
                if (generation != indicatorGeneration) return;
                visual.StopAnimation("Translation"); visual.StopAnimation("Opacity"); visual.StopAnimation("Scale");
                Motion.Place(visual, new Vector3(0, (float)target, 0)); visual.Opacity = 1; visual.Scale = Vector3.One;
            });
        }
        private async Task ToggleSidebar()
        {
            State.SetSidebarCollapsed(!State.SidebarCollapsed);
            if (resizingSidebar) return; resizingSidebar = true;
            try
            {
                do
                {
                    bool collapsed = State.SidebarCollapsed; double target = collapsed ? 68 : 214;
                    int duration = Motion.Duration(Math.Min(250, State.TransitionMilliseconds));
                    double before = sidebarVisibleWidth;
                    foreach (var button in nav.Values) button.Width = target - 22;
                    root.ColumnDefinitions[0].Width = new GridLength(target); workspace.UpdateLayout();
                    var contentVisual = Motion.Visual(pageHost);
                    var beforePosition = new Vector3((float)(before - target), 0, 0); Motion.Place(contentVisual, beforePosition);
                    await Motion.Run(sidebar, duration, compositor =>
                    {
                        sidebarClip.StartAnimation("RightInset", Motion.Scalar(compositor, (float)(214 - target), duration, (float)(214 - before)));
                        contentVisual.StartAnimation("Translation", Motion.Vector(compositor, Vector3.Zero, duration, beforePosition));
                        foreach (var label in sidebarLabels)
                        {
                            label.Opacity = 1;
                            var visual = ElementCompositionPreview.GetElementVisual(label);
                            visual.StartAnimation("Opacity", Motion.Scalar(compositor, collapsed ? 0 : 1, Math.Max(1, (int)(duration * .60)), collapsed ? 1 : 0, collapsed ? 0 : (int)(duration * .35)));
                        }
                    }, () =>
                    {
                        sidebarClip.StopAnimation("RightInset"); sidebarClip.RightInset = (float)(214 - target);
                        contentVisual.StopAnimation("Translation"); Motion.Place(contentVisual, Vector3.Zero);
                        foreach (var label in sidebarLabels)
                        {
                            var visual = ElementCompositionPreview.GetElementVisual(label); visual.StopAnimation("Opacity"); visual.Opacity = 1;
                            label.Opacity = collapsed ? 0 : 1;
                        }
                        sidebarVisibleWidth = target;
                    });
                } while (sidebarVisibleWidth != (State.SidebarCollapsed ? 68 : 214));
            }
            finally { resizingSidebar = false; }
        }
        private static string MixColor(string baseline, Windows.UI.Color accent, double ratio)
        {
            var color = ((SolidColorBrush)Ui.Brush(baseline)).Color;
            return ((byte)(color.R * (1 - ratio) + accent.R * ratio)).ToString("X2") + ((byte)(color.G * (1 - ratio) + accent.G * ratio)).ToString("X2") + ((byte)(color.B * (1 - ratio) + accent.B * ratio)).ToString("X2");
        }
        private ImageSource FrostedWallpaper(string path)
        {
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            if (frostedCache.TryGetValue(path, out var cached) && cached.Stamp == stamp) return cached.Source;
            return CacheFrosted(path, stamp, FrostedPixels(path));
        }
        private async Task PrepareWallpaper(Game game)
        {
            if (EffectiveTheme24 != "Wallpaper") return;
            string path = Wallpaper(game); DateTime stamp = File.GetLastWriteTimeUtc(path);
            if (frostedCache.TryGetValue(path, out var cached) && cached.Stamp == stamp) return;
            var pixels = await Task.Run(() => FrostedPixels(path)); CacheFrosted(path, stamp, pixels);
        }
        private ImageSource CacheFrosted(string path, DateTime stamp, (int Width, int Height, byte[] Pixels) data)
        {
            var source = new WriteableBitmap(data.Width, data.Height);
            using (var stream = source.PixelBuffer.AsStream()) stream.Write(data.Pixels, 0, data.Pixels.Length); source.Invalidate();
            if (frostedCache.Count >= 4) frostedCache.Clear(); frostedCache[path] = (stamp, source); return source;
        }
        private static (int Width, int Height, byte[] Pixels) FrostedPixels(string path)
        {
            using var original = System.Drawing.Image.FromFile(path);
            double scale = 192d / Math.Max(original.Width, original.Height);
            int width = Math.Max(1, (int)(original.Width * scale)), height = Math.Max(1, (int)(original.Height * scale));
            using var bitmap = new System.Drawing.Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap)) graphics.DrawImage(original, 0, 0, width, height);
            var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, width, height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            byte[] pixels = new byte[width * height * 4]; Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); bitmap.UnlockBits(data);
            byte[] temporary = new byte[pixels.Length]; const int radius = 5;
            for (int pass = 0; pass < 4; pass++)
            {
                bool horizontal = pass % 2 == 0;
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) for (int channel = 0; channel < 4; channel++)
                {
                    int sum = 0;
                    for (int offset = -radius; offset <= radius; offset++) { int xx = horizontal ? Math.Clamp(x + offset, 0, width - 1) : x, yy = horizontal ? y : Math.Clamp(y + offset, 0, height - 1); sum += pixels[(yy * width + xx) * 4 + channel]; }
                    temporary[(y * width + x) * 4 + channel] = (byte)(sum / (radius * 2 + 1));
                }
                (pixels, temporary) = (temporary, pixels);
            }
            return (width, height, pixels);
        }
        private Task AddHeroArt(Grid hero, bool right, Game game)
        {
            var picture = new Grid { IsHitTestVisible = false };
            var art = new Grid { IsHitTestVisible = false }; picture.Children.Add(art);
            var compositor = ElementCompositionPreview.GetElementVisual(art).Compositor;
            var surface = LoadedImageSurface.StartLoadFromUri(new Uri(Wallpaper(game)), new Windows.Foundation.Size(1920, 1080));
            var pictureReady = new TaskCompletionSource();
            surface.LoadCompleted += (s, e) =>
            {
                if (e.Status == LoadedImageSourceLoadStatus.Success) pictureReady.TrySetResult();
                else pictureReady.TrySetException(new IOException("无法读取游戏背景图片，请在设置中重新选择。"));
            };
            var source = compositor.CreateSurfaceBrush(surface); source.Stretch = CompositionStretch.UniformToFill;
            CompositionBrush brush = source;
            LoadedImageSurface maskSurface = null; CompositionSurfaceBrush edgeMask = null;
            Task maskReady = Task.CompletedTask;
            if (EffectiveTheme24 == "Wallpaper")
            {
                string maskPath = Path.Combine(AppStorage.Cache("Home"), "hero-edge-mask.png");
                if (!File.Exists(maskPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(maskPath));
                    using var mask = new System.Drawing.Bitmap(256, 256);
                    static double Fade(double position, double start, double end) => Math.Clamp(Math.Min(position / start, (1 - position) / (1 - end)), 0, 1);
                    for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) mask.SetPixel(x, y, System.Drawing.Color.FromArgb((int)(255 * Fade(x / 255d, .05, .95) * Fade(y / 255d, .115, .92)), 255, 255, 255));
                    mask.Save(maskPath, System.Drawing.Imaging.ImageFormat.Png);
                }
                var maskCompletion = new TaskCompletionSource(); maskReady = maskCompletion.Task;
                maskSurface = LoadedImageSurface.StartLoadFromUri(new Uri(maskPath));
                maskSurface.LoadCompleted += (s, e) =>
                {
                    if (e.Status == LoadedImageSourceLoadStatus.Success) maskCompletion.TrySetResult();
                    else maskCompletion.TrySetException(new IOException("无法读取背景渐变遮罩。"));
                };
                edgeMask = compositor.CreateSurfaceBrush(maskSurface); edgeMask.Stretch = CompositionStretch.Fill;
                var masked = compositor.CreateMaskBrush(); masked.Source = source; masked.Mask = edgeMask; brush = masked;
            }
            var visual = compositor.CreateSpriteVisual(); visual.Brush = brush; visual.RelativeSizeAdjustment = Vector2.One;
            ElementCompositionPreview.SetElementChildVisual(art, visual);
            var shade = compositor.CreateLinearGradientBrush(); shade.StartPoint = new Vector2(right ? 1 : 0, 1); shade.EndPoint = new Vector2(right ? .11f : .89f, .10f);
            shade.ColorStops.Add(compositor.CreateColorGradientStop(0, ColorHelper.FromArgb(238, 8, 12, 20)));
            shade.ColorStops.Add(compositor.CreateColorGradientStop(.25f, ColorHelper.FromArgb(205, 8, 12, 20)));
            shade.ColorStops.Add(compositor.CreateColorGradientStop(.56f, ColorHelper.FromArgb(54, 8, 12, 20))); shade.ColorStops.Add(compositor.CreateColorGradientStop(.82f, Colors.Transparent));
            CompositionBrush shadeBrush = shade;
            if (edgeMask != null)
            {
                var maskedShade = compositor.CreateMaskBrush(); maskedShade.Source = shade; maskedShade.Mask = edgeMask; shadeBrush = maskedShade;
            }
            var shadeVisual = compositor.CreateSpriteVisual(); shadeVisual.Brush = shadeBrush; shadeVisual.RelativeSizeAdjustment = Vector2.One;
            var visuals = compositor.CreateContainerVisual(); visuals.RelativeSizeAdjustment = Vector2.One;
            visuals.Children.InsertAtBottom(visual); visuals.Children.InsertAtTop(shadeVisual); ElementCompositionPreview.SetElementChildVisual(art, visuals);
            if (EffectiveTheme24 == "Wallpaper") picture.Opacity = Math.Min(1, State.BackgroundTransparency / 31d);
            hero.Children.Add(picture);
            hero.Unloaded += (s, e) => { ElementCompositionPreview.SetElementChildVisual(art, null); visuals.Dispose(); visual.Dispose(); shadeVisual.Dispose(); surface.Dispose(); maskSurface?.Dispose(); };
            return Task.WhenAll(pictureReady.Task, maskReady);
        }
    }
}
