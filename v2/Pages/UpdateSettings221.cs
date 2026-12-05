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
        private readonly CancellationTokenSource updateLifetime = new();
        private GitHubUpdate221.Manifest availableUpdate;
        private UpdatePackage222.Pending pendingUpdate;
        private Task updateTransfer;
        private GitHubUpdate221.Progress updateProgress;
        private string updateStatus = "";
        private event Action UpdateChanged;
        private ContentDialog updateDialog;
        private bool updateHandoff, installAfterUpdateDialog, updateInstalling, updateDialogOpening;
        private bool UpdateBusy { get { Model.Runtime.Poll(State); return Game.All.Any(Model.Runtime.IsActive) || Model.HasComponentSession; } }
        private bool InstalledUpdateCopy => InstallerBackend.MatchesInstalledCopy(AppContext.BaseDirectory);
        private bool DownloadingUpdate => updateTransfer != null && !updateTransfer.IsCompleted;
        private FrameworkElement UpdateSettings()
        {
            var source = GitHubUpdate221.Configuration(); bool configured = GitHubUpdate221.Configured(source);
            var body = Ui.Stack(8);
            body.Children.Add(Ui.Text(configured ? "GitHub · " + source.Repository : "尚未配置 GitHub 更新仓库。", 13, false, true));
            var automatic = FlowUi.Toggle(State.AutomaticUpdateChecks, "启动时检查更新");
            var preview = FlowUi.Toggle(State.PreviewUpdates, "接收实验性预发布版本");
            var install = FlowUi.Toggle(State.AutomaticUpdateInstallation, "有新版本时自动下载并安装");
            var major = FlowUi.Toggle(State.MajorUpdatesOnly, "仅接收大版本更新");
            var notices = FlowUi.Toggle(State.AvailableUpdateNotices, "发现新版本时显示更新公告");
            var installedNotices = FlowUi.Toggle(State.ReleaseNoticeEnabled, "新版本首次打开显示公告");
            void Save() { State.SetUpdatePreferences(automatic.IsOn, preview.IsOn); State.SetUpdatePolicy(install.IsOn, major.IsOn, notices.IsOn); }
            automatic.Toggled += (s, e) => Save(); preview.Toggled += (s, e) => Save(); install.Toggled += (s, e) => Save(); major.Toggled += (s, e) => Save(); notices.Toggled += (s, e) => Save();
            installedNotices.Toggled += (s, e) => State.SetReleaseNoticeEnabled(installedNotices.IsOn);
            body.Children.Add(Ui.Row("启动时检查更新", automatic));
            body.Children.Add(Ui.Row("有新版本时自动下载并安装", install, "下载完成后在空闲时安装；游戏运行期间暂缓。"));
            body.Children.Add(Ui.Row("仅接收大版本更新", major, "仅接收 2.3、2.4 等版本，忽略 2.3.1、2.3.2 等补丁。"));
            body.Children.Add(Ui.Row("发现新版本时显示更新公告", notices));
            body.Children.Add(Ui.Row("新版本首次打开显示公告", installedNotices));
            body.Children.Add(Ui.Row("接收实验性预发布版本", preview));
            var commands = Ui.Horizontal(8);
            commands.Children.Add(Ui.Button("检查更新", () => _ = SafeAsync(async () => await CheckUpdates(true)), "\uE895", true));
            var github = Ui.Button("GitHub 项目主页", () => Process.Start(new ProcessStartInfo("https://github.com/" + source.Repository) { UseShellExecute = true }), "\uE774"); github.IsEnabled = configured; commands.Children.Add(github); body.Children.Add(commands);
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 6 }; var status = Ui.Text("", 12, false, true);
            var ready = Ui.Button("查看更新", () => _ = SafeAsync(async () => { if (availableUpdate != null) await ShowUpdate(source, availableUpdate); }));
            void Refresh()
            {
                bool active = updateProgress != null; bar.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                if (active) bar.Value = updateProgress.Bytes * 100d / updateProgress.Total;
                status.Text = L10n.T(updateStatus); ready.Visibility = availableUpdate == null ? Visibility.Collapsed : Visibility.Visible;
            }
            body.Children.Add(bar); body.Children.Add(status); body.Children.Add(ready);
            body.Loaded += (s, e) => { UpdateChanged += Refresh; Refresh(); }; body.Unloaded += (s, e) => UpdateChanged -= Refresh;
            body.Children.Add(Ui.Text("更新前自动备份数据，校验发布签名与文件哈希。安装成功后仅保留当前版本的卸载安装包。", 12, false, true));
            if (!InstalledUpdateCopy) body.Children.Add(Ui.Text("当前为便携副本，下载后将打开安装包，由你选择安装位置。", 12, false, true));
            return body;
        }
        private async Task InitializeUpdates222()
        {
            try
            {
                if (InstalledUpdateCopy)
                {
                    await Task.Run(() => {
                        bool confirmed = InstallerRetention222.Confirm(InstallerBackend.CachedInstaller, AppContext.BaseDirectory, App.Version);
                        if (confirmed || !File.Exists(InstallerBackend.CachedInstaller + ".receipt.json") && File.Exists(InstallerBackend.CachedInstaller) && FileVersionInfo.GetVersionInfo(InstallerBackend.CachedInstaller).ProductVersion == App.Version)
                        {
                            UpdatePackage222.Cleanup(UpdatePackage222.Root(DataDirectory), App.Version);
                            UpdatePackage222.Cleanup(AppStorage.Cache("Updates"), App.Version);
                        }
                    });
                }
                pendingUpdate = await Task.Run(() => UpdatePackage222.Load(DataDirectory, GitHubUpdate221.Configuration(), App.Version));
                if (pendingUpdate != null)
                {
                    availableUpdate = pendingUpdate.Manifest; updateStatus = "更新已下载，等待安装。"; UpdateChanged?.Invoke();
                    if (pendingUpdate.Ticket.InstallOnStartup && !UpdateBusy) { await InstallReadyUpdate(); return; }
                    if (pendingUpdate.Ticket.InstallOnStartup) ShowNotice("游戏或插件仍在运行，更新将继续等待。");
                }
            }
            catch (Exception error) { ShowNotice(L10n.T("恢复更新任务失败：") + L10n.T(error.Message), true); }
            if (!updateHandoff) await CheckUpdates(false);
        }
        private async Task CheckUpdates(bool manual)
        {
            var source = GitHubUpdate221.Configuration();
            if (!GitHubUpdate221.Configured(source)) { if (manual) ShowNotice("尚未配置 GitHub 更新仓库。", true); return; }
            if (!manual && (!State.AutomaticUpdateChecks || DateTime.UtcNow - State.LastUpdateCheck < TimeSpan.FromHours(12))) return;
            if (!await updateCheckGate.WaitAsync(0)) return;
            try
            {
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token); cancellation.CancelAfter(TimeSpan.FromSeconds(75));
                var found = await GitHubUpdate221.Check(source, State.PreviewUpdates, cancellation.Token, majorOnly: State.MajorUpdatesOnly); State.RecordUpdateCheck();
                if (DownloadingUpdate || pendingUpdate != null) found = availableUpdate;
                availableUpdate = found; UpdateChanged?.Invoke();
                if (found == null) { if (manual) ShowNotice("当前已是最新版本。"); return; }
                bool announce = manual || State.AvailableUpdateNotices && State.LastNotifiedUpdate != found.Version;
                if (announce) State.RecordAvailableUpdate(found.Version);
                if (!manual && State.AutomaticUpdateInstallation && pendingUpdate == null && !DownloadingUpdate)
                    DispatcherQueue.TryEnqueue(() => BeginUpdateDownload(source, found));
                if (announce) await ShowUpdate(source, found);
                else if (pendingUpdate != null) ShowNotice("更新已下载，等待安装。");
            }
            catch (OperationCanceledException) { if (manual && !updateLifetime.IsCancellationRequested) ShowNotice("检查更新超时，请稍后重试。", true); }
            catch (Exception error) { if (manual) ShowNotice(error.Message, true); }
            finally { updateCheckGate.Release(); }
        }
        private bool CompatibleUpdate(GitHubUpdate221.Manifest update) => update.WindowsBuild <= Environment.OSVersion.Version.Build && GitHubUpdate221.Number(update.MinimumUpdater) <= GitHubUpdate221.Number(App.Version);
        private void BeginUpdateDownload(GitHubUpdate221.Source source, GitHubUpdate221.Manifest update)
        {
            if (DownloadingUpdate || pendingUpdate != null || updateHandoff || updateLifetime.IsCancellationRequested) return;
            if (!CompatibleUpdate(update)) { ShowNotice("此版本需要更新的系统或更新器，请前往 GitHub 下载。", true); return; }
            updateStatus = "正在下载更新…"; updateTransfer = DownloadUpdate222(source, update); UpdateChanged?.Invoke();
        }
        private async Task DownloadUpdate222(GitHubUpdate221.Source source, GitHubUpdate221.Manifest update)
        {
            try
            {
                string folder = UpdatePackage222.Folder(DataDirectory, update.Version), file = Path.Combine(folder, update.File);
                bool cached = await Task.Run(() => { if (!File.Exists(file)) return false; try { GitHubUpdate221.VerifyFile(update, file); return true; } catch (InvalidDataException) { return false; } });
                if (!cached)
                {
                    var progress = new Progress<GitHubUpdate221.Progress>(item => {
                        updateProgress = item; updateStatus = string.Format("{0:F1}% · {1:F1} / {2:F1} MiB · {3:F2} MiB/s", item.Bytes * 100d / item.Total, item.Bytes / 1048576d, item.Total / 1048576d, item.Speed / 1048576d); UpdateChanged?.Invoke();
                    });
                    await GitHubUpdate221.Download(source, update, folder, progress, updateLifetime.Token);
                }
                updateLifetime.Token.ThrowIfCancellationRequested();
                bool deferred = UpdateBusy || updateDialog == null && dialogGate.CurrentCount == 0;
                pendingUpdate = await Task.Run(() => UpdatePackage222.Save(DataDirectory, update, deferred));
                updateStatus = deferred ? "更新已下载，将在退出启动器时提醒安装。" : "更新已下载并校验，准备安装。"; UpdateChanged?.Invoke();
                if (deferred) ShowNotice(updateStatus);
                else if (updateDialog != null) { installAfterUpdateDialog = true; updateDialog.Hide(); }
                else if (InstalledUpdateCopy) await InstallReadyUpdate();
                else ShowNotice("更新已下载，等待安装。");
            }
            catch (OperationCanceledException) { updateStatus = "更新下载已取消。"; }
            catch (Exception error) { updateStatus = L10n.T("更新未完成：") + L10n.T(error.Message); ShowNotice(updateStatus, true); }
            finally { UpdateChanged?.Invoke(); }
        }
        private async Task ShowUpdate(GitHubUpdate221.Source source, GitHubUpdate221.Manifest update)
        {
            if (updateDialogOpening || updateHandoff) return;
            if (!CompatibleUpdate(update)) { await Dialog("需要手动更新", Ui.Text("此版本需要更新的系统或更新器，请前往 GitHub 下载。"), "知道了"); return; }
            updateDialogOpening = true;
            var body = Ui.Stack(12); body.MaxWidth = 640;
            body.Children.Add(Ui.Text(App.Version + "  →  " + update.Version, 19, true));
            body.Children.Add(Ui.Text((update.Size / 1048576d).ToString("F1") + " MiB", 12, false, true));
            string translatedNotes = update.NotesByLanguage != null && update.NotesByLanguage.TryGetValue(L10n.Language, out var localizedNotes) ? localizedNotes : update.Notes;
            var notes = Ui.Scroll(Ui.Text(translatedNotes ?? "")); notes.MaxHeight = 240; body.Children.Add(notes);
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 6 }; body.Children.Add(bar);
            var status = Ui.Text("", 12, false, true); body.Children.Add(status);
            ContentDialog current = null;
            void Refresh()
            {
                if (current == null) return;
                bool ready = pendingUpdate != null;
                bar.Visibility = updateProgress == null ? Visibility.Collapsed : Visibility.Visible;
                if (updateProgress != null) bar.Value = updateProgress.Bytes * 100d / updateProgress.Total;
                status.Text = L10n.T(updateStatus);
                current.PrimaryButtonText = L10n.T(ready ? InstalledUpdateCopy ? "安装并重启" : "打开安装包" : DownloadingUpdate ? "正在下载…" : "下载并更新");
                current.IsPrimaryButtonEnabled = ready ? !UpdateBusy : !DownloadingUpdate;
                current.SecondaryButtonText = ready ? L10n.T("下次启动时安装") : "";
            }
            UpdateChanged += Refresh; Model.Tick += Refresh;
            try
            {
                var result = await Dialog("发现新版本", body, "下载并更新", configure: dialog => {
                    current = updateDialog = dialog; dialog.CloseButtonText = L10n.T("稍后处理"); Refresh();
                    dialog.PrimaryButtonClick += (s, e) => {
                        if (pendingUpdate == null) { e.Cancel = true; BeginUpdateDownload(source, update); Refresh(); }
                        else { installAfterUpdateDialog = true; }
                    };
                });
                if (result == ContentDialogResult.Secondary && pendingUpdate != null)
                { pendingUpdate.Ticket.InstallOnStartup = true; UpdatePackage222.SaveTicket(DataDirectory, pendingUpdate); ShowNotice("将在下次启动时安装更新。"); }
            }
            finally { UpdateChanged -= Refresh; Model.Tick -= Refresh; updateDialog = null; updateDialogOpening = false; }
            if (installAfterUpdateDialog) { installAfterUpdateDialog = false; await InstallReadyUpdate(); }
        }
        private async Task<bool> LaunchPendingInstaller()
        {
            if (pendingUpdate == null || updateInstalling || UpdateBusy) return false;
            updateInstalling = true; Model.UpdateInstallationPending = true;
            try
            {
                if (!CompatibleUpdate(pendingUpdate.Manifest)) throw new InvalidOperationException("此版本需要更新的系统或更新器，请前往 GitHub 下载。");
                if (pluginEdits.Count > 0) await SavePluginEditsAsync(); Model.PlayTime.Save();
                pendingUpdate = await Task.Run(() => UpdatePackage222.Load(DataDirectory, GitHubUpdate221.Configuration(), App.Version));
                if (pendingUpdate == null) return false;
                string backup = Path.Combine(DataDirectory, "Backups", "before-update-" + App.Version + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".phainonbackup"); Directory.CreateDirectory(Path.GetDirectoryName(backup));
                await Task.Run(() => DataBackup.Export(DataDirectory, backup));
                if (UpdateBusy) { ShowNotice("游戏或插件仍在运行，更新将继续等待。"); return false; }
                pendingUpdate.Ticket.InstallOnStartup = false; UpdatePackage222.SaveTicket(DataDirectory, pendingUpdate);
                var start = new ProcessStartInfo(pendingUpdate.File) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(pendingUpdate.File) };
                if (InstalledUpdateCopy) { start.ArgumentList.Add("--update"); start.ArgumentList.Add("--update-data-dir"); start.ArgumentList.Add(DataDirectory); }
                Process.Start(start); updateHandoff = InstalledUpdateCopy; App.RestartRequested = false; return updateHandoff;
            }
            catch (Exception error) { ShowNotice(error.Message, true); return false; }
            finally { updateInstalling = false; Model.UpdateInstallationPending = updateHandoff; }
        }
        private async Task InstallReadyUpdate()
        { if (await LaunchPendingInstaller()) Quit(); }
        private async Task<bool> BeforeUpdateExit222()
        {
            if (pendingUpdate == null || updateHandoff) return true;
            bool busy = UpdateBusy;
            var body = Ui.Stack(10); body.Children.Add(Ui.Text("新版本已下载并校验，选择安装时间。"));
            if (busy) body.Children.Add(Ui.Text("游戏或插件仍在运行，请结束会话后再安装。", 12, false, true));
            ContentDialog current = null;
            void Refresh() { if (current != null) current.IsPrimaryButtonEnabled = !UpdateBusy; }
            Model.Tick += Refresh;
            try
            {
                var result = await Dialog("更新已就绪", body, "现在安装", "下次启动时安装", configure: dialog => { current = dialog; Refresh(); dialog.CloseButtonText = L10n.T("取消退出"); });
                if (result == ContentDialogResult.Primary) return await LaunchPendingInstaller();
                if (result == ContentDialogResult.Secondary) { pendingUpdate.Ticket.InstallOnStartup = true; UpdatePackage222.SaveTicket(DataDirectory, pendingUpdate); return true; }
                return false;
            }
            finally { Model.Tick -= Refresh; }
        }
    }
}
