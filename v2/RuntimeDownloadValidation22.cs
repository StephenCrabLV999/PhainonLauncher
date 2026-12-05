using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static class RuntimeDownloadValidation22
    {
        private sealed class Handler : HttpMessageHandler
        {
            internal Func<HttpResponseMessage> Respond;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.FromResult(Respond()); }
        }
        private sealed class Reports : IProgress<RuntimeDownload22.Transfer> { internal List<RuntimeDownload22.Transfer> Items = new(); public void Report(RuntimeDownload22.Transfer value) => Items.Add(value); }
        internal static int Run(string folder, string official)
        {
            Directory.CreateDirectory(folder); var report = new List<string>(); void Assert(bool value, string message) { if (!value) throw new InvalidDataException(message); }
            try
            {
                var packages = RuntimeDownload22.Packages(); Assert(packages.Length == 4 && packages.First().Id == "vc" && packages.Last().Id == "net8", "prerequisites must be ordered, plugin runtime optional");
                if (official != null)
                {
                    foreach (var package in packages) RuntimeDownload22.Verify(package, Path.Combine(official, package.Id + "-" + package.Version + ".exe"));
                    report.Add("PASS: all four real official packages match pinned SHA-512, trusted Authenticode and Microsoft publisher. No system installation performed.");
                }
                byte[] bytes = RandomNumberGenerator.GetBytes(1024 * 1024);
                var sample = new RuntimeDownload22.Package { Id = "net10", Name = "probe", Version = "1", Url = "https://builds.dotnet.microsoft.com/probe.exe", Size = bytes.Length, SHA512 = Convert.ToHexString(SHA512.HashData(bytes)), Required = true };
                var handler = new Handler { Respond = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) } }; using var client = new HttpClient(handler);
                var progress = new Reports(); string file = RuntimeDownload22.Download(sample, Path.Combine(folder, "valid"), progress, CancellationToken.None, client, false).GetAwaiter().GetResult();
                Assert(File.ReadAllBytes(file).SequenceEqual(bytes) && progress.Items.Any(p => p.Bytes == bytes.Length && p.Total == bytes.Length) && progress.Items.Any(p => p.Phase == "正在校验"), "download must report real progress and verify before completion");
                handler.Respond = () => throw new IOException("network must not be used for verified cache"); RuntimeDownload22.Download(sample, Path.GetDirectoryName(file), progress, CancellationToken.None, client, false).GetAwaiter().GetResult();
                report.Add("PASS: streamed download/progress/size/hash verification and reusing a verified download.");
                handler.Respond = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[bytes.Length]) };
                bool corrupt = false; try { RuntimeDownload22.Download(sample, Path.Combine(folder, "corrupt"), progress, CancellationToken.None, client, false).GetAwaiter().GetResult(); } catch (InvalidDataException) { corrupt = true; }
                Assert(corrupt && !Directory.EnumerateFiles(Path.Combine(folder, "corrupt")).Any(), "corrupt downloads must never reach the installer and partial files must be removed");
                handler.Respond = () => { var response = new HttpResponseMessage(HttpStatusCode.Redirect); response.Headers.Location = new Uri("http://example.org/probe.exe"); return response; };
                bool redirect = false; try { RuntimeDownload22.Download(sample, Path.Combine(folder, "redirect"), progress, CancellationToken.None, client, false).GetAwaiter().GetResult(); } catch (InvalidDataException) { redirect = true; } Assert(redirect, "untrusted/insecure redirects must be rejected");
                using var cancel = new CancellationTokenSource(); cancel.Cancel(); bool canceled = false; try { RuntimeDownload22.Download(sample, Path.Combine(folder, "canceled"), progress, cancel.Token, client, false).GetAwaiter().GetResult(); } catch (OperationCanceledException) { canceled = true; } Assert(canceled, "cancel must stop downloads");
                report.Add("PASS: corrupted downloads, untrusted redirects, cancellation and partial-file cleanup.");
                bool called = false;
                bool restart = RuntimeDownload22.Install(sample, file, folder, start => { Assert(start.Verb == "runas" && start.Arguments.Contains("/quiet /norestart"), "system .NET install must use elevation and suppress forced restart"); called = true; return Task.FromResult(3010); }, false).GetAwaiter().GetResult(); Assert(called && restart, "install must wait for process result and preserve reboot-required state");
                bool failed = false; try { RuntimeDownload22.Install(sample, file, folder, _ => Task.FromResult(1603), false).GetAwaiter().GetResult(); } catch (IOException) { failed = true; } Assert(failed, "installer failure must not be reported as success");
                bool uac = false; try { RuntimeDownload22.Install(sample, file, folder, _ => throw new Win32Exception(1223), false).GetAwaiter().GetResult(); } catch (OperationCanceledException) { uac = true; } Assert(uac, "canceling UAC must be recoverable");
                report.Add("PASS: automatic installer invocation, argument/elevation mapping, completion wait, reboot-required, failure and UAC cancellation (simulated process runner; system unchanged).");
                File.WriteAllLines(Path.Combine(folder, "runtime-download-validation.txt"), report); return 0;
            }
            catch (Exception error) { report.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "runtime-download-validation.txt"), report); return 1; }
        }
    }
}
