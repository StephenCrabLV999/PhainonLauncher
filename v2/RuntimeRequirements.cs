using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PhainonBootstrap;

namespace Phainon
{
    internal static class LaunchEntry
    {
        internal static string Executable => System.IO.Path.Combine(AppContext.BaseDirectory, "PhainonLauncher.exe");
    }
    internal static class RuntimeRequirements
    {
        internal static FrameworkElement View()
        {
            var content = Ui.Stack(10);
            foreach (var item in RuntimeProbe22.Check(true))
            {
                var row = Ui.Stack(4); row.Children.Add(Ui.Label((item.Ready ? "✓  " : "○  ") + L10n.T(item.Name), 14, true));
                row.Children.Add(Ui.Text(L10n.T(item.Ready ? "已就绪" : item.Required ? "需要安装" : "可选插件依赖") + " · " + item.Detail, 12, false, true));
                if (!item.Ready) { string link = item.Url; row.Children.Add(FlowUi.Button("官方下载", () => Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }))); }
                content.Children.Add(FlowUi.Card(row, 12));
            }
            var host = new ContentControl(); var retry = FlowUi.Button("重新检测", () => host.Content = View()); content.Children.Add(retry);
            host.Content = content; return host;
        }
    }
}
