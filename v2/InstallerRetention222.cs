using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Phainon
{
    internal static class InstallerRetention222
    {
        internal sealed class Receipt { public string Version { get; set; } public string InstallPath { get; set; } }
        internal static void Stage(string bootstrap, string cache, string installed, string version)
        {
            UpdatePackage222.NoLinks(cache); Directory.CreateDirectory(Path.GetDirectoryName(cache));
            if (!string.Equals(Path.GetFullPath(bootstrap), Path.GetFullPath(cache), StringComparison.OrdinalIgnoreCase))
            {
                string previous = cache + ".previous.exe";
                if (File.Exists(cache) && !File.Exists(previous)) File.Copy(cache, previous);
                string temporary = cache + ".new"; File.Copy(bootstrap, temporary, true);
                try
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        try { if (File.Exists(cache)) File.Replace(temporary, cache, null); else File.Move(temporary, cache); break; }
                        catch (Exception error) when (attempt < 7 && (error is IOException || error is UnauthorizedAccessException)) { System.Threading.Thread.Sleep(200); }
                    }
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            UpdatePackage222.Atomic(cache + ".receipt.json", JsonSerializer.SerializeToUtf8Bytes(new Receipt { Version = version, InstallPath = Path.GetFullPath(installed) }));
        }
        internal static bool Confirm(string cache, string installed, string version)
        {
            string marker = cache + ".receipt.json"; if (!File.Exists(marker)) return false; UpdatePackage222.NoLinks(marker);
            if (new FileInfo(marker).Length > 4096) return false;
            var receipt = JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(marker));
            if (receipt == null || receipt.Version != version || !string.Equals(receipt.InstallPath, Path.GetFullPath(installed), StringComparison.OrdinalIgnoreCase) || !File.Exists(cache)) return false;
            if (FileVersionInfo.GetVersionInfo(cache).ProductVersion != version || FileVersionInfo.GetVersionInfo(Path.Combine(installed, "PhainonLauncher.exe")).ProductVersion != version) return false;
            string previous = cache + ".previous.exe"; if (File.Exists(previous)) { UpdatePackage222.NoLinks(previous); File.Delete(previous); }
            File.Delete(marker); return true;
        }
    }
}
