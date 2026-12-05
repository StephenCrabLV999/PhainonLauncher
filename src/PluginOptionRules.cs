using System.Collections.Generic;

namespace Phainon
{
    internal static class PluginOptionRules
    {
        private static readonly Dictionary<string, string[]> Required = new Dictionary<string, string[]> {
            { "LaunchOptions.IsExclusiveFullscreen", new[] { "LaunchOptions.Fullscreen" } },
            { "LaunchOptions.CustomResolutionX", new[] { "LaunchOptions.UseCustomResolution" } },
            { "LaunchOptions.CustomResolutionY", new[] { "LaunchOptions.UseCustomResolution" } },
            { "SRCustomFullScreen", new[] { "EnableSRGraphicOptionSet" } },
            { "EnableSRCustomResolutionSet", new[] { "EnableSRGraphicOptionSet" } },
            { "SRCustomResolutionWidth", new[] { "EnableSRGraphicOptionSet", "EnableSRCustomResolutionSet" } },
            { "SRCustomResolutionHeight", new[] { "EnableSRGraphicOptionSet", "EnableSRCustomResolutionSet" } },
            { "DetectSRCustomResolutionMode", new[] { "EnableSRGraphicOptionSet", "EnableSRCustomResolutionSet" } },
            { "FOVTargetGenshin", new[] { "EnableFOVGenshin" } },
            { "EnableFOVGenshinFix", new[] { "EnableFOVGenshin" } },
            { "FOVTargetStarRail", new[] { "EnableFOVStarRail" } },
            { "EnableFOVStarRailFix", new[] { "EnableFOVStarRail" } },
            { "SRFovDepth", new[] { "EnableFOVStarRail" } },
            { "SRFovSpeed", new[] { "EnableFOVStarRail" } },
            { "SRFovRuntime", new[] { "EnableFOVStarRail" } }
        };

        internal static bool IsController(string key)
        {
            if (key == "LaunchOptions.Fullscreen") return true;
            foreach (var parents in Required.Values)
                if (System.Array.IndexOf(parents, key) >= 0) return true;
            return false;
        }

        internal static bool IsEnabled(string key, System.Func<string, bool> enabled)
        {
            if (key == "LaunchOptions.IsWindowBorderless" && enabled("LaunchOptions.Fullscreen")) return false;
            string[] parents;
            if (!Required.TryGetValue(key, out parents)) return true;
            foreach (string parent in parents)
                if (!enabled(parent)) return false;
            return true;
        }

        internal static IEnumerable<string> ControlledKeys
        {
            get
            {
                yield return "LaunchOptions.IsWindowBorderless";
                foreach (string key in Required.Keys) yield return key;
            }
        }
    }
}
