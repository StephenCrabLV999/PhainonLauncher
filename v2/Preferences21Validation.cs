using System;
using System.IO;
using System.Linq;

namespace Phainon
{
    internal static class Preferences21Validation
    {
        internal static void Run(string folder)
        {
            void Assert(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
            string data = Path.Combine(folder, "onboarding-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(data);
            var state = new LauncherState(data, AppContext.BaseDirectory); Assert(state.NeedsOnboarding && state.PlayTimeEnabled, "new and upgraded preferences require the 2.1 guide, with tracking enabled by default");
            Assert(state.GameIconSize == 40 && state.GameIconSpacing == 10, "new configurations must use 40/10 home layout defaults");
            state.SetTheme("Custom", "#778899"); state.SetGameVisible(Game.Zenless, false); state.CompleteOnboarding();
            var saved = new LauncherState(data, AppContext.BaseDirectory); Assert(!saved.NeedsOnboarding && saved.ThemeColor == "#778899" && !saved.IsGameVisible(Game.Zenless), "skip must preserve existing preferences and complete the guide only once");
            var draft = new OnboardingDraft(saved) { Minimal = true, Timing = false, OnRight = false, IconSize = 68, Gap = 24, Theme = "Wallpaper" };
            foreach (var game in Game.All) draft.Paths[game] = ""; draft.Visible[Game.Zenless] = true;
            string before = File.ReadAllText(Path.Combine(data, "launcher.json")); draft.Paths[Game.Zenless] = Path.Combine(data, "missing.exe"); bool rejected = false;
            try { saved.ApplyOnboarding(draft); } catch (ArgumentException) { rejected = true; }
            Assert(rejected && File.ReadAllText(Path.Combine(data, "launcher.json")) == before, "invalid guide paths must not partially commit any preference");
            draft.Paths[Game.Zenless] = ""; saved.ApplyOnboarding(draft); saved = new LauncherState(data, AppContext.BaseDirectory);
            Assert(saved.MinimalMode && !saved.PlayTimeEnabled && !saved.LaunchAreaOnRight && saved.GameIconSize == 68 && saved.GameIconSpacing == 24 && saved.IsGameVisible(Game.Zenless) && !saved.NeedsOnboarding, "guide choices must roundtrip together");
            saved.ResetHomeLayout(); saved = new LauncherState(data, AppContext.BaseDirectory);
            Assert(saved.LaunchAreaOnRight && saved.GameIconSize == 40 && saved.GameIconSpacing == 10 && saved.MinimalMode && !saved.PlayTimeEnabled && saved.ThemeMode == "Wallpaper", "restoring home defaults must persist only the layout and preserve unrelated preferences");
            var play = new PlayTime(Path.Combine(data, "pause-time.json")); var now = DateTime.UtcNow;
            var samples = Game.All.ToDictionary(game => game, game => Array.Empty<PlayTime.ProcessSample>()); samples[Game.Genshin] = new[] { new PlayTime.ProcessSample { Key = "pause-test/1", Start = now } };
            play.Sample(now, 0, samples); play.Sample(now.AddSeconds(10), 10 * TimeSpan.TicksPerSecond, samples); play.PauseTracking();
            play.Sample(now.AddHours(1), TimeSpan.TicksPerHour, samples); play.Sample(now.AddHours(1).AddSeconds(5), TimeSpan.TicksPerHour + 5 * TimeSpan.TicksPerSecond, samples);
            Assert(play.Sessions(Game.Genshin).Sum(session => session.Ticks) == 15 * TimeSpan.TicksPerSecond, "paused time must never be added when tracking resumes");
            string image = Path.Combine(data, "palette.png");
            using (var bitmap = new System.Drawing.Bitmap(48, 48)) { using var graphics = System.Drawing.Graphics.FromImage(bitmap); graphics.Clear(System.Drawing.Color.FromArgb(210, 110, 40)); graphics.FillRectangle(System.Drawing.Brushes.Blue, 0, 0, 10, 48); bitmap.Save(image); }
            var orange = ThemePalette.Extract(image); Assert(orange.R > orange.B && orange.R > orange.G, "wallpaper palette must choose the dominant hue rather than averaging opposing colors");
            using (var bitmap = new System.Drawing.Bitmap(48, 48)) { using var graphics = System.Drawing.Graphics.FromImage(bitmap); graphics.Clear(System.Drawing.Color.FromArgb(50, 190, 80)); bitmap.Save(image); }
            File.SetLastWriteTimeUtc(image, DateTime.UtcNow.AddSeconds(2)); var green = ThemePalette.Extract(image);
            Assert(green.G > green.R && green.G > green.B && ThemePalette.DarkText(Windows.UI.Color.FromArgb(255, 255, 255, 255)) && !ThemePalette.DarkText(Windows.UI.Color.FromArgb(255, 0, 0, 0)), "changed wallpapers must invalidate palette cache and text contrast must adapt");
            using var icon = System.Drawing.Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "zenless.png")); Assert(icon.Width == 256 && icon.Height == 256, "Zenless icon must retain the maximum original ICO frame");
        }
    }
}
