using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

internal static class SetupBootstrap22
{
    internal static void Extract(string directory)
    {
        directory=Path.GetFullPath(directory).TrimEnd('\\');Directory.CreateDirectory(directory);
        if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0||Directory.EnumerateFileSystemEntries(directory).Any())throw new IOException("安装临时目录不可用。");
        using(var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("Phainon.InstallPayload"))using(var zip=new ZipArchive(payload,ZipArchiveMode.Read))
        foreach(var entry in zip.Entries.Where(e=>e.Name.Length>0))
        {
            string relative=entry.FullName.Replace('/','\\');
            if(Path.IsPathRooted(relative)||relative.Split('\\').Any(p=>p==".."||p=="."||p.Length==0||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0))throw new InvalidDataException("安装文件路径无效。");
            string file=Path.GetFullPath(Path.Combine(directory,relative));if(!file.StartsWith(directory+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("安装文件路径无效。");
            Directory.CreateDirectory(Path.GetDirectoryName(file));entry.ExtractToFile(file);
        }
    }
    [STAThread] private static int Main(string[] args)
    {
        string temporary=null;
        try
        {
            if(args.Length==2&&args[0]=="--extract-only"){Extract(args[1]);return 0;}
            temporary=Path.Combine(Path.GetTempPath(),"PhainonSetup22-"+Guid.NewGuid().ToString("N"));Extract(temporary);
            string command="--setup --install-source \""+Path.Combine(temporary,"Payload")+"\" --bootstrap \""+Assembly.GetExecutingAssembly().Location+"\" --bootstrap-pid "+Process.GetCurrentProcess().Id;
            if(args.Contains("--uninstall"))command+=" --uninstall";
            if(args.Contains("--update"))command+=" --update";
            // Preview arguments allow isolated QA without changing registration or user data.
            foreach(string key in new[]{"--setup-preview-target","--setup-preview-page","--update-data-dir"}){int index=Array.IndexOf(args,key);if(index>=0&&index+1<args.Length){if(args[index+1].Contains("\""))throw new ArgumentException("Invalid argument.");command+=" "+key+" \""+args[index+1].TrimEnd('\\')+"\"";}}
            int preview=Array.IndexOf(args,"--setup-preview-target");if(preview>=0&&preview+1<args.Length)command+=" --data-dir \""+Path.Combine(args[preview+1],"preview-data")+"\"";
            string host=Path.Combine(temporary,"Host");
            using(var process=Process.Start(new ProcessStartInfo(Path.Combine(host,"PhainonLauncher.exe"),command){UseShellExecute=true,WorkingDirectory=host})){process.WaitForExit();return process.ExitCode;}
        }
        catch(Exception error){MessageBox.Show("无法打开安装器："+error.Message,"PhainonLauncher",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
        finally{if(temporary!=null&&Directory.Exists(temporary))try{Directory.Delete(temporary,true);}catch{}}
    }
}
