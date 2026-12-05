using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private FrameworkElement CreateLaunchSettings()
        {
            string launcher = Assembly.GetExecutingAssembly().Location;
            var toggle = Switch(StartupRegistration.IsEnabled(launcher), "开机自启动", palette.Accent);
            toggle.Click += (sender, args) =>
            {
                Run(() =>
                {
                    StartupRegistration.SetEnabled(launcher, toggle.IsChecked == true);
                    SetStatus(toggle.IsChecked == true ? "已开启开机自启动。" : "已关闭开机自启动。");
                });
                toggle.IsChecked = StartupRegistration.IsEnabled(launcher);
            };
            var title = new StackPanel();
            title.Children.Add(SectionTitle("开机自启动", "\uE7E8", 16));
            var description = Label("登录 Windows 后自动打开启动器窗口。", 12, Muted);
            description.Margin = new Thickness(0, 4, 8, 0);
            description.TextWrapping = TextWrapping.Wrap;
            title.Children.Add(description);
            var group = new StackPanel();
            group.Children.Add(SettingsRow(title, toggle, 60));
            var close = new ComboBox { Width = 156, ItemsSource = new[] { "每次询问", "最小化到托盘", "直接退出" } };
            var options = new[] { "Ask", "Tray", "Exit" };
            close.SelectedIndex = System.Array.IndexOf(options, state.CloseBehavior);
            System.Windows.Automation.AutomationProperties.SetName(close, "关闭窗口时");
            close.SelectionChanged += (s, e) =>
            {
                if (close.SelectedIndex < 0) return;
                Run(() => state.SetCloseBehavior(options[close.SelectedIndex]));
                close.SelectedIndex = System.Array.IndexOf(options, state.CloseBehavior);
            };
            group.Children.Add(HomeSettingsRow("关闭窗口时", close));
            var card = PanelBox(group, 17);
            card.Margin = new Thickness(0, 0, 0, 12);
            return card;
        }
    }
}
