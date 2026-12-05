using System.Collections.Generic;
using System.Linq;
namespace Phainon
{
    internal sealed partial class LauncherState
    {
        private static string LegacyShortcutName(string name)
        {
            if (name == "Return") return "Enter"; if (name == "Prior") return "PageUp"; if (name == "Next") return "PageDown";
            if (name != null && name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) return "Number" + name[1];
            return name?.Replace("NumPad", "NumberPad");
        }
        private static string CompatibleShortcutName(Windows.System.VirtualKey key)
        { string name = key.ToString(); return name.StartsWith("NumberPad") ? name.Replace("NumberPad", "NumPad") : name.StartsWith("Number") ? name.Replace("Number", "D") : name; }
        public bool ClearTextEnabled => true.Equals(Get(settings, "ClearTextEnabled"));
        public void SetClearTextEnabled(bool enabled) => ChangeSettings(new Dictionary<string, object> { { "ClearTextEnabled", enabled } });
        public void SetGamePath(Game game, string path) => ChangeSettings(new Dictionary<string, object> { { game.PathKey, NormalizePath(path, game) } });
        public bool IsGameVisible(Game game) => game != null && !false.Equals(Get(settings, game.PathKey + "Visible"));
        public Game[] VisibleGames => Game.All.Where(IsGameVisible).ToArray();
        public Game VisibleGame(Game preferred) => IsGameVisible(preferred) ? preferred : VisibleGames.FirstOrDefault();
        public void SetGameVisible(Game game, bool visible) => ChangeSettings(new Dictionary<string, object> { { game.PathKey + "Visible", visible } });
        public void SetVisibleGamePaths(Dictionary<Game, string> paths) => ChangeSettings(paths.ToDictionary(pair => pair.Key.PathKey, pair => (object)NormalizePath(pair.Value, pair.Key)));
    }
}
