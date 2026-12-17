using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static class UpdateValidation221
    {
        internal static int Published(string folder)
        {
            Directory.CreateDirectory(folder);
            try
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(12));
                var source = GitHubUpdate221.Configuration();
                var direct = GitHubUpdate221.Check(source, false, cancellation.Token, currentVersion: "2.4.1").GetAwaiter().GetResult();
                if (direct == null || direct.Version != App.Version || direct.Deltas?.Length > 0) throw new InvalidDataException("The direct update route must use the current signed full installer.");
                var update = GitHubUpdate221.Check(source, true, cancellation.Token, currentVersion: "2.2.0").GetAwaiter().GetResult();
                if (update == null) throw new InvalidDataException("The public signed update index is missing.");
                string file = GitHubUpdate221.Download(source, update, Path.Combine(folder, "download"), new Progress(), cancellation.Token).GetAwaiter().GetResult();
                GitHubUpdate221.VerifyFile(update, file);
                File.WriteAllText(Path.Combine(folder, "published-update-validation.txt"), "PASS: signed stable index selects the current full installer from 2.4.1; real Release download, exact size and SHA-256 verified for " + update.Version + ". Installer not executed.");
                return 0;
            }
            catch (Exception error) { File.WriteAllText(Path.Combine(folder, "published-update-validation.txt"), "FAIL: " + error); return 1; }
        }
        private sealed class Handler : HttpMessageHandler
        {
            internal Func<Uri, HttpResponseMessage> Respond;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation) { cancellation.ThrowIfCancellationRequested(); return Task.FromResult(Respond(request.RequestUri)); }
        }
        private sealed class Progress : IProgress<GitHubUpdate221.Progress> { internal List<GitHubUpdate221.Progress> Items = new(); public void Report(GitHubUpdate221.Progress progress) => Items.Add(progress); }
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder); var report = new List<string>(); void Assert(bool value, string message) { if (!value) throw new InvalidDataException(message); }
            try
            {
                using var rsa = RSA.Create(2048); var source = new GitHubUpdate221.Source { Repository = "example/PhainonLauncher", Branch = "main", PublicKey = rsa.ExportSubjectPublicKeyInfoPem() };
                byte[] payload = RandomNumberGenerator.GetBytes(1024 * 1024); payload[0] = (byte)'M'; payload[1] = (byte)'Z';
                GitHubUpdate221.Manifest Create(string version, string channel) => new() { Product = "PhainonLauncher", Version = version, Tag = "v" + version, Channel = channel, File = "PhainonLauncher-" + version + "-Setup.exe", Size = payload.Length, SHA256 = Convert.ToHexString(SHA256.HashData(payload)), Architecture = "x64", WindowsBuild = 19041, MinimumUpdater = "2.2.1", Notes = "Test update" };
                byte[] Signature(byte[] json) => Encoding.ASCII.GetBytes(Convert.ToBase64String(rsa.SignData(json, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
                var stable = Create("2.2.2", "stable"); var preview = Create("2.2.3", "preview");
                byte[] stableJson = JsonSerializer.SerializeToUtf8Bytes(stable), previewJson = JsonSerializer.SerializeToUtf8Bytes(preview);
                Assert(GitHubUpdate221.Verify(source, stableJson, Signature(stableJson), "stable").Version == stable.Version, "signed manifest must verify");
                bool refused = false; try { GitHubUpdate221.Verify(source, previewJson, Signature(stableJson), "preview"); } catch (InvalidDataException) { refused = true; } Assert(refused, "tampered manifest must be rejected");
                refused = false; try { GitHubUpdate221.Verify(source, stableJson, Signature(stableJson), "preview"); } catch (InvalidDataException) { refused = true; } Assert(refused, "channel mismatch must be rejected");
                Assert(GitHubUpdate221.Number("2.10") > GitHubUpdate221.Number("2.9.9") && GitHubUpdate221.Number("2.2") == GitHubUpdate221.Number("2.2.0"), "version ordering must compare numbers");
                var handler = new Handler { Respond = uri =>
                {
                    byte[] json = uri.AbsolutePath.Contains("/preview/") ? previewJson : stableJson;
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(uri.AbsolutePath.EndsWith(".sig") ? Signature(json) : json) };
                } }; using var client = new HttpClient(handler);
                Assert(GitHubUpdate221.Check(source, false, CancellationToken.None, client, "2.2.1").GetAwaiter().GetResult().Version == "2.2.2", "stable must not receive preview releases");
                Assert(GitHubUpdate221.Check(source, true, CancellationToken.None, client, "2.2.1").GetAwaiter().GetResult().Version == "2.2.3", "preview must select the newest signed channel");
                report.Add("PASS: pinned RSA signature, tamper/channel rejection, numeric versions and stable/preview selection from static GitHub indexes.");
                handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) };
                var progress = new Progress(); string file = GitHubUpdate221.Download(source, stable, Path.Combine(folder, "valid"), progress, CancellationToken.None, client).GetAwaiter().GetResult();
                Assert(progress.Items.Last().Bytes == payload.Length && File.ReadAllBytes(file).SequenceEqual(payload), "download/progress/hash must remain bound to the selected release");
                payload[10] ^= 1; refused = false; try { GitHubUpdate221.Download(source, stable, Path.Combine(folder, "invalid"), progress, CancellationToken.None, client).GetAwaiter().GetResult(); } catch (InvalidDataException) { refused = true; }
                Assert(refused && !Directory.EnumerateFiles(Path.Combine(folder, "invalid")).Any(), "bad package must be refused and partial cleaned");
                handler.Respond = _ => { var response = new HttpResponseMessage(HttpStatusCode.Redirect); response.Headers.Location = new Uri("https://example.org/unsigned.exe"); return response; };
                refused = false; try { GitHubUpdate221.Download(source, stable, Path.Combine(folder, "redirect"), progress, CancellationToken.None, client).GetAwaiter().GetResult(); } catch (InvalidDataException) { refused = true; } Assert(refused, "external redirects must be refused");
                report.Add("PASS: progress, exact size/hash and EXE checks; corrupted packages, unrelated redirects and partial-file cleanup. No real installer executed.");
                var state = new LauncherState(Path.Combine(folder, "preferences"), AppContext.BaseDirectory); state.SetUpdatePreferences(false, false); var reload = new LauncherState(Path.Combine(folder, "preferences"), AppContext.BaseDirectory); Assert(!reload.AutomaticUpdateChecks && !reload.PreviewUpdates, "update settings must survive reload");
                report.Add("PASS: update check and channel preferences persist independently of existing settings.");
                File.WriteAllLines(Path.Combine(folder, "update-validation-2.2.1.txt"), report); return 0;
            }
            catch (Exception error) { report.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "update-validation-2.2.1.txt"), report); return 1; }
        }
    }
}
