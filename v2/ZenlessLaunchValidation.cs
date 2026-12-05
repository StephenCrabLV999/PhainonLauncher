using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace Phainon
{
    internal static class ZenlessLaunchValidation
    {
        internal static bool Run(string folder)
        {
            // This optional fixture is a locally compiled, harmless probe, never an installed game.
            string probe = Path.Combine(folder, "zenless-launch-fixture", "ZenlessZoneZero.exe");
            if (!File.Exists(probe)) return false;
            string data = Path.Combine(folder, "zenless-launch-data"); Directory.CreateDirectory(data);
            var state = new LauncherState(data, AppContext.BaseDirectory); state.SetGamePath(Game.Zenless, probe);
            var tracker = new PlayTime(Path.Combine(data, "play-time.json")); tracker.Load();
            using var process = state.LaunchDirect(Game.Zenless);
            if (process == null) throw new InvalidDataException("Zenless direct launch returned no process.");
            tracker.Poll(state); Thread.Sleep(1600); tracker.Poll(state);
            if (tracker.Sessions(Game.Zenless).Sum(item => item.Ticks) <= 0 || tracker.Sessions(Game.Genshin).Length != 0 || tracker.Sessions(Game.Rail).Length != 0)
                throw new InvalidDataException("Launched Zenless process was not tracked separately.");
            if (!process.WaitForExit(10000)) throw new InvalidDataException("Launch probe did not finish.");
            tracker.Poll(state); tracker.Save();
            string proof = File.ReadAllText(Path.Combine(Path.GetDirectoryName(probe), "launch-proof.txt"));
            if (proof != Path.GetDirectoryName(probe) || Directory.Exists(Path.Combine(data, "IntegratedPlugin")))
                throw new InvalidDataException("Direct launch must use the game directory and deploy no plugin component.");
            return true;
        }
    }
}
