using System;
using System.Collections.Generic;
using System.IO;

namespace Phainon
{
    internal sealed partial class LauncherState
    {
        internal string LanguagePreference => Get(settings, "Language") as string ?? "system";
        internal string AfterGameLaunch => Get(settings, "AfterGameLaunch") as string is string mode && (mode == "Minimize" || mode == "Tray") ? mode : "None";
        internal bool RestoreAfterGame => true.Equals(Get(settings, "RestoreAfterGame"));
        internal string CacheDirectory => Get(settings, "CacheDirectory") as string ?? "";
        internal bool AutomaticBackups => !false.Equals(Get(settings, "AutomaticBackups"));
        internal int BackupRetention => ReadLayoutNumber("BackupRetention", 5, 1, 30);
        internal string BackupDirectory => Get(settings, "BackupDirectory") as string ?? "";
        internal bool PluginRuntimeReady => FindPluginRuntime() != null;
        internal void SetLanguage(string language)
        {
            if (Array.IndexOf(new[] { "system", "zh-CN", "en-US", "ja-JP", "ko-KR" }, language) < 0) throw new ArgumentException("请选择有效语言。");
            ChangeSettings(new Dictionary<string, object> { { "Language", language } });
        }
        internal void SetGameWindowBehavior(string mode, bool restore)
        {
            if (mode != "None" && mode != "Minimize" && mode != "Tray") throw new ArgumentException("请选择有效窗口行为。");
            ChangeSettings(new Dictionary<string, object> { { "AfterGameLaunch", mode }, { "RestoreAfterGame", restore } });
        }
        internal void SetStoragePreferences(string cache, bool automatic, int retention, string backups)
        {
            if (retention < 1 || retention > 30) throw new ArgumentException("备份保留份数范围为 1–30。");
            if (!string.IsNullOrWhiteSpace(cache)) AppStorage.ValidateDirectory(cache);
            if (!string.IsNullOrWhiteSpace(backups)) AppStorage.ValidateDirectory(backups);
            ChangeSettings(new Dictionary<string, object> { { "CacheDirectory", cache ?? "" }, { "AutomaticBackups", automatic }, { "BackupRetention", retention }, { "BackupDirectory", backups ?? "" } });
        }
    }
}
