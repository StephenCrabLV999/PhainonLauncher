using System;
using System.Collections.Generic;
using System.IO;


using Microsoft.Win32;

namespace Phainon
{
    internal sealed partial class LauncherState
    {
        internal bool TouchUiSupported
        {
            get
            {
                return Environment.Is64BitOperatingSystem &&
                    Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                        "CurrentMajorVersionNumber", 0)) >= 10;
            }
        }
        internal bool TouchUiAvailable
        {
            get
            {
                string folder = Path.Combine(Path.GetDirectoryName(packageDir), "TouchUI");
                return File.Exists(Path.Combine(folder, "TouchUILaunch.exe")) &&
                    File.Exists(Path.Combine(folder, "TouchUILaunch.dll"));
            }
        }
        internal bool UseTouchUi(Game game) { return game.SupportsPlugins && Flag(settings, game.PathKey + "TouchUi"); }
        internal string TouchUiFailure(Game game) { return Get(settings, game.PathKey + "TouchUiFailure") as string ?? ""; }
        internal void SetTouchUi(Game game, bool enabled)
        {
            if (enabled && !game.SupportsPlugins) throw new InvalidOperationException("该游戏尚未接入移动端界面。");
            if (enabled && (!TouchUiSupported || !TouchUiAvailable))
                throw new InvalidOperationException("移动端界面需要 Windows 10/11 x64 和完整的 TouchUI 组件。");
            ChangeSettings(new Dictionary<string, object> { { game.PathKey + "TouchUi", enabled } });
        }
        internal void RecordTouchUiFailure(Game game, string message)
        {
            ChangeSettings(new Dictionary<string, object> {
                { game.PathKey + "TouchUi", false }, { game.PathKey + "TouchUiFailure", message }
            });
        }
        internal void ClearTouchUiFailure(Game game)
        {
            if (TouchUiFailure(game).Length > 0)
                ChangeSettings(new Dictionary<string, object> { { game.PathKey + "TouchUiFailure", "" } });
        }
        private void MigrateTouchUiPreferences()
        {
            bool genshin = true.Equals(Get(Profile, "LaunchOptions.UseMobileUI")) ||
                true.Equals(Get(Profile, "EnableGenshinMbUIWt"));
            bool rail = true.Equals(Get(Profile, "EnableStarRailMbUIWt"));
            var changes = new Dictionary<string, object>();
            foreach (Game target in Game.PluginGames)
            {
                string key = target.PathKey + "TouchUi";
                if (!settings.ContainsKey(key) && (target.IsRail ? rail : genshin))
                    changes.Add(key, true);
                if (!TouchUiSupported && (UseTouchUi(target) || changes.ContainsKey(key))) changes[key] = false;
            }
            if (changes.Count > 0) ChangeSettings(changes);
            var launch = (Dictionary<string, object>)Profile["LaunchOptions"];
            bool removed = launch.Remove("UseMobileUI");
            removed |= Profile.Remove("EnableGenshinMbUIWt");
            removed |= Profile.Remove("EnableStarRailMbUIWt");
            foreach (Game target in Game.PluginGames) removed |= Profile.Remove("PhainonDesktopFallback" + target.PathKey);
            if (removed && File.Exists(profileFile)) SaveProfile(Profile);
        }
        private void PrepareTouchUiComponent()
        {
            if (!TouchUiSupported || !TouchUiAvailable)
                throw new IOException("TouchUI 组件缺失或当前系统不支持移动端界面。");
            string source = Path.Combine(Path.GetDirectoryName(packageDir), "TouchUI");
            string destination = Path.Combine(pluginDir, "TouchUI");
            Directory.CreateDirectory(destination);
            foreach (string name in new[] { "TouchUILaunch.exe", "TouchUILaunch.dll" })
            {
                string target = Path.Combine(destination, name);
                string input = Path.Combine(source, name);
                if (!File.Exists(target) || new FileInfo(input).Length != new FileInfo(target).Length ||
                    File.GetLastWriteTimeUtc(input) != File.GetLastWriteTimeUtc(target))
                    File.Copy(input, target, true);
            }
        }
    }

}
