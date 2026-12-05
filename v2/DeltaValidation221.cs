using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
    internal static class DeltaValidation221
    {
        private sealed class Handler : HttpMessageHandler
        {
            internal byte[] Bytes;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Bytes) });
        }
        private sealed class Progress : IProgress<GitHubUpdate221.Progress> { public void Report(GitHubUpdate221.Progress value) { } }
        internal static int Run(string folder)
        {
            var report = new List<string>(); string keyFile = Path.Combine(folder, "ephemeral-test-key.pem");
            void Assert(bool value, string description) { if (!value) throw new InvalidDataException(description); }
            bool Refused(Action action) { try { action(); return false; } catch (Exception error) when (error is InvalidDataException || error is InvalidOperationException || error is IOException) { return true; } }
            try
            {
                Directory.CreateDirectory(folder); string fixtures = Path.Combine(folder, "fixtures"), target = Path.Combine(fixtures, "target");
                Assert(DeltaUpdate221.Allowed("2.2", "2.3.0", "2.2.21") && DeltaUpdate221.Allowed("2.2.21", "2.3", "2.2.21"), "only the major and designated final patch may upgrade to the next major");
                Assert(!DeltaUpdate221.Allowed("2.2.2", "2.3.0", "2.2.21") && !DeltaUpdate221.Allowed("2.2", "2.2.21", "2.2.21") && !DeltaUpdate221.Allowed("2.2.2", "2.2.21", "2.2.21") && !DeltaUpdate221.Allowed("2.2.21", "2.4.0", "2.2.21"), "intermediate patches, same-series updates and skipped majors must never use delta packages");
                using var rsa = RSA.Create(2048); File.WriteAllText(keyFile, rsa.ExportPkcs8PrivateKeyPem());
                var source = new GitHubUpdate221.Source { Repository = "example/PhainonLauncher", Branch = "main", PublicKey = rsa.ExportSubjectPublicKeyInfoPem() };
                GitHubUpdate221.Manifest Release(DeltaUpdate221.Artifact delta, string version = "2.3.0", string final = "2.2.21")
                {
                    var manifest = new GitHubUpdate221.Manifest { Product = "PhainonLauncher", Version = version, Tag = "v" + version, Channel = "stable", File = "PhainonLauncher-" + version + "-Setup.exe", Size = delta.Size + 100000, SHA256 = new string('A',64), Architecture = "x64", WindowsBuild = 19041, MinimumUpdater = "2.2.1", PreviousFinalVersion = final, Deltas = new[] { delta }, Notes = "Test" };
                    byte[] json = JsonSerializer.SerializeToUtf8Bytes(manifest), sig = Encoding.ASCII.GetBytes(Convert.ToBase64String(rsa.SignData(json, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
                    return GitHubUpdate221.Verify(source, json, sig, "stable");
                }
                foreach (var item in new[] { (Name:"base-major",Version:"2.2.0"), (Name:"base-final",Version:"2.2.21") })
                {
                    string previous = Path.Combine(fixtures, item.Name), zip = Path.Combine(folder, DeltaUpdate221.FileName(item.Version, "2.3.0"));
                    var delta = DeltaUpdate221.Build(new DeltaUpdate221.BuildRequest { BaseDirectory = previous, TargetDirectory = target, PreviousFinalVersion = "2.2.21", PrivateKey = keyFile, Output = zip }, source); var release = Release(delta);
                    string standaloneSigned = Path.Combine(folder, "standalone-signed-" + item.Name); Directory.CreateDirectory(standaloneSigned);
                    File.WriteAllBytes(Path.Combine(standaloneSigned, "update.json"), release.SignedJson); File.WriteAllBytes(Path.Combine(standaloneSigned, "update.sig"), release.Signature); File.WriteAllText(Path.Combine(standaloneSigned, "source.json"), JsonSerializer.Serialize(source));
                    InstallerBackend.InstallFiles(previous, Path.Combine(folder, "standalone-base-" + item.Name));
                    string installed = Path.Combine(folder, "installed-" + item.Name); InstallerBackend.InstallFiles(previous, installed); File.WriteAllText(Path.Combine(installed, "user-kept.json"), "{\"keep\":true}");
                    Assert(DeltaUpdate221.Select(release, installed, item.Version) != null, "matching installed fingerprints must select a delta");
                    var package = DeltaUpdate221.Inspect(zip, source, release, delta);
                    Assert(!DeltaUpdate221.Changed(package).Any(entry => entry.Path == "unchanged.txt") && !DeltaUpdate221.Changed(package).Any(entry => entry.Path == "obsolete.txt"), "unchanged and retired files must not be downloaded");
                    DeltaUpdate221.Apply(zip, installed, Path.Combine(folder, "work-" + item.Name), source, release, delta);
                    Assert(DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(installed, true)) == DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(target, false)) && File.Exists(Path.Combine(installed, "user-kept.json")) && !File.Exists(Path.Combine(installed, "obsolete.txt")), "actual staged delta application must match the full target and preserve unmanaged user data");
                }
                report.Add("PASS: only 2.2.0 and designated final 2.2.21 upgrade to 2.3.0; both actual transactions match full target hashes and retain unmanaged data. Intermediate major sources and nonadjacent/skipped-major paths are rejected.");
                foreach (var patch in new[] { (From:"target", To:"patch-one", Base:"2.3.0", Next:"2.3.1"), (From:"patch-one", To:"patch-two", Base:"2.3.1", Next:"2.3.2") })
                {
                    string previous = Path.Combine(fixtures, patch.From), next = Path.Combine(fixtures, patch.To), zip = Path.Combine(folder, DeltaUpdate221.FileName(patch.Base, patch.Next));
                    var delta = DeltaUpdate221.Build(new DeltaUpdate221.BuildRequest { BaseDirectory = previous, TargetDirectory = next, Output = zip, PrivateKey = keyFile }, source);
                    var release = Release(delta, patch.Next, null); string installed = Path.Combine(folder, "installed-" + patch.Next); InstallerBackend.InstallFiles(previous, installed);
                    DeltaUpdate221.Apply(zip, installed, Path.Combine(folder, "work-" + patch.Next), source, release, delta);
                    Assert(DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(installed, true)) == DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(next, false)), "actual adjacent patch transactions must equal the full target");
                }
                report.Add("PASS: actual adjacent patch transactions 2.3.0 to 2.3.1 and 2.3.1 to 2.3.2 exactly match full targets.");
                string baseFinal = Path.Combine(fixtures, "base-final"), archive = Path.Combine(folder, DeltaUpdate221.FileName("2.2.21", "2.3.0"));
                var artifact = new DeltaUpdate221.Artifact { BaseVersion = "2.2.21", File = Path.GetFileName(archive), Size = new FileInfo(archive).Length, SHA256 = DeltaUpdate221.Hash(archive), BaseFingerprint = DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(baseFinal, false)) }; var manifestFinal = Release(artifact);
                string standalone = Path.Combine(folder, "standalone-signed"); Directory.CreateDirectory(standalone);
                File.WriteAllBytes(Path.Combine(standalone, "update.json"), manifestFinal.SignedJson); File.WriteAllBytes(Path.Combine(standalone, "update.sig"), manifestFinal.Signature);
                File.WriteAllText(Path.Combine(standalone, "source.json"), JsonSerializer.Serialize(source));
                string mismatch = Path.Combine(folder, "mismatch"); InstallerBackend.InstallFiles(baseFinal, mismatch); File.WriteAllText(Path.Combine(mismatch, "unchanged.txt"), "user changed installed file");
                Assert(DeltaUpdate221.Select(manifestFinal, mismatch, "2.2.21") == null, "a changed baseline must select the complete installer");
                Assert(Refused(() => DeltaUpdate221.Apply(archive, mismatch, Path.Combine(folder,"no-work"), source, manifestFinal, artifact)), "mismatched baseline must be refused before touching installed files");
                string rollback = Path.Combine(folder, "rollback"); InstallerBackend.InstallFiles(baseFinal, rollback);
                Assert(Refused(() => DeltaUpdate221.Apply(archive, rollback, Path.Combine(folder,"rollback-work"), source, manifestFinal, artifact, () => throw new IOException("simulated registration failure"))), "completion failure must propagate");
                Assert(DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(rollback,true)) == artifact.BaseFingerprint, "completion failure must restore original files, obsolete entries and installation manifest");
                using (var locked = new FileStream(Path.Combine(rollback,"PhainonLauncher.dll"),FileMode.Open,FileAccess.Read,FileShare.Read))
                    Assert(Refused(() => DeltaUpdate221.Apply(archive, rollback, Path.Combine(folder,"locked-work"), source, manifestFinal, artifact)), "locked target must abort and roll back");
                Assert(DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(rollback,true)) == artifact.BaseFingerprint, "locked-file failures must retain the exact original installation");
                report.Add("PASS: baseline modifications fall back to full; locked-file and post-install registration failures restore the exact previous files and ownership manifest.");
                string data=Path.Combine(folder,"pending data"), versionFolder=UpdatePackage222.Folder(data,"2.3.0"); File.Copy(archive,Path.Combine(versionFolder,artifact.File));
                UpdatePackage222.Save(data,manifestFinal,true,artifact,source); var pending=UpdatePackage222.Load(data,source,"2.2.21"); Assert(UpdatePackage222.Delta(pending).BaseVersion=="2.2.21","signed delta selection must survive restart");
                var handler=new Handler{Bytes=File.ReadAllBytes(archive)};using var client=new HttpClient(handler);
                string downloaded=GitHubUpdate221.Download(source,manifestFinal,Path.Combine(folder,"download"),new Progress(),CancellationToken.None,client,artifact).GetAwaiter().GetResult();
                Assert(DeltaUpdate221.Hash(downloaded)==artifact.SHA256,"ZIP transfers must verify SHA-256 and selected release URL");
                string evil=Path.Combine(folder,"evil.zip");File.Copy(archive,evil);using(var zip=ZipFile.Open(evil,ZipArchiveMode.Update)){using var writer=new StreamWriter(zip.CreateEntry("files/../escape.txt").Open());writer.Write("escape");}
                Assert(Refused(()=>DeltaUpdate221.Inspect(evil,source,manifestFinal,artifact)),"extra traversal entries must be refused");
                string unsigned=Path.Combine(folder,"unsigned.zip");File.Copy(archive,unsigned);using(var zip=ZipFile.Open(unsigned,ZipArchiveMode.Update)){zip.GetEntry("delta.sig").Delete();using var writer=new StreamWriter(zip.CreateEntry("delta.sig").Open());writer.Write(Convert.ToBase64String(new byte[256]));}
                Assert(Refused(()=>DeltaUpdate221.Inspect(unsigned,source,manifestFinal,artifact)),"invalid signed inner manifests must be refused");
                Assert(Refused(()=>DeltaUpdate221.Build(new DeltaUpdate221.BuildRequest{BaseDirectory=Path.Combine(fixtures,"base-middle"),TargetDirectory=baseFinal,PreviousFinalVersion="2.2.21",Output=Path.Combine(folder,"forbidden.zip"),PrivateKey=keyFile},source)),"the publishing builder itself must refuse skipped patch packages");
                report.Add("PASS: signed pending delta persistence, real ZIP transfer/hash verification, tampered signatures and traversal rejection. Builder refuses 2.2.2 → 2.2.21. No fixture executable was run; temporary signing key removed.");
                File.WriteAllLines(Path.Combine(folder,"delta-validation.txt"),report);return 0;
            }
            catch(Exception error){report.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(folder,"delta-validation.txt"),report);return 1;}
            finally{if(File.Exists(keyFile))File.Delete(keyFile);}
        }
    }
}
