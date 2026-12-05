using System;
using System.Collections.Generic;
using System.Linq;

namespace Phainon
{
    internal sealed class Game
    {
        public readonly string Id, Name, ShortName, English, ExeFilter, PathKey, AssetName, BackgroundAsset;
        public readonly bool IsRail, SupportsPlugins, SupportsWishes;
        private Game(string id, string name, string shortName, string english, string executables, string pathKey,
            string assetName, string background, bool plugins = false, bool wishes = false, bool rail = false)
        {
            Id = id; Name = name; ShortName = shortName; English = english; ExeFilter = executables; PathKey = pathKey;
            AssetName = assetName; BackgroundAsset = background; SupportsPlugins = plugins; SupportsWishes = wishes; IsRail = rail;
        }
        public static readonly Game Genshin = new("genshin", "原神", "原神", "GENSHIN IMPACT", "YuanShen.exe;GenshinImpact.exe", "GamePath", "genshin", "genshin.jpg", true, true);
        public static readonly Game Rail = new("starrail", "崩坏·星穹铁道", "星穹铁道", "HONKAI: STAR RAIL", "StarRail.exe", "SRGamePath", "rail", "rail.jpg", true, true, true);
        public static readonly Game Zenless = new("zenless", "绝区零", "绝区零", "ZENLESS ZONE ZERO", "ZenlessZoneZero.exe", "ZZZGamePath", "zenless", "zenless-background.png");
        public static readonly Game Petit = new("petit", "星布谷地", "星布谷地", "PETIT PLANET", "PetitPlanet.exe", "HYGGamePath", "petit", "petit-background.png");
        public static readonly Game[] All = { Genshin, Rail, Zenless, Petit };
        public static readonly Game[] PluginGames = All.Where(game => game.SupportsPlugins).ToArray();
    }

    internal sealed partial class LauncherState
    {
        private Game ReadSelectedGame() => Game.All.FirstOrDefault(game => game.Id == Get(settings, "SelectedGameId") as string)
            ?? (true.Equals(Get(settings, "StarRailSelected")) ? Game.Rail : Game.Genshin);
        private void SelectCatalogGame(Game game)
        {
            if (game == null || !Game.All.Contains(game)) throw new ArgumentException("请选择有效游戏。");
            ChangeSettings(new Dictionary<string, object> { { "SelectedGameId", game.Id }, { "StarRailSelected", game.IsRail } });
        }
        public Game VisibleSupportedGame(Game preferred, Func<Game, bool> supports)
            => preferred != null && supports(preferred) && IsGameVisible(preferred) ? preferred : VisibleGames.FirstOrDefault(supports);
    }
}
