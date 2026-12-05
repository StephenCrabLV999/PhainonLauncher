using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Bitmap = System.Drawing.Bitmap;
using DrawingImage = System.Drawing.Image;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly Dictionary<Game, ImageSource> gameIcons = new Dictionary<Game, ImageSource>();

        private static BitmapImage DecodeImage(Stream stream, int width = 0)
        {
            var source = new BitmapImage();
            source.BeginInit();
            source.CacheOption = BitmapCacheOption.OnLoad;
            if (width > 0) source.DecodePixelWidth = width;
            source.StreamSource = stream;
            source.EndInit();
            source.Freeze();
            return source;
        }

        private static BitmapImage DecodeImage(byte[] data)
        {
            using (var stream = new MemoryStream(data)) return DecodeImage(stream);
        }

        private static BitmapImage PresetImage(int index)
        {
            using (var stream = Resource("Phainon.Icon" + index)) return DecodeImage(stream, 96);
        }

        private static byte[] PresetIconBytes(int index)
        {
            using (var stream = Resource("Phainon.Icon" + index))
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                return bytes.ToArray();
            }
        }

        private void UpdateBrandIcon()
        {
            ImageSource image = null;
            if (state.CustomIcon.Length > 0)
            {
                try { image = DecodeImage(Convert.FromBase64String(state.CustomIcon)); }
                catch (FormatException) { }
                catch (NotSupportedException) { }
            }
            image = image ?? PresetImage(1);
            brandImage.Source = image;
            Icon = image;
        }

        private ImageSource GameIcon(Game entry)
        {
            ImageSource cached;
            if (gameIcons.TryGetValue(entry, out cached)) return cached;
            using (var stream = Resource(entry.IsRail ? "Phainon.RailIcon" : "Phainon.GenshinIcon"))
            {
                if (stream == null) return null;
                var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                BitmapFrame best = decoder.Frames[0];
                foreach (var frame in decoder.Frames)
                    if (frame.PixelWidth >= 96 ? (best.PixelWidth < 96 || frame.PixelWidth < best.PixelWidth) :
                        (best.PixelWidth < 96 && frame.PixelWidth > best.PixelWidth)) best = frame;
                best.Freeze();
                gameIcons.Add(entry, best);
                return best;
            }
        }

        private FrameworkElement CreateAppearanceSettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("启动器图标", "\uE91B", 16));
            var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var preview = new Image { Source = brandImage.Source, Height = 46, Width = 46, Stretch = Stretch.Uniform };
            var current = new Border { Background = palette.Selection, BorderBrush = Line, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Width = 57, Height = 57, Margin = new Thickness(0, 0, 12, 0), Child = preview };
            AutomationProperties.SetName(preview, "当前启动器图标");
            row.Children.Add(current);
            var presets = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var choices = new Dictionary<int, Button>();
            int selected = state.SavedIconPreset ?? (state.CustomIcon.Length == 0 ? 1 : 0);
            Action paint = () =>
            {
                foreach (var item in choices)
                {
                    bool active = item.Key == selected;
                    item.Value.Background = active ? palette.Selection : Canvas;
                    item.Value.BorderBrush = active ? palette.Accent : Line;
                    item.Value.BorderThickness = new Thickness(active ? 1.5 : 1);
                    AutomationProperties.SetItemStatus(item.Value, active ? "当前图标" : "");
                }
            };
            foreach (int index in new[] { 1, 2, 3, 4, 5 })
            {
                byte[] image = PresetIconBytes(index);
                if (!state.SavedIconPreset.HasValue && selected == 0 && state.CustomIcon == Convert.ToBase64String(image))
                    selected = index;
                var choice = Action("选择图标 " + index, null, (s, e) => Run(() =>
                {
                    state.SetIcon(index == 1 ? null : image, index);
                    selected = index;
                    paint();
                    UpdateBrandIcon();
                    preview.Source = brandImage.Source;
                    SetStatus("启动器图标已更新。");
                }));
                choice.Content = new Image { Source = PresetImage(index), Width = 35, Height = 35, Stretch = Stretch.Uniform };
                choice.ToolTip = index == 1 ? "图标 1（默认）" : "图标 " + index;
                choice.Width = 47;
                choice.Height = 47;
                choice.Padding = new Thickness(4);
                choice.Margin = new Thickness(0, 3, 6, 3);
                choices.Add(index, choice);
                presets.Children.Add(choice);
            }
            paint();
            var import = Action("导入图片", "\uE8B7", (s, e) => Run(() =>
            {
                var picker = new OpenFileDialog { Title = "选择启动器图标",
                    Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.ico", CheckFileExists = true };
                if (ShowFileDialog(picker) != true) return;
                using (var original = DrawingImage.FromFile(picker.FileName))
                using (var prepared = IconAssets.Prepare(original, true))
                    if (EditIcon(prepared, preview))
                    {
                        selected = 0;
                        paint();
                    }
            }));
            import.Margin = new Thickness(2, 3, 6, 3);
            presets.Children.Add(import);
            var reset = Action("恢复默认", null, (s, e) => Run(() =>
            {
                state.SetIcon(null, 1);
                selected = 1;
                paint();
                UpdateBrandIcon();
                preview.Source = brandImage.Source;
                SetStatus("已恢复默认图标。");
            }));
            reset.Margin = new Thickness(0, 3, 0, 3);
            presets.Children.Add(reset);
            row.Children.Add(presets);
            content.Children.Add(row);
            var card = PanelBox(content, 17);
            card.Margin = new Thickness(0, 17, 0, 0);
            return card;
        }

        private bool EditIcon(Bitmap prepared, Image current)
        {
            var area = IconAssets.Bounds(prepared);
            var dialog = new Window {
                Title = "裁切启动器图标", Width = 365, SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Canvas, Foreground = Ink, Owner = this, FontFamily = FontFamily,
                ShowInTaskbar = false, Resources = Resources
            };
            var layout = new StackPanel { Margin = new Thickness(20) };
            var image = new Image { Width = 142, Height = 142, Stretch = Stretch.Uniform };
            AutomationProperties.SetName(image, "裁切预览");
            layout.Children.Add(new Border { Width = 156, Height = 156, CornerRadius = new CornerRadius(12),
                Background = palette.Selection, Child = image, Margin = new Thickness(0, 0, 0, 13) });
            var zoom = AddCropControl(layout, "缩放", 0.65, 2.5, 1);
            var horizontal = AddCropControl(layout, "水平位置", -35, 35, 0);
            var vertical = AddCropControl(layout, "垂直位置", -35, 35, 0);
            Func<byte[]> crop = () =>
            {
                using (var cropped = IconAssets.Crop(prepared, area, zoom.Value, horizontal.Value, vertical.Value))
                    return IconAssets.Png(cropped);
            };
            RoutedPropertyChangedEventHandler<double> refresh = (s, e) => image.Source = DecodeImage(crop());
            foreach (var slider in new[] { zoom, horizontal, vertical }) slider.ValueChanged += refresh;
            image.Source = DecodeImage(crop());
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0) };
            var cancel = Action("取消", null, (s, e) => dialog.DialogResult = false);
            cancel.IsCancel = true;
            actions.Children.Add(cancel);
            var save = Action("应用图标", null, (s, e) => dialog.DialogResult = true);
            save.IsDefault = true;
            save.Margin = new Thickness(7, 0, 0, 0);
            Emphasize(save);
            actions.Children.Add(save);
            layout.Children.Add(actions);
            dialog.Content = layout;
            if (ShowLauncherDialog(dialog) != true) return false;
            state.SetIcon(crop());
            UpdateBrandIcon();
            current.Source = brandImage.Source;
            SetStatus("启动器图标已更新。");
            return true;
        }

        private Slider AddCropControl(Panel layout, string label, double minimum, double maximum, double value)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var caption = Label(label, 13, Muted);
            caption.Width = 76;
            row.Children.Add(caption);
            var slider = new Slider { Minimum = minimum, Maximum = maximum, Value = value, Height = 28,
                Foreground = palette.Accent, IsMoveToPointEnabled = true,
                Style = (Style)Application.Current.FindResource("FpsSlider") };
            AutomationProperties.SetName(slider, label);
            row.Children.Add(slider);
            layout.Children.Add(row);
            return slider;
        }
    }
}
