using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class StandaloneDeltaBootstrap221
{
    public sealed class Entry { public string Path { get; set; } public long Size { get; set; } public string SHA256 { get; set; } }
    public sealed class Artifact { public string BaseVersion { get; set; } public string File { get; set; } public long Size { get; set; } public string SHA256 { get; set; } public string BaseFingerprint { get; set; } }
    public sealed class Release { public string Product { get; set; } public string Version { get; set; } public string Channel { get; set; } public string PreviousFinalVersion { get; set; } public Artifact[] Deltas { get; set; } }
    public sealed class Package { public int Format { get; set; } public string Product { get; set; } public string BaseVersion { get; set; } public string TargetVersion { get; set; } public string PreviousFinalVersion { get; set; } public string Architecture { get; set; } public Entry[] BaseFiles { get; set; } public Entry[] TargetFiles { get; set; } }
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };
    private static string Argument(string[] args, string key) { int index = Array.IndexOf(args, key); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; }
    private static string Quote(string value) { if (value.IndexOf('"') >= 0) throw new ArgumentException("Invalid path."); return "\"" + value.TrimEnd('\\') + "\""; }
    private static Version Number(string value) { Version parsed; if (!Version.TryParse(value, out parsed)) throw new InvalidDataException("Invalid version."); return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision)); }
    private static bool Allowed(string source, string target, string final)
    {
        var from = Number(source); var to = Number(target);
        if (from.Revision != 0 || to.Revision != 0) return false;
        if (from.Major == to.Major && from.Minor == to.Minor && to.Build == from.Build + 1) return true;
        if (string.IsNullOrEmpty(final)) return false;
        var last = Number(final);
        return to.Build == 0 && to.Revision == 0 && (to.Major == from.Major && to.Minor == from.Minor + 1 || to.Major == from.Major + 1 && to.Minor == 0) && last.Major == from.Major && last.Minor == from.Minor && last.Revision == 0 && (from.Build == 0 && from.Revision == 0 || from == last);
    }
    private static byte[] Resource(string name, int maximum)
    { using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) { if (input == null || input.Length > maximum) throw new InvalidDataException("Invalid package size."); using (var output = new MemoryStream()) { input.CopyTo(output); return output.ToArray(); } } }
    private static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
    private static string FileHash(string file) { using (var sha = SHA256.Create()) using (var input = File.OpenRead(file)) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", ""); }
    private static void Verify(byte[] raw, byte[] signature)
    { using (var rsa = new RSACryptoServiceProvider()) { rsa.FromXmlString(DeltaPublicKey221.Xml); if (!rsa.VerifyData(raw, CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(Encoding.ASCII.GetString(signature)))) throw new InvalidDataException("Package signature verification failed."); } }
    private static string Safe(string root, string relative)
    {
        if (Path.IsPathRooted(relative) || relative.Split('/', '\\').Any(part => part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException("Invalid package path.");
        string full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', '\\'))), prefix = Path.GetFullPath(root).TrimEnd('\\') + "\\";
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid package path.");
        for (string parent = full; parent != null; parent = Path.GetDirectoryName(parent)) if ((File.Exists(parent) || Directory.Exists(parent)) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) throw new IOException("Directory links are not supported.");
        return full;
    }
    private static byte[] Read(ZipArchiveEntry entry, int maximum)
    {
        if (entry == null || entry.Length > maximum) throw new InvalidDataException("Invalid package manifest.");
        using (var input = entry.Open()) using (var output = new MemoryStream()) { byte[] buffer = new byte[16384]; int count; while ((count = input.Read(buffer, 0, buffer.Length)) > 0) { if (output.Length + count > maximum) throw new InvalidDataException("Invalid package manifest."); output.Write(buffer, 0, count); } return output.ToArray(); }
    }
    private static void Entries(Entry[] entries)
    {
        if (entries == null || entries.Length == 0 || entries.Length > 5000 || entries.Any(entry => entry == null || entry.Size < 0 || entry.Size > 512L * 1024 * 1024 || entry.SHA256 == null || entry.SHA256.Length != 64 || !entry.SHA256.All(Uri.IsHexDigit)) || entries.Sum(entry => entry.Size) > 2L * 1024 * 1024 * 1024 || entries.GroupBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1)) throw new InvalidDataException("Invalid package manifest.");
    }
    [STAThread] private static int Main(string[] args)
    {
        string host = null;
        try
        {
            string validation = Argument(args, "--validate-package"), target;
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PhainonLauncher")) target = validation ?? (key == null ? null : key.GetValue("InstallLocation") as string);
            if (string.IsNullOrWhiteSpace(target)) throw new IOException("No installed PhainonLauncher was found. Use the full installer.");
            target = Path.GetFullPath(target).TrimEnd('\\');
            byte[] raw = Resource("Phainon.Release", 65536), signature = Resource("Phainon.ReleaseSignature", 4096), archive = Resource("Phainon.Delta", 512 * 1024 * 1024); Verify(raw, signature);
            var release = Json.Deserialize<Release>(Encoding.UTF8.GetString(raw)); string current = FileVersionInfo.GetVersionInfo(Safe(target, "PhainonLauncher.exe")).ProductVersion;
            if (release == null || release.Product != "PhainonLauncher" || release.Deltas == null || release.Deltas.Length > 2 || (release.Channel != "stable" && release.Channel != "preview")) throw new InvalidDataException("Invalid release manifest.");
            var artifact = release.Deltas.SingleOrDefault(item => Number(item.BaseVersion) == Number(current));
            if (artifact == null || !Allowed(current, release.Version, release.PreviousFinalVersion) || artifact.Size != archive.Length || artifact.SHA256 != Hash(archive)) throw new InvalidDataException("This installation does not match the delta package. Use the full installer.");
            host = Path.Combine(Path.GetTempPath(), "PhainonStandaloneDelta-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(host);
            using (var stream = new MemoryStream(archive)) using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                if (zip.Entries.Count > 5002 || zip.Entries.GroupBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1) || zip.Entries.Any(entry => ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)) throw new InvalidDataException("Invalid delta archive.");
                byte[] packageRaw = Read(zip.GetEntry("delta.json"), 2 * 1024 * 1024); Verify(packageRaw, Read(zip.GetEntry("delta.sig"), 4096));
                var package = Json.Deserialize<Package>(Encoding.UTF8.GetString(packageRaw));
                if (package == null || package.Product != "PhainonLauncher" || package.Format != 1 || package.Architecture != "x64" || package.BaseVersion != artifact.BaseVersion || package.TargetVersion != release.Version || package.PreviousFinalVersion != release.PreviousFinalVersion) throw new InvalidDataException("Invalid delta manifest.");
                Entries(package.BaseFiles); Entries(package.TargetFiles);
                string canonical = string.Concat(package.BaseFiles.OrderBy(entry => entry.Path.ToLowerInvariant(), StringComparer.Ordinal).Select(entry => entry.Path.ToLowerInvariant() + "\t" + entry.Size.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\t" + entry.SHA256.ToUpperInvariant() + "\n"));
                if (Hash(Encoding.UTF8.GetBytes(canonical)) != artifact.BaseFingerprint) throw new InvalidDataException("Invalid baseline fingerprint.");
                string[] owned = File.ReadAllLines(Safe(target, ".phainon-install"));
                if (owned.FirstOrDefault() != "PhainonLauncher" || !new HashSet<string>(owned.Skip(1).Select(path => path.Replace('\\','/')), StringComparer.OrdinalIgnoreCase).SetEquals(package.BaseFiles.Select(entry => entry.Path))) throw new InvalidDataException("The installation manifest does not match.");
                var previous = package.BaseFiles.ToDictionary(entry => entry.Path, StringComparer.OrdinalIgnoreCase);
                foreach (var entry in package.BaseFiles) { string file = Safe(target, entry.Path); if (new FileInfo(file).Length != entry.Size || FileHash(file) != entry.SHA256) throw new InvalidDataException("The installed files have changed. Use the full installer."); }
                var changed = new HashSet<string>(package.TargetFiles.Where(entry => !previous.ContainsKey(entry.Path) || previous[entry.Path].Size != entry.Size || previous[entry.Path].SHA256 != entry.SHA256).Select(entry => "files/" + entry.Path), StringComparer.Ordinal); changed.Add("delta.json"); changed.Add("delta.sig");
                if (zip.Entries.Count != changed.Count || zip.Entries.Any(entry => !changed.Contains(entry.FullName))) throw new InvalidDataException("Unlisted delta payload.");
                foreach (var entry in package.TargetFiles)
                {
                    string copy = Safe(host, entry.Path); Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    if (changed.Contains("files/" + entry.Path))
                    {
                        var payload = zip.GetEntry("files/" + entry.Path); if (payload.Length != entry.Size) throw new InvalidDataException("Invalid payload size.");
                        using (var input = payload.Open()) using (var output = File.Create(copy)) { byte[] buffer = new byte[131072]; long copied = 0; int count; while ((count = input.Read(buffer,0,buffer.Length)) > 0) { if ((copied += count) > entry.Size) throw new InvalidDataException("Invalid payload size."); output.Write(buffer,0,count); } }
                    }
                    else File.Copy(Safe(target, entry.Path), copy);
                    if (new FileInfo(copy).Length != entry.Size || FileHash(copy) != entry.SHA256) throw new InvalidDataException("Payload verification failed.");
                }
            }
            if (validation != null) { string report = Argument(args, "--report"); if (report == null) throw new ArgumentException("A report path is required."); File.WriteAllText(report, "PASS: standalone Framework bootstrap verified outer/inner signatures and baseline, then assembled and verified every target file. No installer or game executed."); return 0; }
            string data = Argument(args, "--data-dir") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher"); data = Path.GetFullPath(data);
            string folder = Safe(data, "Updates/" + release.Version); Directory.CreateDirectory(folder);
            File.WriteAllBytes(Safe(folder, artifact.File), archive); File.WriteAllBytes(Safe(folder, "update.json"), raw); File.WriteAllBytes(Safe(folder, "update.sig"), signature);
            File.WriteAllText(Safe(data, "Updates/pending.json"), Json.Serialize(new { Version = release.Version, Channel = release.Channel, InstallOnStartup = false, DeferredForGame = false, DeltaBaseVersion = artifact.BaseVersion }));
            string request = Safe(host, "standalone-request.json"); File.WriteAllText(request, Json.Serialize(new { Target = target, Data = data, Version = release.Version, Channel = release.Channel, ParentPid = 0, ParentStarted = 0L, Standalone = true }));
            using (var process = Process.Start(new ProcessStartInfo(Safe(host, "PhainonLauncher.App.exe"), "--apply-delta-221 " + Quote(request) + " --data-dir " + Quote(data)) { UseShellExecute = true, WorkingDirectory = host })) { process.WaitForExit(); return process.ExitCode; }
        }
        catch (Exception error)
        {
            string report = Argument(args, "--report"); if (report != null) File.WriteAllText(report, "FAIL: " + error); else MessageBox.Show(error.Message, "PhainonLauncher", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1;
        }
        finally { if (host != null && Directory.Exists(host)) try { Directory.Delete(host,true); } catch { } }
    }
}
