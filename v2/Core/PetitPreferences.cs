using System;
using System.Collections.Generic;
using System.IO;

namespace Phainon
{
    internal sealed partial class LauncherState
    {
        internal bool PetitFpsEnabled => true.Equals(Get(settings, "PetitFpsEnabled"));
        internal int PetitFpsTarget => ReadLayoutNumber("PetitFpsTarget", 1000, 1, 1000);
        internal bool PetitFpsKeepAlive => true.Equals(Get(settings, "PetitFpsKeepAlive"));
        internal string PetitFpsDirectory => Path.Combine(Path.GetDirectoryName(settingsFile), "PetitFps");
        internal string PetitFpsTool => Path.Combine(Path.GetDirectoryName(packageDir), "GameTools", "PetitPlanet", "PetitFps.exe");

        internal void SavePetitSettings(string path, bool enabled, int target, bool keepAlive)
        {
            string normalized = NormalizePath(path, Game.Petit);
            if (target < 1 || target > 1000) throw new ArgumentOutOfRangeException(nameof(target), "目标帧率范围为 1–1000。");
            ChangeSettings(new Dictionary<string, object>
            {
                { Game.Petit.PathKey, normalized }, { "PetitFpsEnabled", enabled },
                { "PetitFpsTarget", target }, { "PetitFpsKeepAlive", keepAlive }
            });
        }
    }
}
