using System;
using System.Collections.Generic;
namespace Phainon
{
    internal sealed partial class LauncherState
    {
        internal bool AutomaticUpdateChecks => !false.Equals(Get(settings, "AutomaticUpdateChecks"));
        internal bool PreviewUpdates => !false.Equals(Get(settings, "PreviewUpdates"));
        internal bool AutomaticUpdateInstallation => true.Equals(Get(settings, "AutomaticUpdateInstallation"));
        internal bool MajorUpdatesOnly => true.Equals(Get(settings, "MajorUpdatesOnly"));
        internal bool AvailableUpdateNotices => !false.Equals(Get(settings, "AvailableUpdateNotices"));
        internal string LastNotifiedUpdate => Get(settings, "LastNotifiedUpdate") as string ?? "";
        internal void SetUpdatePolicy(bool install, bool major, bool notices) => ChangeSettings(new Dictionary<string, object> { { "AutomaticUpdateInstallation", install }, { "MajorUpdatesOnly", major }, { "AvailableUpdateNotices", notices } });
        internal void RecordAvailableUpdate(string version) => ChangeSettings(new Dictionary<string, object> { { "LastNotifiedUpdate", version } });
        internal DateTime LastUpdateCheck => DateTime.TryParse(Get(settings, "LastUpdateCheck") as string, null, System.Globalization.DateTimeStyles.RoundtripKind, out var value) ? value : DateTime.MinValue;
        internal void SetUpdatePreferences(bool automatic, bool preview) => ChangeSettings(new Dictionary<string, object> { { "AutomaticUpdateChecks", automatic }, { "PreviewUpdates", preview } });
        internal void RecordUpdateCheck() => ChangeSettings(new Dictionary<string, object> { { "LastUpdateCheck", DateTime.UtcNow.ToString("O") } });
    }
}
