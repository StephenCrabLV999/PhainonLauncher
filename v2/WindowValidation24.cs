using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Line = Microsoft.UI.Xaml.Shapes.Line;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private bool IsValidation24 => Environment.GetCommandLineArgs().Any(x=>x is "--validate-window-24" or "--validate-window-241" or "--validate-window-244" or "--preview-local-244");
        internal async Task ValidateWindow24(string folder)
        {
            Directory.CreateDirectory(folder); var report = new System.Collections.Generic.List<string>();
            void Check(bool value, string reason) { if (!value) throw new InvalidDataException(reason); report.Add("PASS " + reason); }
            try
            {
                await Task.Delay(1100);
                if (minimal)
                {
                    Check(EffectiveTheme24 == "System" && State.ThemeMode == "Wallpaper", "minimal uses system theme without overwriting saved wallpaper preference");
                    Check(downloads24 == null && updateTransfer == null && downloadTimer24 == null, "minimal initializes neither game downloader nor app update downloader");
                    Check(nav.Keys.Order().SequenceEqual(new[] { 0, 1, 5 }), "minimal navigation contains only launch, plugins and settings");
                    Check(!Descendants(root).OfType<Button>().Any(b => b.Content is StackPanel p && p.Children.OfType<Border>().Any(d => d.Width == 6)), "home playtime control is not loaded in minimal mode");
                    Check(Model.PlayTime != null && State.PlayTimeEnabled, "lightweight background timing remains enabled");
                }
                else
                {
                    SelectPage(5); await Task.Delay(700); root.UpdateLayout();
                    var animated = Descendants(pageHost).OfType<StackPanel>().Where(p => p.ChildrenTransitions?.OfType<RepositionThemeTransition>().Any() == true).ToArray();
                    Check(animated.Length >= 2, "settings category and item stacks use reposition transitions");
                    var expanders = Descendants(pageHost).OfType<Expander>().ToArray();
                    Check(expanders.Length >= 6, "all grouped settings remain on one scrollable page");
                    foreach(var expander in expanders.Take(2)) { expander.IsExpanded = !expander.IsExpanded; await Task.Delay(300); }
                    Check(Descendants(pageHost).OfType<Button>().Where(b => b.MinHeight == 40).All(b => b.VerticalContentAlignment == VerticalAlignment.Center), "settings shortcut button contents are centered on vertical axis");
                    var chart = new NativeChart(new[] { "2026-10", "2026-11", "2026-12" }, new[] { new double[]{10,20,30},new double[]{1,2,3},new double[]{2,4,6} },new[]{"pulls","five","four"},true);
                    pageHost.Content = chart; await Task.Delay(300); root.UpdateLayout();
                    int observed = -1; chart.Hover += i => observed=i;
                    typeof(NativeChart).GetMethod("Select", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(chart,new object[]{44+(chart.ActualWidth-88)/2});
                    var line = Descendants(chart).OfType<Line>().Single(l => l.StrokeDashArray?.Count==2);
                    Check(observed==1 && line.Visibility==Visibility.Visible && Math.Abs(line.X1-chart.ActualWidth/2)<1 && line.Y2>line.Y1,"monthly preview line aligns with selected month across full plot height");
                    chart.Width = 500; root.UpdateLayout(); await Task.Delay(100);
                    Check(Math.Abs(line.X1-chart.ActualWidth/2)<1,"preview line repositions after chart resize (x="+line.X1+", width="+chart.ActualWidth+")");
                    availableUpdate=new GitHubUpdate221.Manifest{Version="99.0.0"};PaintUpdateBadge24();
                    Check(dots24.TryGetValue(nav[5],out var dot)&&dot.Visibility==Visibility.Visible,"software update shows settings red dot");
                    availableUpdate=null;PaintUpdateBadge24();Check(dot.Visibility==Visibility.Collapsed,"settings red dot clears with no available update");
                }
                File.WriteAllLines(Path.Combine(folder,"window24.txt"),report);
            }
            catch(Exception e){File.WriteAllLines(Path.Combine(folder,"window24.txt"),report.Append("FAIL "+e));Environment.ExitCode=1;}
            finally { Quit(); }
        }
    }
}
