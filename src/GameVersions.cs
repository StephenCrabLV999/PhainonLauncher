using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private readonly Dictionary<Game, string> gameVersions = new Dictionary<Game, string>();

        private void WatchGameVersions()
        {
            RefreshGameVersions();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            timer.Tick += (sender, args) => RefreshGameVersions();
            Activated += (sender, args) => RefreshGameVersions();
            Closed += (sender, args) => timer.Stop();
            timer.Start();
        }

        private void RefreshGameVersions()
        {
            bool changed = false;
            foreach (Game entry in Game.All)
            {
                string version = ReadGameVersion(state.GamePath(entry)), previous;
                changed |= !gameVersions.TryGetValue(entry, out previous) || previous != version;
                gameVersions[entry] = version;
            }
            if (changed && page == HomePage && !transitioning) RenderHome();
        }

        internal static string ReadGameVersion(string executable)
        {
            if (string.IsNullOrEmpty(executable) || !File.Exists(executable)) return "";
            string config = Path.Combine(Path.GetDirectoryName(executable), "config.ini");
            try
            {
                foreach (string line in File.ReadLines(config))
                {
                    var info = Regex.Match(line, @"^\s*game_version\s*=\s*(\d+\.\d+(?:\.\d+){0,2})\s*(?:[;#].*)?$", RegexOptions.IgnoreCase);
                    if (!info.Success) continue;
                    string[] parts = info.Groups[1].Value.Split('.');
                    int length = parts.Length;
                    while (length > 2 && parts[length - 1] == "0") length--;
                    return string.Join(".", parts, 0, length);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return "";
        }

        private Border GameVersionBadge(Game entry, Brush foreground)
        {
            string version;
            if (!gameVersions.TryGetValue(entry, out version) || version.Length == 0) return null;
            var badge = new Border {
                Background = ColorOf("#B3293556"),
                BorderBrush = ColorOf("#8295BB"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 0, 7),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Label("v" + version, 13, foreground, FontWeights.SemiBold)
            };
            System.Windows.Automation.AutomationProperties.SetName(badge, "游戏版本 " + version);
            return badge;
        }
    }
}
