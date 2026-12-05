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
    internal static class UpdateValidation222
    {
        private sealed class Handler : HttpMessageHandler
        {
            internal Func<Uri, byte[]> Respond;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Respond(request.RequestUri)) });
        }
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder); var report = new List<string>();
            void Assert(bool value, string message) { if (!value) throw new InvalidDataException(message); }
            try
            {
                string data = Path.Combine(folder, "user data"); var state = new LauncherState(data, AppContext.BaseDirectory);
                Assert(!state.AutomaticUpdateInstallation && !state.MajorUpdatesOnly && state.AvailableUpdateNotices, "patch-upgrade defaults must preserve manual updates and enable discovery announcements");
                state.SetUpdatePolicy(true, true, false); state.RecordAvailableUpdate("2.3.0");
                state = new LauncherState(data, AppContext.BaseDirectory);
                Assert(state.AutomaticUpdateInstallation && state.MajorUpdatesOnly && !state.AvailableUpdateNotices && state.LastNotifiedUpdate == "2.3.0", "independent policies and announcement deduplication must persist");
                Assert(SettingsGroups222.All.SelectMany(group => group.Items).Distinct().Count() == 14 && SettingsGroups222.For("motion").Key == "appearance" && SettingsGroups222.For("paths").Key == "games", "every original section must have exactly one category");
                report.Add("PASS: migrated policy defaults, preference persistence, announcement version and complete settings classification.");
                using var rsa = RSA.Create(2048); var source = new GitHubUpdate221.Source { Repository = "example/PhainonLauncher", Branch = "main", PublicKey = rsa.ExportSubjectPublicKeyInfoPem() };
                byte[] payload = Encoding.ASCII.GetBytes("MZ harmless validation payload");
                byte[] Json(string version) => JsonSerializer.SerializeToUtf8Bytes(new GitHubUpdate221.Manifest { Product = "PhainonLauncher", Version = version, Tag = "v" + version, Channel = "stable", File = "PhainonLauncher-" + version + "-Setup.exe", Size = payload.Length, SHA256 = Convert.ToHexString(SHA256.HashData(payload)), Notes = "Test", Architecture = "x64", WindowsBuild = 19041, MinimumUpdater = "2.2.1" });
                byte[] Sign(byte[] json) => Encoding.ASCII.GetBytes(Convert.ToBase64String(rsa.SignData(json, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
                var handler = new Handler { Respond = uri => { byte[] json = Json(uri.AbsolutePath.Contains("latest-major") ? "2.3.0" : "2.3.2"); return uri.AbsolutePath.EndsWith(".sig") ? Sign(json) : json; } };
                using var client = new HttpClient(handler);
                Assert(GitHubUpdate221.Check(source, false, CancellationToken.None, client, "2.2.2", true).GetAwaiter().GetResult().Version == "2.3.0", "major-only index must retain the major release even after a patch becomes latest");
                Assert(GitHubUpdate221.Check(source, false, CancellationToken.None, client, "2.2.2").GetAwaiter().GetResult().Version == "2.3.2", "normal checks must accept patches");
                Assert(GitHubUpdate221.IsMajor("2.3") && GitHubUpdate221.IsMajor("2.3.0") && !GitHubUpdate221.IsMajor("2.3.1"), "two-part and zero-patch releases must share major semantics");
                report.Add("PASS: independent major index finds 2.3.0 behind latest 2.3.2; normal channels still receive patches.");
                byte[] raw = Json("2.3.2"); var manifest = GitHubUpdate221.Verify(source, raw, Sign(raw), "stable");
                string versionFolder = UpdatePackage222.Folder(data, manifest.Version); File.WriteAllBytes(Path.Combine(versionFolder, manifest.File), payload);
                var pending = UpdatePackage222.Save(data, manifest, true); pending.Ticket.InstallOnStartup = true; UpdatePackage222.SaveTicket(data, pending);
                var restored = UpdatePackage222.Load(data, source, "2.2.2");
                Assert(restored.Ticket.DeferredForGame && restored.Ticket.InstallOnStartup && restored.File == pending.File, "deferred game updates and next-start choice must survive process restart");
                File.WriteAllText(restored.File, "MZ tampered"); bool refused = false;
                try { UpdatePackage222.Load(data, source, "2.2.2"); } catch (InvalidDataException) { refused = true; }
                Assert(refused, "pending packages must be reverified before use"); File.WriteAllBytes(restored.File, payload);
                File.WriteAllText(Path.Combine(UpdatePackage222.Root(data), "pending.json"), "{\"Version\":\"../outside\",\"Channel\":\"stable\"}"); refused = false;
                try { UpdatePackage222.Load(data, source, "2.2.2"); } catch (InvalidDataException) { refused = true; }
                Assert(refused, "untrusted ticket paths must never escape the update store"); UpdatePackage222.SaveTicket(data, pending);
                report.Add("PASS: signed durable pending state, deferred/next-start persistence, re-verification, tamper and path traversal rejection. No executable was run.");
                string install = Path.Combine(folder, "installed"), cache = Path.Combine(folder, "uninstaller", "PhainonLauncher.Setup.exe"); Directory.CreateDirectory(install); Directory.CreateDirectory(Path.GetDirectoryName(cache));
                string executable = Path.Combine(AppContext.BaseDirectory, "PhainonLauncher.exe"); File.Copy(executable, Path.Combine(install, "PhainonLauncher.exe")); File.WriteAllText(cache, "previous installer");
                InstallerRetention222.Stage(executable, cache, install, App.Version);
                Assert(File.Exists(cache + ".previous.exe") && !InstallerRetention222.Confirm(cache, install, "0.0.0") && File.Exists(cache + ".previous.exe"), "old uninstaller must survive an unconfirmed/failed startup");
                Assert(InstallerRetention222.Confirm(cache, install, App.Version) && File.Exists(cache) && !File.Exists(cache + ".previous.exe"), "only matching successful client/installer versions may retire the previous package");
                string oldFolder = UpdatePackage222.Folder(data, "2.2.1"); File.WriteAllText(Path.Combine(oldFolder, "PhainonLauncher-2.2.1-Setup.exe"), "old"); File.WriteAllText(Path.Combine(oldFolder, "unrelated.txt"), "keep");
                UpdatePackage222.Cleanup(UpdatePackage222.Root(data), "2.2.2");
                Assert(!File.Exists(Path.Combine(oldFolder, "PhainonLauncher-2.2.1-Setup.exe")) && File.Exists(Path.Combine(oldFolder, "unrelated.txt")) && File.Exists(pending.File), "cleanup must retain newer pending updates and unrelated files");
                report.Add("PASS: previous installer retained until confirmed success; current uninstaller kept; old managed downloads cleaned without touching future packages or unrelated files.");
                File.WriteAllLines(Path.Combine(folder, "update-validation-2.2.2.txt"), report); return 0;
            }
            catch (Exception error) { report.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "update-validation-2.2.2.txt"), report); return 1; }
        }
    }
}
