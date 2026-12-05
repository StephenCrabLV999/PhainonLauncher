using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

internal static class SetupBootstrap21
{
    internal static Stream Payload() { return Assembly.GetExecutingAssembly().GetManifestResourceStream("Phainon.InstallPayload"); }
    internal static void Extract(string directory)
    {
        directory = Path.GetFullPath(directory).TrimEnd('\\'); Directory.CreateDirectory(directory);
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 || Directory.EnumerateFileSystemEntries(directory).Any()) throw new IOException("安装临时目录不可用。");
        using (var payload = Payload()) using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
        foreach (var entry in archive.Entries.Where(value => value.Name.Length > 0))
        {
            string relative = entry.FullName.Replace('/', '\\');
            if (Path.IsPathRooted(relative) || relative.Split('\\').Any(part => part == ".." || part == "." || part.Length == 0 || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException("安装文件路径无效。");
            string target = Path.GetFullPath(Path.Combine(directory, relative)); if (!target.StartsWith(directory + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("安装文件路径无效。");
            Directory.CreateDirectory(Path.GetDirectoryName(target)); entry.ExtractToFile(target);
        }
    }
    [STAThread]
    private static int Main(string[] args)
    {
        string temporary = null;
        try
        {
            if (args.Length == 2 && args[0] == "--extract-only") { Extract(args[1]); return 0; }
            temporary = Path.Combine(Path.GetTempPath(), "PhainonSetup21-" + Guid.NewGuid().ToString("N")); Extract(temporary);
            string command = "--setup --install-source \"" + temporary + "\" --bootstrap \"" + Assembly.GetExecutingAssembly().Location + "\" --bootstrap-pid " + Process.GetCurrentProcess().Id;
            if (args.Contains("--uninstall")) command += " --uninstall";
            var start = new ProcessStartInfo(Path.Combine(temporary, "PhainonLauncher.exe"), command) { UseShellExecute = true, WorkingDirectory = temporary };
            using (var process = Process.Start(start)) { process.WaitForExit(); return process.ExitCode; }
        }
        catch (Exception exception) { MessageBox.Show("无法打开安装器：" + exception.Message, "PhainonLauncher", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
        finally { if (temporary != null && Directory.Exists(temporary)) try { Directory.Delete(temporary, true); } catch { } }
    }
}
