using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private static void OpenStorageDirectory(string folder) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
        private async Task<string> PickFolder()
        {
            var picker = new FolderPicker(); picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var selected = await picker.PickSingleFolderAsync(); return selected?.Path;
        }
        private FrameworkElement LanguageSettings()
        {
            var content = Ui.Stack(10);
            var language = new ComboBox { Width = 200, ItemsSource = L10n.Names, SelectedIndex = Array.IndexOf(L10n.Codes, State.LanguagePreference) };
            bool selecting = false;
            language.SelectionChanged += async (s, e) =>
            {
                if (selecting || language.SelectedIndex < 0 || L10n.Codes[language.SelectedIndex] == State.LanguagePreference) return;
                string requested = L10n.Codes[language.SelectedIndex];
                var result = await Dialog("更改界面语言", Ui.Text("重新启动以完整应用语言，当前数据与布局保持不变。"), "立即重启", "稍后重启");
                if (result == ContentDialogResult.None) { selecting = true; language.SelectedIndex = Array.IndexOf(L10n.Codes, State.LanguagePreference); selecting = false; return; }
                State.SetLanguage(requested); if (result == ContentDialogResult.Primary) Restart();
            };
            content.Children.Add(Ui.Row("界面语言", language, "简体中文、English、日本語、한국어，或跟随系统。"));
            if (!minimal) content.Children.Add(Ui.Button("检查运行环境", () => _ = SafeAsync(async () => await Dialog("运行环境", RuntimeRequirements.View(), "知道了")), "\uE9D9"));
            return content;
        }
        private FrameworkElement StorageSettings()
        {
            var body = Ui.Stack(10);
            var cache = new TextBox { Text = AppStorage.CacheRoot, IsReadOnly = true, MinWidth = 180, HorizontalAlignment = HorizontalAlignment.Stretch };
            body.Children.Add(Ui.Label("缓存目录", 14, true)); body.Children.Add(cache);
            var size = Ui.Text("正在计算缓存大小…", 12, false, true); body.Children.Add(size);
            size.Loaded += async (s, e) => { try { long bytes = await Task.Run(() => AppStorage.Size(AppStorage.CacheRoot)); size.Text = L10n.T("缓存占用：{0} MiB").Replace("{0}", (bytes / 1048576d).ToString("F1")); } catch (IOException error) { size.Text = error.Message; } };
            var cacheCommands = Ui.Horizontal(8);
            cacheCommands.Children.Add(Ui.Button("打开缓存目录", () => OpenStorageDirectory(AppStorage.CacheRoot), "\uE8B7"));
            cacheCommands.Children.Add(Ui.Button("修改缓存目录", () => _ = SafeAsync(async () =>
            {
                string folder = await PickFolder(); if (folder == null) return; string next = AppStorage.SelectCacheRoot(folder);
                var migrate = new CheckBox { Content = L10n.T("迁移现有缓存"), IsChecked = true };
                var form = Ui.Stack(); form.Children.Add(Ui.Text(next)); form.Children.Add(migrate); form.Children.Add(Ui.Text("新目录在重新启动后生效。迁移成功前保留旧缓存。", 12, false, true));
                if (await Dialog("修改缓存目录", form) != ContentDialogResult.Primary) return;
                bool copy = migrate.IsChecked == true; if (copy) await Task.Run(() => AppStorage.MigrateCache(next));
                State.SetStoragePreferences(next, State.AutomaticBackups, State.BackupRetention, State.BackupDirectory); cache.Text = next; ShowNotice("缓存目录已保存，重新启动后生效。");
            }), "\uE8B5"));
            cacheCommands.Children.Add(Ui.Button("恢复默认", () => { State.SetStoragePreferences("", State.AutomaticBackups, State.BackupRetention, State.BackupDirectory); cache.Text = Path.Combine(DataDirectory, "Cache"); ShowNotice("缓存目录已保存，重新启动后生效。"); })); body.Children.Add(cacheCommands);
            var auto = new ToggleSwitch { IsOn = State.AutomaticBackups, OnContent = "", OffContent = "" };
            var count = new NumberBox { Minimum = 1, Maximum = 30, Value = State.BackupRetention, Width = 85, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            void SaveBackupPreferences() => State.SetStoragePreferences(State.CacheDirectory, auto.IsOn, double.IsNaN(count.Value) ? 5 : (int)count.Value, State.BackupDirectory);
            auto.Toggled += (s, e) => SaveBackupPreferences(); count.ValueChanged += (s, e) => { if (!double.IsNaN(count.Value)) SaveBackupPreferences(); };
            body.Children.Add(Ui.Row("自动备份", auto, "每天首次打开时备份一次个人数据。")); body.Children.Add(Ui.Row("自动备份保留份数", count));
            var backupPath = Ui.Text(DataBackup.BackupFolder(State, DataDirectory), 12, false, true); body.Children.Add(backupPath);
            var destination = Ui.Horizontal(8); destination.Children.Add(Ui.Button("打开备份目录", () => OpenStorageDirectory(AppStorage.ValidateDirectory(DataBackup.BackupFolder(State, DataDirectory))), "\uE8B7"));
            destination.Children.Add(Ui.Button("修改备份目录", () => _ = SafeAsync(async () => { string folder = await PickFolder(); if (folder == null) return; string path = AppStorage.ValidateDirectory(Path.Combine(folder, "PhainonLauncherBackups")); State.SetStoragePreferences(State.CacheDirectory, State.AutomaticBackups, State.BackupRetention, path); backupPath.Text = path; }))); body.Children.Add(destination);
            var operations = Ui.Horizontal(8);
            operations.Children.Add(Ui.Button("导出全部数据", () => _ = SafeAsync(ExportAllData), "\uE898", true));
            operations.Children.Add(Ui.Button("导入备份", () => _ = SafeAsync(ImportAllData), "\uE8B5")); body.Children.Add(operations);
            body.Children.Add(Ui.Text("包含设置、抽卡记录、星铁补录、游玩时长及自定义背景。缓存可重新生成；游戏文件、游戏截图和临时授权不纳入备份。", 12, false, true)); return body;
        }
        private async Task ExportAllData()
        {
            if (pluginEdits.Count > 0) await SavePluginEditsAsync(); Model.PlayTime.Save();
            var picker = new FileSavePicker { SuggestedFileName = "PhainonLauncher-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") };
            picker.FileTypeChoices.Add("PhainonLauncher backup", new[] { ".phainonbackup" }); WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSaveFileAsync(); if (file == null) return;
            await Task.Run(() => DataBackup.Export(DataDirectory, file.Path)); ShowNotice("全部数据已备份。");
        }
        private async Task ImportAllData()
        {
            Model.Runtime.Poll(State);
            if (Game.All.Any(Model.Runtime.IsActive)) throw new InvalidOperationException("请先结束游戏及插件会话，再导入备份。");
            string file = await PickFile(new[] { ".phainonbackup", ".zip" }); if (file == null) return;
            var manifest = await Task.Run(() => DataBackup.Inspect(file));
            var content = Ui.Stack(10); content.Children.Add(Ui.Text(L10n.T("备份版本：{0}").Replace("{0}", manifest.Version)));
            content.Children.Add(Ui.Text(manifest.CreatedUtc.ToLocalTime().ToString("g")));
            var mode = new ComboBox { Width = 260, ItemsSource = new[] { "合并记录，保留当前设置", "覆盖备份中的数据" }, SelectedIndex = 0 };
            var paths = new CheckBox { Content = L10n.T("保留本机游戏路径和存储目录"), IsChecked = true };
            content.Children.Add(mode); content.Children.Add(paths); content.Children.Add(Ui.Text("恢复前自动备份当前数据，完成后重新启动。", 12, false, true));
            if (await Dialog("导入全部数据", content, "恢复并重启") != ContentDialogResult.Primary) return;
            bool merge = mode.SelectedIndex == 0, keepPaths = paths.IsChecked == true;
            Model.BeginDataRestore();
            try { await Task.Run(() => DataBackup.Restore(DataDirectory, file, merge, keepPaths)); }
            catch { Model.CancelDataRestore(); throw; }
            Restart();
        }
    }
}
