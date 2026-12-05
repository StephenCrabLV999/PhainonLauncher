using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private async Task OpenAlbum(Game game)
        {
            if (minimal) return;
            var body = new Grid { Width = 780, Height = 470, RowSpacing = 12 };
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition());
            var toolbar = new Grid(); toolbar.ColumnDefinitions.Add(new ColumnDefinition()); toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = Ui.Text("正在读取截图…", 12, false, true); toolbar.Children.Add(title);
            var folder = Ui.Button("打开截图目录", () => State.OpenScreenshots(game), "\uE8B7"); Grid.SetColumn(folder, 1); toolbar.Children.Add(folder); body.Children.Add(toolbar);
            var gallery = new GridView { IsItemClickEnabled = true, SelectionMode = ListViewSelectionMode.None };
            gallery.ItemTemplate = (DataTemplate)XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Grid Width="224" Height="152" Margin="3"><Grid.RowDefinitions><RowDefinition/><RowDefinition Height="24"/></Grid.RowDefinitions><Border CornerRadius="8" Background="#202020"><Image Source="{Binding Thumbnail}" Stretch="UniformToFill"/></Border><TextBlock Grid.Row="1" Text="{Binding Time}" FontSize="11" Opacity="0.7" Margin="3,3,0,0"/></Grid></DataTemplate>
            """);
            gallery.GroupStyle.Add(new GroupStyle { HeaderTemplate = (DataTemplate)XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Date}" FontWeight="SemiBold" FontSize="16" Margin="6,16,0,8"/></DataTemplate>
            """) });
            Grid.SetRow(gallery, 1); body.Children.Add(gallery);
            var viewer = new Grid { Visibility = Visibility.Collapsed, RowSpacing = 10 }; viewer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); viewer.RowDefinitions.Add(new RowDefinition());
            var controls = Ui.Horizontal(8); var image = new Image { Stretch = Stretch.Uniform }; Grid.SetRow(image, 1); viewer.Children.Add(image);
            AlbumItem[] photos = Array.Empty<AlbumItem>(); int selected = -1;
            void View(int index)
            {
                if (index < 0 || index >= photos.Length) return; selected = index; gallery.Visibility = Visibility.Collapsed; viewer.Visibility = Visibility.Visible;
                image.Source = Ui.Image(photos[index].Path, 1600); title.Text = photos[index].Taken.ToString("yyyy-MM-dd HH:mm:ss") + " · " + (index + 1) + " / " + photos.Length;
            }
            controls.Children.Add(Ui.Button("返回相册", () => { viewer.Visibility = Visibility.Collapsed; gallery.Visibility = Visibility.Visible; title.Text = photos.Length + " 张截图 · 按时间从新到旧"; image.Source = null; }, "\uE72B"));
            controls.Children.Add(Ui.Button("上一张", () => View(selected - 1), "\uE76B")); controls.Children.Add(Ui.Button("下一张", () => View(selected + 1), "\uE76C"));
            controls.Children.Add(Ui.Button("系统应用打开", () => { if (selected >= 0) Process.Start(new ProcessStartInfo(photos[selected].Path) { UseShellExecute = true }); }, "\uE8A7")); viewer.Children.Add(controls); Grid.SetRow(viewer, 1); body.Children.Add(viewer);
            body.KeyDown += (s, e) => { if (viewer.Visibility != Visibility.Visible) return; if (e.Key == VirtualKey.Left) { View(selected - 1); e.Handled = true; } else if (e.Key == VirtualKey.Right) { View(selected + 1); e.Handled = true; } };
            gallery.ItemClick += (s, e) => View(Array.IndexOf(photos, (AlbumItem)e.ClickedItem));
            body.Loaded += async (s, e) =>
            {
                try
                {
                    string directory = File.Exists(State.GamePath(game)) ? State.ScreenshotDirectory(game) : null;
                    folder.IsEnabled = directory != null;
                    if (directory == null || !Directory.Exists(directory)) { title.Text = directory == null ? "请先在设置中配置游戏路径。" : "截图目录尚未创建，先在游戏内保存截图。"; return; }
                    var extensions = new HashSet<string>(new[] { ".png", ".jpg", ".jpeg", ".bmp", ".webp" }, StringComparer.OrdinalIgnoreCase);
                    photos = await Task.Run(() => Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly).Where(f => extensions.Contains(Path.GetExtension(f))).Select(f => new AlbumItem(f)).OrderByDescending(p => p.Taken).ToArray());
                    var groups = photos.GroupBy(p => p.Taken.Date).Select(g => new AlbumGroup { Date = g.Key.ToString(L10n.Chinese ? "yyyy 年 MM 月 dd 日" : "D") + " · " + L10n.T(g.Count() + " 张"), Items = g.ToList() }).ToArray();
                    var source = new CollectionViewSource { Source = groups, IsSourceGrouped = true, ItemsPath = new PropertyPath("Items") }; gallery.ItemsSource = source.View;
                    title.Text = photos.Length + " 张截图 · 按时间从新到旧";
                }
                catch (Exception error) { title.Text = error.Message; }
            };
            await Dialog(game.ShortName + "截图相册", body, "关闭"); image.Source = null; gallery.ItemsSource = null;
        }
    }
    internal sealed class AlbumItem
    {
        public string Path { get; }
        public DateTime Taken { get; }
        public string Time => Taken.ToString("HH:mm:ss");
        public ImageSource Thumbnail => Ui.Image(Path, 448);
        public AlbumItem(string path) { Path = path; Taken = File.GetLastWriteTime(path); }
    }
    internal sealed class AlbumGroup
    {
        public string Date { get; set; }
        public List<AlbumItem> Items { get; set; }
    }
}
