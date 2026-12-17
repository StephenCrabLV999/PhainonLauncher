using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Phainon.Downloads;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private GameDownloads24 downloads24;
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, Border> dots24 = new();
        private readonly HashSet<string> downloadFinished24 = new();
        private DispatcherTimer downloadTimer24;
        private static string Size24(long bytes) => bytes <= 0 ? "—" : (bytes / 1073741824d).ToString("F2") + " GiB";
        private static bool Active24(GameDownloads24.Job job) => job != null && job.Status.State is not ("Finish" or "Canceled");
        private string DownloadLabel24(GameDownloads24.Job job)
        {
            if (job.Status.State == "Finish") return L10n.T(job.Request.Operation == "Predownload" ? "预下载完成" : "下载完成");
            if (job.Status.State == "Canceled") return L10n.T("已取消");
            if (job.CancelRequested && job.Status.State == "Cleaning") return L10n.T("正在取消并清理…");
            string name = job.Status.State switch { "Queue" => "等待下载", "Checking" or "Ready" => "准备下载", "Paused" => "已暂停", "Error" => "下载失败", _ => job.Status.Step switch { "Verifying" => "校验中", "Patching" => "合并中", "Decompressing" => "安装中", "Cleaning" => "整理中", _ => "下载中" } };
            return L10n.T(name) + " · " + Math.Clamp(job.Status.Percent, 0, 100).ToString("F1") + "%";
        }
        private void Dot24(Button button, bool visible)
        {
            if (!dots24.TryGetValue(button, out var dot))
            {
                object content = button.Content;
                button.Content = null;
                var container = new Grid(); container.Children.Add(new ContentPresenter { Content = content, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center });
                dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Ui.Brush("F05E61"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 2, 0), IsHitTestVisible = false };
                container.Children.Add(dot); button.Content = container; dots24.Add(button, dot);
            }
            dot.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
        private void PaintUpdateBadge24() { if (nav.TryGetValue(5, out var settings)) Dot24(settings, !minimal && availableUpdate != null); }
        private async Task InitializeDownloads24(bool query = true)
        {
            if (minimal) return;
            downloads24 ??= new GameDownloads24(DataDirectory, false);
            foreach (var old in downloads24.Jobs.Values.Where(j => j.Status.State == "Finish")) downloadFinished24.Add(old.Request.TaskId);
            Model.BlockGameLaunch24 = game => { var job = downloads24.Get(game); return job != null && job.Request.Operation != "Predownload" && (Active24(job) || job.Scheduled); };
            downloadTimer24 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            downloadTimer24.Tick += (s, e) =>
            {
                downloads24.Poll(); refreshHome?.Invoke(); PaintUpdateBadge24();
                foreach (var game in Game.All)
                {
                    var job = downloads24.Get(game);
                    if (job?.Status.State != "Finish") continue;
                    string key = job.Request.TaskId;
                    if (!downloadFinished24.Add(key)) continue;
                    if (job.Request.Operation != "Predownload")
                    {
                        string exe = Path.Combine(job.Request.InstallPath, job.Status.Executable);
                        if (File.Exists(exe)) Safe(() => State.SetGamePath(game, exe));
                    }
                    ShowNotice(GameNavigation.Name(game) + " · " + L10n.T(job.Request.Operation == "Predownload" ? "预下载完成" : "下载完成"));
                    _ = CheckGameResources24(game);
                }
            };
            downloadTimer24.Start();
            Closed += (s, e) => downloadTimer24.Stop();
            if (query) await Task.WhenAll(Game.All.Where(game => File.Exists(State.GamePath(game))).Select(CheckGameResources24));
        }
        private string InstallFolder24(Game game)
        {
            string path = State.GamePath(game);
            return !string.IsNullOrEmpty(path) ? Path.GetDirectoryName(path) : downloads24?.Get(game)?.Request.InstallPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", game.English.Replace(":", ""));
        }
        private async Task<bool> CheckGameResources24(Game game)
        {
            if (minimal || downloads24 == null) return false;
            try
            {
                string path = InstallFolder24(game);
                var info = await downloads24.Probe(downloads24.Request(game, path, "Probe", GameDownloads24.Channel(path)));
                downloads24.Remember(game, info); refreshHome?.Invoke(); return true;
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { Program.Log("Game resource check " + game.Id + ": " + error.Message); }
            return false;
        }
        private async Task<bool> BeforeDownloadsExit24()
        {
            if (downloads24?.IsBusy != true) return true;
            if (!App.RestartRequested && await Dialog("后台下载尚未完成", Ui.Text("退出启动器会保存并暂停任务，下次可以继续。最小化到托盘则保持下载。"), "暂停并退出") != ContentDialogResult.Primary) return false;
            foreach (var game in Game.All) downloads24.Pause(game);
            for (int i = 0; i < 150 && downloads24.IsBusy; i++) await Task.Delay(200);
            if (downloads24.IsBusy) { ShowNotice("正在等待下载安全暂停，请稍后退出。", true); return false; }
            return true;
        }
        private async Task OpenDownload24(Game game, bool predownload = false)
        {
            if (minimal) return;
            downloads24 ??= new GameDownloads24(DataDirectory, false);
            var job = downloads24.Get(game);
            if (Active24(job)) { await ShowDownloadTask24(game); return; }
            string folder = InstallFolder24(game);
            var path = new TextBox { Text = folder, MinWidth = 240, HorizontalAlignment = HorizontalAlignment.Stretch };
            var pick = Ui.Button("浏览", () => _ = SafeAsync(async () =>
            {
                var picker = new Windows.Storage.Pickers.FolderPicker(); picker.FileTypeFilter.Add("*");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                var selected = await picker.PickSingleFolderAsync(); if (selected != null) path.Text = GameDownloads24.NormalizeFolder(selected.Path, game);
            }), "\uE838");
            var pathRow = new Grid { ColumnSpacing = 8 }; pathRow.ColumnDefinitions.Add(new ColumnDefinition()); pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); pathRow.Children.Add(path); Grid.SetColumn(pick, 1); pathRow.Children.Add(pick);
            var channel = new ComboBox { ItemsSource = new[] { "中国大陆", "国际服", "哔哩哔哩" }, SelectedIndex = GameDownloads24.Channel(folder) switch { "global" => 1, "bilibili" => 2, _ => 0 }, Width = 190 };
            var audio = new[] { new CheckBox { Content = "中文", IsChecked = true }, new CheckBox { Content = "English" }, new CheckBox { Content = "日本語" }, new CheckBox { Content = "한국어" } };
            var audioRow = Ui.Horizontal(10); foreach (var box in audio) audioRow.Children.Add(box);
            var rate = new NumberBox { Value = 0, Minimum = 0, Maximum = 1000, Width = 120, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            var body = Ui.Stack(12); body.MinWidth = 460; body.MaxWidth = 620;
            body.Children.Add(Ui.Text(predownload ? "预下载只准备资源，当前版本仍可启动。" : "安装及更新在后台执行，完成校验后自动登记游戏路径。", 12, false, true));
            body.Children.Add(Ui.Text("游戏目录", 13, true)); body.Children.Add(pathRow); body.Children.Add(Ui.Row("游戏渠道", channel)); body.Children.Add(Ui.Row("语音包", audioRow)); body.Children.Add(Ui.Row("限速（MiB/s，0为不限速）", rate));
            if (File.Exists(State.GamePath(game))) { path.IsEnabled = pick.IsEnabled = channel.IsEnabled = false; foreach (var box in audio) box.IsEnabled = false; }
            if (await Dialog(GameNavigation.Name(game) + " · " + L10n.T(predownload ? "游戏预下载" : "游戏下载"), body, "检查资源", validate: () => { GameDownloads24.NormalizeFolder(path.Text, game); return !double.IsNaN(rate.Value); }) != ContentDialogResult.Primary) return;
            string selectedPath = GameDownloads24.NormalizeFolder(path.Text, game);
            int mask = File.Exists(State.GamePath(game)) ? 0 : audio.Select((b, i) => b.IsChecked == true ? 1 << i : 0).Sum();
            if (!File.Exists(State.GamePath(game)) && Directory.Exists(selectedPath) && Directory.EnumerateFileSystemEntries(selectedPath).Any()) throw new IOException("安装新游戏请选空文件夹；已有游戏请先在游戏设置中定位程序。");
            string selectedChannel = new[] { "cn", "global", "bilibili" }[channel.SelectedIndex];
            var request = downloads24.Request(game, selectedPath, "Probe", selectedChannel, mask, (int)rate.Value);
            ShowNotice("正在检查游戏资源…");
            var info = await downloads24.Probe(request); downloads24.Remember(game, info); refreshHome?.Invoke();
            if (!info.Available || predownload && !info.PreAvailable) { await Dialog("暂无可用资源", Ui.Text(predownload ? "官方尚未开放此游戏的预下载资源。" : "当前渠道尚未开放公开下载资源。"), "确定"); return; }
            bool installed = File.Exists(State.GamePath(game));
            if (predownload && !installed) throw new IOException("请先安装当前游戏版本，再进行预下载。");
            if (installed && !predownload && Version.TryParse(info.LocalVersion, out var currentVersion) && Version.TryParse(info.Latest, out var latestVersion) && currentVersion >= latestVersion) { ShowNotice("当前游戏已是最新版本。"); return; }
            request.Operation = predownload ? "Predownload" : installed ? "Update" : "Install";
            if (request.Operation == "Update" && (Model.Runtime.IsActive(game) || Model.HasComponentSession)) throw new IOException("请结束游戏及插件会话后再更新游戏。");
            request.ExpectedVersion = predownload ? info.PreVersion : info.Latest;
            long bytes = predownload ? info.PreBytes : info.DownloadBytes;
            var confirm = Ui.Stack(10); confirm.Children.Add(Ui.Text((string.IsNullOrEmpty(info.LocalVersion) ? "—" : info.LocalVersion) + " → " + request.ExpectedVersion, 20, true));
            confirm.Children.Add(Ui.Text("下载大小：" + Size24(bytes))); confirm.Children.Add(Ui.Text("所需可用空间：" + Size24(predownload ? info.PreBytes : info.SpaceBytes + info.DownloadBytes)));
            confirm.Children.Add(Ui.Text(selectedPath, 12, false, true));
            if (predownload && info.PreNeedsFull) confirm.Children.Add(Ui.Text("本地版本没有匹配的增量资源，将下载完整预下载资源。请确认下载大小。", 12, true));
            if (!predownload && installed && info.UpdateNeedsFull) confirm.Children.Add(Ui.Text("没有适用的增量包，更新将下载完整资源，请确认大小与磁盘空间。", 12, true));
            if (await Dialog("确认下载", confirm, "开始下载") == ContentDialogResult.Primary) { downloads24.Start(request); refreshHome?.Invoke(); ShowNotice("下载任务已加入后台队列。"); }
        }
        private async Task ShowDownloadTask24(Game game)
        {
            var job = downloads24?.Get(game); if (job == null) { await OpenDownload24(game); return; }
            var body = Ui.Stack(12); body.MinWidth = 440;
            var title = Ui.Text("", 16, true); var details = Ui.Text("", 12, false, true); var error = Ui.Text("", 12, false, true);
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 5 };
            body.Children.Add(title); body.Children.Add(bar); body.Children.Add(details); body.Children.Add(error);
            var controls = Ui.Horizontal(8);
            controls.Children.Add(Ui.Button("暂停", () => downloads24.Pause(game), "\uE769"));
            controls.Children.Add(Ui.Button("继续／重试", () => Safe(() => { var current = downloads24.Get(game); if (current?.Process != null && !current.Process.HasExited) throw new IOException("正在保存下载进度，请稍后重试。"); if (Model.Runtime.IsActive(game) && current.Request.Operation != "Predownload") throw new IOException("请先退出游戏。"); downloads24.Start(current.Request); }), "\uE768"));
            controls.Children.Add(Ui.Button("取消任务", () => _ = SafeAsync(async () => { await downloads24.Cancel(game); refreshHome?.Invoke(); ShowNotice(job.Request.Operation == "Predownload" ? "预下载已取消，已下载资源已清理。" : "任务已取消。"); }), "\uE711"));
            body.Children.Add(controls); body.Children.Add(Ui.Text("关闭此窗口后继续后台下载；退出启动器会保存并暂停。", 12, false, true));
            var folders = Ui.Horizontal(8);
            var installFolder = Ui.Button("打开游戏目录", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(job.Request.InstallPath) { UseShellExecute = true }), "\uE838");
            installFolder.IsEnabled = Directory.Exists(job.Request.InstallPath); folders.Children.Add(installFolder);
            var cacheFolder = Ui.Button("打开缓存目录", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(job.Request.CachePath) { UseShellExecute = true }), "\uE8B7");
            cacheFolder.IsEnabled = Directory.Exists(job.Request.CachePath); folders.Children.Add(cacheFolder); body.Children.Add(folders);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            void Draw() { job = downloads24.Get(game); title.Text = DownloadLabel24(job); bar.Value = Math.Clamp(job.Status.Percent, 0, 100); details.Text = Size24(job.Status.Finished) + " / " + Size24(job.Status.Total) + " · " + (job.Status.Speed / 1048576d).ToString("F2") + " MiB/s" + (job.Status.RemainingSeconds > 0 ? " · " + TimeSpan.FromSeconds(job.Status.RemainingSeconds).ToString(@"hh\:mm\:ss") : ""); error.Text = job.Status.Error; }
            timer.Tick += (s, e) => Draw(); Draw(); timer.Start();
            try { await Dialog(GameNavigation.Name(game) + " · " + L10n.T("下载管理"), body, "关闭"); }
            finally { timer.Stop(); }
        }
    }
}
