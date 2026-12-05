using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class SetupWindow
    {
        private CancellationTokenSource environmentCancellation;
        private async Task EnvironmentOptions(string preview = null)
        {
            if (busy) return;
            try
            {
                target = InstallerBackend.InstallPath(folder.Text); folder.Text = target;
                var body = Page("准备运行环境", "安装器可独立运行。缺少的系统环境可在此下载，完成后自动安装。", 1, "运行环境");
                ((ScrollViewer)content.Content).Content = null;
                var layout = new Grid { RowSpacing = 12 }; layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); layout.RowDefinitions.Add(new RowDefinition()); layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                layout.Children.Add(body); content.Content = layout;
                var rows = Ui.Stack(8); var scroll = Ui.Scroll(rows); Grid.SetRow(scroll, 1); layout.Children.Add(scroll);
                var footer = Ui.Stack(7); Grid.SetRow(footer, 2); layout.Children.Add(footer);
                var status = Ui.Text("", 13, true); footer.Children.Add(status);
                var transfer = new ProgressBar { Minimum = 0, Maximum = 100, Height = 7 }; footer.Children.Add(transfer);
                var messages = Ui.Text("正在检测系统环境…", 12, false, true); footer.Children.Add(messages);
                var controls = new List<Button>();
                var cancel = FlowUi.Button("取消下载", () => environmentCancellation?.Cancel()); cancel.Visibility = Visibility.Collapsed;
                footer.Children.Add(cancel);
                var buttons = new Grid { ColumnSpacing = 8 }; for (int i = 0; i < 3; i++) buttons.ColumnDefinitions.Add(new ColumnDefinition());
                var back = FlowUi.Button("返回安装选项", Options); var retry = FlowUi.Button("重新检测", () => _ = EnvironmentOptions());
                var install = FlowUi.Button(previous == null ? "开始安装" : "开始更新", () => _ = Install(), true, "\uE896"); install.IsEnabled = false;
                buttons.Children.Add(back); Grid.SetColumn(retry, 1); buttons.Children.Add(retry); Grid.SetColumn(install, 2); buttons.Children.Add(install); footer.Children.Add(buttons);
                foreach (var button in new[] { back, retry, install }) button.HorizontalAlignment = HorizontalAlignment.Stretch;
                controls.Add(back); controls.Add(retry); controls.Add(install);
                footer.Children.Add(Ui.Text("环境安装可能请求管理员权限。重启由你决定；共享环境不会随启动器卸载。", 12, false, true));
                var packages = RuntimeDownload22.Packages();
                var conditions = await RuntimeDownload22.Check(source);
                if (previewTarget != null && preview != null) foreach (var condition in conditions.Where(c => c.Id == "net10")) condition.Ready = false;
                foreach (var condition in conditions)
                {
                    var row = Ui.Stack(5); var title = Ui.Text((condition.Ready ? "✓  " : "○  ") + L10n.T(condition.Name), 14, true); row.Children.Add(title);
                    row.Children.Add(Ui.Text(condition.Ready ? "已就绪" : condition.Required ? "需要安装" : "可选插件依赖", 12, false, true));
                    if (!condition.Ready)
                    {
                        var package = packages.FirstOrDefault(p => p.Id == condition.Id);
                        if (package != null)
                        {
                            var commands = Ui.Horizontal(8); var download = FlowUi.Button("下载并安装", () => _ = RunPackages(new[] { package }), true, "\uE896"); controls.Add(download); commands.Children.Add(download);
                            commands.Children.Add(FlowUi.Button("官网下载", () => Process.Start(new ProcessStartInfo(package.Id == "appsdk" ? "https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads" : package.Id == "vc" ? "https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist" : "https://dotnet.microsoft.com/download/dotnet/" + (package.Id == "net10" ? "10.0" : "8.0")) { UseShellExecute = true }))); row.Children.Add(commands);
                        }
                        else row.Children.Add(Ui.Text("当前系统版本或架构不满足运行条件。", 12, false, true));
                    }
                    rows.Children.Add(FlowUi.Card(row, 12));
                }
                install.IsEnabled = conditions.All(c => !c.Required || c.Ready);
                messages.Text = L10n.T(install.IsEnabled ? "必需环境已就绪，可以继续安装。" : "请选择缺少的环境，或一键补齐。原插件另需 .NET 8。");
                var missing = packages.Where(p => conditions.Any(c => c.Id == p.Id && !c.Ready)).ToArray();
                if (missing.Length > 0) { var all = FlowUi.Button("下载并安装全部缺失项", () => _ = RunPackages(missing), true); controls.Add(all); footer.Children.Insert(0, all); }
                if (previewTarget != null && preview == "progress")
                { foreach (var control in controls) control.IsEnabled = false; transfer.Value = 57.3; status.Text = ".NET 10 x64 Runtime · " + L10n.T("正在下载"); messages.Text = "57.3% · 16.8 / 29.2 MiB · 4.25 MiB/s"; }
                async Task RunPackages(RuntimeDownload22.Package[] selected)
                {
                    if (busy) return; busy = true; error.IsOpen = false; foreach (var control in controls) control.IsEnabled = false;
                    environmentCancellation = new CancellationTokenSource(); cancel.Visibility = Visibility.Visible; bool restart = false;
                    string cache = Path.Combine(Path.GetTempPath(), "PhainonRuntime22-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(cache);
                    try
                    {
                        foreach (var package in selected)
                        {
                            cancel.IsEnabled = true; cancel.Visibility = Visibility.Visible;
                            using var client = RuntimeDownload22.Client();
                            var progress = new Progress<RuntimeDownload22.Transfer>(item =>
                            {
                                transfer.IsIndeterminate = item.Phase == "正在校验"; transfer.Value = item.Total == 0 ? 0 : item.Bytes * 100d / item.Total;
                                status.Text = L10n.T(package.Name) + " · " + L10n.T(item.Phase);
                                messages.Text = item.Total == 0 ? "" : string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:F1}% · {1:F1} / {2:F1} MiB · {3:F2} MiB/s", item.Bytes * 100d / item.Total, item.Bytes / 1048576d, item.Total / 1048576d, item.Speed / 1048576d);
                            });
                            string file = await RuntimeDownload22.Download(package, cache, progress, environmentCancellation.Token, client);
                            environmentCancellation.Token.ThrowIfCancellationRequested(); cancel.IsEnabled = false; cancel.Visibility = Visibility.Collapsed;
                            transfer.IsIndeterminate = true; status.Text = L10n.T(package.Name) + " · " + L10n.T("正在安装环境…"); messages.Text = L10n.T("正在等待官方安装程序完成…");
                            restart |= await RuntimeDownload22.Install(package, file, cache);
                        }
                        busy = false; await EnvironmentOptions();
                        if (restart) { error.Severity = InfoBarSeverity.Informational; error.Message = L10n.T("运行环境安装完成，需要重新启动 Windows 后再使用启动器。安装器不会自动重启电脑。"); error.IsOpen = true; }
                    }
                    catch (OperationCanceledException) { busy = false; await EnvironmentOptions(); error.Severity = InfoBarSeverity.Informational; ShowError(new IOException("已取消环境下载或安装，可重试。")); }
                    catch (Exception exception) { busy = false; await EnvironmentOptions(); error.Severity = InfoBarSeverity.Error; ShowError(exception); }
                    finally
                    {
                        environmentCancellation.Dispose(); environmentCancellation = null; busy = false;
                        // Only this operation's own temp folder is removed; system runtimes remain shared.
                        try { foreach (string file in Directory.EnumerateFiles(cache)) File.Delete(file); Directory.Delete(cache); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    }
                }
            }
            catch (Exception exception) { ShowError(exception); }
        }
    }
}
