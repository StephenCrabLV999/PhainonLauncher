using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class UninstallBootstrap221
{
    private static string Argument(string[] args, string key) { int index = Array.IndexOf(args, key); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; }
    private static string Quote(string value) { if (value.IndexOf('"') >= 0) throw new ArgumentException("Invalid path."); return "\"" + value.TrimEnd('\\') + "\""; }
    [STAThread] private static int Main(string[] args)
    {
        string temporary = null;
        try
        {
            string preview = Argument(args, "--setup-preview-target"), target;
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PhainonLauncher")) target = preview == null ? key == null ? null : key.GetValue("InstallLocation") as string : Path.Combine(preview, "installed");
            if (string.IsNullOrWhiteSpace(target)) throw new IOException("No installed PhainonLauncher was found.");
            target = Path.GetFullPath(target).TrimEnd('\\'); string marker = Path.Combine(target, ".phainon-install");
            string[] files = File.ReadAllLines(marker); if (files.Length < 2 || files[0] != "PhainonLauncher") throw new IOException("The installation manifest is invalid.");
            temporary = Path.Combine(Path.GetTempPath(), "PhainonUninstall-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temporary);
            foreach (string relative in files.Skip(1))
            {
                if (Path.IsPathRooted(relative) || relative.Split('\\', '/').Any(part => part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException("Invalid installation path.");
                string original = Path.GetFullPath(Path.Combine(target, relative));
                if (!original.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid installation path.");
                for (string parent = original; parent != null; parent = Path.GetDirectoryName(parent))
                { if ((File.Exists(parent) || Directory.Exists(parent)) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) throw new IOException("Installation links are not supported."); if (string.Equals(parent, target, StringComparison.OrdinalIgnoreCase)) break; }
                // Plugin and artwork files are not required by the uninstall UI.
                if (relative.StartsWith("Plugin\\", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("TouchUI\\", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("GameTools\\", StringComparison.OrdinalIgnoreCase)) continue;
                string copy = Path.Combine(temporary, relative); Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(original, copy);
            }
            string command = "--setup --uninstall --install-source " + Quote(temporary) + " --bootstrap " + Quote(Assembly.GetExecutingAssembly().Location) + " --bootstrap-pid " + Process.GetCurrentProcess().Id;
            if (preview != null) command += " --setup-preview-target " + Quote(preview) + " --data-dir " + Quote(Path.Combine(preview, "uninstall-ui-data"));
            else command += " --data-dir " + Quote(Path.Combine(Path.GetTempPath(), "PhainonUninstallData"));
            using (var process = Process.Start(new ProcessStartInfo(Path.Combine(temporary, "PhainonLauncher.exe"), command) { UseShellExecute = true, WorkingDirectory = temporary })) { process.WaitForExit(); return process.ExitCode; }
        }
        catch (Exception error) { MessageBox.Show("Unable to open the uninstaller: " + error.Message, "PhainonLauncher", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
        finally { if (temporary != null && Directory.Exists(temporary)) try { Directory.Delete(temporary, true); } catch { } }
    }
}
