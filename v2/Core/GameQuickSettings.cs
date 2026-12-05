using System;
using System.Collections.Generic;
using System.Linq;

namespace Phainon
{
    internal sealed partial class LauncherState
    {
        internal string[] SaveQuickGameSettings(Game game, string path, int fps, bool unlimited, bool mobile, string touchPreset, TouchResolutionPreset desktop, bool desktopChanged)
        {
            string normalized = NormalizePath(path, game);
            if (!game.SupportsPlugins) { SetGamePath(game, normalized); return Array.Empty<string>(); }
            if (fps < 1 || fps > 720) throw new ArgumentOutOfRangeException(nameof(fps), "目标帧率范围为 1–720。");
            if (mobile && (!TouchUiSupported || !TouchUiAvailable)) throw new InvalidOperationException("移动端界面需要 Windows 10/11 x64 和完整的 TouchUI 组件。");
            if (touchPreset.Length > 0 && !TouchPresets().Any(item => item.Id == touchPreset)) throw new ArgumentException("所选移动端分辨率预设已不存在。");
            if (desktopChanged && desktop != null && desktop.Id.Length > 0 &&
                (desktop.Width < 1 || desktop.Height < 1 || !game.IsRail && (desktop.Width > 7680 || desktop.Height > 4320))) throw new ArgumentException("分辨率超出插件允许范围。");
            string fpsKey = game.IsRail ? "FpsTargetSR" : "FpsTarget", unlimitedKey = game.IsRail ? "UmlimitedFpsStarRail" : "UmlimitedFpsGenshin";
            var profile = NewProfile(); var changes = new List<string> { fpsKey, unlimitedKey };
            Set(profile, fpsKey, fps); Set(profile, unlimitedKey, unlimited);
            if (desktopChanged && desktop != null)
            {
                string flag = game.IsRail ? "EnableSRCustomResolutionSet" : "LaunchOptions.UseCustomResolution";
                Set(profile, flag, desktop.Id.Length > 0); changes.Add(flag);
                if (desktop.Id.Length > 0)
                {
                    if (game.IsRail) { Set(profile, "EnableSRGraphicOptionSet", true); changes.Add("EnableSRGraphicOptionSet"); }
                    string width = game.IsRail ? "SRCustomResolutionWidth" : "LaunchOptions.CustomResolutionX", height = game.IsRail ? "SRCustomResolutionHeight" : "LaunchOptions.CustomResolutionY";
                    Set(profile, width, desktop.Width); Set(profile, height, desktop.Height); changes.Add(width); changes.Add(height);
                }
            }
            ApplyPluginOptionRules(profile); SaveProfile(profile);
            ChangeSettings(new Dictionary<string, object> { { game.PathKey, normalized }, { game.PathKey + "TouchUi", mobile }, { game.PathKey + "TouchResolutionPreset", touchPreset } });
            return changes.ToArray();
        }
    }
}
