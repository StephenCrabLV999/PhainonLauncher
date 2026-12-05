using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static class GitHubUpdate221
    {
        internal sealed class Source { public string Repository { get; set; } public string Branch { get; set; } public string PublicKey { get; set; } }
        internal sealed class Manifest
        {
            public string Product { get; set; }
            public string Version { get; set; }
            public string Tag { get; set; }
            public string Channel { get; set; }
            public string File { get; set; }
            public long Size { get; set; }
            public string SHA256 { get; set; }
            public string Notes { get; set; }
            public Dictionary<string, string> NotesByLanguage { get; set; }
            public int WindowsBuild { get; set; }
            public string Architecture { get; set; }
            public string MinimumUpdater { get; set; }
            public string PreviousFinalVersion { get; set; }
            public DeltaUpdate221.Artifact[] Deltas { get; set; }
            internal bool IsDeltaArchive;
            internal byte[] SignedJson, Signature;
        }
        internal sealed record Progress(long Bytes, long Total, double Speed);
        internal static Source Configuration()
        {
            using var stream = typeof(GitHubUpdate221).Assembly.GetManifestResourceStream("Phainon.UpdateSource");
            return JsonSerializer.Deserialize<Source>(stream);
        }
        internal static bool Configured(Source source) => source != null && Regex.IsMatch(source.Repository ?? "", @"^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}$") && Regex.IsMatch(source.Branch ?? "", @"^[A-Za-z0-9_.-]{1,100}$") && !string.IsNullOrEmpty(source.PublicKey);
        internal static Version Number(string value) => Regex.IsMatch(value ?? "", @"^\d+\.\d+(?:\.\d+){0,2}$") && Version.TryParse(value, out var parsed) ? new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision)) : throw new InvalidDataException("更新版本号无效。");
        internal static Manifest Verify(Source source, byte[] json, byte[] signature, string channel)
        {
            using var key = RSA.Create(); key.ImportFromPem(source.PublicKey);
            byte[] signed;
            try { signed = Convert.FromBase64String(System.Text.Encoding.ASCII.GetString(signature).Trim()); }
            catch (FormatException) { throw new InvalidDataException("更新签名无效。"); }
            if (!key.VerifyData(json, signed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw new InvalidDataException("更新签名校验失败，已停止更新。");
            var manifest = JsonSerializer.Deserialize<Manifest>(json);
            if (manifest == null || manifest.Product != "PhainonLauncher" || manifest.Channel != channel || manifest.Tag != "v" + manifest.Version || manifest.File != "PhainonLauncher-" + manifest.Version + "-Setup.exe" || manifest.Size <= 0 || manifest.Size > 512L * 1024 * 1024 || !Regex.IsMatch(manifest.SHA256 ?? "", "^[A-Fa-f0-9]{64}$") || manifest.Architecture != "x64" || manifest.WindowsBuild < 19041 || (manifest.Notes?.Length ?? 0) > 30000) throw new InvalidDataException("更新清单格式无效。");
            if (manifest.NotesByLanguage != null && (manifest.NotesByLanguage.Count > 4 || manifest.NotesByLanguage.Any(item => item.Key is not ("zh-CN" or "en-US" or "ja-JP" or "ko-KR") || (item.Value?.Length ?? 0) > 30000))) throw new InvalidDataException("更新清单格式无效。");
            _ = Number(manifest.Version); _ = Number(manifest.MinimumUpdater); DeltaUpdate221.ValidateRelease(manifest); manifest.SignedJson = json; manifest.Signature = signature; return manifest;
        }
        internal static HttpClient Client() => new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan };
        private static async Task<byte[]> Read(HttpClient client, Uri uri, int maximum, CancellationToken cancellation)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri); request.Headers.UserAgent.ParseAdd("PhainonLauncher/" + App.Version);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation); timeout.CancelAfter(TimeSpan.FromSeconds(30));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode) throw new IOException("无法连接 GitHub 更新源，请稍后重试。");
            if (response.Content.Headers.ContentLength > maximum) throw new InvalidDataException("更新清单过大。");
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token); using var output = new MemoryStream(); byte[] buffer = new byte[16384]; int read;
            while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0) { if (output.Length + read > maximum) throw new InvalidDataException("更新清单过大。"); output.Write(buffer, 0, read); }
            return output.ToArray();
        }
        internal static bool IsMajor(string version) { var number = Number(version); return number.Build == 0 && number.Revision == 0; }
        internal static async Task<Manifest> Check(Source source, bool preview, CancellationToken cancellation, HttpClient client = null, string currentVersion = null, bool majorOnly = false)
        {
            if (!Configured(source)) throw new InvalidOperationException("尚未配置 GitHub 更新仓库。");
            using var owned = client == null ? Client() : null; client ??= owned;
            Manifest latest = null;
            foreach (string channel in preview ? new[] { "stable", "preview" } : new[] { "stable" })
            {
                string root = "https://raw.githubusercontent.com/" + source.Repository + "/" + source.Branch + "/updates/" + channel + (majorOnly ? "/latest-major" : "/latest");
                string selected = root + "-v2";
                byte[] json = await Read(client, new Uri(selected + ".json"), 65536, cancellation);
                if (json == null) { selected = root; json = await Read(client, new Uri(selected + ".json"), 65536, cancellation); }
                if (json == null) continue;
                byte[] signature = await Read(client, new Uri(selected + ".sig"), 4096, cancellation); if (signature == null) throw new InvalidDataException("更新签名缺失。");
                var manifest = Verify(source, json, signature, channel);
                if (majorOnly && !IsMajor(manifest.Version)) throw new InvalidDataException("大版本更新清单包含小版本。");
                if (latest == null || Number(manifest.Version) > Number(latest.Version)) latest = manifest;
            }
            return latest != null && Number(latest.Version) > Number(currentVersion ?? App.Version) ? latest : null;
        }
        internal static bool AllowedDownload(Uri uri, Source source, Manifest manifest, bool first) => uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && (first ? uri.Host == "github.com" && uri.AbsolutePath == "/" + source.Repository + "/releases/download/" + manifest.Tag + "/" + manifest.File : new[] { "github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com", "github-releases.githubusercontent.com" }.Contains(uri.Host, StringComparer.OrdinalIgnoreCase));
        internal static Manifest Transport(Manifest release, DeltaUpdate221.Artifact delta) => delta == null ? release : new Manifest { Version = release.Version, Tag = release.Tag, File = delta.File, Size = delta.Size, SHA256 = delta.SHA256, IsDeltaArchive = true };
        internal static async Task<string> Download(Source source, Manifest manifest, string folder, IProgress<Progress> progress, CancellationToken cancellation, HttpClient client = null, DeltaUpdate221.Artifact delta = null)
        {
            if (!Configured(source)) throw new InvalidOperationException("尚未配置 GitHub 更新仓库。");
            manifest = Transport(manifest, delta);
            Directory.CreateDirectory(folder); string file = Path.Combine(folder, manifest.File), partial = file + ".part";
            using var owned = client == null ? Client() : null; client ??= owned;
            try
            {
                Uri uri = new("https://github.com/" + source.Repository + "/releases/download/" + manifest.Tag + "/" + manifest.File); HttpResponseMessage response = null;
                for (int hop = 0; hop <= 5; hop++)
                {
                    if (!AllowedDownload(uri, source, manifest, hop == 0)) throw new InvalidDataException("更新下载地址无效。");
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation); timeout.CancelAfter(TimeSpan.FromSeconds(30));
                    response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                    if ((int)response.StatusCode is >= 300 and < 400)
                    {
                        var location = response.Headers.Location; response.Dispose(); response = null;
                        if (location == null || hop == 5) throw new IOException("更新下载跳转异常。"); uri = location.IsAbsoluteUri ? location : new Uri(uri, location); continue;
                    }
                    break;
                }
                using (response)
                {
                    if (response == null || !response.IsSuccessStatusCode) throw new IOException("更新下载失败，请重试。");
                    if (response.Content.Headers.ContentLength is long size && size != manifest.Size) throw new InvalidDataException("更新文件大小不匹配。");
                    await using var input = await response.Content.ReadAsStreamAsync(cancellation); await using var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
                    byte[] buffer = new byte[131072]; long received = 0, last = 0; double then = 0; var time = Stopwatch.StartNew();
                    progress.Report(new(0, manifest.Size, 0));
                    while (true)
                    {
                        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellation); idle.CancelAfter(TimeSpan.FromSeconds(30));
                        int read = await input.ReadAsync(buffer, idle.Token); if (read == 0) break;
                        received += read; if (received > manifest.Size) throw new InvalidDataException("更新文件大小不匹配。"); await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
                        double now = time.Elapsed.TotalSeconds;
                        if (now - then >= .2 || received == manifest.Size) { progress.Report(new(received, manifest.Size, (received - last) / Math.Max(.001, now - then))); last = received; then = now; }
                    }
                    if (received != manifest.Size) throw new InvalidDataException("更新下载不完整。");
                }
                await Task.Run(() => VerifyFile(manifest, partial), cancellation); File.Move(partial, file, true); return file;
            }
            finally { if (File.Exists(partial)) File.Delete(partial); }
        }
        internal static void VerifyFile(Manifest manifest, string file)
        {
            using var stream = File.OpenRead(file);
            if (stream.Length != manifest.Size || !Convert.ToHexString(SHA256.HashData(stream)).Equals(manifest.SHA256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("更新文件校验失败，已停止安装。");
            stream.Position = 0; if (stream.ReadByte() != (manifest.IsDeltaArchive ? 'P' : 'M') || stream.ReadByte() != (manifest.IsDeltaArchive ? 'K' : 'Z')) throw new InvalidDataException("更新安装包格式无效。");
        }
    }
}
