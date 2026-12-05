using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static class RuntimeDownload22
    {
        internal sealed class Package
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Version { get; set; }
            public string Url { get; set; }
            public string SHA512 { get; set; }
            public long Size { get; set; }
            public bool Required { get; set; }
        }
        internal sealed class Condition
        {
            public string Name { get; set; }
            public bool Ready { get; set; }
            public bool Required { get; set; }
            internal string Id => Name.StartsWith(".NET 10") ? "net10" : Name.StartsWith(".NET 8") ? "net8" : Name.StartsWith("Windows App SDK") ? "appsdk" : Name.StartsWith("Microsoft Visual C++") ? "vc" : "windows";
        }
        internal sealed record Transfer(string Id, string Phase, long Bytes = 0, long Total = 0, double Speed = 0);
        internal static Package[] Packages()
        {
            var packages = JsonSerializer.Deserialize<Package[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "RuntimePackages22.json")));
            if (packages == null || packages.Length != 4 || packages.Select(p => p.Id).Distinct().Count() != 4) throw new InvalidDataException("运行环境下载清单无效。");
            foreach (var package in packages)
                if (!new[] { "vc", "net10", "appsdk", "net8" }.Contains(package.Id) || package.SHA512?.Length != 128 || !package.SHA512.All(Uri.IsHexDigit) || package.Size <= 0 || package.Size > 256 * 1024 * 1024 || !Allowed(new Uri(package.Url))) throw new InvalidDataException("运行环境下载清单无效。");
            return packages.OrderBy(p => Array.IndexOf(new[] { "vc", "net10", "appsdk", "net8" }, p.Id)).ToArray();
        }
        private static bool Allowed(Uri uri) => uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && new[] { "aka.ms", "builds.dotnet.microsoft.com", "download.visualstudio.microsoft.com", "download.microsoft.com", "dotnetcli.azureedge.net", "dotnetcli.blob.core.windows.net" }.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
        internal static async Task<Condition[]> Check(string payload)
        {
            string folder = Path.Combine(Path.GetTempPath(), "PhainonEnvironment-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            try
            {
                var start = new ProcessStartInfo(Path.Combine(payload, "PhainonLauncher.exe")) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = payload };
                start.ArgumentList.Add("--check-runtime-json"); start.ArgumentList.Add("--data-dir"); start.ArgumentList.Add(folder);
                using var process = Process.Start(start); using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                try { await process.WaitForExitAsync(timeout.Token); } catch (OperationCanceledException) { try { process.Kill(); } catch (InvalidOperationException) { } throw new IOException("运行环境检测超时，请重试。"); }
                if (process.ExitCode != 0 && process.ExitCode != 2) throw new IOException("无法检测系统运行环境，请重试。");
                var conditions = JsonSerializer.Deserialize<Condition[]>(File.ReadAllText(Path.Combine(folder, "runtime-check.json")));
                if (conditions == null || conditions.Length != 5 || !conditions.Any(c => c.Id == "net10")) throw new InvalidDataException("运行环境检测结果无效。");
                return conditions;
            }
            finally { foreach (string file in Directory.EnumerateFiles(folder)) File.Delete(file); Directory.Delete(folder); }
        }
        internal static HttpClient Client() => new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20), UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan };
        internal static async Task<string> Download(Package package, string folder, IProgress<Transfer> progress, CancellationToken cancellation, HttpClient client, bool verifyPublisher = true)
        {
            Directory.CreateDirectory(folder); string destination = Path.Combine(folder, package.Id + ".exe"), temporary = destination + ".part";
            if (File.Exists(destination))
            {
                try { await Task.Run(() => Verify(package, destination, verifyPublisher), cancellation); progress.Report(new(package.Id, "已下载并校验", package.Size, package.Size)); return destination; }
                catch (InvalidDataException) { File.Delete(destination); }
            }
            try
            {
                Uri uri = new(package.Url); HttpResponseMessage response = null;
                for (int redirect = 0; redirect <= 5; redirect++)
                {
                    if (!Allowed(uri)) throw new InvalidDataException("运行环境下载地址无效。");
                    using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                    using var headers = CancellationTokenSource.CreateLinkedTokenSource(cancellation); headers.CancelAfter(TimeSpan.FromSeconds(30));
                    try { response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, headers.Token); }
                    catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { throw new IOException("下载连接超时，请重试。"); }
                    if ((int)response.StatusCode is >= 300 and < 400)
                    {
                        var location = response.Headers.Location; response.Dispose(); response = null;
                        if (location == null || redirect == 5) throw new IOException("下载地址跳转异常。");
                        uri = location.IsAbsoluteUri ? location : new Uri(uri, location); continue;
                    }
                    break;
                }
                using (response)
                {
                    if (response == null || !response.IsSuccessStatusCode) throw new IOException("下载失败，请检查网络后重试。");
                    long total = response.Content.Headers.ContentLength ?? package.Size;
                    if (total != package.Size) throw new InvalidDataException("官方安装程序已更新，请使用官网下载或新版安装包。");
                    await using var input = await response.Content.ReadAsStreamAsync(cancellation);
                    await using var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
                    byte[] buffer = new byte[131072]; long received = 0, lastBytes = 0; var clock = Stopwatch.StartNew(); double lastTime = 0;
                    progress.Report(new(package.Id, "正在下载", 0, total));
                    while (true)
                    {
                        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellation); idle.CancelAfter(TimeSpan.FromSeconds(30));
                        int read;
                        try { read = await input.ReadAsync(buffer, idle.Token); }
                        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { throw new IOException("下载连接超时，请重试。"); }
                        if (read == 0) break;
                        received += read; if (received > package.Size) throw new InvalidDataException("下载文件大小异常。");
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
                        double elapsed = clock.Elapsed.TotalSeconds;
                        if (elapsed - lastTime >= .2 || received == total)
                        { progress.Report(new(package.Id, "正在下载", received, total, (received - lastBytes) / Math.Max(.001, elapsed - lastTime))); lastTime = elapsed; lastBytes = received; }
                    }
                    if (received != package.Size) throw new InvalidDataException("下载不完整，请重试。");
                }
                cancellation.ThrowIfCancellationRequested(); progress.Report(new(package.Id, "正在校验", package.Size, package.Size));
                await Task.Run(() => Verify(package, temporary, verifyPublisher), cancellation);
                File.Move(temporary, destination, true); return destination;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        internal static void Verify(Package package, string file, bool publisher = true)
        {
            using var input = File.OpenRead(file);
            if (input.Length != package.Size || !Convert.ToHexString(SHA512.HashData(input)).Equals(package.SHA512, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("运行环境安装程序校验失败，请重新下载。");
            if (publisher) VerifyMicrosoft(file);
        }
        internal static string Arguments(Package package, string log) => package.Id == "appsdk" ? "--quiet" : "/install /quiet /norestart /log \"" + log + "\"";
        internal static bool NeedsRestart(int exitCode) => exitCode is 3010 or 1641;
        internal static bool Success(int exitCode) => exitCode == 0 || NeedsRestart(exitCode);
        internal static async Task<bool> Install(Package package, string file, string folder, Func<ProcessStartInfo, Task<int>> runner = null, bool verifyPublisher = true)
        {
            await Task.Run(() => Verify(package, file, verifyPublisher));
            string log = Path.Combine(folder, package.Id + "-install.log");
            var start = new ProcessStartInfo(file, Arguments(package, log)) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = folder };
            if (package.Id != "appsdk") start.Verb = "runas";
            try
            {
                int code;
                if (runner != null) code = await runner(start);
                else { using var process = Process.Start(start); await process.WaitForExitAsync(); code = process.ExitCode; }
                if (!Success(code)) throw new IOException(L10n.T("环境安装失败（代码 {0}），可重试或使用官网下载。").Replace("{0}", code.ToString()));
                return NeedsRestart(code);
            }
            catch (Win32Exception error) when (error.NativeErrorCode == 1223) { throw new OperationCanceledException("已取消环境安装，可稍后重试。"); }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct TrustFile { internal uint Size; internal IntPtr Path, Handle, Subject; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct TrustData
        { internal uint Size; internal IntPtr Policy, Sip; internal uint Ui, Revocation, Choice; internal IntPtr File; internal uint State; internal IntPtr StateData, Url; internal uint Flags, Context; internal IntPtr Signature; }
        [DllImport("wintrust.dll", ExactSpelling = true)] private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
        private static void VerifyMicrosoft(string path)
        {
            IntPtr name = Marshal.StringToCoTaskMemUni(path), info = Marshal.AllocHGlobal(Marshal.SizeOf<TrustFile>());
            var data = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), Ui = 2, Choice = 1, File = info, State = 1 };
            Guid action = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            try
            {
                Marshal.StructureToPtr(new TrustFile { Size = (uint)Marshal.SizeOf<TrustFile>(), Path = name }, info, false);
                if (WinVerifyTrust(new IntPtr(-1), ref action, ref data) != 0) throw new InvalidDataException("运行环境安装程序的微软签名无效。");
#pragma warning disable SYSLIB0057 // This API extracts Authenticode from a signed executable, not a certificate/PFX file.
                using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
                if (!certificate.Subject.Contains("O=Microsoft Corporation", StringComparison.Ordinal)) throw new InvalidDataException("运行环境安装程序的微软签名无效。");
            }
            finally { data.State = 2; WinVerifyTrust(new IntPtr(-1), ref action, ref data); Marshal.FreeHGlobal(info); Marshal.FreeCoTaskMem(name); }
        }
    }
}
