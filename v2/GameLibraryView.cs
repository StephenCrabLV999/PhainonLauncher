using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed class GameLibraryView : Grid
    {
        private readonly MainWindow owner;
        private readonly Dictionary<string, (DateTime Stamp, GameInstallation.Size Size)> sizes;
        private readonly List<(Game Game, TextBlock Version, TextBlock Path, TextBlock Last, TextBlock Size, Button Directory)> rows = new();
        private CancellationTokenSource scan;
        private int generation;
        private bool active;
        internal GameLibraryView(MainWindow owner, Dictionary<string, (DateTime Stamp, GameInstallation.Size Size)> sizes)
        {
            this.owner = owner; this.sizes = sizes;
            RowSpacing = 10; RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
            Children.Add(Ui.Text("选择在主页展示的游戏，相关模块会同步更新；隐藏游戏仍保留数据与后台计时。", 13, false, true));
            var cards = Ui.Stack(8); var scroll = Ui.Scroll(cards); Grid.SetRow(scroll, 1); Children.Add(scroll);
            foreach (var game in Game.All)
            {
                var row = new Grid { ColumnSpacing = 12, MinHeight = 72 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(102) });
                row.Children.Add(Ui.GameImage(game, 40));
                var details = Ui.Stack(4); details.VerticalAlignment = VerticalAlignment.Center;
                var title = Ui.Horizontal(8); title.Children.Add(Ui.Label(game.Name, 16, true));
                var version = Ui.Label("读取中…", 12, false, true); title.Children.Add(version); details.Children.Add(title);
                var path = Ui.Label("", 12, false, true); path.TextTrimming = TextTrimming.CharacterEllipsis; details.Children.Add(path);
                var metadata = new Grid { ColumnSpacing = 14 }; metadata.ColumnDefinitions.Add(new ColumnDefinition()); metadata.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var last = Ui.Label("", 12, false, true); last.TextTrimming = TextTrimming.CharacterEllipsis; metadata.Children.Add(last);
                var size = Ui.Label("", 12, false, true); Grid.SetColumn(size, 1); metadata.Children.Add(size); details.Children.Add(metadata); Grid.SetColumn(details, 1); row.Children.Add(details);
                var visibility = Ui.Stack(4); visibility.HorizontalAlignment = HorizontalAlignment.Center; visibility.VerticalAlignment = VerticalAlignment.Center;
                visibility.Children.Add(Ui.Label("在主页展示", 12));
                var enabled = new ToggleSwitch { IsOn = owner.State.IsGameVisible(game), OnContent = "", OffContent = "", Width = 44, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Center };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabled, "在主页展示" + game.Name); visibility.Children.Add(enabled); Grid.SetColumn(visibility, 2); row.Children.Add(visibility);
                var tools = Ui.Stack(4); tools.VerticalAlignment = VerticalAlignment.Center;
                var select = CompactAction("进入启动页", "\uE72A", () => owner.OpenGameHome(game)); select.IsEnabled = enabled.IsOn; tools.Children.Add(select);
                var directory = CompactAction("打开目录", "\uE8B7", () => GameInstallation.OpenDirectory(owner.State.GamePath(game))); directory.IsEnabled = File.Exists(owner.State.GamePath(game)); tools.Children.Add(directory);
                ToolTipService.SetToolTip(directory, "打开" + game.Name + "的游戏目录");
                enabled.Toggled += (s, e) => owner.Safe(() => { owner.State.SetGameVisible(game, enabled.IsOn); select.IsEnabled = enabled.IsOn; _ = owner.ApplyGameVisibility(); });
                Grid.SetColumn(tools, 3); row.Children.Add(tools); cards.Children.Add(Ui.Card(row, 10)); rows.Add((game, version, path, last, size, directory));
                bool? previousStack = null;
                row.SizeChanged += (s, e) =>
                {
                    bool narrow = e.NewSize.Width < 680; row.ColumnSpacing = narrow ? 8 : 12;
                    title.Orientation = narrow ? Orientation.Vertical : Orientation.Horizontal; title.Spacing = narrow ? 4 : 10;
                    bool stackMetadata = e.NewSize.Width < 780;
                    if (previousStack != stackMetadata)
                    {
                        previousStack = stackMetadata; metadata.RowDefinitions.Clear();
                        if (stackMetadata) { metadata.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); metadata.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
                        Grid.SetRow(size, stackMetadata ? 1 : 0); Grid.SetColumn(size, stackMetadata ? 0 : 1);
                    }
                };
            }
            Loaded += (s, e) => { active = true; _ = Read(false); };
            Unloaded += (s, e) => { active = false; ++generation; scan?.Cancel(); scan?.Dispose(); scan = null; };
        }
        private static Button CompactAction(string title, string glyph, Action action)
        {
            var button = Ui.Button(title, action); button.Height = button.MinHeight = 30; button.Width = 102;
            button.Padding = new Thickness(6, 0, 6, 0);
            var content = Ui.Horizontal(6); content.Children.Add(Ui.Icon(glyph, 14));
            var label = Ui.Label(title, 13); label.Margin = new Thickness(0, 2, 0, 0); content.Children.Add(label);
            button.Content = content; return button;
        }
        internal async Task Read(bool force)
        {
            if (!active) return; scan?.Cancel(); scan?.Dispose(); scan = new CancellationTokenSource(); var token = scan.Token; int pass = ++generation;
            foreach (var row in rows)
            {
                string executable = owner.State.GamePath(row.Game); bool installed = File.Exists(executable);
                row.Directory.IsEnabled = installed;
                string directory = installed ? Path.GetDirectoryName(Path.GetFullPath(executable)) : null;
                row.Path.Text = "安装位置：" + (directory ?? (string.IsNullOrWhiteSpace(executable) ? "尚未配置" : executable)); ToolTipService.SetToolTip(row.Path, row.Path.Text);
                long latest = owner.Model.PlayTime.Sessions(row.Game).Select(session => session.Started).DefaultIfEmpty().Max();
                row.Last.Text = "最后一次打开：" + (latest == 0 ? "暂无记录" : new DateTime(latest, DateTimeKind.Utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm"));
                ToolTipService.SetToolTip(row.Last, row.Last.Text);
                row.Version.Text = installed ? "读取中…" : "未安装或路径不可用"; row.Size.Text = installed ? "占用空间：正在计算…" : "占用空间：—";
            }
            foreach (var row in rows)
            {
                string executable = owner.State.GamePath(row.Game); if (!File.Exists(executable)) continue;
                string directory = Path.GetDirectoryName(Path.GetFullPath(executable));
                try
                {
                    string version = await Task.Run(() => GameInstallation.Version(executable), token);
                    if (!active || pass != generation) return; row.Version.Text = version.Length > 0 ? "v" + version : "版本未知";
                    if (string.Equals(directory.TrimEnd('\\'), Path.GetPathRoot(directory).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) { row.Size.Text = "占用空间：游戏位于磁盘根目录，未统计"; continue; }
                    if (force || !sizes.TryGetValue(directory, out var cached) || DateTime.UtcNow - cached.Stamp > TimeSpan.FromMinutes(10))
                    {
                        var size = await Task.Run(() => GameInstallation.Measure(directory, token), token);
                        if (!active || pass != generation) return; sizes[directory] = (DateTime.UtcNow, size);
                    }
                    row.Size.Text = "占用空间：" + GameInstallation.FormatSize(sizes[directory].Size);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception error) { if (!active || pass != generation) return; row.Size.Text = "占用空间：暂时无法读取"; ToolTipService.SetToolTip(row.Size, error.Message); }
            }
        }
    }
}
