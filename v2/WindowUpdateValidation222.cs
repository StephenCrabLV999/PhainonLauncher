using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        internal async Task ValidateUpdateExit222(string folder)
        {
            try
            {
                await Task.Delay(1200); Directory.CreateDirectory(folder);
                using var rsa = RSA.Create(2048);
                byte[] payload = Encoding.ASCII.GetBytes("MZ simulated update, never executed");
                var source = new GitHubUpdate221.Source { Repository = "example/PhainonLauncher", Branch = "main", PublicKey = rsa.ExportSubjectPublicKeyInfoPem() };
                var manifest = new GitHubUpdate221.Manifest { Product = "PhainonLauncher", Version = "9.0.0", Tag = "v9.0.0", Channel = "preview", File = "PhainonLauncher-9.0.0-Setup.exe", Size = payload.Length, SHA256 = Convert.ToHexString(SHA256.HashData(payload)), Architecture = "x64", WindowsBuild = 19041, MinimumUpdater = "2.2.1", Notes = "仅用于隔离测试，不会执行安装包。" };
                byte[] json = JsonSerializer.SerializeToUtf8Bytes(manifest), sig = Encoding.ASCII.GetBytes(Convert.ToBase64String(rsa.SignData(json, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
                manifest = GitHubUpdate221.Verify(source, json, sig, "preview");
                File.WriteAllBytes(Path.Combine(UpdatePackage222.Folder(DataDirectory, manifest.Version), manifest.File), payload);
                pendingUpdate = UpdatePackage222.Save(DataDirectory, manifest, true); availableUpdate = manifest;
                Model.Runtime.Begin(Game.Genshin);
                if (await BeforeUpdateExit222()) throw new InvalidDataException("First dialog must be canceled.");
                if (pendingUpdate.Ticket.InstallOnStartup) throw new InvalidDataException("Cancel must not schedule an update.");
                if (!await BeforeUpdateExit222()) throw new InvalidDataException("Second dialog must schedule next startup.");
                if (!UpdatePackage222.Load(DataDirectory, source, App.Version).Ticket.InstallOnStartup) throw new InvalidDataException("Next-start choice did not persist.");
                File.WriteAllText(Path.Combine(folder, "window-update-validation.txt"), "PASS: real exit dialogs while a simulated game is active; immediate install disabled, cancel preserves the session, next-start choice persists. No game or installer executed.");
            }
            catch (Exception error) { Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "window-update-validation.txt"), "FAIL: " + error); }
            finally { pendingUpdate = null; Model.Runtime.Failed(Game.Genshin); State.SetCloseBehavior("Exit"); Quit(); }
        }
    }
}
