using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace PhainonBootstrap
{
    internal sealed class RuntimeCondition
    {
        internal string Name, Url, Detail;
        internal bool Ready, Required;
    }
    internal static class RuntimeProbe22
    {
        [DllImport("Microsoft.WindowsAppRuntime.Bootstrap.dll", CharSet = CharSet.Unicode)]
        private static extern int MddBootstrapInitialize2(uint majorMinor, string tag, ulong minimum, uint options);
        [DllImport("Microsoft.WindowsAppRuntime.Bootstrap.dll")] private static extern void MddBootstrapShutdown();
        private static bool IsX64(string file)
        {
            try
            {
                using (var stream = File.OpenRead(file)) using (var reader = new BinaryReader(stream))
                {
                    if (stream.Length < 64 || reader.ReadUInt16() != 0x5a4d) return false;
                    stream.Position = 0x3c; int offset = reader.ReadInt32(); if (offset < 0 || offset > stream.Length - 6) return false;
                    stream.Position = offset; return reader.ReadUInt32() == 0x4550 && reader.ReadUInt16() == 0x8664;
                }
            }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        internal static string DotnetRoot(int major)
        {
            foreach (string root in new[] { Environment.GetEnvironmentVariable("DOTNET_ROOT_X64"), Environment.GetEnvironmentVariable("DOTNET_ROOT"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet") })
            {
                if (string.IsNullOrEmpty(root) || !IsX64(Path.Combine(root, "dotnet.exe"))) continue;
                string folder = Path.Combine(root, "shared", "Microsoft.NETCore.App"); if (!Directory.Exists(folder)) continue;
                foreach (string item in Directory.EnumerateDirectories(folder, major + ".0.*"))
                { Version version; if (Version.TryParse(Path.GetFileName(item), out version) && IsX64(Path.Combine(item, "hostpolicy.dll"))) return root; }
            }
            return null;
        }
        internal static bool HasAppSdk()
        {
            try { int result = MddBootstrapInitialize2(0x00020002, "", (2UL << 48) | (2UL << 32), 0); if (result < 0) return false; MddBootstrapShutdown(); return true; }
            catch (DllNotFoundException) { return false; } catch (EntryPointNotFoundException) { return false; } catch (BadImageFormatException) { return false; }
        }
        internal static bool HasVisualCpp() { return IsX64(Path.Combine(Environment.SystemDirectory, "vcruntime140.dll")) && IsX64(Path.Combine(Environment.SystemDirectory, "vcruntime140_1.dll")) && IsX64(Path.Combine(Environment.SystemDirectory, "msvcp140.dll")); }
        internal static RuntimeCondition[] Check(bool runningUi)
        {
            bool localUi = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Microsoft.ui.xaml.dll"));
            bool localNet = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "coreclr.dll"));
            return new[] {
                new RuntimeCondition { Name="Windows 10 2004 / Windows 11 · x64", Required=true, Ready=Environment.Is64BitOperatingSystem && Environment.OSVersion.Version.Build >= 19041, Url="https://www.microsoft.com/software-download/windows11", Detail=Environment.OSVersion.Version.ToString() },
                new RuntimeCondition { Name="Microsoft Visual C++ x64 Runtime", Required=true, Ready=HasVisualCpp(), Url="https://aka.ms/vs/17/release/vc_redist.x64.exe", Detail="14.x · x64" },
                new RuntimeCondition { Name=".NET 10 x64 Runtime", Required=true, Ready=DotnetRoot(10)!=null || localNet, Url="https://dotnet.microsoft.com/download/dotnet/10.0", Detail="10.0.x · x64" },
                new RuntimeCondition { Name="Windows App SDK 2.2 Runtime · x64", Required=true, Ready=runningUi || localUi || HasAppSdk(), Url="https://aka.ms/windowsappsdk/2.2/2.2.0/windowsappruntimeinstall-x64.exe", Detail="2.2.0+ · x64" },
                new RuntimeCondition { Name=".NET 8 x64 Runtime · 插件", Required=false, Ready=DotnetRoot(8)!=null, Url="https://dotnet.microsoft.com/download/dotnet/8.0", Detail="8.0.x · x64" }
            };
        }
    }
}
