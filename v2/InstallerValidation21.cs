using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Phainon
{
    internal static class InstallerValidation21
    {
        internal static int Run(string folder, string payloadDirectory = null, string previousDirectory = null)
        {
            var report = new List<string>(); void Assert(bool valid, string detail) { if (!valid) throw new InvalidDataException(detail); }
            try
            {
                payloadDirectory = Path.GetFullPath(payloadDirectory ?? AppContext.BaseDirectory);
                Directory.CreateDirectory(folder); string target = Path.Combine(folder, "upgrade-target");
                if (previousDirectory != null) InstallerBackend.InstallFiles(Path.GetFullPath(previousDirectory), target);
                foreach (string value in new[] { "D:", "D:\\", "D:/" }) Assert(InstallerBackend.InstallPath(value) == "D:\\PhainonLauncher", "drive roots must gain the application folder");
                Directory.CreateDirectory(target); string sentinel = Path.Combine(target, "user-data-kept.json"); File.WriteAllText(sentinel, "{\"keep\":true}");
                InstallerBackend.InstallFiles(payloadDirectory, target);
                foreach (string file in Directory.GetFiles(payloadDirectory, "*", SearchOption.AllDirectories))
                {
                    string installed = Path.Combine(target, Path.GetRelativePath(payloadDirectory, file));
                    using var input = File.OpenRead(file); using var output = File.OpenRead(installed); Assert(SHA256.HashData(input).SequenceEqual(SHA256.HashData(output)), "installed payload differs: " + installed);
                }
                InstallerBackend.InstallFiles(payloadDirectory, target); Assert(File.ReadAllText(sentinel) == "{\"keep\":true}", "upgrade must keep unmanaged personal files");
                if (previousDirectory != null && !File.Exists(Path.Combine(payloadDirectory, "coreclr.dll"))) Assert(!File.Exists(Path.Combine(target, "coreclr.dll")) && !File.Exists(Path.Combine(target, "Microsoft.ui.xaml.dll")) && !Directory.EnumerateFiles(Path.Combine(target, "Runtime"), "*", SearchOption.AllDirectories).Any(), "thin upgrade must remove old private managed/native runtime files");
                report.Add("PASS: drive-root normalization, fresh or legacy-manifest upgrade, repeat update, complete payload hashes and unmanaged-data retention.");
                string retired = Path.Combine(target, "Runtime", "obsolete-private-runtime.dll"), locked = Path.Combine(target, "Runtime", "locked-private-runtime.dll"); Directory.CreateDirectory(Path.GetDirectoryName(retired)); File.WriteAllText(retired, "old runtime"); File.WriteAllText(locked, "locked runtime");
                File.AppendAllLines(Path.Combine(target, InstallerBackend.Marker), new[] { @"Runtime\obsolete-private-runtime.dll", @"Runtime\locked-private-runtime.dll" });
                bool rolledBack = false;
                using (var held = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
                    try { InstallerBackend.InstallFiles(payloadDirectory, target); } catch (IOException) { rolledBack = true; }
                Assert(rolledBack && File.ReadAllText(retired) == "old runtime" && File.ReadAllText(locked) == "locked runtime" && File.ReadAllLines(Path.Combine(target, InstallerBackend.Marker)).Contains(@"Runtime\obsolete-private-runtime.dll"), "failed runtime cleanup must restore removed files and the previous manifest");
                InstallerBackend.InstallFiles(payloadDirectory, target);
                Assert(!File.Exists(retired) && !File.Exists(locked) && !File.ReadAllLines(Path.Combine(target, InstallerBackend.Marker)).Contains(@"Runtime\obsolete-private-runtime.dll") && File.Exists(sentinel), "successful upgrade must remove obsolete private runtime files without deleting user data");
                report.Add("PASS: obsolete private runtimes are removed on upgrade; a locked file rolls the transaction and install manifest back without losing user data.");
                string collision = Path.Combine(folder, "collision-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(collision); File.WriteAllText(Path.Combine(collision, "PhainonLauncher.exe"), "unrelated"); bool rejected = false;
                try { InstallerBackend.InstallFiles(payloadDirectory, collision); } catch (IOException) { rejected = true; }
                Assert(rejected && File.ReadAllText(Path.Combine(collision, "PhainonLauncher.exe")) == "unrelated", "unowned files must never be overwritten"); report.Add("PASS: unrelated same-name files are rejected without changes.");
                InstallerBackend.RemoveInstalledFiles(target); Assert(File.Exists(sentinel) && !File.Exists(Path.Combine(target, "PhainonLauncher.exe")), "uninstall must remove only managed program files");
                report.Add("PASS: manifest-owned uninstall preserves unmanaged data and game files.");
                string data = Path.Combine(folder, "personal-data-" + Guid.NewGuid().ToString("N")); string game = Path.Combine(data, "game"); Directory.CreateDirectory(Path.Combine(game, "ScreenShot"));
                File.WriteAllText(Path.Combine(game, "ZenlessZoneZero.exe"), "game"); File.WriteAllText(Path.Combine(game, "ScreenShot", "keep.png"), "screenshot");
                File.WriteAllText(Path.Combine(data, "launcher.json"), System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { { "ZZZGamePath", Path.Combine(game, "ZenlessZoneZero.exe") } })); File.WriteAllText(Path.Combine(data, "play-time.json"), "[]");
                File.WriteAllText(Path.Combine(data, "unrelated.txt"), "keep"); Directory.CreateDirectory(Path.Combine(data, "ArtworkCache")); File.WriteAllText(Path.Combine(data, "ArtworkCache", "cache.png"), "cache");
                Directory.CreateDirectory(Path.Combine(data, "Cache")); File.WriteAllText(Path.Combine(data, "Cache", "hero-edge-mask.png"), "mask");
                File.WriteAllText(Path.Combine(data, "launcher-custom.png"), "icon"); File.WriteAllText(Path.Combine(data, "launcher-custom.ico"), "icon");
                Directory.CreateDirectory(Path.Combine(data, "PetitFps")); File.WriteAllText(Path.Combine(data, "PetitFps", "session.status"), "fixture");
                InstallerBackend.RemovePersonalData(data);
                Assert(!File.Exists(Path.Combine(data, "launcher.json")) && !File.Exists(Path.Combine(data, "play-time.json")) && !Directory.Exists(Path.Combine(data, "ArtworkCache")) && File.Exists(Path.Combine(game, "ZenlessZoneZero.exe")) && File.Exists(Path.Combine(game, "ScreenShot", "keep.png")) && File.Exists(Path.Combine(data, "unrelated.txt")), "personal cleanup must preserve games, screenshots and unrelated files");
                Assert(!Directory.Exists(Path.Combine(data, "Cache")) && !File.Exists(Path.Combine(data, "launcher-custom.png")) && !File.Exists(Path.Combine(data, "launcher-custom.ico")), "personal cleanup must remove generated masks and custom launcher icons");
                Assert(!Directory.Exists(Path.Combine(data, "PetitFps")), "optional data cleanup must remove the owned Petit FPS session cache");
                report.Add("PASS: optional personal-data cleanup removes owned records/cache while preserving installed games, screenshots and unrelated files. Registry and real user data were not changed.");
                File.WriteAllLines(Path.Combine(folder, "installer-validation-2.1.txt"), report); return 0;
            }
            catch (Exception exception) { report.Add("FAIL: " + exception); File.WriteAllLines(Path.Combine(folder, "installer-validation-2.1.txt"), report); return 1; }
        }
    }
}
