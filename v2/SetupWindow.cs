using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Numerics;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;

namespace Phainon
{
    internal sealed partial class SetupWindow : Window
    {
        private readonly Grid root = new();
        private readonly ContentControl content = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        private readonly Image logo = new() { Width = 170, Height = 170, Stretch = Stretch.Uniform };
        private readonly TextBlock stage = Ui.Label("", 13, true), stageDetail = Ui.Text("", 13, false, true);
        private readonly InfoBar error = new() { IsClosable = true, Severity = InfoBarSeverity.Error };
        private readonly TextBox folder = new() { MinHeight = 42 };
        private readonly ToggleSwitch desktop, menu, startup, tray, keepData = FlowUi.Toggle(true, "保留个人数据");
        private readonly string source, bootstrap, previous, previewTarget;
        private readonly int bootstrapPid;
        private bool busy, isUninstall;
        private bool trayChanged;
        private readonly bool updateRequested;
        private readonly string updateDataDirectory;
        private int logoGeneration;
        private string target;
        private ProgressBar progress;
        private TextBlock progressText;
        private readonly System.Threading.SemaphoreSlim dialogGate = new(1, 1);
        private static string Argument(string[] args, string key) { int index = Array.IndexOf(args, key); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; }
        internal SetupWindow(string[] args)
        {
            source = Argument(args, "--install-source") ?? AppContext.BaseDirectory;
            bootstrap = Argument(args, "--bootstrap") ?? ""; int.TryParse(Argument(args, "--bootstrap-pid"), out bootstrapPid);
            previewTarget = Argument(args, "--setup-preview-target"); previous = previewTarget == null ? InstallerBackend.InstalledPath : Directory.Exists(Path.Combine(previewTarget, "installed")) ? Path.Combine(previewTarget, "installed") : null;
            isUninstall = Array.IndexOf(args, "--uninstall") >= 0; target = previous ?? (previewTarget == null ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", InstallerBackend.Product) : Path.Combine(previewTarget, "installed"));
            updateRequested = !isUninstall && previous != null && Array.IndexOf(args, "--update") >= 0;
            updateDataDirectory = Argument(args, "--update-data-dir");
            desktop = FlowUi.Toggle(previous == null || previewTarget == null && InstallerBackend.HasDesktop(previous), "创建桌面快捷方式");
            menu = FlowUi.Toggle(previous == null || previewTarget == null && InstallerBackend.HasStartMenu(previous), "添加到开始菜单");
            startup = FlowUi.Toggle(previous != null && previewTarget == null && StartupRegistration.IsEnabled(Path.Combine(previous, "PhainonLauncher.exe")), "开机自启动");
            tray = FlowUi.Toggle(InstallerBackend.TrayPreferenceValue(), "关闭窗口时收进托盘"); tray.Toggled += (s, e) => trayChanged = true;
            FlowUi.Configure(this, root, "PhainonLauncher · " + (isUninstall ? "卸载" : "安装"), 1010, 710);
            var layout = new Grid(); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) }); layout.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetRow(layout, 1); root.Children.Add(layout);
            var gradient = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
            gradient.GradientStops.Add(new GradientStop { Color = ColorHelper.FromArgb(255, 38, 51, 70), Offset = 0 });
            gradient.GradientStops.Add(new GradientStop { Color = ColorHelper.FromArgb(255, 24, 27, 37), Offset = 1 });
            var brand = new Grid { Padding = new Thickness(28), Background = gradient };
            brand.RowDefinitions.Add(new RowDefinition()); brand.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var identity = Ui.Stack(16); identity.VerticalAlignment = VerticalAlignment.Center; identity.Children.Add(logo); identity.Children.Add(Ui.Text("Phainon\nLauncher", 33, true)); identity.Children.Add(Ui.Text("为你的每一次出发。", 14, false, true)); brand.Children.Add(identity);
            var status = Ui.Stack(7); status.Children.Add(stage); status.Children.Add(stageDetail); Grid.SetRow(status, 1); brand.Children.Add(status); layout.Children.Add(brand);
            var main = new Grid { Padding = new Thickness(32, 30, 32, 26), RowSpacing = 14 }; main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition()); main.Children.Add(error); Grid.SetRow(content, 1); main.Children.Add(content); Grid.SetColumn(main, 1); layout.Children.Add(main);
            layout.SizeChanged += (s, e) => { layout.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 900 ? 225 : 280); main.Padding = new Thickness(e.NewSize.Width < 900 ? 22 : 32, 24, 22, 24); };
            AppWindow.Closing += (s, e) => { if (busy) { e.Cancel = true; stageDetail.Text = "正在完成操作，请稍候。"; } };
            string demo = Argument(args, "--setup-preview-page");
            if (previewTarget != null && demo != null)
            {
                if (demo == "environment") { folder.Text = target; _ = EnvironmentOptions(); }
                else if (demo == "environment-missing" || demo == "environment-progress") { folder.Text = target; _ = EnvironmentOptions(demo == "environment-progress" ? "progress" : "missing"); }
                else if (demo == "install-progress") { Progress("正在为你准备", "安装文件和必要运行环境正在就位。", "正在安装"); progress.Value = 63; progressText.Text = "正在安装 · 63%"; }
                else if (demo == "installed") InstallComplete();
                else if (demo == "uninstall-progress") { Progress("正在整理与告别", "正在移除程序，个人数据将为你保留。", "正在卸载"); progress.Value = 52; progressText.Text = "正在卸载 · 52%"; }
                else if (demo == "uninstalled") UninstallComplete(true);
                else ShowUninstall();
            }
            else if (isUninstall) ShowUninstall();
            else if (updateRequested) { folder.Text = target; Welcome(); root.Loaded += async (s, e) => { await Task.Delay(200); await Install(); }; }
            else Welcome();
        }
        private StackPanel Page(string title, string description, int icon, string status)
        {
            error.IsOpen = false; stage.Text = status; stageDetail.Text = "PhainonLauncher " + App.Version;
            ChangeLogo(icon);
            var body = Ui.Stack(18); body.Children.Add(Ui.Text(title, 30, true)); body.Children.Add(Ui.Text(description, 14, false, true)); content.Content = Ui.Scroll(body);
            body.Loaded += async (s, e) => await Ui.Fade(body, 0, 1, 220, 7); return body;
        }
        private async void ChangeLogo(int icon)
        {
            if (Equals(logo.Tag, icon)) return; logo.Tag = icon; int pass = ++logoGeneration;
            var visual = ElementCompositionPreview.GetElementVisual(logo); visual.StopAnimation("Scale"); visual.Scale = Vector3.One;
            if (logo.IsLoaded) await Ui.Fade(logo, logo.Opacity, 0, 90); if (pass != logoGeneration) return;
            logo.Source = Ui.Image(Path.Combine(AppContext.BaseDirectory, "Assets", "icon-" + icon + ".png"), 360);
            if (logo.IsLoaded)
            {
                await Ui.Fade(logo, 0, 1, 160); if (pass != logoGeneration) return;
                if (icon == 3 && Motion.Duration(200) > 0)
                {
                    visual.CenterPoint = new Vector3(85, 85, 0); var pulse = visual.Compositor.CreateVector3KeyFrameAnimation();
                    pulse.InsertKeyFrame(0, Vector3.One); pulse.InsertKeyFrame(.5f, new Vector3(1.035f, 1.035f, 1)); pulse.InsertKeyFrame(1, Vector3.One);
                    pulse.Duration = TimeSpan.FromSeconds(2); pulse.IterationBehavior = Microsoft.UI.Composition.AnimationIterationBehavior.Forever; visual.StartAnimation("Scale", pulse);
                }
            }
        }
        private void Welcome()
        {
            isUninstall = false;
            var body = Page(previous == null ? "准备好，开启新的旅程" : "让启动器焕然一新", previous == null ? "安装 PhainonLauncher " + App.DisplayVersion + "，把游戏、插件与游玩记录放在一起。" : "检测到已安装的启动器，将在原位置更新并保留你的个人数据。", 1, previous == null ? "欢迎安装" : "发现已有安装");
            var features = Ui.Stack(14); features.Children.Add(Ui.Heading("四款游戏，一个入口", "\uE80A", 17)); features.Children.Add(Ui.Text("原神 · 崩坏·星穹铁道 · 绝区零 · 星布谷地", 14)); features.Children.Add(Ui.Text("首次配置引导、跟随壁纸配色、独立计时与抽卡分析。", 13, false, true)); body.Children.Add(FlowUi.Card(features, 22));
            var action = FlowUi.Button(previous == null ? "立即安装" : "立即更新", Options, true, "\uE896"); action.HorizontalAlignment = HorizontalAlignment.Stretch; action.Height = 48; body.Children.Add(action);
            var commands = Ui.Horizontal(10); if (previous != null) commands.Children.Add(FlowUi.Button("卸载启动器", ShowUninstall, icon: "\uE74D")); commands.Children.Add(FlowUi.Button("退出", Close)); body.Children.Add(commands);
        }
        private void Options()
        {
            var body = Page(previous == null ? "安排一个合适的位置" : "确认更新选项", "选择安装位置和常用偏好，之后也可以在启动器中调整。", 1, "安装选项");
            body.Children.Add(Ui.Label("安装位置", 14, true)); folder.Text = target; folder.IsReadOnly = previous != null;
            var path = new Grid { ColumnSpacing = 8 }; path.ColumnDefinitions.Add(new ColumnDefinition()); path.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); path.Children.Add(folder);
            var browse = FlowUi.Button("浏览", () => _ = Browse(), icon: "\uE8B7"); browse.IsEnabled = previous == null; Grid.SetColumn(browse, 1); path.Children.Add(browse); body.Children.Add(path);
            folder.LostFocus += (s, e) => { try { folder.Text = InstallerBackend.InstallPath(folder.Text); } catch (Exception exception) { ShowError(exception); } };
            var preferences = Ui.Stack(0); preferences.Children.Add(Ui.Row("创建桌面快捷方式", desktop)); preferences.Children.Add(Ui.Row("添加到开始菜单", menu)); preferences.Children.Add(Ui.Row("开机自启动", startup)); preferences.Children.Add(Ui.Row("关闭窗口时收进托盘", tray)); body.Children.Add(FlowUi.Card(preferences, 16));
            body.Children.Add(Ui.Text(previous == null ? "只选择盘符时，会自动创建 PhainonLauncher 文件夹。" : "更新保留游戏路径、插件、主题、抽卡与游玩记录。", 12, false, true));
            var buttons = Ui.Horizontal(10); buttons.Children.Add(FlowUi.Button("返回", Welcome)); buttons.Children.Add(FlowUi.Button("检查运行环境", () => _ = EnvironmentOptions(), true, "\uE9D9")); body.Children.Add(buttons);
        }
        private async Task Browse()
        {
            try { var picker = new FolderPicker(); picker.FileTypeFilter.Add("*"); WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this)); var selected = await picker.PickSingleFolderAsync(); if (selected != null) folder.Text = InstallerBackend.InstallPath(selected.Path); }
            catch (Exception exception) { ShowError(exception); }
        }
        private void Progress(string title, string detail, string operation)
        {
            var body = Page(title, detail, 3, operation); body.Children.Add(new Border { Height = 35 });
            progress = new ProgressBar { Minimum = 0, Maximum = 100, Value = 0, Height = 8, HorizontalAlignment = HorizontalAlignment.Stretch }; body.Children.Add(progress);
            progressText = Ui.Text("正在准备…", 15, true); body.Children.Add(progressText); body.Children.Add(Ui.Text("请保持窗口打开，完成后会自动进入下一步。", 13, false, true));
            var ring = new ProgressRing { IsActive = true, Width = 38, Height = 38, HorizontalAlignment = HorizontalAlignment.Left }; body.Children.Add(ring);
        }
        private async Task Install()
        {
            if (busy) return;
            try
            {
                target = InstallerBackend.InstallPath(folder.Text); folder.Text = target;
                if (previewTarget == null && !(await RuntimeDownload22.Check(source)).All(condition => !condition.Required || condition.Ready)) { await EnvironmentOptions(); return; }
                if (previewTarget == null) InstallerBackend.ValidateShortcuts(target, desktop.IsOn, menu.IsOn);
                if (updateRequested && !string.IsNullOrWhiteSpace(updateDataDirectory))
                {
                    var state = new LauncherState(Path.GetFullPath(updateDataDirectory), source);
                    var games = new GameRuntime(); games.Poll(state);
                    if (Game.All.Any(games.IsActive)) throw new InvalidOperationException("游戏或插件仍在运行，更新将继续等待。");
                }
                using var running = InstallerBackend.FindRunning(target);
                if (running != null && !await Confirm("启动器正在运行", "是否退出启动器并继续安装？", "退出并继续")) return;
                busy = true; Progress("正在为你准备", "安装文件和必要运行环境正在就位。", previous == null ? "正在安装" : "正在更新");
                bool desktopValue = desktop.IsOn, menuValue = menu.IsOn, startupValue = startup.IsOn, trayValue = tray.IsOn;
                var report = new Progress<int>(value => { progress.Value = value; progressText.Text = "正在安装 · " + value + "%"; });
                await Task.Run(() => { if (running != null) InstallerBackend.RequestExit(running); InstallerBackend.InstallFiles(source, target, report); if (previewTarget == null) InstallerBackend.Register(target, bootstrap, desktopValue, menuValue, startupValue, trayValue, trayChanged); });
                busy = false;
                if (updateRequested)
                {
                    var start = new ProcessStartInfo(Path.Combine(target, "PhainonLauncher.exe")) { UseShellExecute = true, WorkingDirectory = target };
                    if (!string.IsNullOrWhiteSpace(updateDataDirectory)) { start.ArgumentList.Add("--data-dir"); start.ArgumentList.Add(Path.GetFullPath(updateDataDirectory)); }
                    Process.Start(start); Close();
                }
                else InstallComplete();
            }
            catch (Exception exception) { busy = false; Options(); ShowError(exception); }
        }
        private void ShowUninstall()
        {
            isUninstall = true; var body = Page("准备卸载启动器？", "只移除 PhainonLauncher，游戏文件和游戏截图会继续保留。", 4, "卸载确认");
            if (previous == null) { body.Children.Add(Ui.Text("未找到已安装的启动器。", 15)); body.Children.Add(FlowUi.Button("返回安装", Welcome)); return; }
            target = previous; body.Children.Add(FlowUi.Card(Ui.Text("安装位置\n" + target, 14)));
            body.Children.Add(FlowUi.Card(Ui.Row("保留个人数据", keepData, "保留设置、抽卡及补录记录、游玩时长与自定义背景。")));
            body.Children.Add(Ui.Text("关闭此开关后，将清理启动器自己的个人数据。", 13, false, true));
            var buttons = Ui.Horizontal(10); buttons.Children.Add(FlowUi.Button("取消", Close)); buttons.Children.Add(FlowUi.Button("确认卸载", () => _ = Uninstall(), true, "\uE74D")); body.Children.Add(buttons);
        }
        private void InstallComplete()
        {
            var body = Page("一切就绪", "PhainonLauncher " + App.DisplayVersion + " 已准备好，现在就去配置你的游戏。", 2, "安装完成");
            body.Children.Add(FlowUi.Card(Ui.Text("安装位置\n" + target, 14))); var buttons = Ui.Horizontal(10);
            buttons.Children.Add(FlowUi.Button("完成并打开启动器", () => { Process.Start(new ProcessStartInfo(Path.Combine(target, "PhainonLauncher.exe")) { UseShellExecute = true, WorkingDirectory = target }); Close(); }, true, "\uE768")); buttons.Children.Add(FlowUi.Button("退出", Close)); body.Children.Add(buttons);
        }
        private void UninstallComplete(bool keep)
        {
            var body = Page("卸载完成", keep ? "个人数据已保留，期待下次相见。" : "启动器个人数据已清理，感谢这段旅程。", 5, "已卸载");
            body.Children.Add(Ui.Text("游戏文件和游戏截图均已保留。", 14)); body.Children.Add(FlowUi.Button("完成", Close, true));
        }
        private async Task Uninstall()
        {
            if (busy || previous == null) return;
            try
            {
                using var running = InstallerBackend.FindRunning(target);
                if (running != null && !await Confirm("启动器正在运行", "是否退出启动器并继续卸载？", "退出并继续")) return;
                bool keep = keepData.IsOn; busy = true; Progress("正在整理与告别", keep ? "正在移除程序，个人数据将为你保留。" : "正在移除程序与启动器个人数据。", "正在卸载");
                var report = new Progress<int>(value => { progress.Value = value; progressText.Text = "正在卸载 · " + value + "%"; });
                await Task.Run(() =>
                {
                    if (running != null) InstallerBackend.RequestExit(running); InstallerBackend.RemoveInstalledFiles(target, report);
                    if (previewTarget == null) InstallerBackend.FinishUninstall(target, keep, bootstrap, bootstrapPid);
                    else if (!keep) InstallerBackend.RemovePersonalData(Path.Combine(previewTarget, "personal-data"));
                });
                busy = false; UninstallComplete(keep);
            }
            catch (Exception exception) { busy = false; ShowUninstall(); ShowError(exception); }
        }
        private async Task<bool> Confirm(string title, string message, string primary)
        {
            await dialogGate.WaitAsync();
            try
            {
                var dialog = new ContentDialog { XamlRoot = root.XamlRoot, Title = L10n.T(title), Content = Ui.Text(message), PrimaryButtonText = L10n.T(primary), CloseButtonText = L10n.T("取消"), DefaultButton = ContentDialogButton.Close, RequestedTheme = ElementTheme.Dark };
                dialog.Resources["ContentDialogBackground"] = new AcrylicBrush { TintColor = ColorHelper.FromArgb(255, 37, 40, 47), TintOpacity = .90, FallbackColor = ColorHelper.FromArgb(255, 37, 40, 47) };
                return await dialog.ShowAsync() == ContentDialogResult.Primary;
            }
            finally { dialogGate.Release(); }
        }
        internal void ShowError(Exception exception) { error.Message = exception.Message; error.IsOpen = true; }
    }
}
