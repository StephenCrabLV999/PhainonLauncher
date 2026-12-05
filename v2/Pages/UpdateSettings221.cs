using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly SemaphoreSlim updateCheckGate = new(1, 1);
        private GitHubUpdate221.Manifest availableUpdate;
        private FrameworkElement UpdateSettings()
        {
            var source = GitHubUpdate221.Configuration(); bool configured = GitHubUpdate221.Configured(source);
            var body = Ui.Stack(10);
            body.Children.Add(Ui.Text(configured ? "GitHub · " + source.Repository : "尚未配置 GitHub 更新仓库。", 13, false, true));
            var automatic = new ToggleSwitch { IsOn = State.AutomaticUpdateChecks, OnContent = "", OffContent = "" };
            var preview = new ToggleSwitch { IsOn = State.PreviewUpdates, OnContent = "", OffContent = "" };
            void Save() => State.SetUpdatePreferences(automatic.IsOn, preview.IsOn);
            automatic.Toggled += (s, e) => Save(); preview.Toggled += (s, e) => Save();
            body.Children.Add(Ui.Row("启动时检查更新", automatic, "仅检查版本，不会自动下载或安装。"));
            body.Children.Add(Ui.Row("接收实验性预发布版本", preview));
            var commands = Ui.Horizontal(8); var check = Ui.Button("检查更新", () => _ = SafeAsync(async () => await CheckUpdates(true)), "\uE895", true); commands.Children.Add(check);
            var github = Ui.Button("GitHub 项目主页", () => Process.Start(new ProcessStartInfo("https://github.com/" + source.Repository) { UseShellExecute = true }), "\uE774"); github.IsEnabled = configured; commands.Children.Add(github); body.Children.Add(commands);
            body.Children.Add(Ui.Text("下载后校验发布签名与文件哈希。游戏及插件会话结束后，才能退出启动器并更新。", 12, false, true));
            return body;
        }
        private async Task CheckUpdates(bool manual)
        {
            var source = GitHubUpdate221.Configuration();
            if (!GitHubUpdate221.Configured(source)) { if (manual) ShowNotice("尚未配置 GitHub 更新仓库。", true); return; }
            if (!manual && (!State.AutomaticUpdateChecks || DateTime.UtcNow - State.LastUpdateCheck < TimeSpan.FromHours(12))) return;
            if (!await updateCheckGate.WaitAsync(0)) return;
            try
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(75));
                availableUpdate = await GitHubUpdate221.Check(source, State.PreviewUpdates, cancellation.Token); State.RecordUpdateCheck();
                if (availableUpdate == null) { if (manual) ShowNotice("当前已是最新版本。"); return; }
                if (manual) await ShowUpdate(source, availableUpdate);
                else ShowNotice(L10n.T("发现新版本 {0}，可在设置中下载更新。").Replace("{0}", availableUpdate.Version));
            }
            catch (OperationCanceledException) { if (manual) ShowNotice("检查更新超时，请稍后重试。", true); }
            catch (Exception error) { if (manual) ShowNotice(error.Message, true); }
            finally { updateCheckGate.Release(); }
        }
        private async Task ShowUpdate(GitHubUpdate221.Source source, GitHubUpdate221.Manifest update)
        {
            if (update.WindowsBuild > Environment.OSVersion.Version.Build || GitHubUpdate221.Number(update.MinimumUpdater) > GitHubUpdate221.Number(App.Version))
            { await Dialog("需要手动更新", Ui.Text("此版本需要更新的系统或更新器，请前往 GitHub 下载。"), "知道了"); return; }
            using var cancellation = new CancellationTokenSource();
            var body = Ui.Stack(10); body.MaxWidth = 650;
            body.Children.Add(Ui.Text(App.Version + "  →  " + update.Version, 18, true));
            var notes = Ui.Scroll(Ui.Text(update.Notes ?? "")); notes.MaxHeight = 220; body.Children.Add(notes);
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Value = 0, Height = 7 }; body.Children.Add(bar);
            var status = Ui.Text("", 12, false, true); body.Children.Add(status);
            string folder = Path.Combine(AppStorage.Cache("Updates"), update.Version), file = null;
            bool transferring = false, launchInstaller = false; ContentDialog current = null;
            Button download = null;
            download = Ui.Button("下载更新", () => _ = SafeAsync(async () =>
            {
                if (transferring) return; transferring = true; download.IsEnabled = false;
                try
                {
                    var progress = new Progress<GitHubUpdate221.Progress>(item => { bar.Value = item.Bytes * 100d / item.Total; status.Text = string.Format("{0:F1}% · {1:F1} / {2:F1} MiB · {3:F2} MiB/s", bar.Value, item.Bytes / 1048576d, item.Total / 1048576d, item.Speed / 1048576d); });
                    file = await GitHubUpdate221.Download(source, update, folder, progress, cancellation.Token);
                    status.Text = L10n.T("更新包已下载并校验，可安装更新。"); current.IsPrimaryButtonEnabled = true;
                }
                catch (OperationCanceledException) { status.Text = L10n.T("更新下载已取消。"); }
                catch (Exception error) { status.Text = L10n.T(error.Message); }
                finally { transferring = false; download.IsEnabled = !cancellation.IsCancellationRequested; }
            }), "\uE896", true);
            body.Children.Add(download);
            bool installed = InstallerBackend.MatchesInstalledCopy(AppContext.BaseDirectory);
            if (!installed) body.Children.Add(Ui.Text("当前为便携副本，下载后将打开安装包，由你选择安装位置。", 12, false, true));
            var result = await Dialog("发现新版本", body, installed ? "安装并重启" : "打开安装包", configure: dialog =>
            {
                current = dialog; dialog.IsPrimaryButtonEnabled = false;
                dialog.Closing += (s, e) => { if (!launchInstaller) cancellation.Cancel(); };
                dialog.PrimaryButtonClick += async (s, e) =>
                {
                    e.Cancel = true; var deferral = e.GetDeferral();
                    try
                    {
                        if (file == null || transferring) return;
                        Model.Runtime.Poll(State);
                        if (Game.All.Any(Model.Runtime.IsActive) || Model.HasComponentSession) throw new InvalidOperationException("请先结束游戏及插件会话，再安装更新。");
                        if (pluginEdits.Count > 0) await SavePluginEditsAsync(); Model.PlayTime.Save();
                        await Task.Run(() => GitHubUpdate221.VerifyFile(update, file));
                        string backup = Path.Combine(DataDirectory, "Backups", "before-update-" + App.Version + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".phainonbackup"); Directory.CreateDirectory(Path.GetDirectoryName(backup));
                        await Task.Run(() => DataBackup.Export(DataDirectory, backup));
                        var start = new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = folder };
                        if (installed) { start.ArgumentList.Add("--update"); start.ArgumentList.Add("--update-data-dir"); start.ArgumentList.Add(DataDirectory); }
                        Process.Start(start); launchInstaller = installed; e.Cancel = false;
                    }
                    catch (Exception error) { ShowNotice(error.Message, true); }
                    finally { deferral.Complete(); }
                };
            });
            if (result == ContentDialogResult.Primary && launchInstaller) Quit();
        }
    }
}
