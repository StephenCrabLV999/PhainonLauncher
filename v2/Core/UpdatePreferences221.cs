using System;
using System.Collections.Generic;
namespace Phainon
{
    internal sealed partial class LauncherState
    {
        internal bool AutomaticUpdateChecks => !false.Equals(Get(settings, "AutomaticUpdateChecks"));
        internal bool PreviewUpdates => !false.Equals(Get(settings, "PreviewUpdates"));
        internal DateTime LastUpdateCheck => DateTime.TryParse(Get(settings, "LastUpdateCheck") as string, null, System.Globalization.DateTimeStyles.RoundtripKind, out var value) ? value : DateTime.MinValue;
        internal void SetUpdatePreferences(bool automatic, bool preview) => ChangeSettings(new Dictionary<string, object> { { "AutomaticUpdateChecks", automatic }, { "PreviewUpdates", preview } });
        internal void RecordUpdateCheck() => ChangeSettings(new Dictionary<string, object> { { "LastUpdateCheck", DateTime.UtcNow.ToString("O") } });
    }
}
