using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        internal async Task ValidateWindowRuntime22(string folder)
        {
            string report = Path.Combine(folder, "window-validation.txt");
            void Assert(bool value, string message) { if (!value) throw new InvalidDataException(message); }
            try
            {
                await Task.Delay(600);
                Assert(Model.Game == Game.Zenless && State.GamePath(Game.Zenless).StartsWith(folder, StringComparison.OrdinalIgnoreCase), "only the isolated harmless game probe may be launched");
                Model.Start(); await Task.Delay(3400);
                Assert(Model.Runtime.IsRunning(Game.Zenless), "the real probe process must be recognized");
                Assert(Model.PlayTime.IsPlaying(Game.Zenless) == State.PlayTimeEnabled, "the tracking state must follow its independent preference");
                Button launch = Descendants(root).OfType<Button>().FirstOrDefault(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) == L10n.T("运行中"));
                Assert(launch != null && !launch.IsEnabled, "the active game launch button must be disabled and display its running status");
                var timeButton = Descendants(root).OfType<Button>().FirstOrDefault(b => b.Content is StackPanel panel && panel.Children.OfType<Border>().Any(dot => dot.Width == 6));
                Assert(timeButton?.Content is StackPanel timing && timing.Children.OfType<Border>().Single().Visibility == (State.PlayTimeEnabled ? Visibility.Visible : Visibility.Collapsed), "the playtime green dot must match the active tracking state");
                IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
                Assert(State.AfterGameLaunch switch { "Minimize" => IsIconic(handle), "Tray" => !AppWindow.IsVisible, _ => AppWindow.IsVisible && !IsIconic(handle) }, "the requested taskbar/tray/keep-open behavior must be applied");
                File.WriteAllText(report, "PASS: process detection, disabled running button, independent timing, and " + State.AfterGameLaunch + " window behavior." + Environment.NewLine);
                await Task.Delay(10000);
                Assert(!Model.Runtime.IsActive(Game.Zenless), "the game must return to its stopped state after the probe exits");
                bool shouldBeVisible = State.AfterGameLaunch == "None" || State.RestoreAfterGame;
                Assert((AppWindow.IsVisible && !IsIconic(handle)) == shouldBeVisible, "post-game window restoration must follow its preference");
                if (State.PlayTimeEnabled) Assert(Model.PlayTime.Sessions(Game.Zenless).Sum(s => s.Ticks) > 0, "time must accumulate while the window is hidden/minimized");
                File.AppendAllText(report, "PASS: game exit, playtime persistence and restore=" + State.RestoreAfterGame + "." + Environment.NewLine);
            }
            catch (Exception error) { File.AppendAllText(report, "FAIL: " + error + Environment.NewLine); Environment.ExitCode = 1; }
            finally { Quit(); }
        }
        private static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject element)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            { var child = VisualTreeHelper.GetChild(element, i); yield return child; foreach (var item in Descendants(child)) yield return item; }
        }
    }
}
