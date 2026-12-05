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
    internal sealed class DeltaFallbackWindow221 : Window
    {
        private readonly CancellationTokenSource cancellation = new();
        internal DeltaFallbackWindow221(DeltaHost221.Request request)
        {
            var root = new Grid(); FlowUi.Configure(this, root, "PhainonLauncher", 660, 400);
            var body = Ui.Stack(14); body.Margin = new Thickness(28); Grid.SetRow(body, 1); root.Children.Add(body);
            body.Children.Add(Ui.Heading("完整更新", "\uE895", 24));
            body.Children.Add(Ui.Text("差分更新未完成，已恢复原版本，正在改用完整包。"));
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 7 }; body.Children.Add(bar);
            var status = Ui.Text("", 13); body.Children.Add(status); string file = null; GitHubUpdate221.Manifest release = null; bool handedOff = false;
            Button install = null; install = FlowUi.Button("现在安装", () => _ = Install(), true); install.IsEnabled = false;
            var commands = Ui.Horizontal(8); commands.Children.Add(install); commands.Children.Add(FlowUi.Button("取消", Close)); body.Children.Add(commands);
            Closed += (s, e) => { cancellation.Cancel(); if (!handedOff) { var resume = new ProcessStartInfo(Path.Combine(request.Target, "PhainonLauncher.exe")) { UseShellExecute = true }; resume.ArgumentList.Add("--data-dir"); resume.ArgumentList.Add(request.Data); Process.Start(resume); } }; root.Loaded += async (s, e) => await Download();
            async Task Download()
            {
                try
                {
                    string folder = UpdatePackage222.Folder(request.Data, request.Version);
                    var manifest = release = GitHubUpdate221.Verify(GitHubUpdate221.Configuration(), File.ReadAllBytes(Path.Combine(folder, "update.json")), File.ReadAllBytes(Path.Combine(folder, "update.sig")), request.Channel);
                    var progress = new Progress<GitHubUpdate221.Progress>(item => { bar.Value = item.Bytes * 100d / item.Total; status.Text = string.Format("{0:F1}% · {1:F1} / {2:F1} MiB · {3:F2} MiB/s", bar.Value, item.Bytes / 1048576d, item.Total / 1048576d, item.Speed / 1048576d); });
                    file = await GitHubUpdate221.Download(GitHubUpdate221.Configuration(), manifest, folder, progress, cancellation.Token); install.IsEnabled = true; await Install();
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { status.Text = L10n.T(error.Message); }
            }
            async Task Install()
            {
                if (file == null) return;
                try
                {
                    var state = new LauncherState(request.Data, request.Target); var games = new GameRuntime(); games.Poll(state);
                    if (Game.All.Any(games.IsActive)) { status.Text = L10n.T("游戏或插件仍在运行，请结束会话后再安装。"); return; }
                    install.IsEnabled = false;
                    await Task.Run(() => GitHubUpdate221.VerifyFile(release, file));
                    var start = new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(file) };
                    start.ArgumentList.Add("--update"); start.ArgumentList.Add("--update-data-dir"); start.ArgumentList.Add(request.Data); Process.Start(start); handedOff = true; Close();
                }
                catch (Exception error) { install.IsEnabled = true; status.Text = L10n.T(error.Message); }
            }
        }
    }
}
