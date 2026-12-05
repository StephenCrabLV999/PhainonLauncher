using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Phainon
{
    internal sealed partial class PlayTime
    {
        internal void PauseTracking() { active.Clear(); previousWall = default; previousAwake = 0; }
    }
    internal sealed partial class LauncherState
    {
        internal const int DefaultGameIconSize = 40, DefaultGameIconSpacing = 10;
        internal void ResetHomeLayout() => SetGameIconLayout(true, DefaultGameIconSize, DefaultGameIconSpacing);
        internal bool PlayTimeEnabled => !false.Equals(Get(settings, "PlayTimeEnabled"));
        internal void SetPlayTimeEnabled(bool enabled) => ChangeSettings(new Dictionary<string, object> { { "PlayTimeEnabled", enabled } });
        internal bool NeedsOnboarding => !string.Equals(Get(settings, "OnboardingVersion") as string, "2.2", StringComparison.Ordinal);
        internal void CompleteOnboarding() => ChangeSettings(new Dictionary<string, object> { { "OnboardingVersion", "2.2" } });
        internal void ApplyOnboarding(OnboardingDraft draft)
        {
            var changes = new Dictionary<string, object>(); var images = new List<(Game Game, byte[] Bytes)>();
            foreach (var game in Game.All)
            {
                changes[game.PathKey] = NormalizePath(draft.Paths[game], game); changes[game.PathKey + "Visible"] = draft.Visible[game];
                if (draft.Wallpapers.TryGetValue(game, out string path))
                {
                    if (path.Length == 0) images.Add((game, null));
                    else { using var picture = System.Drawing.Image.FromFile(path); images.Add((game, IconAssets.Wallpaper(picture))); }
                }
            }
            changes["PlayTimeEnabled"] = draft.Timing; changes["MinimalMode"] = draft.Minimal;
            changes["ThemeMode"] = draft.Theme; changes["ThemeColor"] = draft.Color;
            changes["LaunchAreaOnRight"] = draft.OnRight; changes["GameIconSize"] = draft.IconSize; changes["GameIconSpacing"] = draft.Gap;
            changes["OnboardingVersion"] = "2.2";
            changes["AfterGameLaunch"] = draft.AfterLaunch; changes["RestoreAfterGame"] = draft.RestoreWindow; changes["Language"] = draft.Language;
            var created = new List<string>(); var old = new List<string>();
            try
            {
                foreach (var item in images)
                {
                    string name = item.Bytes == null ? "" : "wallpaper-" + Guid.NewGuid().ToString("N") + ".jpg";
                    changes[item.Game.PathKey + "Wallpaper"] = name; old.Add(WallpaperPath(item.Game));
                    if (item.Bytes != null) { string file = Path.Combine(Path.GetDirectoryName(settingsFile), name); File.WriteAllBytes(file, item.Bytes); created.Add(file); }
                }
                ChangeSettings(changes);
            }
            catch { foreach (string file in created) TryRemoveWallpaper(file); throw; }
            foreach (string file in old) TryRemoveWallpaper(file);
        }
    }
    internal sealed class OnboardingDraft
    {
        internal readonly Dictionary<Game, string> Paths = new();
        internal readonly Dictionary<Game, bool> Visible = new();
        internal readonly Dictionary<Game, string> Wallpapers = new();
        internal bool Timing, Minimal, Startup, StartupChanged, OnRight, RestoreWindow;
        internal string Theme, Color, Language, AfterLaunch;
        internal int IconSize, Gap;
        internal OnboardingDraft(LauncherState state)
        {
            foreach (var game in Game.All) { Paths[game] = state.GamePath(game); Visible[game] = state.IsGameVisible(game); }
            Timing = state.PlayTimeEnabled; Minimal = state.MinimalMode; Startup = StartupRegistration.IsEnabled(LaunchEntry.Executable);
            RestoreWindow = state.RestoreAfterGame; AfterLaunch = state.AfterGameLaunch; Language = L10n.Preference;
            Theme = state.ThemeMode; Color = state.ThemeColor; OnRight = state.LaunchAreaOnRight; IconSize = state.GameIconSize; Gap = state.GameIconSpacing;
        }
    }
}
