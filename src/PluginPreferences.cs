using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Phainon
{
    internal sealed class TouchResolutionPreset
    {
        public string Id, Name;
        public int Width, Height;
        public string Aspect
        {
            get
            {
                int a = Width, b = Height;
                while (b != 0) { int next = a % b; a = b; b = next; }
                return a == 0 ? "" : Width / a + ":" + Height / a;
            }
        }
        public override string ToString() { return Id.Length == 0 ? Name : Name + " · " + Width + " × " + Height; }
        public TouchResolutionPreset Copy()
        { return new TouchResolutionPreset { Id = Id, Name = Name, Width = Width, Height = Height }; }
    }

    internal sealed partial class LauncherState
    {
        internal List<TouchResolutionPreset> TouchPresets()
        {
            var saved = Get(settings, "TouchResolutionPresets") as IEnumerable<object>;
            if (saved == null) return new List<TouchResolutionPreset> {
                new TouchResolutionPreset { Id = "hd", Name = "高清 16:9", Width = 1280, Height = 720 },
                new TouchResolutionPreset { Id = "fhd", Name = "全高清 16:9", Width = 1920, Height = 1080 },
                new TouchResolutionPreset { Id = "qhd", Name = "高分辨率 16:9", Width = 2560, Height = 1440 },
                new TouchResolutionPreset { Id = "tablet", Name = "平板 16:10", Width = 1920, Height = 1200 }
            };
            var result = new List<TouchResolutionPreset>();
            foreach (var value in saved)
            {
                var item = value as Dictionary<string, object>;
                if (item == null) continue;
                int width, height;
                string id = Get(item, "Id") as string, name = Get(item, "Name") as string;
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || result.Any(row => row.Id == id) ||
                    !int.TryParse(Convert.ToString(Get(item, "Width")), out width) ||
                    !int.TryParse(Convert.ToString(Get(item, "Height")), out height) || !ValidResolution(width, height)) continue;
                result.Add(new TouchResolutionPreset { Id = id, Name = name, Width = width, Height = height });
            }
            return result;
        }

        internal static bool ValidResolution(int width, int height)
        { return width >= 1 && width <= 7680 && height >= 1 && height <= 4320; }

        internal string TouchPresetId(Game game)
        { return Get(settings, game.PathKey + "TouchResolutionPreset") as string ?? ""; }

        internal void SetTouchPreset(Game game, string id)
        {
            if (id.Length > 0 && !TouchPresets().Any(row => row.Id == id))
                throw new ArgumentException("所选分辨率预设已不存在，请重新选择。");
            ChangeSettings(new Dictionary<string, object> { { game.PathKey + "TouchResolutionPreset", id } });
        }

        internal void SaveTouchPresets(IList<TouchResolutionPreset> presets)
        {
            if (presets.Any(row => string.IsNullOrWhiteSpace(row.Id) || string.IsNullOrWhiteSpace(row.Name) ||
                row.Name.Length > 32 || !ValidResolution(row.Width, row.Height)) ||
                presets.Select(row => row.Id).Distinct().Count() != presets.Count)
                throw new ArgumentException("请检查预设名称和分辨率。");
            var changes = new Dictionary<string, object> { { "TouchResolutionPresets", presets.Select(row =>
                new Dictionary<string, object> { { "Id", row.Id }, { "Name", row.Name.Trim() },
                    { "Width", row.Width }, { "Height", row.Height } }).ToArray() } };
            foreach (var game in Game.All)
                if (!presets.Any(row => row.Id == TouchPresetId(game)))
                    changes[game.PathKey + "TouchResolutionPreset"] = "";
            ChangeSettings(changes);
        }

        internal string[] PluginOrder(string tab, string group)
        {
            var values = Get(settings, "PluginOrder/" + tab + "/" + group) as IEnumerable<object>;
            return values == null ? new string[0] : values.OfType<string>().Distinct().ToArray();
        }

        internal void SavePluginOrder(string tab, Dictionary<string, string[]> order)
        {
            ChangeSettings(order.ToDictionary(pair => "PluginOrder/" + tab + "/" + pair.Key,
                pair => (object)pair.Value));
        }

        internal void ApplyTouchResolution(Game game, Dictionary<string, object> profile)
        {
            var preset = TouchPresets().FirstOrDefault(row => row.Id == TouchPresetId(game));
            if (preset == null) return;
            if (game.IsRail)
            {
                // Apply to the session copy so the original desktop profile remains intact.
                Set(profile, "EnableSRGraphicOptionSet", true);
                Set(profile, "EnableSRCustomResolutionSet", true);
                Set(profile, "SRCustomResolutionWidth", preset.Width);
                Set(profile, "SRCustomResolutionHeight", preset.Height);
                string parameters = Convert.ToString(Get(profile, "SRCustomParam"), CultureInfo.InvariantCulture);
                Set(profile, "SRCustomParam", Regex.Replace(parameters,
                    @"(?i)(?<!\S)-screen-(?:width|height)(?:\s+|=)(?:""[^""]*""|\S+)", "").Trim());
            }
            else
            {
                Set(profile, "LaunchOptions.UseCustomResolution", true);
                Set(profile, "LaunchOptions.CustomResolutionX", preset.Width);
                Set(profile, "LaunchOptions.CustomResolutionY", preset.Height);
            }
        }
    }
}
