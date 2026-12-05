using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class Screenshot
        {
            internal string Path;
            internal DateTime Taken;
        }

        private static readonly HashSet<string> ScreenshotExtensions = new HashSet<string>(
            new[] { ".png", ".jpg", ".jpeg", ".bmp", ".webp" }, StringComparer.OrdinalIgnoreCase);

        private void OpenScreenshotAlbum(Game target)
        {
            if (minimalMode) return;
            string directory = File.Exists(state.GamePath(target)) ? state.ScreenshotDirectory(target) : null;
            var dialog = new Window { Owner = this, Title = target.ShortName + "截图相册",
                Width = 900, Height = 650, MinWidth = 540, MinHeight = 360, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Foreground = Ink, FontFamily = FontFamily, Resources = Resources };
            var page = new DockPanel { Margin = new Thickness(18, 7, 18, 18) };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var folder = Action("打开截图目录", "\uE8B7", (s, e) => Run(() => state.OpenScreenshots(target)));
            folder.IsEnabled = directory != null;
            DockPanel.SetDock(folder, Dock.Right);
            header.Children.Add(folder);
            header.Children.Add(SectionTitle(target.ShortName + "截图相册", "\uEB9F", 22));
            DockPanel.SetDock(header, Dock.Top);
            page.Children.Add(header);
            var stage = new Grid();
            var message = Label(directory == null ? "请先在设置中添加游戏路径。" : "正在读取截图…", 14, Muted);
            message.Margin = new Thickness(0, 5, 0, 10);
            DockPanel.SetDock(message, Dock.Top);
            page.Children.Add(message);
            page.Children.Add(stage);
            dialog.Content = page;

            var gallery = new ListBox { Background = Transparent, BorderThickness = new Thickness(0),
                Visibility = Visibility.Collapsed, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                FocusVisualStyle = null };
            ScrollViewer.SetPanningMode(gallery, PanningMode.VerticalOnly);
            ScrollViewer.SetHorizontalScrollBarVisibility(gallery, ScrollBarVisibility.Disabled);
            ScrollViewer.SetCanContentScroll(gallery, true);
            VirtualizingPanel.SetIsVirtualizing(gallery, true);
            VirtualizingPanel.SetVirtualizationMode(gallery, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(gallery, ScrollUnit.Pixel);
            VirtualizingPanel.SetCacheLengthUnit(gallery, VirtualizationCacheLengthUnit.Pixel);
            VirtualizingPanel.SetCacheLength(gallery, new VirtualizationCacheLength(145));
            var rowTemplate = new FrameworkElementFactory(typeof(ScreenshotRowView));
            gallery.ItemTemplate = new DataTemplate { VisualTree = rowTemplate };
            var container = new Style(typeof(ListBoxItem));
            container.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            container.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            var rowContent = new FrameworkElementFactory(typeof(ContentPresenter));
            container.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = rowContent }));
            gallery.ItemContainerStyle = container;
            gallery.Resources.Add(typeof(ScrollBar), Application.Current.FindResource("VerticalOptionsScrollBar"));
            stage.Children.Add(gallery);
            var viewer = new DockPanel { Visibility = Visibility.Collapsed };
            var controls = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var back = Action("返回相册", null, (s, e) => { });
            DockPanel.SetDock(back, Dock.Left);
            controls.Children.Add(back);
            var arrows = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            int selected = -1, columns = 0;
            int previewRequest = 0;
            double galleryOffset = 0;
            Screenshot[] screenshots = new Screenshot[0];
            var image = new Image { Stretch = Stretch.Uniform };
            var imageState = Label("", 14, Muted);
            imageState.HorizontalAlignment = HorizontalAlignment.Center;
            imageState.VerticalAlignment = VerticalAlignment.Center;
            var picture = new Grid();
            picture.Background = ColorOf("#14151F");
            picture.Children.Add(image);
            picture.Children.Add(imageState);
            var cancellation = new CancellationTokenSource();
            CancellationToken token = cancellation.Token;
            var thumbnailSlots = new SemaphoreSlim(3);
            dialog.Closed += (s, e) => cancellation.Cancel();
            Action<int> view = null;
            var previous = Action("上一张", null, (s, e) => view(selected - 1));
            var next = Action("下一张", null, (s, e) => view(selected + 1));
            next.Margin = new Thickness(7, 0, 0, 0);
            arrows.Children.Add(previous);
            arrows.Children.Add(next);
            var openImage = Action("用系统应用打开", "\uE8A7", (s, e) => Run(() =>
            {
                if (selected < 0) return;
                using (Process.Start(new ProcessStartInfo(screenshots[selected].Path) { UseShellExecute = true })) { }
            }));
            openImage.Margin = new Thickness(9, 0, 0, 0);
            arrows.Children.Add(openImage);
            controls.Children.Add(arrows);
            DockPanel.SetDock(controls, Dock.Top);
            viewer.Children.Add(controls);
            viewer.Children.Add(picture);
            stage.Children.Add(viewer);
            view = async index =>
            {
                if (index < 0 || index >= screenshots.Length) return;
                if (selected < 0)
                {
                    var scroller = AlbumScroller(gallery);
                    galleryOffset = scroller == null ? 0 : scroller.VerticalOffset;
                }
                selected = index;
                int request = ++previewRequest;
                var current = screenshots[index];
                gallery.Visibility = Visibility.Collapsed;
                viewer.Visibility = Visibility.Visible;
                previous.IsEnabled = index > 0;
                next.IsEnabled = index < screenshots.Length - 1;
                message.Text = (index + 1) + " / " + screenshots.Length + " · " + Path.GetFileName(current.Path) +
                    " · " + current.Taken.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                image.Source = null;
                imageState.Text = "正在加载图片…";
                int width = Math.Min(2560, Math.Max(900, (int)(picture.ActualWidth * VisualTreeHelper.GetDpi(dialog).DpiScaleX)));
                BitmapSource full = await Task.Run(() => ReadScreenshotImage(current.Path, width));
                if (token.IsCancellationRequested || previewRequest != request) return;
                image.Source = full;
                imageState.Text = full == null ? "这张截图无法读取。" : "";
            };
            back.Click += (s, e) =>
            {
                selected = -1;
                previewRequest++;
                image.Source = null;
                viewer.Visibility = Visibility.Collapsed;
                gallery.Visibility = Visibility.Visible;
                message.Text = screenshots.Length + " 张截图";
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
                {
                    var scroller = AlbumScroller(gallery);
                    if (scroller != null) scroller.ScrollToVerticalOffset(galleryOffset);
                }));
            };
            dialog.PreviewKeyDown += (s, e) =>
            {
                if (selected < 0) return;
                if (e.Key == Key.Left) view(selected - 1);
                else if (e.Key == Key.Right) view(selected + 1);
                else return;
                e.Handled = true;
            };

            Action populate = () =>
            {
                int nextColumns = Math.Max(1, (int)Math.Max(0, gallery.ActualWidth - 20) / 158);
                if (columns == nextColumns || screenshots.Length == 0) return;
                columns = nextColumns;
                gallery.ItemsSource = ScreenshotRows(screenshots, columns).Select(row =>
                {
                    row.Owner = this;
                    row.Open = view;
                    row.Slots = thumbnailSlots;
                    row.Closing = token;
                    return row;
                }).ToArray();
            };
            gallery.SizeChanged += (s, e) => populate();
            dialog.Loaded += async (s, e) =>
            {
                if (directory == null) return;
                try
                {
                    screenshots = await Task.Run(() => FindScreenshots(directory, token));
                    if (token.IsCancellationRequested) return;
                    message.Text = screenshots.Length == 0 ? "截图目录中暂无图片。" : screenshots.Length + " 张截图";
                    gallery.Visibility = screenshots.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                    populate();
                }
                catch (Exception error)
                {
                    if (!(error is IOException) && !(error is UnauthorizedAccessException)) throw;
                    if (!token.IsCancellationRequested) message.Text = "无法读取截图目录。";
                }
            };
            try { ShowLauncherDialog(dialog); }
            finally { image.Source = null; gallery.ItemsSource = null; cancellation.Dispose(); }
        }

        private sealed class ScreenshotRow
        {
            internal DateTime? Date;
            internal ArraySegment<Screenshot> Files;
            internal MainWindow Owner;
            internal Action<int> Open;
            internal SemaphoreSlim Slots;
            internal CancellationToken Closing;
        }

        private static IEnumerable<ScreenshotRow> ScreenshotRows(Screenshot[] screenshots, int columns)
        {
            for (int index = 0; index < screenshots.Length;)
            {
                DateTime day = screenshots[index].Taken.Date;
                yield return new ScreenshotRow { Date = day };
                do
                {
                    int start = index;
                    while (index < screenshots.Length && index - start < columns && screenshots[index].Taken.Date == day) index++;
                    yield return new ScreenshotRow { Files = new ArraySegment<Screenshot>(screenshots, start, index - start) };
                }
                while (index < screenshots.Length && screenshots[index].Taken.Date == day);
            }
        }

        public sealed class ScreenshotRowView : ContentControl
        {
            private CancellationTokenSource pending;

            public ScreenshotRowView()
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch;
                DataContextChanged += (s, e) => RenderRow();
                Loaded += (s, e) => RenderRow();
                Unloaded += (s, e) =>
                {
                    if (pending != null) pending.Cancel();
                    Content = null;
                };
            }

            private async void RenderRow()
            {
                if (pending != null) pending.Cancel();
                var row = DataContext as ScreenshotRow;
                if (row == null || row.Closing.IsCancellationRequested)
                {
                    Content = null;
                    return;
                }
                Height = row.Date.HasValue ? 48 : 131;
                if (!IsLoaded) return;
                if (row.Date.HasValue)
                {
                    var title = Label(row.Date.Value.ToString("yyyy 年 MM 月 dd 日"), 19, row.Owner.Ink, FontWeights.SemiBold);
                    title.Margin = new Thickness(2, 13, 0, 9);
                    Content = title;
                    return;
                }
                var images = new Image[row.Files.Count];
                var tiles = new StackPanel { Orientation = Orientation.Horizontal };
                for (int i = 0; i < row.Files.Count; i++)
                {
                    int index = row.Files.Offset + i;
                    var shot = row.Files.Array[index];
                    var image = new Image { Stretch = Stretch.UniformToFill };
                    images[i] = image;
                    var rounded = new Border { CornerRadius = new CornerRadius(8), Child = image,
                        Background = row.Owner.palette.Selection, Height = 122 };
                    rounded.SizeChanged += (s, e) => rounded.Clip = new RectangleGeometry(new Rect(rounded.RenderSize), 8, 8);
                    var tile = Action(Path.GetFileName(shot.Path), null, (s, e) => row.Open(index));
                    tile.Width = 148;
                    tile.Padding = new Thickness(0);
                    tile.BorderThickness = new Thickness(0);
                    tile.Margin = new Thickness(0, 0, 10, 9);
                    tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    tile.Content = rounded;
                    tile.ToolTip = Path.GetFileName(shot.Path);
                    tiles.Children.Add(tile);
                }
                Content = tiles;
                using (var operation = CancellationTokenSource.CreateLinkedTokenSource(row.Closing))
                {
                    pending = operation;
                    try
                    {
                        await row.Slots.WaitAsync(operation.Token);
                        try
                        {
                            for (int i = 0; i < images.Length; i++)
                            {
                                operation.Token.ThrowIfCancellationRequested();
                                string path = row.Files.Array[row.Files.Offset + i].Path;
                                var bitmap = await Task.Run(() => ReadScreenshotImage(path, 296), operation.Token);
                                if (!operation.IsCancellationRequested) images[i].Source = bitmap;
                            }
                        }
                        finally { row.Slots.Release(); }
                    }
                    catch (OperationCanceledException) { }
                    finally { if (pending == operation) pending = null; }
                }
            }
        }

        private static ScrollViewer AlbumScroller(DependencyObject element)
        {
            var viewer = element as ScrollViewer;
            if (viewer != null) return viewer;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            {
                viewer = AlbumScroller(VisualTreeHelper.GetChild(element, i));
                if (viewer != null) return viewer;
            }
            return null;
        }

        private static Screenshot[] FindScreenshots(string directory, CancellationToken token)
        {
            if (!Directory.Exists(directory)) return new Screenshot[0];
            var items = new List<Screenshot>();
            foreach (string file in Directory.EnumerateFiles(directory))
            {
                if (token.IsCancellationRequested) break;
                if (!ScreenshotExtensions.Contains(Path.GetExtension(file))) continue;
                DateTime fallback = File.GetLastWriteTime(file);
                DateTime captured = fallback;
                try
                {
                    using (var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        var bitmap = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand);
                        var metadata = bitmap.Frames[0].Metadata as BitmapMetadata;
                        DateTime timestamp;
                        if (metadata != null && (DateTime.TryParse(metadata.DateTaken, CultureInfo.InvariantCulture,
                            DateTimeStyles.AllowWhiteSpaces, out timestamp) || DateTime.TryParseExact(metadata.DateTaken,
                            "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp)))
                            captured = timestamp;
                    }
                }
                catch (Exception error) { if (!UnreadableScreenshot(error)) throw; }
                items.Add(new Screenshot { Path = file, Taken = captured });
            }
            return items.OrderByDescending(item => item.Taken)
                .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private static BitmapSource ReadScreenshotImage(string path, int width)
        {
            try
            {
                using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = width;
                    image.StreamSource = file;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
            }
            catch (Exception error)
            {
                if (!UnreadableScreenshot(error)) throw;
                return null;
            }
        }

        private static bool UnreadableScreenshot(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is NotSupportedException ||
                error is InvalidOperationException || error is ArgumentException || error is System.Runtime.InteropServices.COMException;
        }
    }
}
