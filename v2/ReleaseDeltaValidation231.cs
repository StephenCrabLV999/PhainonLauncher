using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Phainon
{
    // Runs only on explicitly supplied isolated validation directories; never registers an install.
    internal static class ReleaseDeltaValidation231
    {
        internal sealed class Request
        {
            public string Base { get; set; }
            public string Target { get; set; }
            public string Signed { get; set; }
            public string Package { get; set; }
            public string Folder { get; set; }
        }
        internal static int Run(string requestFile)
        {
            Request r=null;
            try
            {
                r=JsonSerializer.Deserialize<Request>(File.ReadAllText(requestFile));
                string folder=Path.GetFullPath(r.Folder);
                foreach(string source in new[]{r.Base,r.Target,r.Signed})
                {
                    string path=Path.GetFullPath(source).TrimEnd('\\');
                    if(folder.Equals(path,StringComparison.OrdinalIgnoreCase)||folder.StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase)||path.StartsWith(folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Validation must use an isolated directory.");
                }
                if(Directory.Exists(folder))throw new IOException("Validation output already exists.");
                UpdatePackage222.NoLinks(folder);Directory.CreateDirectory(folder);
                var sourceConfig=GitHubUpdate221.Configuration();
                var manifest=GitHubUpdate221.Verify(sourceConfig,File.ReadAllBytes(Path.Combine(r.Signed,"update-v2.json")),File.ReadAllBytes(Path.Combine(r.Signed,"update-v2.sig")),"stable");
                string baseVersion=System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(r.Base,"PhainonLauncher.exe")).ProductVersion;
                var artifact=manifest.Deltas.Single(d=>GitHubUpdate221.Number(d.BaseVersion)==GitHubUpdate221.Number(baseVersion));
                GitHubUpdate221.VerifyFile(GitHubUpdate221.Transport(manifest,artifact),r.Package);
                string installed=Path.Combine(folder,"installed");InstallerBackend.InstallFiles(r.Base,installed);
                File.WriteAllText(Path.Combine(installed,"retained-personal-data.txt"),"isolated validation sentinel");
                if(DeltaUpdate221.Select(manifest,installed,baseVersion)==null)throw new InvalidDataException("Production baseline did not select the delta.");
                string data=Path.Combine(folder,"isolated data"),cache=UpdatePackage222.Folder(data,manifest.Version);
                File.Copy(r.Package,Path.Combine(cache,artifact.File));UpdatePackage222.Save(data,manifest,false,artifact,sourceConfig);
                var pending=UpdatePackage222.Load(data,sourceConfig,baseVersion);
                if(UpdatePackage222.Delta(pending)?.File!=artifact.File)throw new InvalidDataException("Delta selection did not survive restart.");
                DeltaUpdate221.Apply(r.Package,installed,Path.Combine(folder,"apply-work"),sourceConfig,manifest,artifact);
                if(DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(installed,true))!=DeltaUpdate221.Fingerprint(DeltaUpdate221.Snapshot(r.Target,false))||File.ReadAllText(Path.Combine(installed,"retained-personal-data.txt"))!="isolated validation sentinel")throw new InvalidDataException("Applied production files did not match full release.");
                File.WriteAllText(Path.Combine(folder,"release-delta-validation.txt"),"PASS: production delta selected from exact "+baseVersion+" baseline; signed pending ticket survives reload; actual file transaction equals full "+manifest.Version+" target and retains unmanaged personal data. No real registration, game or installer executed.");return 0;
            }
            catch(Exception error)
            {
                string report=Path.ChangeExtension(requestFile,"error.txt");File.WriteAllText(report,error.ToString());return 1;
            }
        }
    }
}
