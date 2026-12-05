using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Phainon
{
    internal static class PetitValidation
    {
        internal static void Run(string folder)
        {
            void Assert(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
            string data = Path.Combine(folder, "petit-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(data);
            var state = new LauncherState(data, AppContext.BaseDirectory);
            Assert(GameNavigation.Parse(new[] { "--game", "petit" }) == Game.Petit && state.VisibleGames.Contains(Game.Petit), "Petit must support navigation and visibility");
            Assert(!state.PetitFpsEnabled && !state.PetitFpsKeepAlive && state.PetitFpsTarget == 1000, "FPS defaults must match the provided tool and remain opt-in");
            string gameFolder = Path.Combine(data, "game"); Directory.CreateDirectory(gameFolder);
            string game = Path.Combine(gameFolder, "PetitPlanet.exe"); File.WriteAllBytes(game, new byte[21]);
            string profile = Path.Combine(data, "fps_config.json"); string beforeProfile = File.Exists(profile) ? File.ReadAllText(profile) : null;
            state.SavePetitSettings(gameFolder, true, 165, true); state.Select(Game.Petit);
            var saved = new LauncherState(data, AppContext.BaseDirectory);
            Assert(saved.SelectedGame == Game.Petit && saved.GamePath(Game.Petit) == game && saved.PetitFpsEnabled && saved.PetitFpsTarget == 165 && saved.PetitFpsKeepAlive, "Petit settings must survive reload");
            Assert((File.Exists(profile) ? File.ReadAllText(profile) : null) == beforeProfile && !saved.UsePlugin(Game.Petit) && !saved.UseTouchUi(Game.Petit), "Petit must leave the original plugin profiles and touch components alone");
            string before = File.ReadAllText(Path.Combine(data, "launcher.json")); bool rejected = false;
            try { state.SavePetitSettings(game, true, 1001, false); } catch (ArgumentOutOfRangeException) { rejected = true; }
            Assert(rejected && before == File.ReadAllText(Path.Combine(data, "launcher.json")), "invalid FPS must not partially save preferences");
            Assert(PetitFpsSession.Configuration(165, true) == "[Fps]\r\nValue = 165\r\nKeepAlive = 1\r\n", "INI must map both provided tool options exactly");
            Assert(PetitFpsSession.Configuration(1000, false).Contains("KeepAlive = 0"), "one-shot mode must remain the tool default");
            PetitFpsSession.VerifyTool(saved.PetitFpsTool);
            state.SavePetitSettings(game, false, 165, true);
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            Assert(PetitFpsSession.Start(state, self) == null && !Directory.Exists(state.PetitFpsDirectory), "disabled FPS must not create a session or launch a helper");
            var now = DateTime.UtcNow; var samples = Game.All.ToDictionary(item => item, _ => Array.Empty<PlayTime.ProcessSample>());
            samples[Game.Petit] = new[] { new PlayTime.ProcessSample { Key = "petit-probe", Start = now } };
            var tracker = new PlayTime(Path.Combine(data, "play-time.json")); tracker.Sample(now, 0, samples); tracker.Sample(now.AddSeconds(15), 15 * TimeSpan.TicksPerSecond, samples); tracker.Save();
            var reread = new PlayTime(Path.Combine(data, "play-time.json")); reread.Load();
            Assert(reread.Sessions(Game.Petit).Sum(item => item.Ticks) == 15 * TimeSpan.TicksPerSecond && Game.All.Where(item => item != Game.Petit).All(item => reread.Sessions(item).Length == 0), "Petit timing must stay isolated");
            string stale = Path.Combine(data, "stale-session"); Directory.CreateDirectory(stale);
            File.WriteAllText(Path.Combine(stale, "request.json"), System.Text.Json.JsonSerializer.Serialize(new PetitFpsSession.Request { GamePid = self.Id, GameStarted = 1, GamePath = game, Target = 165 }));
            int result = PetitFpsSession.Run(Convert.ToBase64String(Encoding.UTF8.GetBytes(stale)));
            Assert(result == 0 && File.ReadAllLines(Path.Combine(stale, "session.status"))[0] == "ended" && !File.Exists(Path.Combine(stale, "PetitFps.exe")), "stale process identities must never start the tool");
            using var icon = System.Drawing.Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "petit.png"));
            Assert(icon.Width == 256 && icon.Height == 256, "Petit icon must retain the original largest layer");
            string probe = Path.Combine(folder, "petit-launch-fixture", "PetitPlanet.exe");
            if (File.Exists(probe))
            {
                state.SavePetitSettings(probe, false, 165, false);
                var liveTracker = new PlayTime(Path.Combine(data, "probe-time.json"));
                using (var child = state.LaunchDirect(Game.Petit))
                {
                    liveTracker.Poll(state); System.Threading.Thread.Sleep(1200); liveTracker.Poll(state);
                    Assert(liveTracker.Sessions(Game.Petit).Sum(item => item.Ticks) > 0, "directly launched Petit process must accumulate play time");
                    Assert(child.WaitForExit(10000), "Petit launch probe must finish");
                }
                Assert(File.ReadAllText(Path.Combine(Path.GetDirectoryName(probe), "launch-proof.txt")) == Path.GetDirectoryName(probe), "Petit direct launch must use its game directory");
                using var closing = state.LaunchDirect(Game.Petit);
                string ending = Path.Combine(data, "ending-session"); Directory.CreateDirectory(ending);
                File.Copy(state.PetitFpsTool, Path.Combine(ending, "PetitFps.exe"));
                File.WriteAllText(Path.Combine(ending, "request.json"), System.Text.Json.JsonSerializer.Serialize(new PetitFpsSession.Request { GamePid = closing.Id, GameStarted = closing.StartTime.ToUniversalTime().Ticks, GamePath = probe, Target = 165, KeepAlive = true }));
                Assert(PetitFpsSession.Run(Convert.ToBase64String(Encoding.UTF8.GetBytes(ending))) == 0 && File.ReadAllLines(Path.Combine(ending, "session.status"))[0] == "ended" && !File.Exists(Path.Combine(ending, "PetitFps.exe")), "game exit before readiness must end the FPS worker without launching the tool");
                File.WriteAllText(Path.Combine(folder, "petit-launch-validation.txt"), "PASS: local Petit process launches in its own directory, accumulates independent time, and exits before readiness without starting the FPS tool; worker removes its executable copy.");
            }
        }
    }
}
