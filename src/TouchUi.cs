using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
        internal bool UseTouchUi(Game game) { return Flag(settings, game.PathKey + "TouchUi"); }
        internal string TouchUiFailure(Game game) { return Get(settings, game.PathKey + "TouchUiFailure") as string ?? ""; }
        internal void SetTouchUi(Game game, bool enabled)
        {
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
            foreach (Game target in Game.All)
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
            foreach (Game target in Game.All) removed |= Profile.Remove("PhainonDesktopFallback" + target.PathKey);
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

    internal sealed partial class MainWindow
    {
        private FrameworkElement CreateTouchUiSettings(Game target)
        {
            var content = new StackPanel();
            var enabled = Switch(state.UseTouchUi(target), target.ShortName + "移动端界面", palette.Accent);
            enabled.IsEnabled = state.TouchUiSupported && state.TouchUiAvailable;
            enabled.Click += (sender, args) => Run(() =>
            {
                bool value = enabled.IsChecked == true;
                string previous = state.TouchUiFailure(target);
                if (value && previous.Length > 0 && !ConfirmLauncherDialog(this, "重新启用移动端界面",
                    "上次启动结果：" + previous + "\n重新启用后，将在下次启动游戏时尝试触屏模式。", "重新启用"))
                {
                    enabled.IsChecked = state.UseTouchUi(target);
                    return;
                }
                state.SetTouchUi(target, value);
                SetStatus("移动端界面已" + (value ? "开启，下次启动游戏生效。" : "关闭，下次启动将使用桌面界面。"));
            });
            var text = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            text.Children.Add(SectionTitle("移动端界面", "\uE7F4", 15));
            string description = !state.TouchUiSupported ? "当前系统不支持，需 Windows 10/11 x64。"
                : !state.TouchUiAvailable ? "TouchUI 组件缺失，请使用完整安装包修复。"
                : "TouchUILaunch 0.2.3 · 开启后从主页启动游戏即可使用触屏布局。关闭时组件不运行。";
            string failure = state.TouchUiFailure(target);
            if (failure.Length > 0) description += state.UseTouchUi(target)
                ? "\n已选择重试，将在下次启动时再次验证触屏组件。"
                : "\n上次触屏启动失败，已停用。重新开启前会再次提醒。";
            var detail = Label(description, 12, Muted);
            detail.TextWrapping = TextWrapping.Wrap;
            detail.Margin = new Thickness(0, 5, 0, 0);
            text.Children.Add(detail);
            content.Children.Add(SettingsRow(text, enabled, 58));
            var preset = new ComboBox { MinWidth = 170, MaxWidth = 245, Height = 34 };
            var resolutionHint = Label("", 12, Muted);
            resolutionHint.TextWrapping = TextWrapping.Wrap;
            Action updateHint = () =>
            {
                var selection = preset.SelectedItem as TouchResolutionPreset;
                preset.ToolTip = selection == null ? "选择触屏启动分辨率" : selection.ToString();
                resolutionHint.Text = selection == null || selection.Id.Length == 0 ?
                    "沿用原画面配置；两款游戏分别记住选择，下次启动生效。" :
                    selection.Width + " × " + selection.Height + " · " + selection.Aspect + " · 下次启动游戏生效";
            };
            var choices = new List<TouchResolutionPreset> {
                new TouchResolutionPreset { Id = "", Name = "沿用现有画面设置" }
            };
            Action reload = () =>
            {
                choices.RemoveRange(1, choices.Count - 1);
                choices.AddRange(state.TouchPresets());
                preset.ItemsSource = null;
                preset.ItemsSource = choices;
                preset.SelectedItem = choices.Find(row => row.Id == state.TouchPresetId(target)) ?? choices[0];
                updateHint();
            };
            bool refreshing = true;
            reload();
            refreshing = false;
            preset.SelectionChanged += (sender, args) =>
            {
                if (refreshing || preset.SelectedItem == null) return;
                Run(() =>
                {
                    var selection = (TouchResolutionPreset)preset.SelectedItem;
                    state.SetTouchPreset(target, selection.Id);
                    updateHint();
                    SetStatus("触屏启动分辨率已保存，下次启动游戏生效。");
                });
            };
            var manage = Action("管理预设", "\uE713", (sender, args) =>
            {
                OpenTouchPresets();
                refreshing = true;
                reload();
                refreshing = false;
            });
            manage.Height = 34;
            manage.Margin = new Thickness(8, 0, 0, 0);
            var tools = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            tools.Children.Add(preset);
            tools.Children.Add(manage);
            content.Children.Add(SettingsRow(Label("启动分辨率", 14, Ink), tools, 50));
            System.Windows.Automation.AutomationProperties.SetName(preset, "触屏启动分辨率");
            var conflict = Label("预设会覆盖本次启动的宽高参数，桌面配置保留；全屏尺寸受游戏和显示器支持情况影响。", 12, Muted);
            conflict.TextWrapping = TextWrapping.Wrap;
            var resolutionOptions = new StackPanel();
            // Move the resolution row and its guidance together when touch mode is disabled.
            var resolutionRow = content.Children[content.Children.Count - 1];
            content.Children.Remove(resolutionRow);
            resolutionOptions.Children.Add(resolutionRow);
            resolutionOptions.Children.Add(resolutionHint);
            resolutionOptions.Children.Add(conflict);
            resolutionOptions.IsEnabled = enabled.IsChecked == true;
            enabled.Click += (sender, args) => resolutionOptions.IsEnabled = state.UseTouchUi(target);
            content.Children.Add(resolutionOptions);
            var card = PanelBox(content, 20);
            card.Margin = new Thickness(0, 0, 0, 11);
            return card;
        }
    }
}
